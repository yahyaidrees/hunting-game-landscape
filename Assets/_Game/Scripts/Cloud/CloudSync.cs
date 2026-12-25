using System;
using System.Collections.Generic;
using Game.Save;

namespace Game.Cloud
{
    public enum CloudState
    {
        /// <summary>Not connected: the farm is on this phone only.</summary>
        Off,
        Connecting,
        On,
        /// <summary>Signed in, but this phone's farm belongs to another account. Nothing is stored or read until the player
        /// says that it belongs to this one now.</summary>
        OtherAccount,
        /// <summary>A newer version of the game stored the farm: this one cannot read it and must not touch it.</summary>
        NewerGame,
    }

    /// <summary>What this phone remembers of the cloud, in a small file of its own: the account and the yes belong to the phone.</summary>
    [Serializable]
    public sealed class CloudNotes
    {
        /// <summary>The player's own word: 0 none yet, 1 on, 2 off.</summary>
        public int choice;
        /// <summary>The farm's question to connect: how often and when last (Unix seconds).</summary>
        public int asks;
        public long lastAskUtc;
        /// <summary>The player knows that the farm is stored without having asked for it.</summary>
        public bool told;
        /// <summary>The name in the account, to show on the page.</summary>
        public string player = "";
        /// <summary>The stored game that was there last time, and the farm's print when it was last the same as the stored one.</summary>
        public string seen = "", print = "";
        public long storedUtc;
        /// <summary>The last one was not known to be on the server yet.</summary>
        public bool waiting;
    }

    /// <summary>The phone as the cloud save needs it: its save, its clocks, and whether now is a good moment.</summary>
    public interface ICloudPhone
    {
        SaveData Save { get; }
        /// <summary>Writes the save to the disk now.</summary>
        bool Write();
        /// <summary>Nothing is going on that a changed farm would disturb.</summary>
        bool MayReplace { get; }
        /// <summary>Puts the joined save in the place of this phone's. <paramref name="restored"/>: this phone had none of its own yet.</summary>
        bool Replace(SaveData joined, bool restored);
        /// <summary>Counts a farm's income up to now.</summary>
        void CountOn(FarmData farm);
        /// <summary>The stored game's page, for the service's own list.</summary>
        CloudPage Page(SaveData save, string text);
        void Keep(CloudNotes notes);
        /// <summary>Unix seconds.</summary>
        long Now { get; }
        /// <summary>Seconds that only run forward.</summary>
        double Seconds { get; }
        void Log(string evt, params (string, object)[] values);
    }

    /// <summary>
    /// One phone's side of the cloud save (Phase 2 plan, M6). It looks at what is stored, takes in what another phone added
    /// (<see cref="SaveJoin"/>), and stores the farm when it has changed. The player never has to choose between two farms.
    /// - A stored game is marked in the save, and the save is on the disk, before it leaves the phone: whatever is lost on
    ///   the way, the phone knows its own game again.
    /// - Nothing is ever written over a game this phone has not seen. The service says when two phones were at it at once.
    /// - It stores only what the cloud does not have yet, so two phones do not keep passing the same farm back and forth.
    /// No Unity here, so the tests can play several phones against each other.
    /// </summary>
    public sealed class CloudSync
    {
        /// <summary>Another phone stored one in between: so often it is joined again before it waits for the next time.</summary>
        const int MaxRounds = 5;
        const double AnswerTime = 60, SignInTime = 300;
        /// <summary>The service sends a stored game in its own time: so soon it is asked whether it has arrived (seconds).</summary>
        const double ArrivedAfter = 10;
        static readonly double[] retryAfter = { 20, 60, 300 };

        readonly ICloudGames games;
        readonly ICloudPhone phone;
        readonly CloudNotes notes;
        readonly double storeEvery, lookEvery;

        readonly string run = CloudText.NewRun();
        string me = "";              // a short code of the signed-in account
        int turn, rounds, fails, count;
        bool busy, looked, lookAgain, changed, onItsWay;
        double answerBy, tryAt, lookedAt, storedAt;

        public CloudSync(ICloudGames games, ICloudPhone phone, CloudNotes notes, double storeEvery = 90, double lookEvery = 300)
        {
            this.games = games; this.phone = phone; this.notes = notes;
            this.storeEvery = storeEvery; this.lookEvery = lookEvery;
        }

