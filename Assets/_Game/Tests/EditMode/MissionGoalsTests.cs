using Game.Hunt;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>The mission goals of hunts 7 to 10 (M4): the watch post's, the call's and the escort's.</summary>
    public sealed class MissionGoalsTests
    {
        static HuntFacts Won() => new HuntFacts { killed = true, cleanKill = true, shots = 1, hits = 1, seconds = 300f, shotDistance = 40f };

        [Test]
        public void WatchPostGoals()
        {
            var f = Won();
            f.shots = 6; f.hits = 3;
            Assert.IsTrue(HuntGoals.Met(new HuntGoal(GoalKind.NoBreach), f));
            Assert.IsTrue(HuntGoals.Met(new HuntGoal(GoalKind.FewMisses, 3f), f), "three misses are allowed");
            Assert.IsFalse(HuntGoals.Met(new HuntGoal(GoalKind.LeaderHit), f));
            f.breaches = 1; f.hits = 2; f.leaderHit = true;
            Assert.IsFalse(HuntGoals.Met(new HuntGoal(GoalKind.NoBreach), f));
            Assert.IsFalse(HuntGoals.Met(new HuntGoal(GoalKind.FewMisses, 3f), f), "four misses are one too many");
            Assert.IsTrue(HuntGoals.Met(new HuntGoal(GoalKind.LeaderHit), f));
        }

        [Test]
        public void CallGoalCountsEveryCall()
        {
            var f = Won();
            f.calls = 2;
            Assert.IsTrue(HuntGoals.Met(new HuntGoal(GoalKind.FewCalls, 2f), f));
            f.calls = 3;
            Assert.IsFalse(HuntGoals.Met(new HuntGoal(GoalKind.FewCalls, 2f), f));
        }

        [Test]
        public void EscortGoalFailsOnOneBite()
        {
            var f = Won();
            Assert.IsTrue(HuntGoals.Met(new HuntGoal(GoalKind.GoatsSafe), f));
            f.goatsHurt = 1;
            Assert.IsFalse(HuntGoals.Met(new HuntGoal(GoalKind.GoatsSafe), f));
        }

        [Test]
        public void HuntTenScoresItsThreeGoals()
        {
            var goals = new[] { new HuntGoal(GoalKind.CleanKill), new HuntGoal(GoalKind.GoatsSafe), new HuntGoal(GoalKind.UnderTime, 900f) };
            var f = Won();
            f.goatsHurt = 2; f.seconds = 242f;
            Assert.AreEqual(0b101, HuntGoals.Evaluate(goals, f), "the play test: clean, two bites, four minutes");
            f.killed = false;
            Assert.AreEqual(0, HuntGoals.Evaluate(goals, f), "no stars when the leader gets away");
        }

        [Test]
        public void HeldPostWinsWithoutAKillOfItsOwn()
        {
            // the watch post's result counts as won (Held): its goals are scored with killed set
            var f = new HuntFacts { killed = true, shots = 5, hits = 4, breaches = 0, leaderHit = true };
            var goals = new[] { new HuntGoal(GoalKind.NoBreach), new HuntGoal(GoalKind.LeaderHit), new HuntGoal(GoalKind.FewMisses, 3f) };
            Assert.AreEqual(0b111, HuntGoals.Evaluate(goals, f));
        }
    }
}
