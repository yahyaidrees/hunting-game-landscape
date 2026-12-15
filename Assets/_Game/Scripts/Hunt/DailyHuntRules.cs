using System;
using System.Collections.Generic;
using Game.Save;
using Game.Tracking;

namespace Game.Hunt
{
    /// <summary>One day's daily hunt, picked from the date: who, where, which way, in what light and wind.</summary>
    public struct DailyHuntPlan
    {
        /// <summary>The day it is for (yyyymmdd).</summary>
        public int day;
        /// <summary>Indexes in the config's species, pens and that pen's routes.</summary>
        public int species, pen, route;
        public bool dawn;
        /// <summary>The wind's base direction (degrees, toward which it blows).</summary>
        public float windDegrees;
        public HuntGoal[] goals;
        /// <summary>The signs along the trail, in order (between the pen's two signs and the bed).</summary>
        public ClueKind[] trailSigns;
        public float trailAgeHours;
        /// <summary>For everything else the layout picks (the words of each sign, the trail's bends).</summary>
        public ulong seed;
    }

    /// <summary>
    /// The daily hunt's rules (M4), apart from Unity so they can be tested: when it opens, which predators have been
    /// met, what each day's hunt is (the same all day, different for each save, never the same predator or pen two
    /// days running when there is a choice), and the weekly streak: each paid win moves the streak one day on, and a
    /// missed day pauses it (plan: streaks never reset).
    /// </summary>
    public static class DailyHuntRules
    {
        public const int StreakDays = 7;

        /// <summary>A small seeded random number source (splitmix64): the same numbers on every device.</summary>
        public sealed class Rng
        {
            ulong state;
            public Rng(ulong seed) => state = seed;

            public ulong NextULong()
            {
                ulong z = state += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }

            /// <summary>0 .. n-1 (0 when n is 0 or less).</summary>
            public int Next(int n) => n <= 0 ? 0 : (int)(NextULong() % (ulong)n);
            /// <summary>0 (inclusive) .. 1 (exclusive).</summary>
            public float Value() => (NextULong() >> 40) / (float)(1UL << 24);
            public float Range(float min, float max) => min + (max - min) * Value();
        }

        public static ulong Seed(int day, long saveSeed) => new Rng((ulong)day * 0x2545F4914F6CDD1DUL ^ (ulong)saveSeed).NextULong();

        public static bool Opens(SaveData d, DailyHuntConfig c) => c && (string.IsNullOrEmpty(c.opensAfterHunt) || d.IsHuntDone(c.opensAfterHunt));

        /// <summary>The species the player has met in the story, in the config's order.</summary>
        public static List<int> Met(SaveData d, DailyHuntConfig c)
        {
            var list = new List<int>();
            for (int i = 0; i < c.species.Length; i++)
                if (c.species[i] != null && (string.IsNullOrEmpty(c.species[i].metAfterHunt) || d.IsHuntDone(c.species[i].metAfterHunt))) list.Add(i);
            return list;
        }

        static List<int> PensWithRoutes(DailyHuntConfig c)
        {
            var list = new List<int>();
            for (int i = 0; i < c.pens.Length; i++)
                if (c.pens[i] != null && c.pens[i].routes != null && c.pens[i].routes.Count > 0) list.Add(i);
            return list;
        }

        static DateTime DateOf(int day) => new DateTime(day / 10000, day / 100 % 100, day % 100);
        static int KeyOf(DateTime d) => d.Year * 10000 + d.Month * 100 + d.Day;

        /// <summary>The day before a yyyymmdd day.</summary>
        public static int DayBefore(int day) => KeyOf(DateOf(day).AddDays(-1));
        public static int DayAfter(int day) => KeyOf(DateOf(day).AddDays(1));

        /// <summary>The days are picked one after the other from here, so each day knows the day before's real pick.</summary>
        static readonly DateTime Epoch = new DateTime(2026, 1, 1);
        const int MaxDaysBack = 4000;

        // the day's first two draws: who and where, before avoiding yesterday's
        static (int species, int pen) Raw(int day, long saveSeed, List<int> met, List<int> pens)
        {
            var r = new Rng(Seed(day, saveSeed));
            return (met[r.Next(met.Count)], pens[r.Next(pens.Count)]);
        }

        static int Next(List<int> options, int current) => options[(options.IndexOf(current) + 1) % options.Count];

        // who and where, moved on by one when it is what the day before had: walked forward day by day from the
        // epoch (a few hundred cheap steps), so the day before is its real pick, not its first draw
        static (int species, int pen) Pick(int day, long saveSeed, List<int> met, List<int> pens)
        {
            var date = DateOf(day);
            var t = date.AddDays(-Math.Min(MaxDaysBack, Math.Max(0, (date - Epoch).Days)));
            (int species, int pen) before = (-1, -1), today = before;
            for (; t <= date; t = t.AddDays(1))
            {
                today = Raw(KeyOf(t), saveSeed, met, pens);
                if (met.Count > 1 && today.species == before.species) today.species = Next(met, today.species);
                if (pens.Count > 1 && today.pen == before.pen) today.pen = Next(pens, today.pen);
                before = today;
            }
            return today;
        }