        public CloudState State { get; private set; }
        /// <summary>Something is on its way to the service or back.</summary>
        public bool Busy => busy;
        /// <summary>What went wrong last ("": nothing). It is tried again by itself.</summary>
        public string Problem { get; private set; } = "";
        /// <summary>Another phone's progress is there and waits for a calm moment.</summary>
        public bool NewsWaiting { get; private set; }
        /// <summary>Whatever the cloud has to say to this phone at its start has been said (or it could not be reached).</summary>
        public bool Settled => State != CloudState.Connecting && (State != CloudState.On || looked || Problem != "");
        /// <summary>The state, the time of the last stored game, or a problem changed.</summary>
        public event Action Changed;

        /// <summary>The save holds the account as this code, never as the service's own number.</summary>
        public static string Code(string accountId) => string.IsNullOrEmpty(accountId) ? "" : SaveFile.Checksum("farm " + accountId).Substring(0, 12);

        // ---------- the account ----------

        /// <summary>Connects. <paramref name="asked"/>: the player tapped for it, so the service may show its window.</summary>
        public void Connect(bool asked)
        {
            if (busy || State == CloudState.Connecting) return;
            State = CloudState.Connecting;
            Problem = "";
            int t = Begin(asked ? SignInTime : AnswerTime);
            void Answer(CloudAccount a) { if (t == turn) OnAccount(a, asked); }
            Changed?.Invoke();
            if (asked) games.SignIn(Answer); else games.Check(Answer);
        }

        void OnAccount(CloudAccount a, bool asked)
        {
            busy = false;
            Problem = a.signedIn ? "" : a.error ?? "";
            phone.Log("cloud_account", ("signed_in", a.signedIn), ("asked", asked), ("error", a.error ?? ""), ("service", games.Name));
            if (!a.signedIn) { State = CloudState.Off; Changed?.Invoke(); return; }
            me = Code(a.id);
            notes.player = a.name ?? "";
            phone.Keep(notes);
            Enter();
        }

        void Enter()
        {
            string owner = phone.Save.cloud.owner;
            State = owner != "" && owner != me ? CloudState.OtherAccount : CloudState.On;
            looked = false;
            Changed?.Invoke();
            Sync();
        }

        /// <summary>The player says that this phone's farm belongs to the account that is signed in now. If that one has a
        /// farm of its own, the two become one.</summary>
        public void MoveHere()
        {
            if (State != CloudState.OtherAccount) return;
            SaveJoin.MoveTo(phone.Save, me);
            notes.seen = notes.print = "";
            phone.Write();
            phone.Log("cloud_moved");
            Enter();
        }

        /// <summary>Stops here. What is stored stays where it is.</summary>
        public void TurnOff()
        {
            turn++;
            if (busy) games.Close();
            busy = NewsWaiting = looked = false;
            State = CloudState.Off;
            Problem = "";
            Changed?.Invoke();
        }

        // ---------- when ----------

        /// <summary>Once a second while the farm is open.</summary>
        public void Tick()
        {
            double now = phone.Seconds;
            if (busy)
            {
                if (now < answerBy) return;
                turn++;                      // an answer that still comes is not listened to
                games.Close();
                if (State == CloudState.Connecting) State = CloudState.Off;
                Fail(CloudErrors.TimedOut);
                return;
            }
            if (State != CloudState.On || now < tryAt) return;
            if (NewsWaiting) { if (phone.MayReplace) Sync(); return; }
            // (one that waits for a connection is looked after more often)
            double again = onItsWay ? storedAt + ArrivedAfter : lookedAt + (notes.waiting ? storeEvery : lookEvery);
            if (Problem != "" || !looked || lookAgain || now >= again) { Sync(); return; }
            if (!changed || now - storedAt < storeEvery) return;
            changed = false;
            if (SaveJoin.Print(phone.Save) != notes.print) Sync();
        }

        /// <summary>The save was written: perhaps there is something to store.</summary>
        public void Written() => changed = true;

        /// <summary>The farm opens, or the player comes back to the game: another phone may have played meanwhile.</summary>
        public void LookAgain()
        {
            if (Problem != "" && State == CloudState.On) tryAt = 0;
            lookAgain = true;
        }

        /// <summary>The player asks to store it now.</summary>
        public void Now()
        {
            tryAt = 0;
            Sync();
        }

        void Sync()
        {
            if (State != CloudState.On || busy) return;
            rounds = 0;
            int t = Begin(AnswerTime);
            Changed?.Invoke();
            games.Open(f => { if (t == turn) OnOpened(f); });
        }

        int Begin(double seconds)
        {
            busy = true;
            answerBy = phone.Seconds + seconds;
            return ++turn;
        }

        // ---------- what is stored ----------

