using System;
using Game.Core.Analytics;
using Game.Core.Consent;
using Game.Economy;
using Game.Save;
using UnityEngine;

namespace Game.Ads
{
    /// <summary>
    /// Ads in the running game (Phase 2 plan, M5): <see cref="AdRules"/> on the player's save and the ads behind
    /// <see cref="IAdNetwork"/>. Screens ask <see cref="CanOffer"/>, show a button, and <see cref="Watch"/> gives the
    /// reward only once the ad was seen to its end. A hunt's result card leaves through <see cref="AtBreak"/>. The game
    /// stands still and silent while an ad is up. With no network (a phone build without one, no connection, nothing
    /// loaded) nothing is offered and nothing shows. The network itself starts only after the first won hunt and, where
    /// the law asks for it, after the player has answered the consent form (<see cref="Privacy"/>).
    /// </summary>
    public static class Ads
    {
        static AdsConfig config;
        static IAdNetwork network;
        static bool started;
        static float timeScaleWas = 1f;
        static bool soundWasPaused;

        /// <summary>An ad covers the game.</summary>
        public static bool Showing { get; private set; }

        /// <summary>What can be offered may have changed: an ad is loaded or used up, the day's counts moved.</summary>
        public static event Action Changed;

        /// <summary>For tests: the clock (Unix seconds) instead of the save's.</summary>
        public static Func<long> ClockOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            config = null;
            UseNetwork(null);
            Changed = null; ClockOverride = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            Visits.Ensure();
            if (network == null)
            {
#if UNITY_EDITOR
                Privacy.UseForm(new TestConsentForm());
                UseNetwork(TestAds.UsePlugin ? MaxLibrary.Create(Config) : new TestAds());
#elif UNITY_ANDROID
                Privacy.UseForm(new GoogleConsentForm());
                UseNetwork(MaxLibrary.Create(Config));
#endif
            }
            Prepare();
        }

        /// <summary>Where ads come from (null: nowhere). Tests give their own.</summary>
        public static void UseNetwork(IAdNetwork n)
        {
            Privacy.Changed -= OnPrivacy;
            if (network != null) network.ReadyChanged -= RaiseChanged;
            network = n;
            Showing = started = false;
            if (n == null) return;
            n.ReadyChanged += RaiseChanged;
            Privacy.Changed += OnPrivacy;
            TryStart();
        }

        // ---------- when they begin ----------

        /// <summary>This version of the game has ads.</summary>
        public static bool Present => network != null;

        /// <summary>The tutorial is behind the player: from here on ads can be offered.</summary>
        static bool Unlocked => SaveGame.Data.huntsDone.Count >= RemoteTuning.GetInt("ads_from_hunts", Config.fromHunts);

        /// <summary>At the start of the game and whenever the farm opens. From the first won hunt on it finds out whether
        /// this player has to be asked first (the farm then shows the form when nothing else is going on), and starts
        /// the ads as soon as they may.</summary>
        public static void Prepare()
        {
            if (network == null || !Unlocked) return;
            Privacy.Check();
            TryStart();
        }

        static void TryStart()
        {
            if (started || network == null || !Unlocked || !Privacy.AdsAllowed) return;
            started = true;
            network.SetPersonal(Privacy.PersonalAds);
            network.Start();
            RaiseChanged();
        }

        static void OnPrivacy()
        {
            if (started) network.SetPersonal(Privacy.PersonalAds);
            else TryStart();
        }

        static void RaiseChanged() => Changed?.Invoke();

        public static AdsConfig Config
        {
            get
            {
                if (config) return config;
                config = Resources.Load<AdsConfig>(AdsConfig.ResourceName);
                if (!config)
                {
                    Debug.LogWarning("[ads] no AdsConfig under Resources; using the defaults in code");
                    config = ScriptableObject.CreateInstance<AdsConfig>();
                }
                return config;
            }
        }

        static AdsData Data => SaveGame.Data.ads;
        static long Now => ClockOverride != null ? ClockOverride() : SaveGame.Now;

        // ---------- the values, with Remote Config on top ----------

        /// <summary>What one ad takes off a running timer.</summary>
        public static int CutSeconds => 60 * Math.Max(1, RemoteTuning.GetInt("ads_cut_minutes", Config.cutMinutes));
        /// <summary>A timer with this long to go is worth an ad: with less it is over about as soon as the ad is.</summary>
        public static bool WorthCutting(long secondsLeft) => secondsLeft > 120;
        /// <summary>Waiting coins from which doubling them is offered.</summary>
        public static int IncomeFrom => Math.Max(1, RemoteTuning.GetInt("ads_income_from", Config.incomeFrom));

        static int PerDay(AdPlacement p) => RemoteTuning.GetInt("ads_day_" + AdsConfig.Key(p), Config.PerDay(p));

        static BetweenTuning Between => new BetweenTuning
        {
            on = RemoteTuning.GetBool("ads_between", Config.between),
            afterLoss = RemoteTuning.GetBool("ads_between_after_loss", Config.betweenAfterLoss),
            fromSession = RemoteTuning.GetInt("ads_between_from_session", Config.betweenFromSession),
            afterPlaySeconds = 60.0 * RemoteTuning.GetFloat("ads_between_after_minutes", Config.betweenAfterMinutes),
            gapSeconds = RemoteTuning.GetInt("ads_between_gap", Config.betweenGapSeconds),
            afterRewardSeconds = RemoteTuning.GetInt("ads_between_after_reward", Config.betweenAfterRewardSeconds),
            perDay = RemoteTuning.GetInt("ads_between_day", Config.betweenPerDay),
        };

