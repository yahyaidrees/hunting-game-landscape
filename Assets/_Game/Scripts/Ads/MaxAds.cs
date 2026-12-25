using System;
using Game.Core.Analytics;
using UnityEngine;

namespace Game.Ads
{
    /// <summary>The two ads the game has.</summary>
    public enum AdKind
    {
        /// <summary>Chosen by the player, for a reward.</summary>
        Rewarded,
        /// <summary>Between two hunts.</summary>
        Between,
    }

    /// <summary>What one shown ad earned.</summary>
    public struct AdPaid
    {
        public AdKind kind;
        public string placement;
        /// <summary>The ad network that won the place, and its ad unit.</summary>
        public string source, unit;
        /// <summary>US dollars; below zero when the network does not say.</summary>
        public double value;
    }

    /// <summary>The bare calls of AppLovin's library (<see cref="MaxLibrary"/>), so that everything decided around them
    /// can be tested. Everything is raised on the main thread.</summary>
    public interface IMaxLibrary
    {
        void SetPersonal(bool allowed);
        /// <summary><paramref name="started"/> comes once; false when it could not reach its service.</summary>
        void Start(Action<bool> started);
        void Load(AdKind kind);
        bool Ready(AdKind kind);
        void Show(AdKind kind, string placement);

        event Action<AdKind> Loaded;
        event Action<AdKind, string> NotLoaded;
        event Action<AdKind> Closed;
        event Action<AdKind, string> NotShown;
        /// <summary>The ad for a reward was watched to its end. Can come before or shortly after it closed.</summary>
        event Action Earned;
        event Action<AdPaid> Paid;
    }

    /// <summary>
    /// Real ads (Phase 2 plan, M5): AppLovin MAX, which asks AppLovin, AdMob and Unity Ads for each ad and shows the
    /// best paid one. Keeps one of each kind loaded, tries again more and more slowly when there is none, and always
    /// answers a shown ad exactly once, so the game never stays frozen behind one.
    /// </summary>
    public sealed class MaxAds : IAdNetwork
    {
        /// <summary>The reward may be reported this long after the ad has closed.</summary>
        public const float RewardGrace = 1f;
        /// <summary>An ad covers the game, and the game does not run under it. When it has run this long after all, the
        /// ad never appeared.</summary>
        public const float NothingAppeared = 20f;
        const int SlowestStep = 6;   // 2^6: at most about a minute between two tries

        sealed class Slot
        {
            public AdKind kind;
            public bool loaded;
            public int failures;
        }

        sealed class Shown
        {
            public AdKind kind;
            public Action<AdResult> ended;
            public bool earned, closed;
            public float gameRan;
        }

        readonly IMaxLibrary library;
        readonly Action<float, Action> later;
        readonly Slot rewarded = new Slot { kind = AdKind.Rewarded }, between = new Slot { kind = AdKind.Between };
        Shown shown;

        /// <param name="later">Runs something after so many seconds of real time.</param>
        public MaxAds(IMaxLibrary library, Action<float, Action> later)
        {
            this.library = library;
            this.later = later;
            library.Loaded += OnLoaded;
            library.NotLoaded += OnNotLoaded;
            library.Closed += OnClosed;
            library.NotShown += OnNotShown;
            library.Earned += OnEarned;
            library.Paid += OnPaid;
        }

        public string Name => "max";
        public bool RewardedReady => rewarded.loaded;
        public bool BetweenReady => between.loaded;
        public event Action ReadyChanged;

        public void SetPersonal(bool allowed) => library.SetPersonal(allowed);

        public void Start() => library.Start(ok =>
        {
            if (!ok) Debug.LogWarning("[ads] AppLovin did not start properly; ads are asked for anyway");
            library.Load(AdKind.Rewarded);
            library.Load(AdKind.Between);
        });

        // ---------- loading ----------

        Slot Of(AdKind kind) => kind == AdKind.Rewarded ? rewarded : between;

        void OnLoaded(AdKind kind)
        {
            var slot = Of(kind);
            slot.loaded = true;
            slot.failures = 0;
            ReadyChanged?.Invoke();
        }

        void OnNotLoaded(AdKind kind, string why)
        {
            var slot = Of(kind);
            slot.loaded = false;
            slot.failures++;
            if (slot.failures == 1) Debug.Log($"[ads] no ad loaded ({kind}): {why}");   // (once: without a connection it goes on for hours)
            later(1 << Math.Min(SlowestStep, slot.failures), () => library.Load(kind));
        }

        // ---------- showing ----------

        public void ShowRewarded(string placement, Action<AdResult> ended) => Show(rewarded, placement, ended);
        public void ShowBetween(string placement, Action<AdResult> ended) => Show(between, placement, ended);

        void Show(Slot slot, string placement, Action<AdResult> ended)
        {
            if (shown != null) { later(0f, () => ended(AdResult.Failed)); return; }
            slot.loaded = false;   // used up, or it was not there after all
            shown = new Shown { kind = slot.kind, ended = ended };
            ReadyChanged?.Invoke();
            if (library.Ready(slot.kind)) library.Show(slot.kind, placement);
            else
            {
                var s = shown;
                later(0f, () => { if (shown == s) Finish(AdResult.Failed); });
            }
        }

        void OnEarned()
        {
            if (shown == null || shown.kind != AdKind.Rewarded) return;
            shown.earned = true;
            if (shown.closed) Finish(AdResult.Finished);
        }

        void OnClosed(AdKind kind)
        {
            if (shown == null || shown.kind != kind || shown.closed) return;
            shown.closed = true;
            if (kind == AdKind.Between || shown.earned) { Finish(AdResult.Finished); return; }
            var s = shown;
            later(RewardGrace, () => { if (shown == s) Finish(AdResult.ClosedEarly); });
        }

        void OnNotShown(AdKind kind, string why)
        {
            Debug.LogWarning($"[ads] an ad could not be shown ({kind}): {why}");
            if (shown != null && shown.kind == kind) Finish(AdResult.Failed);
        }

        /// <summary>The game ran for this long although an ad should cover it.</summary>
        public void GameRan(float seconds)
        {
            if (shown == null || shown.closed) return;
            shown.gameRan += seconds;
            if (shown.gameRan < NothingAppeared) return;
            Debug.LogWarning("[ads] an ad was asked for and nothing appeared; the game goes on");
            Finish(shown.earned ? AdResult.Finished : AdResult.Failed);
        }

        void Finish(AdResult result)
        {
            var s = shown;
            shown = null;
            library.Load(s.kind);
            s.ended(result);
        }

        // ---------- what it earned ----------

        // Firebase's own name and parameters for this, so its reports count it as ad revenue
        static void OnPaid(AdPaid p)
        {
            if (p.value < 0) return;
            AnalyticsEvents.Log("ad_impression", ("ad_platform", "AppLovin"), ("ad_source", p.source), ("ad_unit_name", p.unit),
                                ("ad_format", p.kind == AdKind.Rewarded ? "rewarded" : "interstitial"), ("placement", p.placement),
                                ("value", p.value), ("currency", "USD"));
        }
    }
}