        void OnOpened(CloudFound f)
        {
            if (!string.IsNullOrEmpty(f.error)) { Fail(f.error); return; }
            var save = phone.Save;
            SaveData stored = null;
            string storedId = "";
            var news = new List<SaveData>();
            for (int i = 0; i < 2; i++)
            {
                switch (CloudText.Read(i == 0 ? f.stored : f.mine, out var found, out var id))
                {
                    case CloudText.Problem.Newer:
                        games.Close();
                        busy = false;
                        State = CloudState.NewerGame;
                        phone.Log("cloud_newer_game");
                        Changed?.Invoke();
                        return;
                    case CloudText.Problem.Damaged:
                        phone.Log("cloud_damaged");   // nobody can read it: the next stored game takes its place
                        continue;
                    case CloudText.Problem.Empty:
                        continue;
                }
                if (i == 0) { stored = found; storedId = id; }
                if (!SaveJoin.Knows(save, id)) news.Add(found);
            }

            if (news.Count > 0)
            {
                var joined = save;
                foreach (var n in news) joined = SaveJoin.Join(joined, n, phone.CountOn);
                if (SaveJoin.Print(joined) == SaveJoin.Print(save)) save.cloud = joined.cloud;   // nothing to see: this phone has all of it
                else
                {
                    if (!phone.MayReplace) { NewsWaiting = true; games.Close(); Done(); return; }
                    bool restored = SaveJoin.Fresh(save);
                    if (!phone.Replace(joined, restored)) { games.Close(); Fail(CloudErrors.NotWritten); return; }
                    phone.Log("cloud_joined", ("restored", restored), ("hunts", joined.huntsDone.Count), ("both_at_once", f.mine != null));
                    save = phone.Save;
                }
            }
            // (when two are at it at once, the stored one is the server's)
            if (stored != null && (f.fresh || f.mine != null)) SaveJoin.Arrived(save, stored);
            notes.seen = storedId;
            NewsWaiting = lookAgain = onItsWay = false;
            looked = true;
            lookedAt = phone.Seconds;

            string print = SaveJoin.Print(save);
            bool same = stored != null && SaveJoin.Print(stored) == print;
            if (f.mine == null && (same || SaveJoin.Fresh(save)))
            {
                games.Close();
                if (same) { notes.print = print; notes.waiting = !f.fresh; }
                Done();
                return;
            }
            string stamp = Stamp(save);
            if (stamp == null) { games.Close(); Fail(CloudErrors.NotWritten); return; }
            int t = Begin(AnswerTime);
            games.Store(phone.Page(save, CloudText.Write(save, stamp)), s => { if (t == turn) OnStored(s, stamp, print); });
        }

        /// <summary>The save remembers the game it is about to become, on the disk, before that leaves (null: it could not be written).</summary>
        string Stamp(SaveData save)
        {
            string id = CloudText.Id(run, ++count);
            save.cloud.owner = me;
            SaveJoin.Stamp(save, id);
            return phone.Write() ? id : null;
        }

        void OnStored(CloudStored s, string id, string print)
        {
            if (s.found.HasValue)
            {
                if (++rounds < MaxRounds) OnOpened(s.found.Value);
                else { games.Close(); Fail(CloudErrors.TooMany); }
                return;
            }
            if (!string.IsNullOrEmpty(s.error)) { Fail(s.error); return; }
            if (s.arrived) { SaveJoin.Arrived(phone.Save, id); phone.Write(); }
            notes.seen = id;
            notes.print = print;
            notes.storedUtc = phone.Now;
            notes.waiting = onItsWay = !s.arrived;
            storedAt = phone.Seconds;
            Done();
        }

        /// <summary>The app goes to the background, where Android may end it: stores what is new, if nobody else stored one meanwhile.</summary>
        public void Leaving()
        {
            if (State != CloudState.On || busy || NewsWaiting || !looked || notes.seen == "") return;
            var save = phone.Save;
            string print = SaveJoin.Print(save);
            if (print == notes.print) return;
            string stamp = Stamp(save);
            if (stamp == null) return;
            int t = Begin(AnswerTime);
            games.StoreIfUnchanged(CloudText.Start(notes.seen), phone.Page(save, CloudText.Write(save, stamp)), s =>
            {
                if (t != turn) return;
                if (s.error == CloudErrors.Changed) { lookAgain = true; Done(); }
                else OnStored(s, stamp, print);
            });
        }

        void Done()
        {
            busy = false;
            fails = 0;
            tryAt = 0;
            Problem = "";
            phone.Keep(notes);
            Changed?.Invoke();
        }

        void Fail(string error)
        {
            busy = false;
            if (Problem == "") phone.Log("cloud_problem", ("error", error), ("service", games.Name));
            Problem = error;
            tryAt = phone.Seconds + retryAfter[Math.Min(fails++, retryAfter.Length - 1)];
            phone.Keep(notes);
            Changed?.Invoke();
        }
    }
}
