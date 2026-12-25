using System;
using System.IO;
using Game.Core.Analytics;
using Game.Core.Consent;
using Game.Save;
using UnityEngine;

namespace Game.Cloud
{
    /// <summary>
    /// The cloud save in the running game (Phase 2 plan, M6): <see cref="CloudSync"/> on the player's save, and the service
    /// behind <see cref="ICloudGames"/>. Google's library starts by itself only where players do not have to be asked first
    /// (<see cref="Privacy.MustAsk"/>); everywhere else only once the player has tapped "Connect". What another phone added
    /// is taken in on the farm, when nothing else is going on there, and never in the middle of a hunt. Without a service
    /// (no Play Games number in <see cref="CloudConfig"/>) nothing of this shows.
    /// </summary>
    public static class CloudSave
    {
        const int NoWord = 0, SaidYes = 1, SaidNo = 2;
        /// <summary>Away for longer than this: another phone may have played meanwhile (seconds).</summary>
        const float LongAway = 60f;

        static CloudConfig config;
        static ICloudGames games;
        static CloudSync sync;
        static CloudNotes notes = new CloudNotes();
        static bool tried, asking;

        /// <summary>Something to show changed: connected or not, stored, a problem.</summary>
        public static event Action Changed;
        /// <summary>The farm in memory is another one now, joined with the stored one: the screen that shows it loads again.
        /// True: this phone had none of its own yet.</summary>
        public static event Action<bool> Joined;

        // ---------- what the game's screens give ----------

        /// <summary>The farm may be exchanged at this moment. Nobody says so in a hunt.</summary>
        public static Func<bool> MayReplace;
        /// <summary>Counts a farm's income up to now (the farm's own rule).</summary>
        public static Action<FarmData> CountOn;
        /// <summary>One line about a farm, for the list of saved games in Google's app.</summary>
        public static Func<SaveData, string> Describe;
        /// <summary>A picture file for the same list ("": none).</summary>
        public static string Cover = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            config = null;
            UseService(null);
            Changed = null; Joined = null;
            MayReplace = null; CountOn = null; Describe = null; Cover = "";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
#if UNITY_EDITOR
            if (TestCloud.On) UseService(TestCloud.Create());
#elif UNITY_ANDROID
            if (Config.HasId) UseService(new PlayGamesCloud());
#endif
            if (games != null) Keeper.Ensure();
        }

        /// <summary>Which service to use (null: none).</summary>
        public static void UseService(ICloudGames g)
        {
            SaveGame.Saved -= OnSaved;
            games = g;
            sync = null;
            tried = asking = false;
            notes = new CloudNotes();
            if (g == null) return;
            notes = ReadNotes();
            sync = new CloudSync(g, new ThisPhone(), notes, Config.storeEvery, Config.lookEvery);
            sync.Changed += OnChanged;
            SaveGame.Saved += OnSaved;
        }

        static void OnSaved() => sync?.Written();

        static void OnChanged()
        {
            if (asking && State != CloudState.Connecting)
            {
                // a player who closed the service's window again has not said yes
                asking = false;
                if (State != CloudState.Off) { notes.choice = SaidYes; WriteNotes(notes); }
            }
            Changed?.Invoke();
        }

        public static CloudConfig Config
        {
            get
            {
                if (config) return config;
                config = Resources.Load<CloudConfig>(CloudConfig.ResourceName);
                if (!config) config = ScriptableObject.CreateInstance<CloudConfig>();
                return config;
            }
        }

        // ---------- what to show ----------

        /// <summary>This version of the game can store a farm.</summary>
        public static bool Present => sync != null && RemoteTuning.GetBool("cloud_on", Config.on) && SaveGame.CanWrite;
        public static CloudState State => sync?.State ?? CloudState.Off;
        public static bool Busy => sync != null && sync.Busy;
        /// <summary>What went wrong last ("": nothing); it is tried again by itself.</summary>
        public static string Problem => sync?.Problem ?? "";
        /// <summary>Another phone's progress is there and waits until nothing else is going on.</summary>
        public static bool NewsWaiting => sync != null && sync.NewsWaiting;
        /// <summary>The player's name in Google Play Games.</summary>
        public static string Player => notes.player;
        /// <summary>When the farm was last stored (Unix seconds, 0: never on this phone).</summary>
        public static long StoredUtc => notes.storedUtc;
        /// <summary>The last stored farm waits on this phone for a connection.</summary>
        public static bool Waiting => notes.waiting;
        /// <summary>Whatever the cloud has to say at the start has been said. Purchases wait for it, so that a new phone does
        /// not give again what the stored farm has already.</summary>
        public static bool Settled => !Present || sync.Settled;

        // ---------- connecting ----------

        static bool MayStart => notes.choice == SaidYes || (notes.choice == NoWord && !Privacy.MustAsk);

        /// <summary>Connects without asking, where that is allowed: once a run, when there is a connection, and again when the
        /// service could not be reached.</summary>
        public static void StartQuietly()
        {
            if (!Present || State != CloudState.Off || !MayStart || !games.Online || (tried && Problem == "")) return;
            tried = true;
            sync.Connect(false);
        }

        /// <summary>Nothing has been played on this phone yet, and its player may have a farm in the cloud: worth a short wait
        /// before the first hunt begins.</summary>
        public static bool MayRestore => Present && MayStart && games.Online && SaveJoin.Fresh(SaveGame.Data);

