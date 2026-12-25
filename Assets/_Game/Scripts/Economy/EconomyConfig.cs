using Game.Core.Analytics;
using Game.Save;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>
    /// The economy's starting values (plan section 9, "Economy rules and starting values"), as one data asset.
    /// Every value can be overridden from Remote Config under the key in its tooltip, so the economy is tuned
    /// from playtests and analytics without a store update. Read the values through <see cref="EconomyValues"/>, never
    /// from the asset directly.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Economy Config", fileName = "EconomyConfig")]
    public sealed class EconomyConfig : ScriptableObject
    {
        /// <summary>The asset's name under a Resources folder.</summary>
        public const string ResourceName = "EconomyConfig";

        [Header("Story hunt reward (100 base + 50 per star + 1 to 3 materials)")]
        [Tooltip("eco_hunt_coins")] public int huntCoins = 100;
        [Tooltip("eco_hunt_coins_per_star")] public int huntCoinsPerStar = 50;
        [Tooltip("eco_hunt_materials_min")] public int huntMaterialsMin = 1;
        [Tooltip("eco_hunt_materials_max")] public int huntMaterialsMax = 3;

        [Header("New player")]
        [Tooltip("eco_start_coins")] public int startCoins = 0;
        [Tooltip("eco_start_gems")] public int startGems = 0;

        [Header("Old game players (decision 7)")]
        [Tooltip("eco_veteran_gems")] public int veteranGems = 100;
        [Tooltip("The veteran's rifle, the starting rifle in a finer finish (an item id). Never change it once shipped.")]
        public string veteranSkin = "skin_rifle_veteran";

        [Header("Farm (used from M2)")]
        [Tooltip("eco_upgrade_timers: seconds per building level, comma separated (1 min, 5 min, 30 min, 2 h, 8 h)")]
        public int[] upgradeTimers = { 60, 300, 1800, 7200, 28800 };
        [Tooltip("eco_storage_hours: livestock income fills the storage in this many hours")]
        public float storageHours = 8f;
        [Tooltip("eco_free_upgrades: the first farm upgrades are free")]
        public int freeUpgrades = 1;
        [Tooltip("eco_raid_after_hours: a raid appears this many hours after the last won hunt")]
        public float raidAfterHours = 24f;
        [Tooltip("eco_woodpile_hours: the woodpile by the house gathers one wood in this many hours")]
        public float woodpileHours = 8f;
        [Tooltip("eco_woodpile_cap: it holds at most this much wood until it is collected")]
        public int woodpileCap = 3;
        [Tooltip("eco_finish_minutes_per_gem: finishing an upgrade now costs one gem per this many minutes left (at least one)")]
        public float finishMinutesPerGem = 10f;
        [Tooltip("eco_builders: upgrades that can run at the same time")]
        public int builders = 1;
    }

    /// <summary>The economy values in use: Remote Config if it has the key, else the <see cref="EconomyConfig"/> asset.</summary>
    public static class EconomyValues
    {
        static EconomyConfig config;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => config = null;

        public static EconomyConfig Config
        {
            get
            {
                if (config) return config;
                config = Resources.Load<EconomyConfig>(EconomyConfig.ResourceName);
                if (!config)
                {
                    Debug.LogWarning("[economy] no EconomyConfig under Resources; using the defaults in code");
                    config = ScriptableObject.CreateInstance<EconomyConfig>();
                }
                return config;
            }
        }

        public static int HuntCoins => RemoteTuning.GetInt("eco_hunt_coins", Config.huntCoins);
        public static int HuntCoinsPerStar => RemoteTuning.GetInt("eco_hunt_coins_per_star", Config.huntCoinsPerStar);
        public static int HuntMaterialsMin => RemoteTuning.GetInt("eco_hunt_materials_min", Config.huntMaterialsMin);
        public static int HuntMaterialsMax => RemoteTuning.GetInt("eco_hunt_materials_max", Config.huntMaterialsMax);
        public static int StartCoins => RemoteTuning.GetInt("eco_start_coins", Config.startCoins);
        public static int StartGems => RemoteTuning.GetInt("eco_start_gems", Config.startGems);
        public static int VeteranGems => RemoteTuning.GetInt("eco_veteran_gems", Config.veteranGems);
        public static string VeteranSkin => Config.veteranSkin;
        public static float StorageHours => RemoteTuning.GetFloat("eco_storage_hours", Config.storageHours);
        public static int FreeUpgrades => RemoteTuning.GetInt("eco_free_upgrades", Config.freeUpgrades);
        public static float RaidAfterHours => RemoteTuning.GetFloat("eco_raid_after_hours", Config.raidAfterHours);
        public static float WoodpileHours => Mathf.Max(0.1f, RemoteTuning.GetFloat("eco_woodpile_hours", Config.woodpileHours));
        public static int WoodpileCap => Mathf.Max(1, RemoteTuning.GetInt("eco_woodpile_cap", Config.woodpileCap));
        public static float FinishMinutesPerGem => RemoteTuning.GetFloat("eco_finish_minutes_per_gem", Config.finishMinutesPerGem);
        public static int Builders => Mathf.Max(1, RemoteTuning.GetInt("eco_builders", Config.builders));

        /// <summary>Seconds to build a level (0-based), from Remote Config "eco_upgrade_timers" or the asset.</summary>
        public static int UpgradeSeconds(int level)
        {
            var timers = Config.upgradeTimers;
            var remote = RemoteTuning.GetString("eco_upgrade_timers", null);
            if (remote != null)
            {
                var parts = remote.Split(',');
                var parsed = new int[parts.Length];
                bool ok = parts.Length > 0;
                for (int i = 0; i < parts.Length && ok; i++)
                    ok = int.TryParse(parts[i].Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out parsed[i]);
                if (ok) timers = parsed;
            }
            if (timers == null || timers.Length == 0) return 0;
            return timers[Mathf.Clamp(level, 0, timers.Length - 1)];
        }

        /// <summary>
        /// A story hunt's reward (plan section 9): nothing if the animal escaped; otherwise the base coins plus a
        /// bonus per star, and one material per star within the min and max (a 3-star hunt pays 2.5 times a
        /// 0-star one).
        /// </summary>
        public static (int coins, int materials) HuntReward(bool killed, int stars)
        {
            if (!killed) return (0, 0);
            stars = Mathf.Clamp(stars, 0, 3);
            int min = Mathf.Max(0, HuntMaterialsMin), max = Mathf.Max(min, HuntMaterialsMax);
            return (Mathf.Max(0, HuntCoins + HuntCoinsPerStar * stars), Mathf.Clamp(stars, min, max));
        }

        public static string Name(Currency c) => c switch
        {
            Currency.Coins => "coins",
            Currency.Gems => "gems",
            Currency.Wood => "wood",
            Currency.Iron => "iron",
            Currency.Leather => "leather",
            _ => c.ToString().ToLowerInvariant(),
        };
    }
}
