using System;
using System.Collections.Generic;
using Game.Core.Analytics;
using Game.Save;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>A level curve: the level an XP total reaches and how far it is toward the next.</summary>
    public readonly struct LevelCurve
    {
        public readonly int stepBase, stepAdd;
        public LevelCurve(int stepBase, int stepAdd) { this.stepBase = Math.Max(1, stepBase); this.stepAdd = Math.Max(0, stepAdd); }

        /// <summary>XP to go from <paramref name="level"/> to the next.</summary>
        public int Step(int level) => stepBase + stepAdd * Math.Max(0, level - 1);

        /// <summary>Total XP at which <paramref name="level"/> starts (level 1: 0).</summary>
        public long Start(int level)
        {
            long xp = 0;
            for (int l = 1; l < level; l++) xp += Step(l);
            return xp;
        }

        public int Level(long xp)
        {
            int level = 1;
            for (long need = Step(1); xp >= need && level < 999; need = Step(level)) { xp -= need; level++; }
            return level;
        }

        /// <summary>0 to 1 toward the next level.</summary>
        public float Progress(long xp)
        {
            int level = Level(xp);
            return Mathf.Clamp01((float)(Math.Max(0, xp) - Start(level)) / Step(level));
        }
    }

    /// <summary>
    /// Hunter level and farm level in the running game. Hunter XP is saved (<see cref="SaveData.hunterXp"/>); farm XP is
    /// worked out from the buildings (Game.Farm), so it can never disagree with what the player built.
    /// </summary>
    public static class Progression
    {
        static ProgressionConfig config;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { config = null; HunterLevelUp = null; }

        /// <summary>The hunter reached a new level: the level before and after.</summary>
        public static event Action<int, int> HunterLevelUp;

        public static ProgressionConfig Config
        {
            get
            {
                if (config) return config;
                config = Resources.Load<ProgressionConfig>(ProgressionConfig.ResourceName);
                if (!config)
                {
                    Debug.LogWarning("[progression] no ProgressionConfig under Resources; using the defaults in code");
                    config = ScriptableObject.CreateInstance<ProgressionConfig>();
                }
                return config;
            }
        }

        public static int HunterXpWin => RemoteTuning.GetInt("prog_hunter_xp_win", Config.hunterXpWin);
        public static int HunterXpPerStar => RemoteTuning.GetInt("prog_hunter_xp_star", Config.hunterXpPerStar);
        public static int HunterXpEscape => RemoteTuning.GetInt("prog_hunter_xp_escape", Config.hunterXpEscape);
        public static int FarmXpPerLevel => RemoteTuning.GetInt("prog_farm_xp_per_level", Config.farmXpPerLevel);
        public static int FarmXpPerAnimal => RemoteTuning.GetInt("prog_farm_xp_per_animal", Config.farmXpPerAnimal);

        public static LevelCurve HunterCurve => new LevelCurve(RemoteTuning.GetInt("prog_hunter_step_base", Config.hunterStepBase),
                                                               RemoteTuning.GetInt("prog_hunter_step_add", Config.hunterStepAdd));
        public static LevelCurve FarmCurve => new LevelCurve(RemoteTuning.GetInt("prog_farm_step_base", Config.farmStepBase),
                                                             RemoteTuning.GetInt("prog_farm_step_add", Config.farmStepAdd));

        /// <summary>XP a hunt pays: a win plus a bonus per star; an escape a little.</summary>
        public static int HuntXp(bool killed, int stars) =>
            killed ? Math.Max(0, HunterXpWin + HunterXpPerStar * Mathf.Clamp(stars, 0, 3)) : Math.Max(0, HunterXpEscape);

        public static int HunterXp => SaveGame.Data.hunterXp;
        public static int HunterLevel => HunterCurve.Level(HunterXp);
        public static float HunterProgress => HunterCurve.Progress(HunterXp);

        /// <summary>Adds hunter XP (saved with the next save); returns the levels before and after.</summary>
        public static (int before, int after) AddHunterXp(int xp, string source)
        {
            var data = SaveGame.Data;
            int before = HunterCurve.Level(data.hunterXp);
            if (xp <= 0) return (before, before);
            data.hunterXp = (int)Math.Min(int.MaxValue, (long)data.hunterXp + xp);
            int after = HunterCurve.Level(data.hunterXp);
            if (after > before)
            {
                AnalyticsEvents.Log("level_up", ("track", "hunter"), ("level", after), ("source", source));
                HunterLevelUp?.Invoke(before, after);
            }
            return (before, after);
        }

        /// <summary>The unlocks opened when going from <paramref name="before"/> to <paramref name="after"/>, for the level-up
        /// line. What is not in the game yet (<see cref="LevelUnlock.later"/>) is left out, here and in <see cref="NextUnlock"/>.</summary>
        public static List<LevelUnlock> UnlocksBetween(UnlockTrack track, int before, int after) =>
            UnlocksBetween(Config.unlocks, track, before, after);

        public static List<LevelUnlock> UnlocksBetween(LevelUnlock[] unlocks, UnlockTrack track, int before, int after)
        {
            var list = new List<LevelUnlock>();
            foreach (var u in unlocks) if (!u.later && u.track == track && u.level > before && u.level <= after) list.Add(u);
            return list;
        }

        /// <summary>The level that opens an unlock id, or 0 if no level does.</summary>
        public static int LevelFor(string id, out UnlockTrack track)
        {
            foreach (var u in Config.unlocks)
                if (u.id == id) { track = u.track; return u.level; }
            track = UnlockTrack.Hunter;
            return 0;
        }

        /// <summary>The next unlock on a track after a level, if any.</summary>
        public static bool NextUnlock(UnlockTrack track, int level, out LevelUnlock next) => NextUnlock(Config.unlocks, track, level, out next);

        public static bool NextUnlock(LevelUnlock[] unlocks, UnlockTrack track, int level, out LevelUnlock next)
        {
            next = default;
            bool found = false;
            foreach (var u in unlocks)
                if (!u.later && u.track == track && u.level > level && (!found || u.level < next.level)) { next = u; found = true; }
            return found;
        }
    }
}
