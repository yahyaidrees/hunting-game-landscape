using Game.Hunt;
using Game.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Optional goals and stars (Phase 2 plan, M3).</summary>
    public sealed class HuntGoalsTests
    {
        static HuntFacts Kill(bool clean = true) => new HuntFacts
        {
            killed = true, cleanKill = clean, shots = 1, hits = 1, senseUses = 0, signsRead = 5, signsTotal = 5,
            seconds = 300f, shotDistance = 40f,
        };

        [Test]
        public void NoStarsWithoutAKill()
        {
            var f = Kill();
            f.killed = false;
            var goals = new[] { new HuntGoal(GoalKind.OneShot), new HuntGoal(GoalKind.NoSense), new HuntGoal(GoalKind.AllSigns) };
            Assert.AreEqual(0, HuntGoals.Evaluate(goals, f));
        }

        [Test]
        public void EachGoalReadsItsFact()
        {
            var f = Kill(clean: false);
            f.shots = 2; f.hits = 1; f.senseUses = 1; f.signsRead = 4; f.fled = true; f.seconds = 500f; f.shotDistance = 30f;
            Assert.IsFalse(HuntGoals.Met(new HuntGoal(GoalKind.CleanKill), f));
            Assert.IsFalse(HuntGoals.Met(new HuntGoal(GoalKind.OneShot), f));
            Assert.IsFalse(HuntGoals.Met(new HuntGoal(GoalKind.NoMiss), f));
            Assert.IsFalse(HuntGoals.Met(new HuntGoal(GoalKind.NoSense), f));
            Assert.IsFalse(HuntGoals.Met(new HuntGoal(GoalKind.AllSigns), f));
            Assert.IsFalse(HuntGoals.Met(new HuntGoal(GoalKind.Unseen), f));
            Assert.IsFalse(HuntGoals.Met(new HuntGoal(GoalKind.UnderTime, 480f), f));
            Assert.IsFalse(HuntGoals.Met(new HuntGoal(GoalKind.LongShot, 50f), f));

            var g = Kill();
            Assert.IsTrue(HuntGoals.Met(new HuntGoal(GoalKind.CleanKill), g));
            Assert.IsTrue(HuntGoals.Met(new HuntGoal(GoalKind.OneShot), g));
            Assert.IsTrue(HuntGoals.Met(new HuntGoal(GoalKind.NoMiss), g));
            Assert.IsTrue(HuntGoals.Met(new HuntGoal(GoalKind.NoSense), g));
            Assert.IsTrue(HuntGoals.Met(new HuntGoal(GoalKind.AllSigns), g));
            Assert.IsTrue(HuntGoals.Met(new HuntGoal(GoalKind.Unseen), g));
            Assert.IsTrue(HuntGoals.Met(new HuntGoal(GoalKind.UnderTime, 480f), g));
            Assert.IsTrue(HuntGoals.Met(new HuntGoal(GoalKind.LongShot, 40f), g));
        }

        [Test]
        public void MaskHasABitPerGoalMet()
        {
            var f = Kill(clean: false);
            var goals = new[] { new HuntGoal(GoalKind.CleanKill), new HuntGoal(GoalKind.OneShot), new HuntGoal(GoalKind.NoSense) };
            int mask = HuntGoals.Evaluate(goals, f);
            Assert.AreEqual(0b110, mask);
            Assert.AreEqual(2, HuntGoals.Count(mask));
            Assert.IsFalse(HuntGoals.Has(mask, 0));
            Assert.IsTrue(HuntGoals.Has(mask, 2));
        }

        [Test]
        public void OnlyThreeGoalsCount()
        {
            var goals = new[] { new HuntGoal(GoalKind.OneShot), new HuntGoal(GoalKind.NoSense), new HuntGoal(GoalKind.AllSigns), new HuntGoal(GoalKind.NoMiss) };
            Assert.AreEqual(0b111, HuntGoals.Evaluate(goals, Kill()));
        }

        [Test]
        public void StarsAddUpAcrossPlaysAndStay()
        {
            var save = new SaveData();
            Assert.AreEqual(0b001, save.AddStars("R01_H01", 0b001));
            Assert.AreEqual(0b100, save.AddStars("R01_H01", 0b101), "only the new goal is new");
            Assert.AreEqual(0, save.AddStars("R01_H01", 0b000), "a worse play takes nothing away");
            Assert.AreEqual(0b101, save.StarsMask("R01_H01"));
            save.AddStars("R01_H02", 0b111);
            Assert.AreEqual(5, save.TotalStars);
            Assert.AreEqual(0, save.StarsMask("R01_H03"));
        }
    }
}
