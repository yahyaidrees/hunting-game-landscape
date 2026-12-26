using System.Collections.Generic;
using System.Linq;
using Game.Economy;
using Game.Farm;
using Game.Save;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>Hunter level and farm level (Phase 2 plan, M3): the level curve, hunt XP, farm XP from buildings, the save step.</summary>
    public sealed class ProgressionTests
    {
        readonly List<Object> made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in made) Object.DestroyImmediate(o);
            made.Clear();
        }

        [Test]
        public void LevelCurveGrowsByTheStep()
        {
            var c = new LevelCurve(150, 100);   // 150 to level 2, 250 more to 3, 350 more to 4
            Assert.AreEqual(1, c.Level(0));
            Assert.AreEqual(1, c.Level(149));
            Assert.AreEqual(2, c.Level(150));
            Assert.AreEqual(2, c.Level(399));
            Assert.AreEqual(3, c.Level(400));
            Assert.AreEqual(4, c.Level(750));
            Assert.AreEqual(400, c.Start(3));
            Assert.AreEqual(0.5f, c.Progress(275), 1e-4f);
            Assert.AreEqual(0f, c.Progress(400), 1e-4f);
        }

        [Test]
        public void LevelCurveIgnoresBadValues()
        {
            var c = new LevelCurve(0, -5);   // Remote Config typo: still a working curve, never a loop forever
            Assert.AreEqual(11, c.Level(10));
            Assert.AreEqual(1, c.Level(-50));
        }

        [Test]
        public void HuntXpPaysAWinAndItsStars()
        {
            var cfg = ScriptableObject.CreateInstance<ProgressionConfig>();
            made.Add(cfg);
            Assert.AreEqual(cfg.hunterXpWin, Progression.HuntXp(true, 0));
            Assert.AreEqual(cfg.hunterXpWin + 3 * cfg.hunterXpPerStar, Progression.HuntXp(true, 3));
            Assert.AreEqual(cfg.hunterXpWin + 3 * cfg.hunterXpPerStar, Progression.HuntXp(true, 7), "stars are capped at three");
            Assert.AreEqual(cfg.hunterXpEscape, Progression.HuntXp(false, 2), "an escape pays the small amount, stars or not");
        }

        [Test]
        public void FarmXpComesFromBuildingLevelsAndNewAnimals()
        {
            var pen = Def("goat_pen", BuildingKind.Livestock, 3, 4, 5);
            var fence = Def("fences", BuildingKind.Defence, 0, 0, 0);
            var catalog = ScriptableObject.CreateInstance<FarmCatalog>();
            made.Add(catalog);
            catalog.buildings = new List<BuildingDefinition> { pen, fence };
            var f = new FarmData();
            FarmRules.Setup(f, catalog, 1_800_000_000);
            Assert.AreEqual(0, FarmRules.FarmXp(f, catalog, 40, 10), "a new farm has no farm XP");

            f.Find("goat_pen").level = 3;   // levels 2 and 3: 80 + 120, and 2 animals more than the starting 3
            f.Find("fences").level = 2;     // 80
            Assert.AreEqual(80 + 120 + 20 + 80, FarmRules.FarmXp(f, catalog, 40, 10));

            f.Find("fences").level = 9;     // a level past the last one counts as the last
            Assert.AreEqual(80 + 120 + 20 + 80 + 120, FarmRules.FarmXp(f, catalog, 40, 10));
        }

        [Test]
        public void UnlocksAreFoundByTrackAndLevel()
        {
            var cfg = ScriptableObject.CreateInstance<ProgressionConfig>();
            made.Add(cfg);
            Assert.That(System.Array.Exists(cfg.unlocks, u => u.track == UnlockTrack.Farm && u.level == 3 && u.id == "region_r02"),
                        "Region 2 (the pine forest) opens at farm level 3 (plan section 6)");
            Assert.AreEqual(3, Progression.LevelFor("region_r02", out var track));
            Assert.AreEqual(UnlockTrack.Farm, track);
            Assert.AreEqual(0, Progression.LevelFor("no_such_item", out _));
            Assert.IsTrue(Progression.NextUnlock(UnlockTrack.Hunter, 1, out var next));
            Assert.AreEqual("scope_6x", next.id);
            Assert.IsEmpty(Progression.UnlocksBetween(UnlockTrack.Hunter, 1, 1));
        }

        /// <summary>What is planned but not in the game yet is not promised at a level-up (Gate C).</summary>
        [Test]
        public void WhatIsNotBuiltYetIsNotAnnounced()
        {
            var unlocks = new[]
            {
                new LevelUnlock { track = UnlockTrack.Hunter, level = 2, id = "planned", later = true },
                new LevelUnlock { track = UnlockTrack.Hunter, level = 4, id = "built" },
                new LevelUnlock { track = UnlockTrack.Farm, level = 3, id = "other_track" },
            };
            Assert.IsEmpty(Progression.UnlocksBetween(unlocks, UnlockTrack.Hunter, 1, 3));
            Assert.AreEqual("built", Progression.UnlocksBetween(unlocks, UnlockTrack.Hunter, 1, 4).Single().id);
            Assert.IsTrue(Progression.NextUnlock(unlocks, UnlockTrack.Hunter, 1, out var next));
            Assert.AreEqual("built", next.id);
            Assert.IsFalse(Progression.NextUnlock(unlocks, UnlockTrack.Hunter, 4, out _));

            // the settings the game ships with
            var shipped = Resources.Load<ProgressionConfig>(ProgressionConfig.ResourceName).unlocks;
            Assert.IsFalse(Progression.NextUnlock(shipped, UnlockTrack.Farm, 1, out _), "the pine forest is not built yet");
            CollectionAssert.AreEqual(new[] { "scope_6x", "weapon_oak_classic", "weapon_ammo_stock", "weapon_camo_silencer", "weapon_stag_hunter" },
                                      Progression.UnlocksBetween(shipped, UnlockTrack.Hunter, 1, 99).Select(u => u.id));
        }

        [Test]
        public void VersionOneSaveGetsHunterXpForItsWins()
        {
            var d = new SaveData { version = 1 };
            d.MarkHuntDone("R01_H01");
            d.MarkHuntDone("R01_H02");
            d.AddStars("R01_H01", 0b101);
            Assert.IsTrue(SaveMigrations.Migrate(d));
            Assert.AreEqual(SaveData.CurrentVersion, d.version);
            Assert.AreEqual(2 * 100 + 2 * 50, d.hunterXp);

            var fresh = new SaveData();   // a new save is already at the current version: nothing to seed
            Assert.IsFalse(SaveMigrations.Migrate(fresh));
            Assert.AreEqual(0, fresh.hunterXp);
        }

        BuildingDefinition Def(string id, BuildingKind kind, params int[] animals)
        {
            var d = ScriptableObject.CreateInstance<BuildingDefinition>();
            made.Add(d);
            d.id = id; d.kind = kind;
            d.levels = new BuildingLevel[animals.Length];
            for (int i = 0; i < animals.Length; i++) d.levels[i] = new BuildingLevel { animals = animals[i], incomePerHour = 10 };
            return d;
        }
    }
}
