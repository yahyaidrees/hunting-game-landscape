#if UNITY_EDITOR
using System;
using System.Collections.Generic;

namespace Game.Cloud
{
    /// <summary>
    /// A service that behaves like Google's saved games as far as the game can tell, for the editor (Game > Cloud) and the
    /// tests: a server with one saved game for each account, and phones that keep a copy, go on without a connection, and
    /// find out only later that another phone was faster. Nothing leaves the computer.
    /// </summary>
    public sealed class StandInCloud : ICloudGames
    {
        [Serializable]
        public sealed class Slot
        {
            public string account = "", text = "";
            public int version;
        }

        [Serializable]
        public sealed class Server
        {
            public List<Slot> slots = new List<Slot>();

            public Slot Of(string account)
            {
                var s = slots.Find(x => x.account == account);
                if (s == null) slots.Add(s = new Slot { account = account });
                return s;
            }
        }

        [Serializable]
        public sealed class Phone
        {
            public bool online = true, signedIn = true;
            public string account = "player-1", name = "Test Hunter";
            /// <summary>The service's copy on this phone: which of the server's versions it is, and whether the phone wrote on it since.</summary>
            public string copy = "";
            public int version;
            public bool pending;
        }

        readonly Server server;
        readonly Phone phone;
        readonly Action<Action> later;
        bool open, conflict;
        int conflictWith;

        /// <summary>Runs after the next game was opened, before it is stored: what another phone does in that moment.</summary>
        public Action InBetween;
        /// <summary>The next game is stored, but the app never hears of it.</summary>
        public bool LoseAnswer;
        /// <summary>A stored game goes to the server a moment later, by itself (as Google's library does it).</summary>
        public bool SendsLater;

        /// <param name="later">How answers come back: at once in the tests, a moment later in the editor.</param>
        public StandInCloud(Server server, Phone phone, Action<Action> later = null)
        {
            this.server = server;
            this.phone = phone;
            this.later = later ?? (a => a());
        }

        public string Name => "test";
        public bool Online => phone.online;
        Slot Mine => server.Of(phone.account);

        public void Check(Action<CloudAccount> answer) => later(() => answer(Account(phone.signedIn)));

        public void SignIn(Action<CloudAccount> answer) => later(() =>
        {
            if (phone.online) phone.signedIn = true;
            answer(phone.signedIn ? Account(true) : new CloudAccount { error = CloudErrors.Offline });
        });

        CloudAccount Account(bool signedIn) => signedIn ? new CloudAccount { signedIn = true, id = phone.account, name = phone.name, error = "" } : new CloudAccount { error = "" };

        public void Open(Action<CloudFound> answer) => later(() =>
        {
            Close();
            bool synced = Send();
            var found = Found(synced);
            answer(found);
        });

        CloudFound Found(bool synced)
        {
            if (!phone.signedIn) return new CloudFound { error = "signed_out" };
            if (phone.online && !synced)
            {
                conflict = true;
                conflictWith = Mine.version;
                return new CloudFound { stored = Mine.text, mine = phone.copy };
            }
            if (!phone.online && phone.version == 0 && !phone.pending) return new CloudFound { error = CloudErrors.Offline };
            open = true;
            return new CloudFound { stored = phone.copy, fresh = phone.online };
        }

        /// <summary>The service's own work in the background: brings this phone's copy and the server together where that is
        /// possible without throwing one away. False: it is not, both have changed.</summary>
        public bool Send()
        {
            if (!phone.online) return false;
            var s = Mine;
            if (phone.pending)
            {
                if (s.version != phone.version) return false;
                s.text = phone.copy;
                s.version++;
                phone.pending = false;
            }
            phone.copy = s.text;
            phone.version = s.version;
            return true;
        }

        public void Store(CloudPage page, Action<CloudStored> answer) => later(() =>
        {
            var between = InBetween;
            InBetween = null;
            between?.Invoke();
            if (conflict)
            {
                conflict = false;
                if (!phone.online) { answer(new CloudStored { error = CloudErrors.Offline }); return; }
                phone.copy = page.text;
                if (Mine.version != conflictWith) { answer(new CloudStored { found = Found(false) }); return; }   // yet another one
                Mine.text = page.text;
                phone.version = ++Mine.version;
                phone.pending = false;
                answer(new CloudStored { arrived = true });
                return;
            }
            if (!open) { answer(new CloudStored { error = "not_open" }); return; }
            var stored = Commit(page);
            if (LoseAnswer) LoseAnswer = false; else answer(stored);
        });

        public void StoreIfUnchanged(string start, CloudPage page, Action<CloudStored> answer) => later(() =>
        {
            Close();
            var f = Found(Send());
            if (!string.IsNullOrEmpty(f.error)) answer(new CloudStored { error = f.error });
            else if (f.mine != null || !f.stored.StartsWith(start, StringComparison.Ordinal)) { Close(); answer(new CloudStored { error = CloudErrors.Changed }); }
            else answer(Commit(page));
        });

        CloudStored Commit(CloudPage page)
        {
            open = false;
            phone.copy = page.text;
            phone.pending = true;
            return new CloudStored { arrived = !SendsLater && Send() };
        }

        public void Close() => open = conflict = false;

        /// <summary>Another phone of the same player stores a game on the server, without this one knowing.</summary>
        public void OtherPhoneStores(string text)
        {
            Mine.text = text;
            Mine.version++;
        }
    }
}
#endif
