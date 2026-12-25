#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using System.Threading;
using UnityEngine;
using UnityEngine.Scripting;

namespace Game.Cloud
{
    /// <summary>
    /// Google Play Games on the phone (Phase 2 plan, M6). The work is done by the game's own small Java class,
    /// Assets/Plugins/Android/CloudGames.java, on a thread of its own; this side passes the calls on and brings the
    /// answers to Unity's thread. Google's library starts with the first call here, not with the app (the build step
    /// CloudBuild takes its own early start out).
    /// </summary>
    public sealed class PlayGamesCloud : ICloudGames
    {
        /// <summary>The saved game's name. Never change it: a game stored under another name is not found again.</summary>
        const string Saved = "farm";
        const string JavaClass = "com.metaphasegames.farmer.CloudGames";

        SynchronizationContext unity;
        AndroidJavaObject java;
        Action<CloudAccount> account;
        Action<CloudFound> opened;
        Action<CloudStored> stored;

        public string Name => "play_games";
        public bool Online => Application.internetReachability != NetworkReachability.NotReachable;

        public void Check(Action<CloudAccount> answer) => Account(answer, false);
        public void SignIn(Action<CloudAccount> answer) => Account(answer, true);

        void Account(Action<CloudAccount> answer, bool ask)
        {
            account = answer;
            string failed = Call("account", ask);
            if (failed != null) OnAccount(new CloudAccount { error = failed });
        }

        public void Open(Action<CloudFound> answer)
        {
            opened = answer;
            stored = null;
            string failed = Call("open", Saved);
            if (failed != null) OnOpened(new CloudFound { error = failed });
        }

        public void Store(CloudPage p, Action<CloudStored> answer)
        {
            stored = answer;
            string failed = Call("store", Saved, p.text, p.description ?? "", p.playedMs, p.progress, p.cover ?? "");
            if (failed != null) OnStored(new CloudStored { error = failed });
        }

        public void StoreIfUnchanged(string start, CloudPage p, Action<CloudStored> answer)
        {
            stored = answer;
            string failed = Call("storeIfUnchanged", Saved, start, p.text, p.description ?? "", p.playedMs, p.progress, p.cover ?? "");
            if (failed != null) OnStored(new CloudStored { error = failed });
        }

        public void Close() { if (java != null) Call("close"); }

        /// <summary>Null when the call went out, otherwise what is wrong.</summary>
        string Call(string method, params object[] args)
        {
            try
            {
                if (java == null)
                {
                    unity = SynchronizationContext.Current;
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    java = new AndroidJavaObject(JavaClass, activity, new Listener(this));
                }
                java.Call(method, args);
                return null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[cloud] Google Play Games failed: " + e.Message);
                return "exception";
            }
        }

        void OnAccount(CloudAccount a) { var answer = account; account = null; answer?.Invoke(a); }

        void OnOpened(CloudFound f)
        {
            // when a game was being stored, this says what another phone stored in between
            if (stored != null) { OnStored(string.IsNullOrEmpty(f.error) ? new CloudStored { found = f } : new CloudStored { error = f.error }); return; }
            var answer = opened;
            opened = null;
            answer?.Invoke(f);
        }

        void OnStored(CloudStored s) { var answer = stored; stored = null; answer?.Invoke(s); }

        // the names of the methods are the Java interface's
        sealed class Listener : AndroidJavaProxy
        {
            readonly PlayGamesCloud cloud;
            public Listener(PlayGamesCloud cloud) : base(JavaClass + "$Listener") => this.cloud = cloud;

            void Post(Action run) => cloud.unity.Post(_ => run(), null);

            [Preserve]
            public void onAccount(bool signedIn, string id, string name, string error) =>
                Post(() => cloud.OnAccount(new CloudAccount { signedIn = signedIn, id = id, name = name, error = error }));

            [Preserve]
            public void onOpened(string error, string stored, string mine, bool fresh) =>
                Post(() => cloud.OnOpened(new CloudFound { error = error, stored = stored, mine = mine, fresh = fresh }));

            [Preserve]
            public void onStored(string error, bool arrived) =>
                Post(() => cloud.OnStored(new CloudStored { error = error, arrived = arrived }));
        }
    }
}
#endif
