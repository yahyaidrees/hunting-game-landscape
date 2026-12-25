using System;
using System.IO;
using Game.Core.Analytics;
using UnityEngine;

namespace Game.Save
{
    /// <summary>
    /// The player's save (Phase 2 plan, M1): one file, <c>save.json</c> in the app's data folder, loaded on first
    /// use and kept in memory. Systems change <see cref="Data"/> and call <see cref="Save"/> at moments that
    /// matter (a hunt ends, the wallet changes, a purchase); anything else marked with <see cref="MarkDirty"/> is
    /// written when the app goes to the background or quits.
    ///
    /// The first time (no file yet) the save is filled from PlayerPrefs: the playtest builds' progress and the old
    /// game's keys (<see cref="LegacyPrefsImport"/>).
    /// </summary>
    public static class SaveGame
    {
        public const string FileName = "save.json";

        static SaveData data;
        static bool dirty, readOnly;
        static string overridePath;

        /// <summary>The save file. Tests point it at a temporary folder with <see cref="UsePath"/>.</summary>
        public static string FilePath => overridePath ?? Path.Combine(Application.persistentDataPath, FileName);

        public static SaveData Data { get { EnsureLoaded(); return data; } }
        public static bool IsLoaded => data != null;

        /// <summary>This launch created the save (a new player, or the first launch after the update).</summary>
        public static bool CreatedThisLaunch { get; private set; }

        /// <summary>Raised after every write.</summary>
        public static event Action Saved;

        /// <summary>The save as it was before the cloud's was joined into it, beside the save (for support).</summary>
        public static string BeforeJoinPath => Path.Combine(Path.GetDirectoryName(FilePath) ?? "", "save-before-cloud.json");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            data = null; dirty = readOnly = false; overridePath = null; CreatedThisLaunch = false; Saved = null;
        }

        /// <summary>Loads before the first scene, so every scene (Boot, or a scene played directly in the editor) finds it ready.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void LoadAtStart() => EnsureLoaded();

        /// <summary>For tests: use another file (null: the real one) and forget what is in memory.</summary>
        public static void UsePath(string path)
        {
            overridePath = path;
            data = null; dirty = readOnly = false; CreatedThisLaunch = false;
        }

        public static void EnsureLoaded()
        {
            if (data != null) return;
            Load(new PlayerPrefsReader());
            if (Application.isPlaying && overridePath == null) Keeper.Ensure();
        }

        /// <summary>Loads the file (or creates the save). Public for tests, which pass their own prefs.</summary>
        public static void Load(IPrefsReader prefs)
        {
            CreatedThisLaunch = false;
            readOnly = false;
            SaveData loaded = null;
            string path = FilePath;
            if (SaveFile.TryRead(path, out var json, out var source, out var damaged))
            {
                loaded = Parse(json);
                if (source == SaveFile.Source.Backup)
                    Report("save_restored_backup", path);
            }
            if (damaged != null) KeepDamagedCopy(damaged);

            bool write;
            if (loaded == null)
            {
                // a new player, the first launch after the update, or both copies damaged
                loaded = new SaveData { createdUtc = Now };
                LegacyPrefsImport.Import(loaded, prefs);
                CreatedThisLaunch = true;
                write = true;
                AnalyticsEvents.Log("save_created", ("veteran", loaded.veteran.isVeteran), ("no_ads", loaded.entitlements.noAds),
                                    ("unlock_all", loaded.entitlements.unlockAll), ("damaged", damaged != null));
            }
            else if (loaded.version > SaveData.CurrentVersion)
            {
                // written by a newer build: read it, but never write it back with fields this build does not know
                readOnly = true;
                write = false;
                loaded.FillNulls();
                Debug.LogWarning($"[save] file version {loaded.version} is newer than this build ({SaveData.CurrentVersion}); not writing it this session");
            }
            else write = SaveMigrations.Migrate(loaded);

            data = loaded;
            if (write) Save();
        }

        static SaveData Parse(string json)
        {
            try
            {
                var d = JsonUtility.FromJson<SaveData>(json);
                d?.FillNulls();
                return d;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[save] could not parse the save: " + e.Message);
                return null;
            }
        }

        public static void MarkDirty() => dirty = true;

        public static void SaveIfDirty() { if (dirty) Save(); }

        /// <summary>False when the file is a newer build's: it is read but never written, so nothing should be sold.</summary>
        public static bool CanWrite { get { EnsureLoaded(); return !readOnly; } }

        /// <summary>Writes the save now. False when it was not written (a full disk, or a newer build's file): a purchase
        /// is then not confirmed, so the shop delivers it again.</summary>
        public static bool Save()
        {
            if (data == null || readOnly) return false;
            data.savedUtc = Now;
            data.saveCount++;
            data.appVersion = Application.version;
            try
            {
                SaveFile.Write(FilePath, JsonUtility.ToJson(data, Application.isEditor));
                dirty = false;
            }
            catch (Exception e)
            {
                dirty = true;   // tried again at the next save or when the app pauses
                Debug.LogError("[save] write failed: " + e);
                AnalyticsEvents.Log("save_write_failed", ("error", e.GetType().Name));
                return false;
            }
            Saved?.Invoke();
            return true;
        }

        /// <summary>Puts another save in the place of this one and writes it: the one joined with the cloud's (M6). Whoever
        /// calls it reloads the screen that shows the save. The file as it was is kept (<see cref="BeforeJoinPath"/>).</summary>
        public static bool Replace(SaveData joined)
        {
            if (joined == null || !CanWrite) return false;
            try { SaveFile.Write(BeforeJoinPath, JsonUtility.ToJson(data)); }
            catch (Exception e) { Debug.LogWarning("[save] no copy of the save before the join: " + e.Message); }
            joined.FillNulls();
            data = joined;
            return Save();
        }

        /// <summary>Editor and tests: forget the save and delete its files (PlayerPrefs are not touched).</summary>
        public static void DeleteFiles()
        {
            data = null; dirty = readOnly = false;
            SaveFile.DeleteAll(FilePath);
        }

        public static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        static void KeepDamagedCopy(string path)
        {
            try
            {
                var copy = Path.Combine(Path.GetDirectoryName(path) ?? "", $"save-damaged-{Now}.json");
                File.Copy(path, copy, true);
                Report("save_damaged", path);
            }
            catch (Exception) { /* keeping the copy is a courtesy, never a reason to fail */ }
        }

        static void Report(string evt, string path)
        {
            Debug.LogWarning($"[save] {evt}: {path}");
            AnalyticsEvents.Log(evt);
        }

        sealed class PlayerPrefsReader : IPrefsReader
        {
            public bool HasKey(string key) => PlayerPrefs.HasKey(key);
            public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
        }

        /// <summary>Writes pending changes when the app goes to the background (Android may kill it there) or quits.</summary>
        sealed class Keeper : MonoBehaviour
        {
            static Keeper instance;

            public static void Ensure()
            {
                if (instance) return;
                var go = new GameObject("SaveKeeper") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(go);
                instance = go.AddComponent<Keeper>();
                Game.Core.Flow.SceneFlow.Leaving += _ => SaveIfDirty();
            }

            void OnApplicationPause(bool paused) { if (paused) SaveIfDirty(); }
            void OnApplicationFocus(bool focused) { if (!focused) SaveIfDirty(); }
            void OnApplicationQuit() => SaveIfDirty();
        }
    }
}
