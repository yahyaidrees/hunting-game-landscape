using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Core.Analytics;
using Game.Economy;
using Game.Save;
using Game.Store;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// The hunter pass (Phase 2 plan, M5): a season of the player's own from the day the workshop opens, points and
    /// steps, rewards taken once, premium paid for by an order, the end of a season, and phones with a wrong date.
    /// </summary>
    public sealed class PassTests
    {
        sealed class FakeRemote : Dictionary<string, string>, IRemoteValues
        {
            public bool TryGetString(string key, out string value) => TryGetValue(key, out value);
        }

        static readonly DateTime First = new DateTime(2026, 12, 15, 10, 0, 0);
        string dir;
        FakeBilling shop;
        readonly List<PurchaseReport> reports = new List<PurchaseReport>();

        static PassSeasonData Season => SaveGame.Data.pass.season;
        static int Gems => Wallet.Get(Currency.Gems);
        static int Coins => Wallet.Get(Currency.Coins);
        static void Day(int n) => Daily.ClockOverride = () => First.AddDays(n);
        static int Key(int n) => DailyRules.DayKey(First.AddDays(n));

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "fotj-pass-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveGame.UsePath(Path.Combine(dir, SaveGame.FileName));
            Day(0);
            NewSave();
            shop = new FakeBilling();
            Shop.UseBilling(shop);
            reports.Clear();
            Shop.Finished += reports.Add;
        }

        [TearDown]
        public void TearDown()
        {
            Shop.Finished -= reports.Add;
            Shop.UseBilling(null);
            RemoteTuning.Provider = null;
            Daily.ClockOverride = null;
            SaveGame.UsePath(null);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        /// <summary>A new player's save on their first farm day.</summary>
        static void NewSave()
        {
            SaveGame.DeleteFiles();
            SaveGame.Data.wallet = new WalletData();
            SaveGame.Data.entitlements = new EntitlementData();
            SaveGame.Data.huntsDone.Clear();   // the editor's own PlayerPrefs may bring some in
            Login.Begin();
        }

        /// <summary>The workshop is built on the first day and stands on the second, when the first season begins.</summary>
        static PassNews Begin()
        {
            SaveGame.Data.workshop.buildDay = Key(0);
            Day(1);
            return HunterPass.Visit();
        }

        void OpenShop()
        {
            Shop.Begin();
            shop.Open();
        }

        // ---------- the season ----------

        [Test]
        public void TheFirstSeasonBeginsWhenTheWorkshopStands()
        {
            OpenShop();
            Assert.AreEqual(0, HunterPass.Visit().began);
            Assert.IsFalse(HunterPass.Open);
            Assert.AreEqual(0, HunterPass.HuntPoints(3, true), "no points without a season");
            Assert.AreEqual(0, HunterPass.MissionPoints(MissionTier.Hard));
            Assert.AreEqual(0, HunterPass.Add(100, "test"));
            Assert.AreEqual(0, HunterPass.Waiting);
            Assert.IsFalse(Shop.CanBuy(StoreConfig.HunterPass), "nothing to sell yet");

            SaveGame.Data.workshop.buildDay = Key(0);
            Assert.AreEqual(0, HunterPass.Visit().began, "it is still being built");

            var news = Begin();
            Assert.AreEqual(1, news.began);
            Assert.AreEqual(0, news.ended);
            Assert.IsTrue(HunterPass.Open);
            Assert.AreEqual(1, HunterPass.Reached, "the first step is open at once");
            Assert.AreEqual(1, HunterPass.Waiting, "everyone's reward on it; premium's is not theirs yet");
            Assert.AreEqual(27 * 86400L + 14 * 3600, HunterPass.SecondsLeft, "28 days, today among them, to midnight");
            Assert.AreEqual(0, HunterPass.Visit().began, "once");

            SaveGame.UsePath(SaveGame.FilePath);
            Assert.AreEqual(1, HunterPass.Number, "it is in the file");
        }

        [Test]
        public void HuntsAndMissionsBringPoints()
        {
            Begin();
            Assert.AreEqual(25, HunterPass.HuntPoints(3, false));
            Assert.AreEqual(15, HunterPass.HuntPoints(1, false));
            Assert.AreEqual(40, HunterPass.HuntPoints(3, true));

            var m = Daily.Missions[0];
            Assert.IsTrue(Daily.TryDef(m, out var def));
            Assert.IsFalse(Daily.Claim(0, out _), "not finished");
            Assert.AreEqual(0, Season.points);
            m.progress = 1_000_000;
            Assert.IsTrue(Daily.Claim(0, out _));
            Assert.AreEqual(def.tier == MissionTier.Easy ? 15 : def.tier == MissionTier.Medium ? 25 : 35, Season.points);
            Assert.IsFalse(Daily.Claim(0, out _), "and only once");
        }

        [Test]
        public void StepsOpenWithPointsUpToTheLast()
        {
            Begin();
            int last = HunterPass.Steps - 1;
            Assert.AreEqual((0, 100), HunterPass.Progress);
            HunterPass.Add(99, "test");
            Assert.AreEqual(1, HunterPass.Reached);
            Assert.AreEqual((99, 100), HunterPass.Progress);
            Assert.AreEqual(1, HunterPass.PointsTo(1));
            Assert.AreEqual(101, HunterPass.PointsTo(2));
            HunterPass.Add(1, "test");
            Assert.AreEqual(2, HunterPass.Reached);
            Assert.AreEqual((0, 100), HunterPass.Progress);
            Assert.AreEqual(0, HunterPass.PointsTo(1));

            HunterPass.Add(last * 100 - 101, "test");
            Assert.AreEqual(last, HunterPass.Reached);
            Assert.IsFalse(HunterPass.CanTake(last, false));
            HunterPass.Add(1, "test");
            Assert.AreEqual(HunterPass.Steps, HunterPass.Reached);
            Assert.AreEqual((100, 100), HunterPass.Progress, "full");
            HunterPass.Add(5000, "test");
            Assert.AreEqual(HunterPass.Steps, HunterPass.Reached);
            Assert.AreEqual(HunterPass.Steps, HunterPass.Waiting);
        }

        // ---------- rewards ----------

        [Test]
        public void ARewardIsPaidOnceAndOnlyOnAStepThatIsReached()
        {
            Begin();
            Assert.IsFalse(HunterPass.Take(0, true, out _), "premium's reward needs premium");
            Assert.IsFalse(HunterPass.Take(1, false, out _), "not reached");
            Assert.IsFalse(HunterPass.Take(-1, false, out _));
            Assert.IsFalse(HunterPass.Take(99, false, out _));
            Assert.AreEqual(0, Coins);

            Assert.IsTrue(HunterPass.Take(0, false, out var got));
            Assert.AreEqual(150, got.coins);
            Assert.AreEqual(150, Coins);
            Assert.IsTrue(HunterPass.Taken(0, false));
            Assert.IsFalse(HunterPass.Take(0, false, out _));
            Assert.AreEqual(150, Coins);

            SaveGame.UsePath(SaveGame.FilePath);
            Assert.IsFalse(HunterPass.Take(0, false, out _), "nor after a restart");
        }

        [Test]
        public void TakeAllPaysEverythingThatWaits()
        {
            Begin();
            HunterPass.Add(10_000, "test");
            HunterPass.GivePremium("test");
            Assert.AreEqual(2 * HunterPass.Steps, HunterPass.Waiting);
            Assert.IsTrue(HunterPass.Take(1, true, out _));
            var got = HunterPass.TakeAll();
            Assert.AreEqual(2 * HunterPass.Steps - 1, got.Count);
            Assert.AreEqual(0, HunterPass.Waiting);
            Assert.AreEqual(2100 + 5000, Coins);
            Assert.AreEqual(45 + 500, Gems);
            Assert.AreEqual(7 + 18, Wallet.Get(Currency.Wood));
            Assert.AreEqual(7 + 8, Wallet.Get(Currency.Iron));
            Assert.AreEqual(7 + 8, Wallet.Get(Currency.Leather));
            Assert.AreEqual(10 + 10, Workshop.Stock(WorkshopConfig.WindChecker));
            Assert.AreEqual(6 + 6, Workshop.Stock(WorkshopConfig.PredatorCall));
            Assert.IsTrue(SaveGame.Data.Owns(WorkshopConfig.CageTrap));
            Assert.IsEmpty(HunterPass.TakeAll());
        }

        [Test]
        public void AnItemThePlayerHasTurnsIntoGems()
        {
            Begin();
            HunterPass.Add(400, "test");
            HunterPass.GivePremium("test");
            Assert.AreEqual(WorkshopConfig.CageTrap, HunterPass.RewardAt(4, true).itemId);
            Assert.IsTrue(HunterPass.Take(4, true, out _));
            Assert.IsTrue(SaveGame.Data.Owns(WorkshopConfig.CageTrap));
            Assert.AreEqual(WorkshopConfig.CageTrap, HunterPass.RewardAt(4, true).itemId, "it was the trap, and still says so");

            NewSave();
            Begin();
            HunterPass.Add(400, "test");
            HunterPass.GivePremium("test");
            SaveGame.Data.workshop.crafting = WorkshopConfig.CageTrap;
            Assert.IsFalse(HunterPass.RewardAt(4, true).HasItem);
            Assert.AreEqual(25, HunterPass.RewardAt(4, true).gems, "one on the bench counts too");
            Assert.IsTrue(HunterPass.Take(4, true, out _));
            Assert.AreEqual(25, Gems);
            Assert.IsFalse(SaveGame.Data.Owns(WorkshopConfig.CageTrap));
        }

        // ---------- the end of a season ----------

        [Test]
        public void ASeasonThatEndsPaysWhatWasWaitingAndTheNextBegins()
        {
            Begin();
            HunterPass.Add(250, "test");   // three steps
            HunterPass.GivePremium("test");
            HunterPass.Take(0, false, out _);
            int coins = Coins;

            Day(28);
            Assert.AreEqual(0, HunterPass.Visit().ended, "its last day");
            Assert.AreEqual(14 * 3600, HunterPass.SecondsLeft);

            Day(29);
            Assert.AreEqual(0, HunterPass.SecondsLeft);
            var news = HunterPass.Visit();
            Assert.AreEqual(1, news.ended);
            Assert.AreEqual(3, news.endedStep);
            Assert.AreEqual(5, news.paid.Count, "six rewards on three steps, one of them taken earlier");
            Assert.AreEqual(coins + 300, Coins);
            Assert.AreEqual(60, Gems);
            Assert.AreEqual(11, Wallet.Get(Currency.Wood));

            Assert.AreEqual(2, news.began);
            Assert.AreEqual(2, HunterPass.Number);
            Assert.AreEqual(0, Season.points);
            Assert.IsFalse(HunterPass.Premium, "premium is for one season");
            Assert.AreEqual(Key(29), Season.firstDay);
            Assert.AreEqual(1, HunterPass.Waiting);
            Assert.AreEqual(0, HunterPass.Visit().ended, "told once");
        }

        [Test]
        public void AFarmLeftAloneForMonthsHasOneSeasonToCatchUpOn()
        {
            Begin();
            Day(200);
            var news = HunterPass.Visit();
            Assert.AreEqual(1, news.ended);
            Assert.AreEqual(2, news.began);
            Assert.AreEqual(Key(200), Season.firstDay, "the new one has all its days still to come");
        }

        // ---------- values that change while a season runs ----------

        [Test]
        public void ASeasonKeepsTheLengthAndStepSizeItBeganWith()
        {
            Begin();
            HunterPass.Add(250, "test");
            RemoteTuning.Provider = new FakeRemote { { "pass_days", "7" }, { "pass_step_points", "200" }, { "pass_points_hunt", "50" } };
            Assert.AreEqual(3, HunterPass.Reached);
            Assert.AreEqual(27 * 86400L + 14 * 3600, HunterPass.SecondsLeft);
            Assert.AreEqual(65, HunterPass.HuntPoints(3, false), "points are those of the day");

            Day(29);
            HunterPass.Visit();
            Assert.AreEqual(200, Season.stepPoints);
            Assert.AreEqual(Key(35), Season.lastDay);
        }

        [Test]
        public void SwitchedOffARunningSeasonGoesOnToItsEndAndNoOtherBegins()
        {
            Begin();
            OpenShop();
            Assert.IsTrue(Shop.CanBuy(StoreConfig.HunterPass));
            RemoteTuning.Provider = new FakeRemote { { "pass_on", "0" } };
            Assert.IsTrue(HunterPass.Open);
            Assert.AreEqual(25, HunterPass.Add(HunterPass.HuntPoints(3, false), "test"));
            Assert.IsFalse(Shop.CanBuy(StoreConfig.HunterPass), "but premium is not sold any more");

            Day(29);
            var news = HunterPass.Visit();
            Assert.AreEqual(1, news.ended);
            Assert.AreEqual(1, news.paid.Count);
            Assert.AreEqual(0, news.began);
            Assert.IsFalse(HunterPass.Open);

            RemoteTuning.Provider = null;
            Assert.AreEqual(2, HunterPass.Visit().began, "switched on again");
        }

        // ---------- premium ----------

        [Test]
        public void PremiumOpensTheStepsAlreadyReachedToo()
        {
            Begin();
            OpenShop();
            HunterPass.Add(300, "test");   // four steps
            HunterPass.TakeAll();
            Assert.IsTrue(Shop.Buy(StoreConfig.HunterPass));
            shop.Deliver(StoreConfig.HunterPass, "P1");
            Assert.IsTrue(HunterPass.Premium);
            Assert.AreEqual(4, HunterPass.Waiting);
            Assert.IsTrue(reports.Last().goods.pass);
            Assert.IsFalse(reports.Last().forNextSeason);
            CollectionAssert.AreEqual(new[] { "P1" }, shop.confirmed);
            Assert.IsFalse(Shop.CanBuy(StoreConfig.HunterPass), "this season has it");

            shop.Deliver(StoreConfig.HunterPass, "P1");   // the confirmation got lost
            Assert.AreEqual(0, SaveGame.Data.pass.premiumWaiting, "one payment is one season");
            Assert.AreEqual(1, reports.Count);

            Day(29);
            HunterPass.Visit();
            Assert.IsFalse(HunterPass.Premium);
            Assert.IsTrue(Shop.CanBuy(StoreConfig.HunterPass), "and can be bought for the next");
        }

        [Test]
        public void APaymentThatComesTooLateCountsForTheNextSeason()
        {
            Begin();
            OpenShop();
            Assert.IsTrue(Shop.Buy(StoreConfig.HunterPass));
            shop.Refuse(StoreConfig.HunterPass, BillingResult.Pending);
            Assert.IsFalse(Shop.CanBuy(StoreConfig.HunterPass));
            Assert.IsFalse(HunterPass.Premium, "nothing before it is paid");

            RemoteTuning.Provider = new FakeRemote { { "pass_on", "0" } };
            Day(29);
            HunterPass.Visit();
            Assert.IsFalse(HunterPass.Open);
            shop.Deliver(StoreConfig.HunterPass, "SLOW");   // paid at the counter after the season's end
            Assert.IsTrue(reports.Last().forNextSeason);
            Assert.AreEqual(1, SaveGame.Data.pass.premiumWaiting);

            RemoteTuning.Provider = null;
            Assert.AreEqual(2, HunterPass.Visit().began);
            Assert.IsTrue(HunterPass.Premium);
            Assert.AreEqual(0, SaveGame.Data.pass.premiumWaiting);
            Assert.AreEqual(2, HunterPass.Waiting);
        }

        [Test]
        public void ASecondPaymentInOneSeasonIsKeptForTheNext()
        {
            Begin();
            OpenShop();
            shop.Deliver(StoreConfig.HunterPass, "P1");
            shop.Deliver(StoreConfig.HunterPass, "P2");
            Assert.IsTrue(HunterPass.Premium);
            Assert.IsTrue(reports.Last().forNextSeason);
            Assert.AreEqual(1, SaveGame.Data.pass.premiumWaiting);
            Day(29);
            HunterPass.Visit();
            Assert.IsTrue(HunterPass.Premium);
            Assert.IsFalse(Shop.CanBuy(StoreConfig.HunterPass));
        }

        // ---------- a phone with a wrong date ----------

        [Test]
        public void ADateThatWasAheadForAWhileCostsNoSeason()
        {
            Begin();
            HunterPass.Add(150, "test");
            HunterPass.GivePremium("test");
            Day(5);
            HunterPass.Take(0, false, out _);

            Day(400);   // set ahead: the season looks over, the next begins
            Assert.AreEqual(2, HunterPass.Visit().began);
            HunterPass.Add(60, "test");

            Day(6);     // and right again
            var news = HunterPass.Visit();
            Assert.AreEqual(0, news.ended);
            Assert.AreEqual(0, news.began);
            Assert.AreEqual(1, HunterPass.Number, "the season goes on");
            Assert.AreEqual(Key(28), Season.lastDay);
            Assert.AreEqual(210, Season.points, "with the points of both");
            Assert.IsTrue(HunterPass.Premium);
            Assert.AreEqual(2, HunterPass.Waiting, "only the third step's: the first two were paid when it looked over");

            Day(29);
            Assert.AreEqual(1, HunterPass.Visit().ended);
            Assert.AreEqual(2, HunterPass.Number);
        }

        [Test]
        public void PremiumBoughtWhileTheDateWasAheadIsNotLost()
        {
            Begin();
            Day(400);
            HunterPass.Visit();
            HunterPass.GivePremium("test");
            Day(3);
            HunterPass.Visit();
            Assert.AreEqual(1, HunterPass.Number);
            Assert.IsTrue(HunterPass.Premium, "it moves to the season that goes on");

            // and if that one had premium already, it waits for the next
            Day(400);
            HunterPass.Visit();
            HunterPass.GivePremium("test");
            Day(4);
            HunterPass.Visit();
            Assert.IsTrue(HunterPass.Premium);
            Assert.AreEqual(1, SaveGame.Data.pass.premiumWaiting);
        }

        [Test]
        public void ASeasonBegunOnAWrongDateMovesToTheRightOne()
        {
            // the first season began while the phone was a year ahead
            SaveGame.Data.workshop.buildDay = Key(0);
            Day(365);
            Assert.AreEqual(1, HunterPass.Visit().began);
            HunterPass.Add(150, "test");
            HunterPass.GivePremium("test");
            Day(2);
            var news = HunterPass.Visit();
            Assert.AreEqual(0, news.ended);
            Assert.AreEqual(1, HunterPass.Number);
            Assert.AreEqual(Key(2), Season.firstDay);
            Assert.AreEqual(Key(29), Season.lastDay);
            Assert.AreEqual(150, Season.points);
            Assert.IsTrue(HunterPass.Premium);

            // the second did, and the first is really over by the time the date is right
            Day(400);
            HunterPass.Visit();
            Assert.AreEqual(2, HunterPass.Number);
            Day(40);
            HunterPass.Visit();
            Assert.AreEqual(2, HunterPass.Number);
            Assert.AreEqual(Key(40), Season.firstDay);
        }

        [Test]
        public void AnEmptyBatteryOrAFlightWestChangesNothing()
        {
            Begin();
            HunterPass.Add(150, "test");
            Day(0);   // over the date line, a day back
            HunterPass.Visit();
            Assert.AreEqual(Key(1), Season.firstDay);
            Assert.AreEqual(1, HunterPass.Number);
            Assert.AreEqual(28 * 86400L, HunterPass.SecondsLeft + 10 * 3600, "never more than the whole season");

            Daily.ClockOverride = () => new DateTime(2015, 1, 1, 0, 5, 0);   // the phone's date after an empty battery
            var news = HunterPass.Visit();
            Assert.AreEqual(0, news.began);
            Assert.AreEqual(0, news.ended);
            Assert.AreEqual(Key(1), Season.firstDay);
            Assert.AreEqual(150, Season.points);
            Assert.IsTrue(HunterPass.Take(1, false, out _), "what is earned can be taken all the same");

            Day(3);
            HunterPass.Visit();
            Assert.AreEqual(25 * 86400L + 14 * 3600, HunterPass.SecondsLeft);
        }

        // ---------- the values ----------

        [Test]
        public void TheLadderHoldsTogether()
        {
            foreach (var c in new[] { ScriptableObject.CreateInstance<PassConfig>(), Resources.Load<PassConfig>(PassConfig.ResourceName) })
            {
                if (!c) continue;   // the asset is made by the farm builder
                Assert.That(c.steps.Length, Is.InRange(2, PassRules.MaxSteps), "each step is a bit of an int");
                for (int i = 0; i < c.steps.Length; i++)
                    foreach (var g in new[] { c.steps[i].free, c.steps[i].premium })
                    {
                        string at = "step " + (i + 1);
                        Assert.IsTrue(g.coins + g.gems + g.wood + g.iron + g.leather > 0 || g.HasTool || g.HasItem, at + " gives something");
                        Assert.IsFalse(g.pass || g.noAds, at);
                        if (g.HasTool) Assert.IsTrue(WorkshopConfig.Defaults().Any(r => r.id == g.toolId && r.kind == CraftKind.Stock), at);
                        if (!g.HasItem) continue;
                        Assert.IsTrue(WorkshopConfig.Defaults().Any(r => r.id == g.itemId && r.kind == CraftKind.Owned), at);
                        Assert.Greater(g.ownedItemGems, 0, at + ": something for those who have it");
                    }
            }
            var store = Resources.Load<StoreConfig>(StoreConfig.ResourceName);
            foreach (var products in new[] { StoreConfig.DefaultProducts(), store ? store.products : StoreConfig.DefaultProducts() })
            {
                var pass = products.Single(p => p.id == StoreConfig.HunterPass);
                Assert.IsTrue(pass.goods.pass);
                Assert.IsFalse(pass.oneTime, "bought anew for each season");
                Assert.AreEqual(StoreTab.Pass, pass.tab);
            }
        }

        [Test]
        public void ASaveFromBeforeThePassLoads()
        {
            string path = Path.Combine(dir, "older.json");
            SaveFile.Write(path, "{\"version\":2,\"wallet\":{\"coins\":7,\"startGiven\":true},\"workshop\":{\"buildDay\":20261201},\"pass\":null}");
            SaveGame.UsePath(path);
            Assert.AreEqual(7, SaveGame.Data.wallet.coins);
            Assert.IsNotNull(SaveGame.Data.pass.season);
            Assert.IsNotNull(SaveGame.Data.pass.before);
            Assert.IsFalse(HunterPass.Open);
            Assert.AreEqual(1, HunterPass.Visit().began, "a player whose workshop stands has a pass at the next farm visit");
        }
    }
}
