using System;
using System.Collections.Generic;
using Game.Save;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>What a daily mission asks for. Each is counted where it happens (the hunt's end, the farm).</summary>
    public enum MissionKind
    {
        /// <summary>Hunts won (the predator killed).</summary>
        WinHunts,
        /// <summary>Stars earned in hunts (the optional goals met in each won play, counted again on a replay).</summary>
        EarnStars,
        /// <summary>Signs read on the trail and at the attack scene.</summary>
        ReadSigns,
        /// <summary>Clean kills (heart and lungs).</summary>
        CleanKills,
        /// <summary>Animals saved after the kill (carried home, watered, led home and treated).</summary>
        RescueAnimals,
        /// <summary>Coins of livestock income collected on the farm.</summary>
        CollectIncome,
    }

    /// <summary>One mission a day comes from each tier: an easy one, a medium one and a hard one.</summary>
    public enum MissionTier { Easy, Medium, Hard }

    /// <summary>A mission in the list the day's three are drawn from.</summary>
    [Serializable]
    public struct MissionDef
    {
        [Tooltip("Saved in the player's file: never change it once shipped (retire a mission by removing it).")]
        public string id;
        public MissionKind kind;
        public MissionTier tier;
        [Min(1)] public int target;
        [Min(0)] public int coins;
        [Tooltip("A material paid besides the coins (none when the amount is 0).")]
        public Currency material;
        [Min(0)] public int materials;
    }

    /// <summary>
    /// The daily loop's values (Phase 2 plan, M4: three missions a day and a free daily chest), as one data asset
    /// under Resources. The chest and the bonus can be overridden from Remote Config under the key in each tooltip;
    /// the mission list itself ships with the game.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Daily Config", fileName = "DailyConfig")]
    public sealed class DailyConfig : ScriptableObject
    {
        public const string ResourceName = "DailyConfig";

        [Header("The free daily chest")]
        [Tooltip("daily_chest_coins_min")] public int chestCoinsMin = 40;
        [Tooltip("daily_chest_coins_max")] public int chestCoinsMax = 90;
        [Tooltip("daily_chest_materials_min")] public int chestMaterialsMin = 1;
        [Tooltip("daily_chest_materials_max")] public int chestMaterialsMax = 2;
        [Tooltip("daily_chest_gems: plan section 9, free gems that teach what gems do")] public int chestGems = 2;

        [Header("All three missions done")]
        [Tooltip("daily_bonus_gems")] public int bonusGems = 5;

        [Header("The missions (one of each tier a day)")]
        public MissionDef[] missions = DefaultMissions();

        /// <summary>
        /// The first list (2026-12-15). Every mission can be done on any day with what the game has: hunts can be
        /// played again, and the livestock always earns. Easy ones pay about half a hunt, hard ones more than one.
        /// </summary>
        public static MissionDef[] DefaultMissions() => new[]
        {
            M("easy_signs_8", MissionKind.ReadSigns, MissionTier.Easy, 8, 50),
            M("easy_win_1", MissionKind.WinHunts, MissionTier.Easy, 1, 50),
            M("easy_collect_60", MissionKind.CollectIncome, MissionTier.Easy, 60, 50),
            M("medium_stars_3", MissionKind.EarnStars, MissionTier.Medium, 3, 80, Currency.Wood, 1),
            M("medium_clean_1", MissionKind.CleanKills, MissionTier.Medium, 1, 80, Currency.Iron, 1),
            M("medium_rescue_1", MissionKind.RescueAnimals, MissionTier.Medium, 1, 80, Currency.Leather, 1),
            M("hard_win_3", MissionKind.WinHunts, MissionTier.Hard, 3, 120, Currency.Wood, 2),
            M("hard_stars_6", MissionKind.EarnStars, MissionTier.Hard, 6, 120, Currency.Iron, 2),
            M("hard_signs_25", MissionKind.ReadSigns, MissionTier.Hard, 25, 120, Currency.Leather, 2),
            M("hard_clean_2", MissionKind.CleanKills, MissionTier.Hard, 2, 120, Currency.Leather, 2),
        };

        static MissionDef M(string id, MissionKind kind, MissionTier tier, int target, int coins, Currency material = Currency.Wood, int materials = 0) =>
            new MissionDef { id = id, kind = kind, tier = tier, target = target, coins = coins, material = material, materials = materials };
    }

    /// <summary>What the chest or the bonus pays.</summary>
    public struct DailyReward
    {
        public int coins, gems, materials;
        public Currency material;
    }

    /// <summary>The chest's values in use (Remote Config or the asset).</summary>
    public struct ChestTuning
    {
        public int coinsMin, coinsMax, materialsMin, materialsMax, gems;
    }

    /// <summary>
    /// The daily loop's rules on a <see cref="DailyData"/>, with no clock, wallet or Unity in them, so tests can
    /// play any number of days (Game.Economy.Daily runs them on the real save, the phone's date and the wallet).
    /// </summary>
    public static class DailyRules
    {
        public const int PerDay = 3;

        /// <summary>A local date as yyyymmdd.</summary>
        public static int DayKey(DateTime local) => local.Year * 10000 + local.Month * 100 + local.Day;

        /// <summary>
        /// Gives the day its three missions, one of each tier, each of a different kind, and none of yesterday's
        /// if the list allows. Nothing changes when the save already has this day, or a later one (a clock moved
        /// back). True when a new set was drawn. <paramref name="seed"/> is fixed per player (their save's
        /// creation time), so the same day always draws the same set.
        /// </summary>
        public static bool StartDay(DailyData d, int day, int seed, IReadOnlyList<MissionDef> pool)
        {
            if (day <= 0 || day <= d.day) return false;
            var yesterday = new HashSet<string>();
            foreach (var m in d.missions) yesterday.Add(m.id);
            var rng = new System.Random(unchecked(day * 7919 + seed));
            var kinds = new HashSet<MissionKind>();
            d.missions.Clear();
            foreach (MissionTier tier in Enum.GetValues(typeof(MissionTier)))
            {
                var fresh = new List<MissionDef>();
                var any = new List<MissionDef>();
                foreach (var m in pool)
                {
                    if (m.tier != tier || string.IsNullOrEmpty(m.id) || kinds.Contains(m.kind)) continue;
                    any.Add(m);
                    if (!yesterday.Contains(m.id)) fresh.Add(m);
                }
                var from = fresh.Count > 0 ? fresh : any;
                if (from.Count == 0) continue;
                var pick = from[rng.Next(from.Count)];
                kinds.Add(pick.kind);
                d.missions.Add(new MissionData { id = pick.id });
            }
            d.day = day;
            d.bonusClaimed = false;
            d.daysWithMissions++;
            return true;
        }

        public static bool TryFind(IReadOnlyList<MissionDef> pool, string id, out MissionDef def)
        {
            foreach (var m in pool)
                if (m.id == id) { def = m; return true; }
            def = default;
            return false;
        }

        public static bool IsComplete(MissionData m, IReadOnlyList<MissionDef> pool) =>
            TryFind(pool, m.id, out var def) && m.progress >= def.target;

        /// <summary>
        /// Adds to every unpaid mission of this kind (up to its target). Returns the ones it completed now.
        /// </summary>
        public static List<MissionDef> Count(DailyData d, MissionKind kind, int amount, IReadOnlyList<MissionDef> pool)
        {
            var done = new List<MissionDef>();
            if (amount <= 0) return done;
            foreach (var m in d.missions)
            {
                if (m.claimed || !TryFind(pool, m.id, out var def) || def.kind != kind || m.progress >= def.target) continue;
                m.progress = Math.Min(def.target, m.progress + amount);
                if (m.progress >= def.target) done.Add(def);
            }
            return done;
        }

        /// <summary>Marks a finished mission paid and returns what it pays; false if it is not finished or already paid.</summary>
        public static bool Claim(DailyData d, int index, IReadOnlyList<MissionDef> pool, out MissionDef def)
        {
            def = default;
            if (index < 0 || index >= d.missions.Count) return false;
            var m = d.missions[index];
            if (m.claimed || !TryFind(pool, m.id, out def) || m.progress < def.target) return false;
            m.claimed = true;
            d.missionsClaimed++;
            return true;
        }

        /// <summary>Missions finished and not yet paid.</summary>
        public static int Claimable(DailyData d, IReadOnlyList<MissionDef> pool)
        {
            int n = 0;
            foreach (var m in d.missions) if (!m.claimed && IsComplete(m, pool)) n++;
            return n;
        }

        /// <summary>All of the day's missions paid, and the bonus not yet taken.</summary>
        public static bool BonusReady(DailyData d)
        {
            if (d.bonusClaimed || d.missions.Count == 0) return false;
            foreach (var m in d.missions) if (!m.claimed) return false;
            return true;
        }

        public static bool TakeBonus(DailyData d)
        {
            if (!BonusReady(d)) return false;
            d.bonusClaimed = true;
            return true;
        }

        /// <summary>The free chest can be opened: not yet today, and the clock has not gone back behind the last one.</summary>
        public static bool ChestReady(DailyData d, int day) => day > 0 && day > d.chestDay;

        /// <summary>Opens today's chest: false if it was opened already. Its contents depend only on the day and the player.</summary>
        public static bool OpenChest(DailyData d, int day, int seed, ChestTuning t, out DailyReward reward)
        {
            reward = default;
            if (!ChestReady(d, day)) return false;
            reward = ChestContents(day, seed, t);
            d.chestDay = day;
            d.chestsOpened++;
            return true;
        }

        public static DailyReward ChestContents(int day, int seed, ChestTuning t)
        {
            var rng = new System.Random(unchecked(day * 104729 + seed * 31 + 17));
            int cMin = Math.Max(0, t.coinsMin), cMax = Math.Max(cMin, t.coinsMax);
            int mMin = Math.Max(0, t.materialsMin), mMax = Math.Max(mMin, t.materialsMax);
            var materials = new[] { Currency.Wood, Currency.Iron, Currency.Leather };
            return new DailyReward
            {
                coins = rng.Next(cMin, cMax + 1),
                material = materials[rng.Next(materials.Length)],
                materials = rng.Next(mMin, mMax + 1),
                gems = Math.Max(0, t.gems),
            };
        }
    }
}
