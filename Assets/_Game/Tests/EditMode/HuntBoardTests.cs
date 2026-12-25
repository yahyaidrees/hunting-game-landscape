using System.Collections.Generic;
using System.Linq;
using Game.Hunt;
using Game.UI.Farm;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The hunt board's map (Phase 2 plan, M3 and M4): no pin covers another or the farm's name, wherever today's
    /// prowler lies.</summary>
    public sealed class HuntBoardTests
    {
        static HuntCatalog Story => AssetDatabase.LoadAssetAtPath<HuntCatalog>("Assets/_Game/Data/Hunts/HuntCatalog_Story.asset");

        /// <summary>What stands on the map before the daily hunt's pin, as the board gathers it.</summary>
        static List<(Vector2 at, Vector2 gap)> Taken(HuntCatalog story)
        {
            var taken = story.story.Where(e => e.hunt).Select(e => (e.hunt.boardPin, HuntBoardPanel.PinGap)).ToList();
            taken.Add((HuntBoardPanel.RegionAt, HuntBoardPanel.PinGap));
            taken.Add((story.farmPin + HuntBoardPanel.FarmCentre, HuntBoardPanel.FarmGap));
            return taken;
        }

        [Test]
        public void TheStorysPinsLeaveTheFarmItsName()
        {
            var story = Story;
            foreach (var e in story.story.Where(e => e.hunt))
                Assert.Greater(HuntBoardPanel.Apart(e.hunt.boardPin, story.farmPin + HuntBoardPanel.FarmCentre, HuntBoardPanel.FarmGap), 0.98f, e.hunt.huntId + " covers the farm");
        }

        [Test]
        public void EveryDailyRouteHasAClearPlace()
        {
            var taken = Taken(Story);
            var routes = DailyHunt.Config.pens.SelectMany(p => p.routes).ToList();
            Assert.Greater(routes.Count, 3);
            foreach (var r in routes)
            {
                var at = HuntBoardPanel.FreePlace(r.boardPin, taken);
                foreach (var t in taken) Assert.GreaterOrEqual(HuntBoardPanel.Apart(at, t.at, t.gap), 1f, $"route to rest spot {r.spot}: pin at {at} is on what stands at {t.at}");
                var area = HuntBoardPanel.PinArea;
                Assert.IsTrue(at.x >= area.xMin - 0.001f && at.x <= area.xMax + 0.001f && at.y >= area.yMin - 0.001f && at.y <= area.yMax + 0.001f, $"{at} is over the map's edge");
            }
        }

        /// <summary>The meadow's builder makes the hunts and the farm's puts their pins on the map: with only the first
        /// done, every pin sits in the map's middle.</summary>
        [Test]
        public void EveryHuntHasItsPlaceOnTheMap()
        {
            var middle = new Vector2(0.5f, 0.5f);
            foreach (var e in Story.story.Where(e => e.hunt))
                Assert.AreNotEqual(middle, e.hunt.boardPin, e.hunt.huntId + " has no place yet: build the farm scene after the meadow");
            foreach (var r in DailyHunt.Config.pens.SelectMany(p => p.routes))
                Assert.AreNotEqual(middle, r.boardPin, $"the route to rest spot {r.spot} has no place yet: build the farm scene after the meadow");
        }

        [Test]
        public void APinMovesOnlyWhenItMust()
        {
            Vector2 gap = new Vector2(0.2f, 0.2f), at = new Vector2(0.31f, 0.47f);
            Assert.AreEqual(at, HuntBoardPanel.FreePlace(at, new List<(Vector2, Vector2)>()));
            Assert.AreEqual(at, HuntBoardPanel.FreePlace(at, new List<(Vector2, Vector2)> { (new Vector2(0.6f, 0.47f), gap) }));
            var beside = HuntBoardPanel.FreePlace(at, new List<(Vector2, Vector2)> { (new Vector2(0.35f, 0.47f), gap) });
            Assert.GreaterOrEqual(HuntBoardPanel.Apart(beside, new Vector2(0.35f, 0.47f), gap), 1f);
            Assert.Less((beside - at).magnitude, 0.2f, "to the side it was on, not across the map");
        }

        [Test]
        public void AFullMapGivesThePlaceWithTheMostRoom()
        {
            // one mark in the middle that wants all of the map: the corners are farthest from it
            var area = HuntBoardPanel.PinArea;
            var taken = new List<(Vector2, Vector2)> { (area.center, new Vector2(2f, 2f)) };
            var at = HuntBoardPanel.FreePlace(area.center + new Vector2(0f, -0.05f), taken);
            Assert.Greater(Mathf.Abs(at.x - area.center.x), area.width * 0.5f - 0.03f);
            Assert.Greater(Mathf.Abs(at.y - area.center.y), area.height * 0.5f - 0.03f);
        }

        /// <summary>The ranger's words on the first farm visit: the free upgrade, then the dog; each once.</summary>
        [Test]
        public void TheRangerSpeaksOfTheUpgradeAndThenOfTheDog()
        {
            FarmGuide.Words Next(bool open, bool said, bool earlier, bool tomorrow, bool dogSaid) => FarmGuide.Next(open, said, earlier, tomorrow, dogSaid);
            Assert.AreEqual(FarmGuide.Words.Upgrade, Next(true, false, false, true, false), "a new player");
            Assert.AreEqual(FarmGuide.Words.None, Next(true, true, false, true, false), "the arrow alone, until it is started");
            Assert.AreEqual(FarmGuide.Words.Dog, Next(false, true, false, true, false), "the upgrade is under way");
            Assert.AreEqual(FarmGuide.Words.None, Next(false, true, false, true, true), "all said");
            Assert.AreEqual(FarmGuide.Words.Dog, Next(true, true, true, true, false), "left alone on an earlier visit: the dog all the same");
            Assert.AreEqual(FarmGuide.Words.Dog, Next(false, false, false, true, false), "no free upgrade, or started before the ranger could speak");
            Assert.AreEqual(FarmGuide.Words.None, Next(false, false, false, false, false), "a farm from before: the dog is there, or due");
        }
    }
}
