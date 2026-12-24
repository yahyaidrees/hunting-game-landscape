using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Ads;
using Game.Core.Analytics;
using Game.Core.Consent;
using Game.Economy;
using Game.Farm;
using Game.Hunt;
using Game.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// Ads (Phase 2 plan, M5): a reward is paid once and only for an ad seen to its end, a day's counts hold, nobody
    /// sees an ad between hunts on their first visit, and each reward does what its button says.
    /// </summary>
    public sealed class AdsTests
    {
        /// <summary>A network whose ads end when the test says so.</summary>
        sealed class FakeAds : IAdNetwork
        {
            public string Name => "fake";
            public bool RewardedReady { get; set; } = true;
            public bool BetweenReady { get; set; } = true;
            public event Action ReadyChanged;
            public int started, rewarded, between;
            Action<AdResult> ended;

            public void Start() => started++;
            public void SetPersonal(bool allowed) { }
            public void ShowRewarded(string placement, Action<AdResult> e) { rewarded++; ended = e; }
            public void ShowBetween(string placement, Action<AdResult> e) { between++; ended = e; }
            public void End(AdResult r) => ended(r);
            public void Load(bool ready) { RewardedReady = BetweenReady = ready; ReadyChanged?.Invoke(); }
        }

        sealed class FakeRemote : IRemoteValues
        {
            public readonly Dictionary<string, string> values = new Dictionary<string, string>();
            public bool TryGetString(string key, out string value) => values.TryGetValue(key, out value);
        }

        const long T0 = 1_800_000_000;
        const int Day = 20270115;
        string dir;
        long now;
        FakeAds net;
        FakeRemote remote;
        IRemoteValues remoteWas;
        readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();

        static AdsData Data => SaveGame.Data.ads;
        static AdPlacement[] Placements => (AdPlacement[])Enum.GetValues(typeof(AdPlacement));

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "fotj-ads-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveGame.UsePath(Path.Combine(dir, SaveGame.FileName));
            SaveGame.Data.wallet = new WalletData();
            SaveGame.Data.entitlements = new EntitlementData();
            SaveGame.Data.huntsDone.Clear();   // the editor's own PlayerPrefs may bring some in
            SaveGame.Data.huntsDone.Add("R01_H01");
            now = T0;
            Ads.Ads.ClockOverride = () => now;
            remoteWas = RemoteTuning.Provider;
            RemoteTuning.Provider = remote = new FakeRemote();
            Privacy.UseMemory(true);
            Privacy.RegionOverride = () => false;   // where nobody has to be asked (PrivacyTests has the rest)
            Ads.Ads.UseNetwork(net = new FakeAds());
        }

        [TearDown]
        public void TearDown()
        {
            Ads.Ads.UseNetwork(null);
            Privacy.UseMemory(false);
            Ads.Ads.ClockOverride = null;
            RemoteTuning.Provider = remoteWas;
            Daily.ClockOverride = null;
            foreach (var o in made) UnityEngine.Object.DestroyImmediate(o);
            made.Clear();
            SaveGame.UsePath(null);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        /// <summary>Someone who has been here before and has played a while.</summary>
        void Returning()
        {
            Data.sessions = 2;
            Data.playSeconds = 3600;
        }

        static readonly HuntBreak Won = new HuntBreak { won = true };

        // ---------- the rules ----------

        [Test]
        public void ComingBackAfterAWhileIsANewVisit()
        {
            var d = new AdsData();
            Assert.IsTrue(AdRules.Seen(d, T0, 1800), "the first");
            Assert.IsFalse(AdRules.Seen(d, T0 + 1800, 1800), "a phone call is not a new visit");
            Assert.IsFalse(AdRules.Seen(d, T0 + 3600, 1800), "counted from when it was last on screen");
            Assert.IsTrue(AdRules.Seen(d, T0 + 3600 + 1801, 1800));
            Assert.IsFalse(AdRules.Seen(d, T0 - 90000, 1800), "a clock moved back is not a visit");
            Assert.AreEqual(2, d.sessions);
        }

        [Test]
        public void ADaysCountsStartOverTheNextDayButNotOnAnEarlierOne()
        {
            var d = new AdsData();
            AdRules.StartDay(d, Day);
            for (int i = 0; i < 3; i++) AdRules.CountWatched(d, "retry");
            AdRules.CountWatched(d, "sense");
            AdRules.CountBetween(d, T0);
            Assert.AreEqual(0, AdRules.Left(d, "retry", 3));
            Assert.AreEqual(2, AdRules.Left(d, "sense", 3));
            Assert.AreEqual(0, AdRules.Left(d, "retry", 2), "never below nothing");

            Assert.IsFalse(AdRules.StartDay(d, Day), "the same day");
            Assert.IsFalse(AdRules.StartDay(d, Day - 1), "a clock moved back gives no new ads");
            Assert.AreEqual(0, AdRules.Left(d, "retry", 3));

            Assert.IsTrue(AdRules.StartDay(d, Day + 1));
            Assert.AreEqual(3, AdRules.Left(d, "retry", 3));
            Assert.AreEqual(0, d.betweenToday);
            Assert.AreEqual(4, d.watchedTotal, "the totals stay");
            Assert.AreEqual(1, d.betweenTotal);
        }

        static BetweenTuning Tuning() => new BetweenTuning
        {
            on = true, fromSession = 2, afterPlaySeconds = 600, gapSeconds = 180, afterRewardSeconds = 180, perDay = 4,
        };

        [Test]
        public void NoAdBetweenHuntsForANewPlayer()
        {
            var d = new AdsData { sessions = 1, playSeconds = 5000 };
            Assert.AreEqual(BetweenBlock.NewPlayer, AdRules.Between(d, Won, Tuning(), false, T0), "the first visit, however long");
            d = new AdsData { sessions = 2, playSeconds = 599 };
            Assert.AreEqual(BetweenBlock.NewPlayer, AdRules.Between(d, Won, Tuning(), false, T0), "the first ten minutes, however many visits");
            d.playSeconds = 600;
            Assert.AreEqual(BetweenBlock.None, AdRules.Between(d, Won, Tuning(), false, T0));
        }

        [Test]
        public void NoAdBetweenHuntsWhereItDoesNotBelong()
        {
            var d = new AdsData { sessions = 5, playSeconds = 9000 };
            var t = Tuning();
            Assert.AreEqual(BetweenBlock.Bought, AdRules.Between(d, Won, t, true, T0), "bought off");
            Assert.AreEqual(BetweenBlock.NotHere, AdRules.Between(d, new HuntBreak(), t, false, T0), "a lost hunt is bad enough");
            Assert.AreEqual(BetweenBlock.NotHere, AdRules.Between(d, new HuntBreak { won = true, tutorial = true }, t, false, T0));
            Assert.AreEqual(BetweenBlock.AfterReward, AdRules.Between(d, new HuntBreak { won = true, rewardWatched = true }, t, false, T0));

            t.afterLoss = true;
            Assert.AreEqual(BetweenBlock.None, AdRules.Between(d, new HuntBreak(), t, false, T0), "unless Remote Config says so");
            Assert.AreEqual(BetweenBlock.NotHere, AdRules.Between(d, new HuntBreak { tutorial = true }, t, false, T0), "never in the tutorial");
            t.on = false;
            Assert.AreEqual(BetweenBlock.Off, AdRules.Between(d, Won, t, false, T0));
        }

        [Test]
        public void AdsBetweenHuntsKeepTheirDistanceAndTheDaysNumber()
        {
            var d = new AdsData { sessions = 5, playSeconds = 9000, lastRewardedUtc = T0 };
            Assert.AreEqual(BetweenBlock.AfterReward, AdRules.Between(d, Won, Tuning(), false, T0 + 179));
            Assert.AreEqual(BetweenBlock.None, AdRules.Between(d, Won, Tuning(), false, T0 + 180));

            long t = T0 + 180;
            for (int i = 0; i < 4; i++, t += 180)
            {
                Assert.AreEqual(BetweenBlock.None, AdRules.Between(d, Won, Tuning(), false, t));
                AdRules.CountBetween(d, t);
                Assert.AreEqual(BetweenBlock.TooSoon, AdRules.Between(d, Won, Tuning(), false, t + 179));
            }
            Assert.AreEqual(BetweenBlock.DayFull, AdRules.Between(d, Won, Tuning(), false, t));

            // a clock moved back: the last one lies ahead of now, and does not block for good
            d = new AdsData { sessions = 5, playSeconds = 9000, lastBetweenUtc = T0 + 90000, lastRewardedUtc = T0 + 90000 };
            Assert.AreEqual(BetweenBlock.None, AdRules.Between(d, Won, Tuning(), false, T0));
        }

        // ---------- an ad for a reward ----------

        [Test]
        public void TheRewardIsPaidOnceAndOnlyForAnAdSeenToItsEnd()
        {
            int paid = 0;
            var ends = new List<AdResult>();
            void Ended(AdResult r) { ends.Add(r); Assert.IsFalse(Ads.Ads.Showing, "the game runs again before anyone hears of it"); }

            foreach (var early in new[] { AdResult.ClosedEarly, AdResult.Failed })
            {
                Assert.IsTrue(Ads.Ads.Watch(AdPlacement.Retry, () => paid++, Ended));
                net.End(early);
                Assert.AreEqual(0, paid, early.ToString());
                Assert.AreEqual(0, AdRules.Watched(Data, "retry"), "and it costs none of the day's ads");
            }

            Assert.IsTrue(Ads.Ads.Watch(AdPlacement.Retry, () => paid++, Ended));
            Assert.AreEqual(0, paid, "not before it has ended");
            net.End(AdResult.Finished);
            net.End(AdResult.Finished);   // a network that answers twice
            Assert.AreEqual(1, paid);
            Assert.AreEqual(1, AdRules.Watched(Data, "retry"));
            CollectionAssert.AreEqual(new[] { AdResult.ClosedEarly, AdResult.Failed, AdResult.Finished }, ends);

            SaveGame.UsePath(SaveGame.FilePath);   // closed and opened again
            Assert.AreEqual(1, AdRules.Watched(Data, "retry"), "it is in the file");
        }

        [Test]
        public void TheRewardAndItsCountAreSavedTogether()
        {
            Assert.IsTrue(Ads.Ads.Watch(AdPlacement.DoubleHunt, () => Wallet.Add(Currency.Coins, 45, "test", false)));
            net.End(AdResult.Finished);
            SaveGame.UsePath(SaveGame.FilePath);
            Assert.AreEqual(45, Wallet.Get(Currency.Coins));
            Assert.AreEqual(1, AdRules.Watched(Data, "double_hunt"));
        }

        [Test]
        public void OneAdAtATime()
        {
            Assert.IsTrue(Ads.Ads.Watch(AdPlacement.Sense, null));
            Assert.IsTrue(Ads.Ads.Showing);
            Assert.IsFalse(Ads.Ads.CanOffer(AdPlacement.Retry));
            Assert.IsFalse(Ads.Ads.Watch(AdPlacement.Retry, null));
            net.End(AdResult.Finished);
            Assert.IsFalse(Ads.Ads.Showing);
            Assert.IsTrue(Ads.Ads.CanOffer(AdPlacement.Retry));
            Assert.AreEqual(1, net.rewarded);
        }

        [Test]
        public void NothingIsOfferedThatCannotBeWatchedOrKept()
        {
            Assert.IsTrue(Placements.All(Ads.Ads.CanOffer));

            net.Load(false);
            Assert.IsFalse(Placements.Any(Ads.Ads.CanOffer), "none loaded");
            net.Load(true);

            SaveGame.Data.huntsDone.Clear();
            Assert.IsFalse(Placements.Any(Ads.Ads.CanOffer), "before the first hunt is won");
            SaveGame.Data.huntsDone.Add("R01_H01");

            remote.values["ads_rewarded"] = "0";
            Assert.IsFalse(Placements.Any(Ads.Ads.CanOffer), "switched off from Remote Config");
            remote.values.Clear();

            Ads.Ads.UseNetwork(null);
            Assert.IsFalse(Placements.Any(Ads.Ads.CanOffer), "no network");
            Ads.Ads.UseNetwork(net);
            Assert.IsTrue(Placements.All(Ads.Ads.CanOffer));

            SaveGame.Data.entitlements.noAds = true;
            Assert.IsTrue(Placements.All(Ads.Ads.CanOffer), "who bought the others off may still choose these");

            string path = Path.Combine(dir, "newer.json");
            var newer = new SaveData { version = SaveData.CurrentVersion + 1 };
            newer.huntsDone.Add("R01_H01");
            SaveFile.Write(path, JsonUtility.ToJson(newer));
            LogAssert.Expect(LogType.Warning, new Regex("newer than this build"));
            SaveGame.UsePath(path);
            Assert.IsFalse(Placements.Any(Ads.Ads.CanOffer), "a reward this build could not save");
        }

        [Test]
        public void ADayHasItsNumberOfAdsForEachReward()
        {
            foreach (var p in Placements)
            {
                int day = Ads.Ads.Config.PerDay(p);
                Assert.Greater(day, 0, p + " has a limit in the asset");
                for (int i = 0; i < day; i++)
                {
                    Assert.AreEqual(day - i, Ads.Ads.LeftToday(p));
                    Assert.IsTrue(Ads.Ads.Watch(p, null));
                    net.End(AdResult.Finished);
                }
                Assert.IsFalse(Ads.Ads.CanOffer(p), p + ": the day's are used up");
                Assert.IsFalse(Ads.Ads.Watch(p, null));
            }
            remote.values["ads_day_retry"] = "50";
            Assert.IsTrue(Ads.Ads.CanOffer(AdPlacement.Retry), "Remote Config can give more");
            remote.values.Clear();

            Daily.ClockOverride = () => DateTime.Now.AddDays(1);
            Assert.IsTrue(Placements.All(Ads.Ads.CanOffer), "the next day");
            Daily.ClockOverride = null;
            Assert.AreEqual(Ads.Ads.Config.PerDay(AdPlacement.Retry), Ads.Ads.LeftToday(AdPlacement.Retry), "the clock back again: the later day goes on");
            Assert.AreEqual(Placements.Sum(p => Ads.Ads.Config.PerDay(p)), Data.watchedTotal);
        }

        [Test]
        public void EveryPlacementHasItsOwnName()
        {
            CollectionAssert.AreEqual(new[] { "double_hunt", "double_income", "cut_timer", "sense", "retry", "second_chest", "photos_now" },
                                      Placements.Select(AdsConfig.Key), "in saves, Remote Config and analytics: never changed once shipped");
            CollectionAssert.AreEquivalent(Placements, AdsConfig.DefaultLimits().Select(l => l.placement));
        }

        // ---------- between hunts ----------

        [Test]
        public void OnTheFirstVisitTheGameGoesStraightOn()
        {
            Data.sessions = 1;
            Data.playSeconds = 3600;
            int gone = 0;
            Ads.Ads.AtBreak(Won, () => gone++);
            Assert.AreEqual(1, gone);
            Assert.AreEqual(0, net.between);
        }

        [Test]
        public void AnAdBetweenHuntsShowsAndThenTheGameGoesOn()
        {
            Returning();
            int gone = 0;
            Ads.Ads.AtBreak(Won, () => gone++);
            Assert.AreEqual(1, net.between);
            Assert.AreEqual(0, gone, "not under the ad");
            net.End(AdResult.Finished);
            Assert.AreEqual(1, gone);
            Assert.AreEqual(1, Data.betweenToday);
            Assert.AreEqual(now, Data.lastBetweenUtc);

            Ads.Ads.AtBreak(Won, () => gone++);
            Assert.AreEqual(1, net.between, "too soon after the last");
            Assert.AreEqual(2, gone);

            now += Ads.Ads.Config.betweenGapSeconds;
            Ads.Ads.AtBreak(Won, () => gone++);
            net.End(AdResult.Failed);
            Assert.AreEqual(3, gone, "one that would not show holds nobody up");
            Assert.AreEqual(1, Data.betweenToday, "and does not count");

            net.Load(false);
            Ads.Ads.AtBreak(Won, () => gone++);
            Assert.AreEqual(4, gone, "none loaded");
            Assert.AreEqual(2, net.between);
        }

        [Test]
        public void NoneBetweenHuntsRightAfterAnAdForAReward()
        {
            Returning();
            foreach (var end in new[] { AdResult.Finished, AdResult.ClosedEarly })
            {
                Ads.Ads.Watch(AdPlacement.DoubleIncome, null);
                net.End(end);
                int gone = 0;
                Ads.Ads.AtBreak(Won, () => gone++);
                Assert.AreEqual(1, gone);
                Assert.AreEqual(0, net.between, "after one " + end);
                now += Ads.Ads.Config.betweenAfterRewardSeconds;
            }
            Ads.Ads.Watch(AdPlacement.DoubleIncome, null);
            net.End(AdResult.Failed);   // they saw none
            Ads.Ads.AtBreak(Won, () => { });
            Assert.AreEqual(1, net.between);
        }

        [Test]
        public void WhoBoughtThemOffSeesNoneBetweenHunts()
        {
            Returning();
            SaveGame.Data.entitlements.noAds = true;
            int gone = 0;
            Ads.Ads.AtBreak(Won, () => gone++);
            Assert.AreEqual(1, gone);
            Assert.AreEqual(0, net.between);
        }

        [Test]
        public void WithoutANetworkTheGameGoesOn()
        {
            Returning();
            Ads.Ads.UseNetwork(null);
            int gone = 0;
            Ads.Ads.AtBreak(Won, () => gone++);
            Assert.AreEqual(1, gone);
        }

        // ---------- the rewards ----------

        BuildingDefinition OpenFarm()
        {
            var pen = ScriptableObject.CreateInstance<BuildingDefinition>();
            pen.id = "goat_pen";
            pen.kind = BuildingKind.Livestock;
            pen.levels = Enumerable.Range(1, 3).Select(i => new BuildingLevel { incomePerHour = 10 * i }).ToArray();
            var catalog = ScriptableObject.CreateInstance<FarmCatalog>();
            catalog.buildings = new List<BuildingDefinition> { pen };
            made.Add(pen);
            made.Add(catalog);
            Farm.Farm.Open(catalog);
            return pen;
        }

        [Test]
        public void TwiceTheWaitingIncome()
        {
            OpenFarm();
            SaveGame.Data.farm.stored = 40.6;
            Assert.AreEqual(80, Farm.Farm.Collect(true));
            Assert.AreEqual(80, Wallet.Get(Currency.Coins));
            Assert.AreEqual(0, Farm.Farm.Waiting);
            Assert.AreEqual(0, Farm.Farm.Collect(true), "nothing waits, nothing is doubled");

            SaveGame.Data.farm.stored = 40;
            Assert.AreEqual(40, Farm.Farm.Collect());
            Assert.AreEqual(120, Wallet.Get(Currency.Coins));
        }

        [Test]
        public void TimeOffAnUpgrade()
        {
            var pen = OpenFarm();
            Assert.IsFalse(Farm.Farm.CutTimer(pen, 1800), "none is running");
            var b = Farm.Farm.State(pen);
            b.upgradeStartedUtc = SaveGame.Now;
            b.upgradeEndsUtc = SaveGame.Now + 7200;
            Assert.IsTrue(Farm.Farm.CutTimer(pen, 1800));
            Assert.AreEqual(5400, Farm.Farm.SecondsLeft(pen), 2);
            Assert.AreEqual(1, b.level);
            for (int i = 0; i < 3; i++) Assert.IsTrue(Farm.Farm.CutTimer(pen, 1800));
            Assert.AreEqual(2, b.level, "the last one finishes it");
            Assert.IsFalse(b.Upgrading);
            Assert.IsFalse(Farm.Farm.CutTimer(pen, 1800));
        }

        [Test]
        public void TimeOffACraft()
        {
            Assert.IsFalse(Workshop.CutTimer(1800), "the bench is empty");
            var w = SaveGame.Data.workshop;
            w.crafting = WorkshopConfig.WindChecker;
            w.craftStartUtc = SaveGame.Now;
            w.craftEndsUtc = SaveGame.Now + 2700;
            Assert.IsTrue(Workshop.CutTimer(1800));
            Assert.AreEqual(900, Workshop.SecondsLeft, 2);
            Assert.IsFalse(Workshop.Ready);
            Assert.IsTrue(Workshop.CutTimer(1800));
            Assert.IsTrue(Workshop.Ready);
            Assert.IsFalse(Workshop.CutTimer(1800), "it only waits to be taken");
        }

        [Test]
        public void AnotherChestComesBesideTheFreeOne()
        {
            Assert.IsTrue(Daily.OpenChest(out _));
            int coins = Wallet.Get(Currency.Coins), gems = Wallet.Get(Currency.Gems);
            var r = Daily.OpenExtraChest();
            Assert.Greater(r.coins, 0);
            Assert.AreEqual(coins + r.coins, Wallet.Get(Currency.Coins));
            Assert.AreEqual(gems + r.gems, Wallet.Get(Currency.Gems));
            Assert.AreEqual(2, SaveGame.Data.daily.chestsOpened);
            Assert.IsFalse(Daily.ChestReady);

            Daily.ClockOverride = () => DateTime.Now.AddDays(1);
            Assert.IsTrue(Daily.ChestReady);
            Daily.OpenExtraChest();   // the day changed while the ad was up
            Assert.IsTrue(Daily.ChestReady, "the new day's free one is still there");
        }

        [Test]
        public void TheCamerasPhotosAtOnce()
        {
            Assert.IsFalse(TrailCam.RevealNow(), "no camera is out");
            Assert.IsTrue(TrailCam.Leave("The goat pen", "R01_H01", new List<TrailPhoto> { new TrailPhoto { file = "a.jpg", species = "Fox" } }));
            Assert.IsFalse(TrailCam.Ready);
            Assert.IsTrue(TrailCam.RevealNow());
            Assert.IsTrue(TrailCam.Ready);
            Assert.IsFalse(TrailCam.RevealNow(), "they are here already");
        }

        // ---------- a lost hunt taken up again ----------

        [Test]
        public void AKeptMomentGivesBackEveryCount()
        {
            var r = new HuntReport
            {
                cluesFound = 7, shots = 4, hits = 2, senseUses = 3, breaches = 1, calls = 2, goatsHurt = 1, raidersDown = 5,
                wrongTrail = true, leaderHit = true, fled = true,
            };
            var cp = new HuntCheckpoint();
            cp.Read(r);
            var back = new HuntReport();
            cp.Write(back);
            foreach (var f in typeof(HuntReport).GetFields())
                if (f.FieldType == typeof(int) || f.FieldType == typeof(bool)) Assert.AreEqual(f.GetValue(r), f.GetValue(back), f.Name);
        }
    }
}