        /// <summary>The day's hunt; false when there is nothing to make it from (no predator met, no route).</summary>
        public static bool Plan(DailyHuntConfig c, SaveData d, int day, out DailyHuntPlan plan)
        {
            plan = default;
            if (!c || day < 10000101) return false;
            var met = Met(d, c);
            var pens = PensWithRoutes(c);
            if (met.Count == 0 || pens.Count == 0) return false;
            var (species, pen) = Pick(day, d.createdUtc, met, pens);

            var r = new Rng(Seed(day, d.createdUtc) ^ 0x5DEECE66DUL);
            plan.day = day;
            plan.species = species;
            plan.pen = pen;
            plan.route = r.Next(c.pens[pen].routes.Count);
            plan.dawn = r.Value() < c.dawnChance;
            plan.windDegrees = (r.Next(8) * 45f + r.Range(-15f, 15f) + 360f) % 360f;

            // the first goal always, then two different ones from the pool
            var pool = new List<HuntGoal>(c.goalPool ?? Array.Empty<HuntGoal>());
            pool.RemoveAll(g => g.kind == c.firstGoal.kind);
            var goals = new List<HuntGoal> { c.firstGoal };
            while (goals.Count < HuntGoals.Max && pool.Count > 0)
            {
                int i = r.Next(pool.Count);
                goals.Add(pool[i]);
                pool.RemoveAt(i);
            }
            plan.goals = goals.ToArray();

            // a print first, then no two signs of a kind in a row
            int n = Math.Max(1, c.trailSignsMin + r.Next(Math.Max(1, c.trailSignsMax - c.trailSignsMin + 1)));
            var kinds = new[] { ClueKind.Footprint, ClueKind.Scat, ClueKind.FurOrTwig };
            plan.trailSigns = new ClueKind[n];
            plan.trailSigns[0] = ClueKind.Footprint;
            for (int i = 1; i < n; i++)
            {
                var k = kinds[r.Next(kinds.Length)];
                if (k == plan.trailSigns[i - 1]) k = kinds[(Array.IndexOf(kinds, k) + 1) % kinds.Length];
                plan.trailSigns[i] = k;
            }
            plan.trailAgeHours = r.Range(c.trailAgeHours.x, c.trailAgeHours.y);
            plan.seed = r.NextULong();
            return true;
        }

        // ---------- the streak and the reward ----------

        /// <summary>The streak day the next paid win is (1..7).</summary>
        public static int StreakDay(DailyHuntData h) => h.wins % StreakDays + 1;

        public static int StreakPercent(DailyHuntConfig c, int streakDay) => Math.Max(0, streakDay - 1) * Math.Max(0, c.streakPercentPerDay);

        public static int Gems(DailyHuntConfig c, int streakDay) => Math.Max(0, c.gems) + (streakDay >= StreakDays ? Math.Max(0, c.weekGems) : 0);

        /// <summary>Coins with the streak's bonus on top.</summary>
        public static int WithStreak(int coins, int percent) => coins + (int)Math.Round(coins * percent / 100.0);

        public static bool WonOn(DailyHuntData h, int day) => h.lastWonDay == day;

        /// <summary>A won daily hunt for its day: false (and nothing changes) when that day was already paid.</summary>
        public static bool Win(DailyHuntData h, int day, out int streakDay)
        {
            streakDay = StreakDay(h);
            if (day <= 0 || h.lastWonDay == day) return false;
            h.wins++;
            h.lastWonDay = day;
            return true;
        }

        /// <summary>Fills the placeholders in a line of the daily hunt's words.</summary>
        public static string Fill(string s, DailyHuntConfig.Species sp, DailyHuntConfig.Pen pen)
        {
            if (string.IsNullOrEmpty(s)) return s ?? "";
            string name = sp != null ? sp.name : "";
            string lower = name.ToLowerInvariant();
            return s.Replace("{Predator}", name).Replace("{predator}", lower)
                    .Replace("{The}", "The " + lower).Replace("{the}", "the " + lower)
                    .Replace("{place}", pen != null ? pen.place : "").Replace("{animals}", pen != null ? pen.animals : "");
        }

        /// <summary>One of a sign's wordings, picked by a seed.</summary>
        public static string Pick(string[] lines, ulong seed) => lines == null || lines.Length == 0 ? "" : lines[(int)(seed % (ulong)lines.Length)];
    }
}
