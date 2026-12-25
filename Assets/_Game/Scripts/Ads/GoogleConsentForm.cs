using System;
using System.Threading;
using Game.Core.Consent;
using UnityEngine;
using UnityEngine.Scripting;

namespace Game.Ads
{
    /// <summary>What Google's consent library says, as the game keeps it.</summary>
    public static class GoogleConsent
    {
        // ConsentInformation.ConsentStatus
        public const int Unknown = 0, NotRequired = 1, Required = 2, Obtained = 3;

        /// <param name="digits">The four answers as the library keeps them (<see cref="ConsentValues.GoogleKey"/>).</param>
        public static ConsentState State(int status, string digits) => status switch
        {
            NotRequired => new ConsentState { known = true, values = ConsentValues.Parse(digits) },
            Required => new ConsentState { known = true, applies = true, due = true },   // an answer that ran out no longer counts
            Obtained => new ConsentState { known = true, applies = true, values = ConsentValues.Parse(digits) },
            _ => default,
        };
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>
    /// Google's certified consent form on the phone (the User Messaging Platform library, Phase 2 plan M5), called
    /// directly: AppLovin's own flow would show it at the first start and begin with the ads at once. What the form
    /// says, and where it is shown, is set up in AdMob under Privacy &amp; messaging; until a message is published
    /// there the library answers with an error and no ads are loaded. The library belongs to Android's own main
    /// thread, the game's answers to Unity's.
    /// </summary>
    public sealed class GoogleConsentForm : IConsentForm
    {
        const string Package = "com.google.android.ump.";

        readonly SynchronizationContext unity = SynchronizationContext.Current;
        AndroidJavaProxy success, failure, dismissed;   // kept while Android may still call them

        public void Check(Action<ConsentState> done) => OnAndroid(done, activity =>
        {
            using var info = Information(activity);
            using var request = Request(activity);
            success = new Success(() => Answer(done, Read(activity)));
            failure = new Failure(error => { Warn("the consent service did not answer", error); Answer(done, default); });
#if GAME_PERFLAB
            if (AdsLab.Forget) info.Call("reset");
#endif
            info.Call("requestConsentInfoUpdate", activity, request, success, failure);
        });

        public void Show(Action<ConsentState> done) => Open("loadAndShowConsentFormIfRequired", done);
        public void ShowAgain(Action<ConsentState> done) => Open("showPrivacyOptionsForm", done);

        void Open(string method, Action<ConsentState> done) => OnAndroid(done, activity =>
        {
            dismissed = new Dismissed(error =>
            {
                if (error != null) Warn("the consent form could not be shown", error);
                Answer(done, error != null ? default : Read(activity));
            });
            using var platform = new AndroidJavaClass(Package + "UserMessagingPlatform");
            platform.CallStatic(method, activity, dismissed);
        });

        static AndroidJavaObject Information(AndroidJavaObject activity)
        {
            using var platform = new AndroidJavaClass(Package + "UserMessagingPlatform");
            return platform.CallStatic<AndroidJavaObject>("getConsentInformation", activity);
        }

        static AndroidJavaObject Request(AndroidJavaObject activity)
        {
            using var builder = new AndroidJavaObject(Package + "ConsentRequestParameters$Builder");
#if GAME_PERFLAB
            if (AdsLab.Europe)   // the form as a player in Europe gets it, on the one phone named
            {
                using var debug = new AndroidJavaObject(Package + "ConsentDebugSettings$Builder", activity);
                debug.Call<AndroidJavaObject>("setDebugGeography", 1)?.Dispose();
                debug.Call<AndroidJavaObject>("addTestDeviceHashedId", AdsLab.ConsentPhone)?.Dispose();
                using var settings = debug.Call<AndroidJavaObject>("build");
                builder.Call<AndroidJavaObject>("setConsentDebugSettings", settings)?.Dispose();
            }
#endif
            return builder.Call<AndroidJavaObject>("build");
        }

        static ConsentState Read(AndroidJavaObject activity)
        {
            using var info = Information(activity);
            using var manager = new AndroidJavaClass("android.preference.PreferenceManager");
            using var kept = manager.CallStatic<AndroidJavaObject>("getDefaultSharedPreferences", activity);
            int status = info.Call<int>("getConsentStatus");
            string digits = kept.Call<string>("getString", ConsentValues.GoogleKey, "");
            if (status == GoogleConsent.Obtained && string.IsNullOrEmpty(digits))
                Debug.LogWarning("[privacy] the form left no answers for the game (consent mode is off in AdMob's message): counted as no");
            return GoogleConsent.State(status, digits);
        }

        static void Warn(string what, AndroidJavaObject error) =>
            Debug.LogWarning($"[privacy] {what}: {error?.Call<int>("getErrorCode")} {error?.Call<string>("getMessage")}");

        // ---------- between the two threads ----------

        void OnAndroid(Action<ConsentState> done, Action<AndroidJavaObject> run)
        {
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() => Guard(done, () => run(activity))));
            }
            catch (Exception e) { Fail(done, e); }
        }

        void Guard(Action<ConsentState> done, Action run)
        {
            try { run(); }
            catch (Exception e) { Fail(done, e); }
        }

        void Fail(Action<ConsentState> done, Exception e)
        {
            Debug.LogWarning("[privacy] Google's consent library failed: " + e.Message);
            Answer(done, default);
        }

        void Answer(Action<ConsentState> done, ConsentState state) => unity.Post(_ => done(state), null);

        // the names of the methods are the library's own
        sealed class Success : AndroidJavaProxy
        {
            readonly Action run;
            public Success(Action run) : base(Package + "ConsentInformation$OnConsentInfoUpdateSuccessListener") => this.run = run;
            [Preserve] public void onConsentInfoUpdateSuccess() => run();
        }

        sealed class Failure : AndroidJavaProxy
        {
            readonly Action<AndroidJavaObject> run;
            public Failure(Action<AndroidJavaObject> run) : base(Package + "ConsentInformation$OnConsentInfoUpdateFailureListener") => this.run = run;
            [Preserve] public void onConsentInfoUpdateFailure(AndroidJavaObject error) => run(error);
        }

        sealed class Dismissed : AndroidJavaProxy
        {
            readonly Action<AndroidJavaObject> run;
            public Dismissed(Action<AndroidJavaObject> run) : base(Package + "ConsentForm$OnConsentFormDismissedListener") => this.run = run;
            [Preserve] public void onConsentFormDismissed(AndroidJavaObject error) => run(error);
        }
    }
#endif
}