        /// <summary>The player tapped "Connect".</summary>
        public static void Connect()
        {
            if (!Present) return;
            tried = asking = notes.told = true;
            sync.Connect(true);
        }

        /// <summary>The player no longer wants the farm stored. The stored one stays in their account, and theirs to delete.</summary>
        public static void TurnOff()
        {
            if (sync == null) return;
            notes.choice = SaidNo;
            WriteNotes(notes);
            sync.TurnOff();
            AnalyticsEvents.Log("cloud_off");
        }

        /// <summary>This phone's farm belongs to the account that is signed in now (<see cref="CloudState.OtherAccount"/>).</summary>
        public static void MoveHere() => sync?.MoveHere();

        public static void StoreNow() => sync?.Now();

        // ---------- the farm's question and its message ----------

        public static bool ShouldAsk => Present && State == CloudState.Off && !Busy && games.Online && CloudRules.ShouldAsk(notes, SaveGame.Data.huntsDone.Count, SaveGame.Now,
            RemoteTuning.GetInt("cloud_ask_from_hunts", Config.askFromHunts), Config.askAgainDays, Config.maxAsks);

        public static void Asked()
        {
            notes.asks++;
            notes.lastAskUtc = SaveGame.Now;
            WriteNotes(notes);
            AnalyticsEvents.Log("cloud_ask", ("time", notes.asks));
        }

        /// <summary>The farm is stored although the player never asked for it: to be told once.</summary>
        public static bool ToTell => Present && !notes.told && State == CloudState.On && notes.storedUtc > 0;

        public static void Told() { notes.told = true; WriteNotes(notes); }

        // ---------- the farm ----------

        public static void FarmOpened()
        {
            if (!Present) return;
            StartQuietly();
            sync.LookAgain();
        }

        /// <summary>Once a second while the farm is open.</summary>
        public static void Tick()
        {
            if (sync == null) return;
            if (!Present) { if (State != CloudState.Off) sync.TurnOff(); return; }   // switched off from outside
            if (!tried) StartQuietly();   // the connection is there now
            sync.Tick();
        }

        // ---------- this phone ----------

        sealed class ThisPhone : ICloudPhone
        {
            public SaveData Save => SaveGame.Data;
            public bool Write() => SaveGame.Save();
            public bool MayReplace => CloudSave.MayReplace != null && CloudSave.MayReplace();

            public bool Replace(SaveData joined, bool restored)
            {
                if (!SaveGame.Replace(joined)) return false;
                CloudSave.Joined?.Invoke(restored);
                return true;
            }

            public void CountOn(FarmData farm) => CloudSave.CountOn?.Invoke(farm);

            public CloudPage Page(SaveData save, string text) => new CloudPage
            {
                text = text,
                description = Describe?.Invoke(save) ?? "",
                playedMs = (long)(save.ads.playSeconds * 1000),
                progress = save.hunterXp,
                cover = !string.IsNullOrEmpty(Cover) && File.Exists(Cover) ? Cover : "",
            };

            public void Keep(CloudNotes n) => WriteNotes(n);
            public long Now => SaveGame.Now;
            public double Seconds => Time.realtimeSinceStartupAsDouble;
            public void Log(string evt, params (string, object)[] values) => AnalyticsEvents.Log(evt, values);
        }

        // the notes lie beside the save, but are not part of it: a stored farm does not carry them to another phone
        static string NotesPath => Path.Combine(Path.GetDirectoryName(SaveGame.FilePath) ?? "", "cloud.json");

        static CloudNotes ReadNotes()
        {
            CloudNotes n = null;
            try { if (SaveFile.TryRead(NotesPath, out var json, out _, out _)) n = JsonUtility.FromJson<CloudNotes>(json); }
            catch (Exception e) { Debug.LogWarning("[cloud] notes not read: " + e.Message); }
            return n ?? new CloudNotes();
        }

        /// <summary>For the editor's menus: this phone has never heard of a cloud.</summary>
        public static void ForgetNotes() => SaveFile.DeleteAll(NotesPath);

        static void WriteNotes(CloudNotes n)
        {
            try { SaveFile.Write(NotesPath, JsonUtility.ToJson(n)); }
            catch (Exception e) { Debug.LogWarning("[cloud] notes not written: " + e.Message); }
        }

        /// <summary>Stores the farm when the app goes to the background, in every scene.</summary>
        sealed class Keeper : MonoBehaviour
        {
            static Keeper instance;
            float leftAt;

            public static void Ensure()
            {
                if (instance) return;
                var go = new GameObject("CloudKeeper") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(go);
                instance = go.AddComponent<Keeper>();
            }

            void OnApplicationPause(bool paused)
            {
                if (sync == null) return;
                if (paused)
                {
                    leftAt = Time.realtimeSinceStartup;
                    if (Present) sync.Leaving();
                }
                else if (Time.realtimeSinceStartup - leftAt > LongAway) sync.LookAgain();
            }
        }
    }

    /// <summary>The farm's question to a player who is not connected (tested on its own).</summary>
    public static class CloudRules
    {
        public static bool ShouldAsk(CloudNotes n, int huntsDone, long now, int fromHunts, int againDays, int maxAsks) =>
            fromHunts > 0 && n.choice == 0 && huntsDone >= fromHunts && n.asks < maxAsks
            && (n.asks == 0 || now - n.lastAskUtc >= againDays * 86400L || now < n.lastAskUtc);
    }
}
