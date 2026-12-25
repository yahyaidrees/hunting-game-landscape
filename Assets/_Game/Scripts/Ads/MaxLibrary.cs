using System;
using System.Collections;
using Game.Core.Consent;
using UnityEngine;

namespace Game.Ads
{
    /// <summary>
    /// <see cref="IMaxLibrary"/> on AppLovin's Unity plugin. The library's key is not in the project: the build puts it
    /// in (Game.Editor.AdsBuild). AppLovin's own consent flow stays off, the game asks with Google's form
    /// (<see cref="GoogleConsentForm"/>) and passes the answer on here. In the editor the plugin shows stand-ins.
    /// </summary>
    public sealed class MaxLibrary : IMaxLibrary
    {
        readonly string rewardedId, betweenId;
        Action<bool> started;

        public event Action<AdKind> Loaded;
        public event Action<AdKind, string> NotLoaded;
        public event Action<AdKind> Closed;
        public event Action<AdKind, string> NotShown;
        public event Action Earned;
        public event Action<AdPaid> Paid;

        MaxLibrary(string rewardedId, string betweenId)
        {
            this.rewardedId = rewardedId;
            this.betweenId = betweenId;
            MaxSdkBase.InvokeEventsOnUnityMainThread = true;
            MaxSdkCallbacks.OnSdkInitializedEvent += c => { var s = started; started = null; s?.Invoke(c.IsSuccessfullyInitialized); };

            MaxSdkCallbacks.Rewarded.OnAdLoadedEvent += (id, _) => Loaded?.Invoke(AdKind.Rewarded);
            MaxSdkCallbacks.Rewarded.OnAdLoadFailedEvent += (id, e) => NotLoaded?.Invoke(AdKind.Rewarded, Say(e));
            MaxSdkCallbacks.Rewarded.OnAdHiddenEvent += (id, _) => Closed?.Invoke(AdKind.Rewarded);
            MaxSdkCallbacks.Rewarded.OnAdDisplayFailedEvent += (id, e, _) => NotShown?.Invoke(AdKind.Rewarded, Say(e));
            MaxSdkCallbacks.Rewarded.OnAdReceivedRewardEvent += (id, r, _) => Earned?.Invoke();
            MaxSdkCallbacks.Rewarded.OnAdRevenuePaidEvent += (id, i) => Paid?.Invoke(Read(AdKind.Rewarded, i));

            MaxSdkCallbacks.Interstitial.OnAdLoadedEvent += (id, _) => Loaded?.Invoke(AdKind.Between);
            MaxSdkCallbacks.Interstitial.OnAdLoadFailedEvent += (id, e) => NotLoaded?.Invoke(AdKind.Between, Say(e));
            MaxSdkCallbacks.Interstitial.OnAdHiddenEvent += (id, _) => Closed?.Invoke(AdKind.Between);
            MaxSdkCallbacks.Interstitial.OnAdDisplayFailedEvent += (id, e, _) => NotShown?.Invoke(AdKind.Between, Say(e));
            MaxSdkCallbacks.Interstitial.OnAdRevenuePaidEvent += (id, i) => Paid?.Invoke(Read(AdKind.Between, i));
        }

        /// <summary>The game's real ads, or null when the config names no ad units.</summary>
        public static MaxAds Create(AdsConfig config)
        {
            if (string.IsNullOrWhiteSpace(config.rewardedUnit) || string.IsNullOrWhiteSpace(config.betweenUnit))
            {
                Debug.LogWarning("[ads] no ad units in AdsConfig: no ads");
                return null;
            }
            var clock = Clock.Create();
            var ads = new MaxAds(new MaxLibrary(config.rewardedUnit.Trim(), config.betweenUnit.Trim()), clock.Later);
            if (!Application.isEditor) clock.ads = ads;   // (the editor's stand-ins do not stop the game)
            return ads;
        }

        // A "no" goes to every ad network twice: as no consent (Europe) and as "do not sell my data" (the United States).
        public void SetPersonal(bool allowed)
        {
            MaxSdk.SetHasUserConsent(allowed);
            MaxSdk.SetDoNotSell(!allowed);
        }

        public void Start(Action<bool> done)
        {
            started = done;
#if GAME_PERFLAB
            AdsLab.BeforeStart();
#endif
            MaxSdk.InitializeSdk();
        }

        public void Load(AdKind kind)
        {
            if (kind == AdKind.Rewarded) MaxSdk.LoadRewardedAd(rewardedId); else MaxSdk.LoadInterstitial(betweenId);
        }

        public bool Ready(AdKind kind) => kind == AdKind.Rewarded ? MaxSdk.IsRewardedAdReady(rewardedId) : MaxSdk.IsInterstitialReady(betweenId);

        public void Show(AdKind kind, string placement)
        {
            if (kind == AdKind.Rewarded) MaxSdk.ShowRewardedAd(rewardedId, placement); else MaxSdk.ShowInterstitial(betweenId, placement);
        }

        static string Say(MaxSdkBase.ErrorInfo e) => e == null ? "" : e.Code + " " + e.Message;

        static AdPaid Read(AdKind kind, MaxSdkBase.AdInfo i) => new AdPaid
        {
            kind = kind, placement = i.Placement, source = i.NetworkName, unit = i.AdUnitIdentifier, value = i.Revenue,
        };

        /// <summary>Real time, which runs on while the game stands still.</summary>
        sealed class Clock : MonoBehaviour
        {
            public MaxAds ads;

            public static Clock Create()
            {
                var go = new GameObject("AdClock") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(go);
                return go.AddComponent<Clock>();
            }

            public void Later(float seconds, Action run) { if (this) StartCoroutine(Wait(seconds, run)); }

            static IEnumerator Wait(float seconds, Action run)
            {
                if (seconds > 0f) yield return new WaitForSecondsRealtime(seconds); else yield return null;
                run();
            }

            // (the first frame after an ad counts the whole time under it: a frame is never more than a tenth of a second here)
            void Update() { if (ads != null && Application.isFocused) ads.GameRan(Mathf.Min(Time.unscaledDeltaTime, 0.1f)); }
        }
    }
}
