using System;
using System.Collections.Generic;
using Game.Economy;
using Game.Hunt;
using Game.Save;
using Game.Tracking;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The daily hunt's rules (Phase 2 plan, M4): when it opens, who comes, the same hunt all day, the streak, one paid win a day.</summary>
    public sealed class DailyHuntTests
    {
        static int Day(int offset) => DailyRules.DayKey(new DateTime(2026, 12, 15).AddDays(offset));

        static DailyHuntConfig Config()
        {
            var c = ScriptableObject.CreateInstance<DailyHuntConfig>();
            c.species = new[]
            {
                new DailyHuntConfig.Species { name = "Wolf", metAfterHunt = "" },
                new DailyHuntConfig.Species { name = "Fox", metAfterHunt = "R01_H03" },
                new DailyHuntConfig.Species { name = "Jackal", metAfterHunt = "R01_H04" },
            };
            var pens = new List<DailyHuntConfig.Pen>();
            for (int i = 0; i < 5; i++)
            {
                var p = new DailyHuntConfig.Pen { place = "pen " + i, animals = "goats" };
                p.routes.Add(new DailyHuntConfig.Route { spot = 0, points = new[] { Vector3.zero, Vector3.forward * 60f }, length = 60f });
                p.routes.Add(new DailyHuntConfig.Route { spot = 1, points = new[] { Vector3.zero, Vector3.right * 80f }, length = 80f });
                pens.Add(p);
            }
            c.pens = pens.ToArray();
            return c;
        }

        static SaveData Save(params string[] done)
        {
            var d = new SaveData { createdUtc = 1765800000 };
            foreach (var h in done) d.MarkHuntDone(h);
            return d;
        }

        [Test]
        public void ItOpensOnceTheSecondStoryHuntIsWon()
        {
            var c = Config();
            Assert.IsFalse(DailyHuntRules.Opens(Save(), c));
            Assert.IsFalse(DailyHuntRules.Opens(Save("R01_H01"), c));
            Assert.IsTrue(DailyHuntRules.Opens(Save("R01_H01", "R01_H02"), c));
        }

        [Test]
        public void OnlyPredatorsMetInTheStoryCome()
        {
            var c = Config();
            CollectionAssert.AreEqual(new[] { 0 }, DailyHuntRules.Met(Save("R01_H02"), c));
            CollectionAssert.AreEqual(new[] { 0, 1 }, DailyHuntRules.Met(Save("R01_H02", "R01_H03"), c));
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, DailyHuntRules.Met(Save("R01_H02", "R01_H03", "R01_H04"), c));
            var d = Save("R01_H02");
            for (int i = 0; i < 30; i++)
            {
                Assert.IsTrue(DailyHuntRules.Plan(c, d, Day(i), out var p));
                Assert.AreEqual(0, p.species, "only the wolf before the fox hunt");
            }
        }

        [Test]
        public void TheDaysHuntIsTheSameAllDayAndChangesTheNext()
        {
            var c = Config();
            var d = Save("R01_H02", "R01_H03", "R01_H04");
            Assert.IsTrue(DailyHuntRules.Plan(c, d, Day(0), out var a));
            Assert.IsTrue(DailyHuntRules.Plan(c, d, Day(0), out var b));
            Assert.AreEqual(a.species, b.species);
            Assert.AreEqual(a.pen, b.pen);
            Assert.AreEqual(a.route, b.route);
            Assert.AreEqual(a.seed, b.seed);
            Assert.AreEqual(a.windDegrees, b.windDegrees);
            CollectionAssert.AreEqual(a.trailSigns, b.trailSigns);
            int differ = 0;
            for (int i = 1; i <= 10; i++)
            {
                Assert.IsTrue(DailyHuntRules.Plan(c, d, Day(i), out var next));
                if (next.seed != a.seed) differ++;
            }
            Assert.AreEqual(10, differ);
        }

        [Test]
        public void NeverThePredatorOrPenOfTheDayBefore()
        {
            var c = Config();
            var d = Save("R01_H02", "R01_H03", "R01_H04");
            for (int i = 0; i < 120; i++)
            {
                Assert.IsTrue(DailyHuntRules.Plan(c, d, Day(i), out var today));
                Assert.IsTrue(DailyHuntRules.Plan(c, d, DailyHuntRules.DayBefore(Day(i)), out var before));
                Assert.AreNotEqual(before.species, today.species, "day " + i);
                Assert.AreNotEqual(before.pen, today.pen, "day " + i);
            }
        }

        [Test]
        public void EveryPlanIsWhole()
        {
            var c = Config();
            var d = Save("R01_H02", "R01_H03", "R01_H04");
            int dawn = 0;
            for (int i = 0; i < 200; i++)
            {
                Assert.IsTrue(DailyHuntRules.Plan(c, d, Day(i), out var p));
                Assert.That(p.route, Is.InRange(0, 1));
                Assert.That(p.windDegrees, Is.InRange(0f, 360f));
                Assert.AreEqual(HuntGoals.Max, p.goals.Length);
                Assert.AreEqual(GoalKind.CleanKill, p.goals[0].kind);
                Assert.AreNotEqual(p.goals[1].kind, p.goals[2].kind);
                Assert.That(p.trailSigns.Length, Is.InRange(c.trailSignsMin, c.trailSignsMax));
                Assert.AreEqual(ClueKind.Footprint, p.trailSigns[0]);
                for (int k = 1; k < p.trailSigns.Length; k++) Assert.AreNotEqual(p.trailSigns[k - 1], p.trailSigns[k]);
                Assert.That(p.trailAgeHours, Is.InRange(c.trailAgeHours.x, c.trailAgeHours.y));
                if (p.dawn) dawn++;
            }
            Assert.That(dawn, Is.InRange(40, 100), "about a third at dawn");
        }

        [Test]
        public void NoPlanWithoutARoute()
        {
            var c = Config();
            foreach (var p in c.pens) p.routes.Clear();
            Assert.IsFalse(DailyHuntRules.Plan(c, Save("R01_H02"), Day(0), out _));
        }

        [Test]
        public void OnlyTheDaysFirstWinIsPaid()
        {
            var h = new DailyHuntData();
            Assert.IsTrue(DailyHuntRules.Win(h, Day(0), out var s1));
            Assert.AreEqual(1, s1);
            Assert.IsTrue(DailyHuntRules.WonOn(h, Day(0)));
            Assert.IsFalse(DailyHuntRules.Win(h, Day(0), out _), "the same day again");
            Assert.AreEqual(1, h.wins);
            Assert.IsTrue(DailyHuntRules.Win(h, Day(1), out var s2));
            Assert.AreEqual(2, s2);
        }

        [Test]
        public void AMissedDayPausesTheStreakAndDaySevenPaysTheWeek()
        {
            var c = Config();
            var h = new DailyHuntData();
            int[] days = { 0, 1, 4, 5, 9, 10, 11, 12 };   // gaps never reset it
            var streak = new List<int>();
            foreach (var d in days) { Assert.IsTrue(DailyHuntRules.Win(h, Day(d), out var s)); streak.Add(s); }
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6, 7, 1 }, streak);
            Assert.AreEqual(0, DailyHuntRules.StreakPercent(c, 1));
            Assert.AreEqual(60, DailyHuntRules.StreakPercent(c, 7));
            Assert.AreEqual(c.gems, DailyHuntRules.Gems(c, 6));
            Assert.AreEqual(c.gems + c.weekGems, DailyHuntRules.Gems(c, 7));
            Assert.AreEqual(250, DailyHuntRules.WithStreak(250, 0));
            Assert.AreEqual(275, DailyHuntRules.WithStreak(250, 10));
            Assert.AreEqual(400, DailyHuntRules.WithStreak(250, 60));
        }

        [Test]
        public void WordsGetTheDaysPredatorAndPlace()
        {
            var sp = new DailyHuntConfig.Species { name = "Jackal" };
            var pen = new DailyHuntConfig.Pen { place = "the hen run", animals = "hens" };
            Assert.AreEqual("The jackal came round the hen run for the hens. Jackal, jackal, the jackal.",
                DailyHuntRules.Fill("{The} came round {place} for the {animals}. {Predator}, {predator}, {the}.", sp, pen));
        }

        [Test]
        public void AnOldSaveGetsAnEmptyDailyHunt()
        {
            var d = JsonUtility.FromJson<SaveData>("{\"huntsDone\":[\"R01_H01\",\"R01_H02\"]}");
            Assert.IsNotNull(d.dailyHunt);
            Assert.AreEqual(0, d.dailyHunt.wins);
            Assert.AreEqual(0, d.dailyHunt.lastWonDay);
            Assert.AreEqual(1, DailyHuntRules.StreakDay(d.dailyHunt));
        }
    }
}
