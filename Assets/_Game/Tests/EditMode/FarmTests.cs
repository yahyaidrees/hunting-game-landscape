using System.Collections.Generic;
using Game.Farm;
using Game.Save;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The farm's rules (Phase 2 plan, M2): income over time away, the storage, raids, upgrades on timers.</summary>
    public sealed class FarmTests
    {
        const long T0 = 1_800_000_000;   // some moment (Unix seconds)
        const long Hour = 3600;

        FarmCatalog catalog;
        BuildingDefinition pen, paddock, fence;
        FarmTuning tuning;
        readonly List<Object> made = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            pen = Def("goat_pen", BuildingKind.Livestock, new[] { (10, 0), (20, 0), (30, 0) });
            paddock = Def("paddock", BuildingKind.Livestock, new[] { (5, 0), (8, 0), (12, 0) });
            fence = Def("fences", BuildingKind.Defence, new[] { (0, 50), (0, 40), (0, 30) });
            catalog = ScriptableObject.CreateInstance<FarmCatalog>();
            made.Add(catalog);
            catalog.buildings = new List<BuildingDefinition> { pen, paddock, fence };
            catalog.raidLossWithoutDefence = 60;
            tuning = new FarmTuning
            {
                storageHours = 8, raidAfterHours = 24, finishMinutesPerGem = 10, freeUpgrades = 1, builders = 1,
                upgradeSeconds = level => new[] { 60, 300, 1800, 7200, 28800 }[Mathf.Clamp(level, 0, 4)],
            };
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in made) Object.DestroyImmediate(o);
            made.Clear();
        }

        BuildingDefinition Def(string id, BuildingKind kind, (int income, int loss)[] levels)
        {
            var d = ScriptableObject.CreateInstance<BuildingDefinition>();
            made.Add(d);
            d.id = id; d.kind = kind;
            d.levels = new BuildingLevel[levels.Length];
            for (int i = 0; i < levels.Length; i++)
                d.levels[i] = new BuildingLevel { incomePerHour = levels[i].income, raidLossPercent = levels[i].loss, coins = 100 * i, wood = i };
            return d;
        }

        FarmData NewFarm()
        {
            var f = new FarmData();
            FarmRules.Setup(f, catalog, T0);
            f.lastHuntWonUtc = T0;
            return f;
        }

        [Test]
        public void SetupAddsEveryBuildingAtLevelOne()
        {
            var f = NewFarm();
            Assert.AreEqual(3, f.buildings.Count);
            Assert.That(f.buildings.TrueForAll(b => b.level == 1 && !b.Upgrading));
            Assert.AreEqual(T0, f.countedToUtc);
            FarmRules.Setup(f, catalog, T0 + Hour);   // a second visit changes nothing
            Assert.AreEqual(3, f.buildings.Count);
            Assert.AreEqual(T0, f.startedUtc);
        }

        [Test]
        public void IncomeAddsUpAndStopsWhenTheStorageIsFull()
        {
            var f = NewFarm();
            FarmRules.Advance(f, catalog, tuning, T0 + 2 * Hour);
            Assert.AreEqual(30, FarmRules.Waiting(f));                  // 15 an hour for 2 hours
            FarmRules.Advance(f, catalog, tuning, T0 + 20 * Hour);
            Assert.AreEqual(120, FarmRules.Waiting(f));                 // full at 8 hours: 15 x 8
            Assert.AreEqual(120, FarmRules.TakeStored(f));
            Assert.AreEqual(0, FarmRules.Waiting(f));
        }

        [Test]
        public void CollectingKeepsTheFractions()
        {
            var f = NewFarm();
            FarmRules.Advance(f, catalog, tuning, T0 + 600);           // 10 minutes: 2.5 coins
            Assert.AreEqual(2, FarmRules.TakeStored(f));
            Assert.AreEqual(0.5, f.stored, 1e-6);
        }

        [Test]
        public void ARaidStartsADayAfterTheLastWonHuntAndFencesLowerIt()
        {
            var f = NewFarm();
            Assert.IsFalse(FarmRules.RaidActive(f, tuning, T0 + 23 * Hour));
            Assert.IsTrue(FarmRules.RaidActive(f, tuning, T0 + 24 * Hour));
            Assert.AreEqual(0.5, FarmRules.RaidLoss(f, catalog), 1e-9);   // fences level 1
            f.Find("fences").level = 3;
            Assert.AreEqual(0.3, FarmRules.RaidLoss(f, catalog), 1e-9);

            f.Find("fences").level = 1;
            f.countedToUtc = T0 + 24 * Hour;                              // counted up to the raid
            FarmRules.Advance(f, catalog, tuning, T0 + 26 * Hour);
            Assert.AreEqual(15, FarmRules.Waiting(f));                    // 2 hours at half of 15 an hour

            f.lastHuntWonUtc = T0 + 26 * Hour;                            // a won hunt ends the raid
            Assert.IsFalse(FarmRules.RaidActive(f, tuning, T0 + 27 * Hour));
        }

        [Test]
        public void TheWoodpileStartsWithOneAndFillsToItsCap()
        {
            tuning.woodpileHours = 8; tuning.woodpileCap = 3;
            var f = new FarmData();
            const long T0 = 1_000_000;
            Assert.AreEqual(0, FarmRules.WoodReady(f, tuning, T0), "not started");
            Assert.IsTrue(FarmRules.BeginWoodpile(f, tuning, T0));
            Assert.IsFalse(FarmRules.BeginWoodpile(f, tuning, T0 + 10), "starts once");
            Assert.AreEqual(1, FarmRules.WoodReady(f, tuning, T0), "one ready on the first visit");
            Assert.AreEqual(2, FarmRules.WoodReady(f, tuning, T0 + 8 * 3600));
            Assert.AreEqual(3, FarmRules.WoodReady(f, tuning, T0 + 30 * 3600), "capped");
            Assert.AreEqual(0, FarmRules.WoodNextSeconds(f, tuning, T0 + 30 * 3600), "full: nothing to wait for");
        }

        [Test]
        public void CollectingWoodKeepsTheTimeTowardTheNextUnlessFull()
        {
            tuning.woodpileHours = 8; tuning.woodpileCap = 3;
            var f = new FarmData();
            const long T0 = 1_000_000;
            FarmRules.BeginWoodpile(f, tuning, T0);
            // 1 ready at T0, a second at T0+8h; collected at T0+10h: 2 taken, 2 h toward the next kept
            Assert.AreEqual(2, FarmRules.CollectWood(f, tuning, T0 + 10 * 3600));
            Assert.AreEqual(0, FarmRules.WoodReady(f, tuning, T0 + 10 * 3600));
            Assert.AreEqual(6 * 3600, FarmRules.WoodNextSeconds(f, tuning, T0 + 10 * 3600));
            Assert.AreEqual(0, FarmRules.CollectWood(f, tuning, T0 + 11 * 3600), "nothing ready");
            // left full for days: 3 taken, and the count starts again from then
            long late = T0 + 100 * 3600;
            Assert.AreEqual(3, FarmRules.CollectWood(f, tuning, late));
            Assert.AreEqual(8 * 3600, FarmRules.WoodNextSeconds(f, tuning, late));
            // the clock moved back: nothing, and it restarts from the earlier time
            Assert.AreEqual(0, FarmRules.CollectWood(f, tuning, late - 50 * 3600));
            Assert.AreEqual(late - 50 * 3600, f.woodFromUtc);
        }

        [Test]
        public void TheCageTrapHalvesTheRaidUntilItSprings()
        {
            var f = NewFarm();
            tuning.trapRaidLossScale = 0.5;
            f.countedToUtc = T0 + 24 * Hour;                              // the raid has started
            f.trapUntilUtc = T0 + 26 * Hour;
            Assert.IsTrue(FarmRules.TrapActive(f, T0 + 25 * Hour));
            Assert.AreEqual(0.25, FarmRules.RaidLossAt(f, catalog, tuning, T0 + 25 * Hour), 1e-9);
            Assert.AreEqual(0.5, FarmRules.RaidLossAt(f, catalog, tuning, T0 + 26 * Hour), 1e-9, "sprung: the fences' share again");
            FarmRules.Advance(f, catalog, tuning, T0 + 28 * Hour);
            Assert.AreEqual(37, FarmRules.Waiting(f), "2 hours at 15 less a quarter, then 2 hours at half");
        }

        [Test]
        public void TheRaidSplitsTheTimeAway()
        {
            var f = NewFarm();
            f.countedToUtc = T0 + 22 * Hour;
            FarmRules.Advance(f, catalog, tuning, T0 + 26 * Hour);        // 2 hours healthy, 2 hours raided
            Assert.AreEqual(30 + 15, FarmRules.Waiting(f));
        }

        [Test]
        public void TheFirstUpgradeIsFreeAndTheNextCosts()
        {
            var f = NewFarm();
            var b = f.Find("goat_pen");
            Assert.IsTrue(FarmRules.NextIsFree(f, tuning));
            Assert.AreEqual(0, FarmRules.UpgradeCost(f, pen, b, tuning).coins);
            Assert.AreEqual(UpgradeBlock.None, FarmRules.CanStart(f, pen, b, tuning));
            FarmRules.StartUpgrade(f, b, tuning, T0);
            Assert.IsFalse(FarmRules.NextIsFree(f, tuning));
            Assert.AreEqual(100, FarmRules.UpgradeCost(f, paddock, f.Find("paddock"), tuning).coins);
        }

        [Test]
        public void OneBuilderAtATime()
        {
            var f = NewFarm();
            FarmRules.StartUpgrade(f, f.Find("goat_pen"), tuning, T0);
            Assert.AreEqual(UpgradeBlock.Upgrading, FarmRules.CanStart(f, pen, f.Find("goat_pen"), tuning));
            Assert.AreEqual(UpgradeBlock.BuildersBusy, FarmRules.CanStart(f, paddock, f.Find("paddock"), tuning));
        }

        [Test]
        public void AnUpgradeFinishesWhileAwayAndRaisesTheIncomeFromThatMoment()
        {
            var f = NewFarm();
            var b = f.Find("goat_pen");
            FarmRules.StartUpgrade(f, b, tuning, T0);                     // level 1 to 2: 60 seconds
            Assert.AreEqual(T0 + 60, b.upgradeEndsUtc);
            var done = FarmRules.Advance(f, catalog, tuning, T0 + Hour + 60);
            Assert.AreEqual(1, done.Count);
            Assert.AreEqual(2, b.level);
            Assert.IsFalse(b.Upgrading);
            Assert.AreEqual(1, f.upgradesDone);
            // 60 s at 15 an hour, then an hour at 25 an hour
            Assert.AreEqual(15.0 / 60 + 25, f.stored, 1e-6);
            // the next timer is the second one (5 minutes)
            Assert.AreEqual(300, FarmRules.UpgradeSeconds(b, tuning));
        }

        [Test]
        public void TheTopLevelCannotBeUpgraded()
        {
            var f = NewFarm();
            var b = f.Find("goat_pen");
            b.level = 3;
            Assert.AreEqual(UpgradeBlock.MaxLevel, FarmRules.CanStart(f, pen, b, tuning));
            Assert.AreEqual(0, FarmRules.UpgradeCost(f, pen, b, tuning).coins);
        }

        [Test]
        public void AClockSetBackGivesNothingTwice()
        {
            var f = NewFarm();
            FarmRules.Advance(f, catalog, tuning, T0 + 4 * Hour);
            Assert.AreEqual(60, FarmRules.TakeStored(f));
            FarmRules.Advance(f, catalog, tuning, T0 + 1 * Hour);         // the phone's clock goes back
            Assert.AreEqual(0, FarmRules.Waiting(f));
            FarmRules.Advance(f, catalog, tuning, T0 + 4 * Hour);         // and forward again
            Assert.AreEqual(0, FarmRules.Waiting(f));
            Assert.AreEqual(T0 + 4 * Hour, f.countedToUtc);
        }

        [Test]
        public void FinishingNowCostsAGemPerTenMinutesLeft()
        {
            Assert.AreEqual(0, FarmRules.FinishNowGems(0, tuning));
            Assert.AreEqual(1, FarmRules.FinishNowGems(30, tuning));
            Assert.AreEqual(1, FarmRules.FinishNowGems(600, tuning));
            Assert.AreEqual(2, FarmRules.FinishNowGems(601, tuning));
            Assert.AreEqual(48, FarmRules.FinishNowGems(8 * Hour, tuning));
        }

        [Test]
        public void TheFarmSurvivesTheSaveFile()
        {
            var d = new SaveData();
            FarmRules.Setup(d.farm, catalog, T0);
            FarmRules.StartUpgrade(d.farm, d.farm.Find("paddock"), tuning, T0);
            d.farm.stored = 12.75;
            var back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(d));
            Assert.AreEqual(3, back.farm.buildings.Count);
            Assert.IsTrue(back.farm.Find("paddock").Upgrading);
            Assert.AreEqual(12.75, back.farm.stored, 1e-9);
        }
    }
}
