using System;
using System.IO;
using System.Linq;
using Game.Economy;
using Game.Hunt;
using Game.Save;
using Game.UI.Farm;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The first sign of Three-Toes (Phase 2 plan, Gate C, day 3): when it turns up, and its page in the journal.</summary>
    public sealed class LegendClueTests
    {
        static readonly DateTime First = new DateTime(2027, 1, 4, 18, 0, 0);
        string dir;

        static void Day(int n) => Daily.ClockOverride = () => First.AddDays(n);

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "fotj-legend-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveGame.UsePath(Path.Combine(dir, SaveGame.FileName));
            SaveGame.Replace(new SaveData());
            Day(0);
        }

        [TearDown]
        public void TearDown()
        {
            Daily.ClockOverride = null;
            SaveGame.UsePath(null);
            Directory.Delete(dir, true);
        }

        [Test]
        public void ItTurnsUpOnTheFourthDay()
        {
            var s = new StoryData();
            for (int day = 0; day < 3; day++) Assert.IsFalse(LegendClues.IsDue(s, day, 3, false), "day " + day);
            Assert.IsTrue(LegendClues.IsDue(s, 3, 3, false));
            Assert.IsTrue(LegendClues.IsDue(s, 40, 3, false), "however long the player was away");
            Assert.IsTrue(LegendClues.IsDue(s, 0, 3, true), "who has won all of the Meadow need not wait");
            s.legendClues.Add(LegendClues.ThreeToesTrack);
            Assert.IsFalse(LegendClues.IsDue(s, 9, 3, true), "found once");
        }

        [Test]
        public void DaysAreCountedFromTheFirstFarmVisit()
        {
            Assert.AreEqual(0, LegendClues.DayNumber(0, 20270104), "no farm visit yet");
            Assert.AreEqual(0, LegendClues.DayNumber(20270104, 20270104));
            Assert.AreEqual(3, LegendClues.DayNumber(20261230, 20270102), "over the new year");
            Assert.AreEqual(0, LegendClues.DayNumber(20270104, 20270101), "a clock moved back");
        }

        [Test]
        public void TheHuntWonOnThatDayFindsItOnce()
        {
            Login.Begin();
            Day(2);
            Assert.IsFalse(LegendClues.AfterWin("R01_H04"));
            Assert.IsFalse(LegendClues.Unread);
            Day(3);
            Assert.IsTrue(LegendClues.AfterWin("R01_H05"));
            Assert.IsTrue(LegendClues.Found(LegendClues.ThreeToesTrack));
            Assert.AreEqual(1, LegendClues.ThreeToesFound);
            Assert.IsFalse(LegendClues.AfterWin("R01_H06"), "one sign, not one a hunt");
            Assert.AreEqual(1, LegendClues.ThreeToesFound);
        }

        [Test]
        public void ItsPageOpensByItselfOnce()
        {
            Assert.IsFalse(LegendClues.Read(LegendClues.ThreeToesTrack, "farm"), "nothing was found");
            Login.Begin();
            Day(5);
            LegendClues.AfterWin("R01_H05");
            Assert.IsTrue(LegendClues.Unread);
            Assert.IsTrue(LegendClues.Read(LegendClues.ThreeToesTrack, "farm"));
            Assert.IsFalse(LegendClues.Unread);
            Assert.IsFalse(LegendClues.Read(LegendClues.ThreeToesTrack, "board"), "read again from the hunt board");
            Assert.AreEqual(1, SaveGame.Data.story.legendRead.Count);
        }

        /// <summary>The Meadow's last hunt as the catalog has it, and the board's mark of the next region free of pins.</summary>
        [Test]
        public void TheStoryAndTheBoardFitTheSign()
        {
            var story = AssetDatabase.LoadAssetAtPath<HuntCatalog>("Assets/_Game/Data/Hunts/HuntCatalog_Story.asset").story;
            Assert.AreEqual(LegendClues.LastMeadowHunt, story.Last(e => e.hunt).hunt.huntId);

            float Apart(Vector2 a, Vector2 b) => HuntBoardPanel.Apart(a, b, HuntBoardPanel.PinGap);
            var hunts = story.Where(e => e.hunt).Select(e => e.hunt).ToList();
            for (int i = 0; i < hunts.Count; i++)
            {
                Assert.Greater(Apart(hunts[i].boardPin, HuntBoardPanel.RegionAt), 0.98f, hunts[i].huntId + " lies on the pine forest's mark");
                for (int j = 0; j < i; j++) Assert.Greater(Apart(hunts[i].boardPin, hunts[j].boardPin), 0.98f, $"{hunts[i].huntId} lies on {hunts[j].huntId}");
            }
        }
    }
}
