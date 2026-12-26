using System.Collections.Generic;
using Game.Economy;
using Game.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>The workshop (Phase 2 plan, M4): built the day after the first farm visit, one timed craft at a
    /// time, collected by tap; stock tools used one at a time.</summary>
    public sealed class WorkshopTests
    {
        const long T0 = 1_800_000_000;
        const int Day0 = 20261216, Day1 = 20261217, Day2 = 20261218;

        static Recipe Find(string id)
        {
            foreach (var r in WorkshopConfig.Defaults()) if (r.id == id) return r;
            Assert.Fail("no recipe " + id);
            return default;
        }

        static WorkshopData BuiltOn(int buildDay)
        {
            var w = new WorkshopData();
            WorkshopRules.Begin(w, Day0);
            WorkshopRules.StartBuildIfDue(w, buildDay);
            return w;
        }

        [Test]
        public void ItIsBuiltTheDayAfterTheFirstVisitAndReadyTheNext()
        {
            var w = new WorkshopData();
            Assert.IsTrue(WorkshopRules.Begin(w, Day0));
            Assert.IsFalse(WorkshopRules.Begin(w, Day1), "the first visit is noted once");
            Assert.IsFalse(WorkshopRules.StartBuildIfDue(w, Day0), "not on the first day");
            Assert.IsFalse(WorkshopRules.Building(w, Day0));
            Assert.IsTrue(WorkshopRules.StartBuildIfDue(w, Day1));
            Assert.IsFalse(WorkshopRules.StartBuildIfDue(w, Day2), "started once");
            Assert.IsTrue(WorkshopRules.Building(w, Day1));
            Assert.IsFalse(WorkshopRules.Built(w, Day1));
            Assert.IsTrue(WorkshopRules.Built(w, Day2));
            Assert.IsFalse(WorkshopRules.Building(w, Day2));
        }

        [Test]
        public void TheFreeWindCheckersAreGivenOnceWhenItOpens()
        {
            var w = BuiltOn(Day1);
            Assert.IsFalse(WorkshopRules.GiveFree(w, Day1, 3), "not while building");
            Assert.IsTrue(WorkshopRules.GiveFree(w, Day2, 3));
            Assert.IsFalse(WorkshopRules.GiveFree(w, Day2 + 1, 3));
            Assert.AreEqual(3, WorkshopRules.Stock(w, WorkshopConfig.WindChecker));
        }

        [Test]
        public void ACraftWaitsForTheBenchTheLevelAndTheHunt()
        {
            var w = BuiltOn(Day1);
            var owned = new HashSet<string>();
            var won = new HashSet<string>();
            var scope = Find(WorkshopConfig.Scope6x);
            var call = Find(WorkshopConfig.PredatorCall);
            var trap = Find(WorkshopConfig.CageTrap);

            Assert.AreEqual(CraftBlock.NotBuilt, WorkshopRules.CanCraft(w, trap, Day1, owned.Contains, 5, won.Contains));
            Assert.AreEqual(CraftBlock.HunterLevel, WorkshopRules.CanCraft(w, scope, Day2, owned.Contains, 2, won.Contains));
            Assert.AreEqual(CraftBlock.None, WorkshopRules.CanCraft(w, scope, Day2, owned.Contains, 3, won.Contains));
            Assert.AreEqual(CraftBlock.Hunt, WorkshopRules.CanCraft(w, call, Day2, owned.Contains, 3, won.Contains));
            won.Add("R01_H02");
            Assert.AreEqual(CraftBlock.None, WorkshopRules.CanCraft(w, call, Day2, owned.Contains, 3, won.Contains));

            WorkshopRules.StartCraft(w, trap, T0);
            Assert.AreEqual(CraftBlock.Busy, WorkshopRules.CanCraft(w, call, Day2, owned.Contains, 3, won.Contains));
            owned.Add(trap.id);
            Assert.AreEqual(CraftBlock.Owned, WorkshopRules.CanCraft(w, trap, Day2, owned.Contains, 3, won.Contains),
                            "a thing kept for good is made once");
        }

        [Test]
        public void ACraftRunsOnItsTimerAndIsCollectedOnce()
        {
            var w = BuiltOn(Day1);
            var trap = Find(WorkshopConfig.CageTrap);
            var granted = new List<string>();
            WorkshopRules.StartCraft(w, trap, T0);
            Assert.IsTrue(WorkshopRules.Crafting(w));
            Assert.IsFalse(WorkshopRules.Ready(w, T0 + trap.seconds - 1));
            Assert.AreEqual(1, WorkshopRules.SecondsLeft(w, T0 + trap.seconds - 1));
            Assert.AreEqual(0.5f, WorkshopRules.Progress(w, T0 + trap.seconds / 2), 1e-4f);
            Assert.IsFalse(WorkshopRules.Collect(w, trap, T0 + 10, id => { granted.Add(id); return true; }), "not ready yet");
            Assert.IsTrue(WorkshopRules.Ready(w, T0 + trap.seconds));
            Assert.IsTrue(WorkshopRules.Collect(w, trap, T0 + trap.seconds, id => { granted.Add(id); return true; }));
            Assert.AreEqual(new[] { trap.id }, granted.ToArray());
            Assert.IsFalse(WorkshopRules.Crafting(w));
            Assert.IsFalse(WorkshopRules.Collect(w, trap, T0 + trap.seconds, id => { granted.Add(id); return true; }));
            Assert.AreEqual(1, w.crafted);
        }

        [Test]
        public void StockToolsAddUsesAndAreUsedUp()
        {
            var w = BuiltOn(Day1);
            var call = Find(WorkshopConfig.PredatorCall);
            WorkshopRules.StartCraft(w, call, T0);
            WorkshopRules.Collect(w, call, T0 + call.seconds, _ => true);
            Assert.AreEqual(3, WorkshopRules.Stock(w, call.id), "three uses a craft");
            Assert.IsTrue(WorkshopRules.Use(w, call.id));
            Assert.IsTrue(WorkshopRules.Use(w, call.id));
            Assert.IsTrue(WorkshopRules.Use(w, call.id));
            Assert.IsFalse(WorkshopRules.Use(w, call.id), "none left");
            Assert.IsFalse(WorkshopRules.Use(w, WorkshopConfig.WindChecker), "never had any");
        }

        [Test]
        public void FinishingEarlyCostsGemsByTheTimeLeft()
        {
            Assert.AreEqual(0, WorkshopRules.FinishNowGems(0, 10));
            Assert.AreEqual(1, WorkshopRules.FinishNowGems(30, 10));
            Assert.AreEqual(12, WorkshopRules.FinishNowGems(2 * 3600, 10), "two hours at 10 minutes a gem");
        }

        [Test]
        public void TheRecipesMatchTheOwnersChoices()
        {
            var scope = Find(WorkshopConfig.Scope6x);
            Assert.AreEqual(CraftKind.Owned, scope.kind);
            Assert.AreEqual(3, scope.hunterLevel, "opens at hunter level 3, as the level unlock says");
            Assert.AreEqual(CraftKind.Owned, Find(WorkshopConfig.CageTrap).kind);
            Assert.AreEqual(3, Find(WorkshopConfig.PredatorCall).gives);
            Assert.AreEqual(5, Find(WorkshopConfig.WindChecker).gives);
            Assert.AreEqual(0, Find(WorkshopConfig.WindChecker).wood + Find(WorkshopConfig.WindChecker).iron, "coins only");
        }
    }
}
