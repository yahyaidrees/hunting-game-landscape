using System;
using System.Collections.Generic;
using System.Linq;
using Game.Economy;
using Game.Save;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The daily missions and chest (Phase 2 plan, M4): the day's set, progress, claims, the bonus, the chest, a clock moved back.</summary>
    public sealed class DailyTests
    {
        const int Seed = 1_800_000_123;
        static readonly MissionDef[] Pool = DailyConfig.DefaultMissions();
        static readonly ChestTuning Chest = new ChestTuning { coinsMin = 40, coinsMax = 90, materialsMin = 1, materialsMax = 2, gems = 2 };

        static int Day(int offset) => DailyRules.DayKey(new DateTime(2026, 12, 15).AddDays(offset));

        static DailyData NewDay(int offset = 0)
        {
            var d = new DailyData();
            Assert.IsTrue(DailyRules.StartDay(d, Day(offset), Seed, Pool));
            return d;
        }

        static MissionDef Def(MissionData m)
        {
            Assert.IsTrue(DailyRules.TryFind(Pool, m.id, out var def), "unknown mission " + m.id);
            return def;
        }

        [Test]
        public void TheMissionListIsSound()
        {
            Assert.AreEqual(Pool.Length, Pool.Select(m => m.id).Distinct().Count(), "mission ids are unique");
            foreach (var m in Pool)
            {
                Assert.IsFalse(string.IsNullOrEmpty(m.id));
                Assert.Greater(m.target, 0, m.id);
                Assert.Greater(m.coins, 0, m.id);
            }
            foreach (MissionTier t in Enum.GetValues(typeof(MissionTier)))
                Assert.IsTrue(Pool.Any(m => m.tier == t), "a mission of tier " + t);
        }

        [Test]
        public void ADayHasOneMissionOfEachTierEachOfADifferentKind()
        {
            for (int day = 0; day < 60; day++)
            {
                var d = NewDay(day);
                Assert.AreEqual(DailyRules.PerDay, d.missions.Count);
                var defs = d.missions.Select(Def).ToList();
                CollectionAssert.AreEqual(new[] { MissionTier.Easy, MissionTier.Medium, MissionTier.Hard }, defs.Select(m => m.tier).ToArray());
                Assert.AreEqual(3, defs.Select(m => m.kind).Distinct().Count(), "three different kinds on day " + day);
            }
        }

        [Test]
        public void TheSameDayAlwaysDrawsTheSameSet()
        {
            var a = NewDay(3);
            var b = NewDay(3);
            CollectionAssert.AreEqual(a.missions.Select(m => m.id).ToArray(), b.missions.Select(m => m.id).ToArray());
        }

        [Test]
        public void NoMissionRepeatsFromTheDayBefore()
        {
            var d = NewDay(0);
            for (int day = 1; day < 60; day++)
            {
                var yesterday = d.missions.Select(m => m.id).ToList();
                Assert.IsTrue(DailyRules.StartDay(d, Day(day), Seed, Pool));
                foreach (var m in d.missions) CollectionAssert.DoesNotContain(yesterday, m.id, "day " + day);
            }
            Assert.AreEqual(60, d.daysWithMissions);
        }

        [Test]
        public void TheSameDayOrAnEarlierOneKeepsTheSet()
        {
            var d = NewDay(5);
            var ids = d.missions.Select(m => m.id).ToArray();
            d.missions[0].progress = 1;
            Assert.IsFalse(DailyRules.StartDay(d, Day(5), Seed, Pool), "same day");
            Assert.IsFalse(DailyRules.StartDay(d, Day(2), Seed, Pool), "clock moved back");
            CollectionAssert.AreEqual(ids, d.missions.Select(m => m.id).ToArray());
            Assert.AreEqual(1, d.missions[0].progress, "progress kept");
            Assert.AreEqual(Day(5), d.day);
        }

        [Test]
        public void ProgressCountsUpToTheTargetAndFinishesOnce()
        {
            var d = NewDay();
            var m = d.missions[2];
            var def = Def(m);
            var done = DailyRules.Count(d, def.kind, def.target - 1, Pool);
            Assert.IsFalse(done.Any(x => x.id == def.id));
            Assert.AreEqual(def.target - 1, m.progress);
            done = DailyRules.Count(d, def.kind, 50, Pool);
            Assert.IsTrue(done.Any(x => x.id == def.id), "finished now");
            Assert.AreEqual(def.target, m.progress, "capped at the target");
            done = DailyRules.Count(d, def.kind, 1, Pool);
            Assert.IsFalse(done.Any(x => x.id == def.id), "finishes only once");
        }

        [Test]
        public void OtherKindsDoNotCount()
        {
            var d = NewDay();
            var kinds = d.missions.Select(m => Def(m).kind).ToList();
            var other = ((MissionKind[])Enum.GetValues(typeof(MissionKind))).First(k => !kinds.Contains(k));
            DailyRules.Count(d, other, 100, Pool);
            Assert.IsTrue(d.missions.All(m => m.progress == 0));
        }

        [Test]
        public void AMissionIsPaidOnceAndOnlyWhenFinished()
        {
            var d = NewDay();
            Assert.IsFalse(DailyRules.Claim(d, 0, Pool, out _), "not finished");
            var def = Def(d.missions[0]);
            DailyRules.Count(d, def.kind, def.target, Pool);
            Assert.AreEqual(1, DailyRules.Claimable(d, Pool));
            Assert.IsTrue(DailyRules.Claim(d, 0, Pool, out var paid));
            Assert.AreEqual(def.id, paid.id);
            Assert.IsFalse(DailyRules.Claim(d, 0, Pool, out _), "paid already");
            Assert.AreEqual(0, DailyRules.Claimable(d, Pool));
            Assert.AreEqual(1, d.missionsClaimed);
            DailyRules.Count(d, def.kind, 5, Pool);
            Assert.AreEqual(def.target, d.missions[0].progress, "a paid mission stops counting");
            Assert.IsFalse(DailyRules.Claim(d, 7, Pool, out _), "no such mission");
        }

        [Test]
        public void TheBonusComesOnceAllThreeArePaid()
        {
            var d = NewDay();
            for (int i = 0; i < d.missions.Count; i++)
            {
                Assert.IsFalse(DailyRules.BonusReady(d));
                var def = Def(d.missions[i]);
                DailyRules.Count(d, def.kind, def.target, Pool);
                Assert.IsTrue(DailyRules.Claim(d, i, Pool, out _));
            }
            Assert.IsTrue(DailyRules.BonusReady(d));
            Assert.IsTrue(DailyRules.TakeBonus(d));
            Assert.IsFalse(DailyRules.TakeBonus(d), "once a day");
            Assert.IsTrue(DailyRules.StartDay(d, Day(1), Seed, Pool));
            Assert.IsFalse(d.bonusClaimed, "a new day, a new bonus");
        }

        [Test]
        public void TheChestOpensOnceADayAndNotAfterTheClockGoesBack()
        {
            var d = new DailyData();
            Assert.IsTrue(DailyRules.ChestReady(d, Day(0)));
            Assert.IsTrue(DailyRules.OpenChest(d, Day(0), Seed, Chest, out var r));
            Assert.That(r.coins, Is.InRange(40, 90));
            Assert.That(r.materials, Is.InRange(1, 2));
            Assert.AreEqual(2, r.gems);
            CollectionAssert.Contains(new[] { Currency.Wood, Currency.Iron, Currency.Leather }, r.material);
            Assert.IsFalse(DailyRules.OpenChest(d, Day(0), Seed, Chest, out _), "once a day");
            Assert.IsFalse(DailyRules.ChestReady(d, Day(-1)), "clock moved back");
            Assert.IsTrue(DailyRules.OpenChest(d, Day(1), Seed, Chest, out _), "the next day");
            Assert.AreEqual(2, d.chestsOpened);
        }

        [Test]
        public void AChestHoldsTheSameForTheSameDay()
        {
            var a = DailyRules.ChestContents(Day(4), Seed, Chest);
            var b = DailyRules.ChestContents(Day(4), Seed, Chest);
            Assert.AreEqual(a.coins, b.coins);
            Assert.AreEqual(a.material, b.material);
            Assert.AreEqual(a.materials, b.materials);
        }

        [Test]
        public void DailyStateSurvivesTheSaveFile()
        {
            var save = new SaveData();
            save.daily = NewDay(2);
            save.daily.missions[1].progress = 2;
            save.daily.chestDay = Day(2);
            var back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
            Assert.AreEqual(Day(2), back.daily.day);
            Assert.AreEqual(3, back.daily.missions.Count);
            Assert.AreEqual(2, back.daily.missions[1].progress);
            Assert.AreEqual(Day(2), back.daily.chestDay);
        }

        [Test]
        public void AnOldSaveWithoutDailyStateIsFilledIn()
        {
            var back = JsonUtility.FromJson<SaveData>("{\"version\":2,\"hunterXp\":300}");
            SaveMigrations.Migrate(back);
            Assert.IsNotNull(back.daily);
            Assert.IsNotNull(back.daily.missions);
            Assert.AreEqual(0, back.daily.day);
            Assert.IsTrue(DailyRules.ChestReady(back.daily, Day(0)));
        }
    }
}
