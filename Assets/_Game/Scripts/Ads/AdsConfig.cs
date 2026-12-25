using System;
using UnityEngine;

namespace Game.Ads
{
    /// <summary>The rewards a player can watch an ad for (game plan section 11).</summary>
    public enum AdPlacement
    {
        /// <summary>The hunt's coins and materials once more, on the result card of a won hunt.</summary>
        DoubleHunt,
        /// <summary>The farm's waiting income collected twice.</summary>
        DoubleIncome,
        /// <summary>Time off a running upgrade or craft.</summary>
        CutTimer,
        /// <summary>Hunter Sense without its long wait for the rest of the hunt.</summary>
        Sense,
        /// <summary>A lost hunt taken up again from the last sign, or the last wave.</summary>
        Retry,
        /// <summary>Another daily chest.</summary>
        SecondChest,
        /// <summary>The trail camera's photos without waiting.</summary>
        PhotosNow,
    }

    /// <summary>How often a placement may be watched.</summary>
    [Serializable]
    public struct AdLimit
    {
        public AdPlacement placement;
        [Tooltip("Ads a day for this reward (0: never offered).")]
        [Min(0)] public int perDay;
    }

    /// <summary>
    /// The ads' values (Phase 2 plan, M5; game plan section 11), as one data asset under Resources. Every one of them
    /// can be changed from Remote Config without a new build; its key is in each field's tooltip.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Ads Config", fileName = "AdsConfig")]
    public sealed class AdsConfig : ScriptableObject
    {
        public const string ResourceName = "AdsConfig";

        [Header("Ads the player chooses, for a reward")]
        [Tooltip("ads_rewarded: offers them at all.")]
        public bool rewarded = true;
        [Tooltip("ads_day_<placement>: how many a day for each reward.")]
        public AdLimit[] limits = DefaultLimits();
        [Tooltip("ads_from_hunts: story hunts won before the first offer (1: none during the tutorial).")]
        [Min(0)] public int fromHunts = 1;
        [Tooltip("ads_cut_minutes: what one ad takes off a running timer.")]
        [Min(1)] public int cutMinutes = 30;
        [Tooltip("ads_income_from: waiting coins from which doubling them is offered.")]
        [Min(1)] public int incomeFrom = 30;

        [Header("Ads between hunts (never for a player who bought them off)")]
        [Tooltip("ads_between: shows them at all.")]
        public bool between = true;
        [Tooltip("ads_between_from_session: none before this visit (2: none in the first).")]
        [Min(1)] public int betweenFromSession = 2;
        [Tooltip("ads_between_after_minutes: none before this much play in all.")]
        [Min(0f)] public float betweenAfterMinutes = 10f;
        [Tooltip("ads_between_gap: seconds from one to the next.")]
        [Min(0)] public int betweenGapSeconds = 180;
        [Tooltip("ads_between_after_reward: seconds after an ad watched for a reward.")]
        [Min(0)] public int betweenAfterRewardSeconds = 180;
        [Tooltip("ads_between_day: how many a day.")]
        [Min(0)] public int betweenPerDay = 4;
        [Tooltip("ads_between_after_loss: also after a hunt that was lost.")]
        public bool betweenAfterLoss;

        [Header("Where real ads come from (AppLovin MAX; the old game's ad units)")]
        [Tooltip("MAX ad unit for the ads with a reward.")]
        public string rewardedUnit = "299c94ab4459a918";
        [Tooltip("MAX ad unit for the ads between hunts.")]
        public string betweenUnit = "ddc407766f89e4bf";

        [Header("Visits")]
        [Tooltip("Away for longer than this begins a new visit (as Firebase counts them).")]
        [Min(1f)] public float newSessionMinutes = 30f;

        /// <summary>The first set (2026-12-24): together they allow the plan's 4 to 6 ads a day and a few more.</summary>
        public static AdLimit[] DefaultLimits() => new[]
        {
            Limit(AdPlacement.DoubleHunt, 10),
            Limit(AdPlacement.DoubleIncome, 3),
            Limit(AdPlacement.CutTimer, 6),
            Limit(AdPlacement.Sense, 3),
            Limit(AdPlacement.Retry, 3),
            Limit(AdPlacement.SecondChest, 1),
            Limit(AdPlacement.PhotosNow, 2),
        };

        static AdLimit Limit(AdPlacement p, int perDay) => new AdLimit { placement = p, perDay = perDay };

        /// <summary>The asset's limit for a placement (0 when it has none).</summary>
        public int PerDay(AdPlacement p)
        {
            if (limits != null)
                foreach (var l in limits)
                    if (l.placement == p) return l.perDay;
            return 0;
        }

        /// <summary>A placement's name in the save, in Remote Config and in analytics. Never change one once shipped.</summary>
        public static string Key(AdPlacement p) => p switch
        {
            AdPlacement.DoubleHunt => "double_hunt",
            AdPlacement.DoubleIncome => "double_income",
            AdPlacement.CutTimer => "cut_timer",
            AdPlacement.Sense => "sense",
            AdPlacement.Retry => "retry",
            AdPlacement.SecondChest => "second_chest",
            _ => "photos_now",
        };
    }
}
