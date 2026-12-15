using System;
using System.Collections.Generic;
using Game.Economy;
using Game.Save;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The login ladder (Phase 2 plan, M4): a day after the start, once a day, a missed day pauses it, day 7's rifle, later weeks.</summary>
    public sealed class LoginTests
    {
        static int Day(int offset) => DailyRules.DayKey(new DateTime(2026, 12, 15).AddDays(offset));

        static LoginConfig Config() => ScriptableObject.CreateInstance<LoginConfig>();

        static LoginData Started(int offset = 0)
        {
            var d = new LoginData();
            Assert.IsTrue(LoginRules.Begin(d, Day(offset)));
            return d;
        }

        static LoginReward Take(LoginData d, int dayOffset, LoginConfig c, HashSet<string> owned = null)
        {
            Assert.IsTrue(LoginRules.Claim(d, Day(dayOffset), c, id => owned != null && owned.Contains(id), out var r, out _), "claim on day " + dayOffset);
            if (r.HasItem) owned?.Add(r.itemId);
            return r;
        }

        [Test]
        public void TheLaddersHaveSevenDaysAndTheFirstEndsInTheRifle()
        {
            var c = Config();
            Assert.AreEqual(LoginConfig.Days, c.firstWeek.Length);
            Assert.AreEqual(LoginConfig.Days, c.repeatWeek.Length);
            Assert.AreEqual(LoginRules.RifleId, c.firstWeek[6].itemId);
            for (int i = 0; i < 7; i++)
            {
                var r = c.repeatWeek[i];
                Assert.IsFalse(r.HasItem, "later weeks give no item");
                Assert.Greater(r.coins + r.gems + r.materials, 0, "repeat day " + (i + 1) + " pays something");
                if (i < 6) Assert.Greater(c.firstWeek[i].coins + c.firstWeek[i].gems + c.firstWeek[i].materials, 0, "first week day " + (i + 1));
            }
        }

        [Test]
        public void NothingBeforeTheStartNorOnTheFirstDay()
        {
            var d = new LoginData();
            Assert.IsFalse(LoginRules.Ready(d, Day(5)), "not begun");
            d = Started();
            Assert.IsFalse(LoginRules.Begin(d, Day(1)), "begins once");
            Assert.AreEqual(Day(0), d.startDay);
            Assert.IsFalse(LoginRules.Ready(d, Day(0)), "the first visit's day is the farm's");
            Assert.IsTrue(LoginRules.Ready(d, Day(1)));
        }

        [Test]
        public void OneRewardADay()
        {
            var c = Config();
            var d = Started();
            Take(d, 1, c);
            Assert.IsFalse(LoginRules.Ready(d, Day(1)));
            Assert.IsFalse(LoginRules.Claim(d, Day(1), c, null, out _, out _));
            Assert.AreEqual(1, d.claimed);
            Assert.IsTrue(LoginRules.Ready(d, Day(2)));
        }

        [Test]
        public void AMissedDayPausesTheLadderAndNeverResetsIt()
        {
            var c = Config();
            var d = Started();
            Take(d, 1, c);
            Take(d, 2, c);
            // three days away
            var r = Take(d, 6, c);
            Assert.AreEqual(c.firstWeek[2].gems, r.gems, "day 3's reward after the gap");
            Assert.AreEqual(3, d.claimed);
        }

        [Test]
        public void AClockMovedBackGivesNothing()
        {
            var c = Config();
            var d = Started();
            Take(d, 3, c);
            Assert.IsFalse(LoginRules.Ready(d, Day(2)));
            Assert.IsFalse(LoginRules.Ready(d, Day(3)));
            Assert.IsTrue(LoginRules.Ready(d, Day(4)));
        }

        [Test]
        public void DaySevenGivesTheRifleThenTheRepeatWeekFollows()
        {
            var c = Config();
            var d = Started();
            var owned = new HashSet<string>();
            LoginReward last = default;
            for (int i = 1; i <= 7; i++) last = Take(d, i, c, owned);
            Assert.AreEqual(LoginRules.RifleId, last.itemId);
            Assert.IsTrue(owned.Contains(LoginRules.RifleId));

            // the finished week stays on show that day, all ticked
            LoginRules.View(d, Day(7), out int week, out int taken);
            Assert.AreEqual(0, week); Assert.AreEqual(7, taken);
            // the next day: the repeat week
            LoginRules.View(d, Day(8), out week, out taken);
            Assert.AreEqual(1, week); Assert.AreEqual(0, taken);
            var r = Take(d, 8, c, owned);
            Assert.AreEqual(c.repeatWeek[0].coins, r.coins);
            for (int i = 9; i <= 14; i++) r = Take(d, i, c, owned);
            Assert.AreEqual(c.repeatWeek[6].gems, r.gems);
            Assert.IsFalse(r.HasItem);
            LoginRules.View(d, Day(15), out week, out taken);
            Assert.AreEqual(2, week, "weeks go on");
        }

        [Test]
        public void ARifleAlreadyOwnedTurnsIntoGems()
        {
            var c = Config();
            var d = Started();
            var owned = new HashSet<string> { LoginRules.RifleId };
            LoginReward last = default;
            for (int i = 1; i <= 7; i++) last = Take(d, i, c, owned);
            Assert.IsFalse(last.HasItem);
            Assert.AreEqual(c.ownedItemGems, last.gems);
            // once taken, the day card names the rifle again
            Assert.AreEqual(LoginRules.RifleId, LoginRules.RewardAt(c, 0, 6, true, id => true).itemId);
        }

        [Test]
        public void AnOldSaveGetsAnEmptyLadder()
        {
            var data = JsonUtility.FromJson<SaveData>("{\"version\":2,\"hunterXp\":300}");
            SaveMigrations.Migrate(data);
            Assert.IsNotNull(data.login);
            Assert.AreEqual(0, data.login.claimed);
            var back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
            Assert.AreEqual(0, back.login.startDay);
        }
    }
}
