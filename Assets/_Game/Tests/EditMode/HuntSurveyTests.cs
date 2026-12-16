using Game.Hunt;
using Game.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Trap and survey hunts (M4, hunt 6 "The vixen"): the wait after setting the trap and the camera.</summary>
    public sealed class HuntSurveyTests
    {
        const string Id = "R01_H06";
        const double Wait = 3.0;   // hours
        const long T0 = 1_800_000_000L;

        [Test]
        public void NothingSetMeansNoWait()
        {
            var save = new SaveData();
            Assert.IsFalse(HuntSurveyRules.IsSet(save, Id));
            Assert.AreEqual(0, HuntSurveyRules.SecondsLeft(save, Id, Wait, T0));
            Assert.IsFalse(HuntSurveyRules.Ready(save, Id, Wait, T0));
            Assert.IsFalse(HuntSurveyRules.Rush(save, Id, Wait, T0));
        }

        [Test]
        public void SetStartsTheWaitAndKeepsThePhoto()
        {
            var save = new SaveData();
            HuntSurveyRules.Set(save, Id, T0, "survey.jpg");
            Assert.IsTrue(HuntSurveyRules.IsSet(save, Id));
            Assert.AreEqual("survey.jpg", HuntSurveyRules.Find(save, Id).photo);
            Assert.AreEqual(3 * 3600, HuntSurveyRules.SecondsLeft(save, Id, Wait, T0));
            Assert.AreEqual(3600, HuntSurveyRules.SecondsLeft(save, Id, Wait, T0 + 2 * 3600));
            Assert.IsFalse(HuntSurveyRules.Ready(save, Id, Wait, T0 + 2 * 3600));
            Assert.IsTrue(HuntSurveyRules.Ready(save, Id, Wait, T0 + 3 * 3600));

            // setting again (a second first part) replaces, never adds
            HuntSurveyRules.Set(save, Id, T0 + 10, null);
            Assert.AreEqual(1, save.surveys.Count);
            Assert.AreEqual("", HuntSurveyRules.Find(save, Id).photo);
        }

        [Test]
        public void ClockMovedBackCountsAsTheFullWait()
        {
            var save = new SaveData();
            HuntSurveyRules.Set(save, Id, T0, "");
            Assert.AreEqual(3 * 3600, HuntSurveyRules.SecondsLeft(save, Id, Wait, T0 - 86400));
        }

        [Test]
        public void RushOpensItNowOnlyWhileWaiting()
        {
            var save = new SaveData();
            HuntSurveyRules.Set(save, Id, T0, "");
            Assert.IsTrue(HuntSurveyRules.Rush(save, Id, Wait, T0 + 600));
            Assert.IsTrue(HuntSurveyRules.Ready(save, Id, Wait, T0 + 600));
            Assert.IsFalse(HuntSurveyRules.Rush(save, Id, Wait, T0 + 600));   // nothing left to pay for
        }

        [Test]
        public void RushPriceFollowsTheWorkshopRate()
        {
            // 2 h 50 min left at 10 minutes a gem: 17 gems (the board showed this in the play test)
            Assert.AreEqual(17, Game.Economy.WorkshopRules.FinishNowGems(2 * 3600 + 50 * 60, 10.0));
        }

        [Test]
        public void FreshTrailStarIsLostOnTheOldTrail()
        {
            var f = new HuntFacts { killed = true, cleanKill = true, shots = 1, hits = 1 };
            Assert.IsTrue(HuntGoals.Met(new HuntGoal(GoalKind.FreshTrail), f));
            f.wrongTrail = true;
            Assert.IsFalse(HuntGoals.Met(new HuntGoal(GoalKind.FreshTrail), f));
            f.killed = false; f.wrongTrail = false;
            Assert.AreEqual(0, HuntGoals.Evaluate(new[] { new HuntGoal(GoalKind.FreshTrail) }, f));
        }

        [Test]
        public void OldSavesGainAnEmptySurveyList()
        {
            var save = new SaveData { version = SaveData.CurrentVersion, surveys = null };
            SaveMigrations.Migrate(save);   // fills what an older save lacks
            Assert.IsNotNull(save.surveys);
            save.surveys.Add(null);
            save.surveys.Add(new HuntSurveyData { huntId = "" });
            save.surveys.Add(new HuntSurveyData { huntId = Id, photo = null });
            SaveMigrations.Migrate(save);
            Assert.AreEqual(1, save.surveys.Count);
            Assert.AreEqual("", save.surveys[0].photo);
        }
    }
}