        // ---------- for a reward ----------

        /// <summary>How many more ads today has for this reward.</summary>
        public static int LeftToday(AdPlacement p)
        {
            if (AdRules.StartDay(Data, Daily.Today)) SaveGame.MarkDirty();
            return AdRules.Left(Data, AdsConfig.Key(p), PerDay(p));
        }

        /// <summary>An ad for this reward can be watched now. Never during the tutorial, and not when the reward could
        /// not be kept (a save from a newer build).</summary>
        public static bool CanOffer(AdPlacement p) =>
            started && !Showing && network.RewardedReady && SaveGame.CanWrite
            && RemoteTuning.GetBool("ads_rewarded", Config.rewarded)
            && Unlocked
            && LeftToday(p) > 0;

        /// <summary>A screen shows the offer (for how many players take it).</summary>
        public static void Offered(AdPlacement p) => AnalyticsEvents.Log("ad_offer", ("placement", AdsConfig.Key(p)), ("left", LeftToday(p)));

        /// <summary>Shows an ad. <paramref name="reward"/> runs only if it was watched to the end;
        /// <paramref name="ended"/> follows however it ended. False when there is none to show.</summary>
        public static bool Watch(AdPlacement p, Action reward, Action<AdResult> ended = null)
        {
            if (!CanOffer(p)) return false;
            string key = AdsConfig.Key(p);
            AnalyticsEvents.Log("ad_watch", ("placement", key), ("network", network.Name));
            Show(network.ShowRewarded, key, result =>
            {
                if (result != AdResult.Failed) Data.lastRewardedUtc = Now;
                if (result == AdResult.Finished)
                {
                    AdRules.CountWatched(Data, key);
                    reward?.Invoke();
                    AnalyticsEvents.Log("ad_reward", ("placement", key), ("today", AdRules.Watched(Data, key)), ("total", Data.watchedTotal));
                }
                else AnalyticsEvents.Log(result == AdResult.ClosedEarly ? "ad_closed_early" : "ad_failed", ("placement", key));
                SaveGame.Save();
                ended?.Invoke(result);
            });
            return true;
        }

        // ---------- between hunts ----------

        /// <summary>The player leaves a hunt's result card: shows an ad if one may show, then goes on.</summary>
        public static void AtBreak(HuntBreak at, Action then)
        {
            AdRules.StartDay(Data, Daily.Today);
            var block = AdRules.Between(Data, at, Between, SaveGame.Data.entitlements.noAds, Now);
            if (block != BetweenBlock.None || !started || Showing || !network.BetweenReady)
            {
                if (network != null && (Application.isEditor || Debug.isDebugBuild))
                    Debug.Log($"[ads] none between hunts: {(block == BetweenBlock.None ? "nothing loaded" : block.ToString())} (visit {Data.sessions}, {Data.playSeconds / 60:0} min played, {Data.betweenToday} today)");
                then();
                return;
            }
            const string key = "hunt_end";
            Show(network.ShowBetween, key, result =>
            {
                if (result == AdResult.Failed) AnalyticsEvents.Log("ad_failed", ("placement", key));
                else
                {
                    AdRules.CountBetween(Data, Now);
                    AnalyticsEvents.Log("ad_between", ("placement", key), ("today", Data.betweenToday), ("total", Data.betweenTotal));
                }
                SaveGame.Save();
                then();
            });
        }

        // ---------- while one is up ----------

        // the game stands still and silent under the ad, and goes on as it was before anyone hears how it ended
        static void Show(Action<string, Action<AdResult>> show, string key, Action<AdResult> ended)
        {
            Showing = true;
            if (Application.isPlaying)
            {
                timeScaleWas = Time.timeScale;
                soundWasPaused = AudioListener.pause;
                Time.timeScale = 0f;
                AudioListener.pause = true;
            }
            bool answered = false;
            show(key, result =>
            {
                if (answered) return;
                answered = true;
                Showing = false;
                if (Application.isPlaying)
                {
                    Time.timeScale = timeScaleWas;
                    AudioListener.pause = soundWasPaused;
                }
                ended(result);
                RaiseChanged();
            });
        }

        /// <summary>Counts visits and time played, from the first scene to the last.</summary>
        sealed class Visits : MonoBehaviour
        {
            const float WriteEvery = 30f;
            static Visits instance;
            float sinceWrite;

            public static void Ensure()
            {
                if (instance) return;
                var go = new GameObject("AdVisits") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(go);
                instance = go.AddComponent<Visits>();
            }

            void Start() => Seen();
            void OnApplicationPause(bool paused) { if (paused) Keep(); else Seen(); }

            void Seen()
            {
                if (AdRules.Seen(Data, Now, 60.0 * Config.newSessionMinutes))
                    AnalyticsEvents.Log("visit", ("number", Data.sessions), ("minutes_played", (int)(Data.playSeconds / 60)));
                SaveGame.MarkDirty();
            }

            void Keep()
            {
                sinceWrite = 0f;
                Data.lastSeenUtc = Now;
                SaveGame.MarkDirty();
            }

            void Update()
            {
                if (Showing || !Application.isFocused) return;
                float passed = Mathf.Min(Time.unscaledDeltaTime, 1f);   // (a long hitch or a pause is not play)
                Data.playSeconds += passed;
                sinceWrite += passed;
                if (sinceWrite >= WriteEvery) Keep();
            }
        }
    }
}
