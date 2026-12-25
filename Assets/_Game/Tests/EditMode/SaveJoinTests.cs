using System;
using System.Collections.Generic;
using System.Linq;
using Game.Save;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>Two phones with one farm (Phase 2 plan, M6): the joining rules, and the text that is stored.</summary>
    public sealed class SaveJoinTests
    {
        static SaveData New(int coins = 500, int gems = 20, long created = 1000)
        {
            var d = new SaveData { createdUtc = created };
            d.wallet.startGiven = true;
            d.wallet.coins = coins;
            d.wallet.gems = gems;
            return d;
        }

        static SaveData Copy(SaveData d) => SaveJoin.Copy(d);

        /// <summary>One farm on two phones: both grew from the same stored game.</summary>
        static (SaveData a, SaveData b) Two(SaveData from)
        {
            SaveJoin.Stamp(from, "base");
            return (Copy(from), Copy(from));
        }

        static string Same(SaveData d)
        {
            var c = Copy(d);
            c.saveCount = 0; c.savedUtc = 0;
            c.cloud = new CloudData();
            foreach (var list in new[] { c.huntsDone, c.owned, c.story.openingsSeen, c.story.tipsDone, c.story.legendClues, c.story.legendRead, c.store.bought, c.store.orders }) list.Sort(string.CompareOrdinal);
            c.huntStars.Sort((x, y) => string.CompareOrdinal(x.id, y.id));
            return JsonUtility.ToJson(c, true);
        }

        // ---------- nothing is forgotten ----------

        [Test]
        public void EveryPartOfTheSaveHasItsRule()
        {
            // A new field in the save needs a rule in SaveJoin.Join (and a line in a test here) before it goes on this list.
            var known = new HashSet<string>
            {
                "version", "createdUtc", "savedUtc", "saveCount", "appVersion", "wallet", "story", "huntsDone", "owned", "entitlements", "veteran",
                "farm", "huntStars", "hunterXp", "daily", "login", "dailyHunt", "trailCam", "dog", "workshop", "huntWeapon", "surveys", "notify",
                "store", "ads", "pass", "cloud",
            };
            var fields = typeof(SaveData).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).Select(f => f.Name);
            CollectionAssert.AreEquivalent(known, fields);
        }

        /// <summary>The other phone played on for a week while this one lay in a drawer: this one takes all of it.</summary>
        [Test]
        public void TheOtherPhonesWeekArrivesWhole()
        {
            var start = Played(New());
            var (drawer, other) = Two(start);
            Week(other);
            SaveJoin.Stamp(other, "week");
            var joined = SaveJoin.Join(drawer, other);
            Assert.AreEqual(Same(other), Same(joined));
            Assert.IsTrue(SaveJoin.Knows(joined, "week"));
            Assert.IsTrue(SaveJoin.Knows(joined, "base"));
        }

        /// <summary>And the other way round: an old game in the cloud changes nothing on the phone that played on.</summary>
        [Test]
        public void AnOldStoredGameChangesNothing()
        {
            var start = Played(New());
            var (other, phone) = Two(start);
            SaveJoin.Stamp(other, "old");
            Week(phone);
            var joined = SaveJoin.Join(phone, other);
            Assert.AreEqual(Same(phone), Same(joined));
        }

        [Test]
        public void JoiningAgainChangesNothing()
        {
            var (a, b) = Two(Played(New()));
            Week(a);
            b.wallet.coins += 70;
            b.MarkHuntDone("R01_H09");
            SaveJoin.Stamp(b, "b1");
            var once = SaveJoin.Join(a, b);
            Assert.AreEqual(Same(once), Same(SaveJoin.Join(once, b)));
            SaveJoin.Stamp(once, "j");
            Assert.AreEqual(Same(once), Same(SaveJoin.Join(b, once)));
        }

        /// <summary>The first days: hunts, the dog, the workshop with a craft on the bench, a pass season.</summary>
        static SaveData Played(SaveData d)
        {
            d.story.introSeen = d.story.raidSeen = true;
            d.MarkHuntDone("R01_H01");
            d.MarkHuntDone("R01_H02");
            d.AddStars("R01_H01", 3);
            d.hunterXp = 400;
            d.farm.started = true;
            d.farm.startedUtc = 1100;
            d.farm.countedToUtc = 90000;
            d.farm.lastHuntWonUtc = 80000;
            d.farm.woodFromUtc = 85000;
            d.farm.buildings.Add(new BuildingData { id = "goat_pen", level = 2 });
            d.farm.buildings.Add(new BuildingData { id = "fences", level = 1, upgradeStartedUtc = 89000, upgradeEndsUtc = 95000 });
            d.farm.upgradesStarted = 2;
            d.farm.upgradesDone = 1;
            d.daily.day = 20261201;
            d.daily.chestDay = 20261201;
            d.daily.missions.Add(new MissionData { id = "win1", progress = 1 });
            d.login.startDay = 20261130;
            d.login.claimed = 1;
            d.login.lastDay = 20261201;
            d.dog.firstDay = 20261130;
            d.dog.arrived = true;
            d.dog.arrivedUtc = 70000;
            d.dog.name = "Rex";
            d.workshop.firstDay = 20261130;
            d.workshop.buildDay = 20261201;
            d.workshop.freeGiven = true;
            d.workshop.crafting = "scope_6x";
            d.workshop.craftStartUtc = 88000;
            d.workshop.craftEndsUtc = 99000;
            d.workshop.stock.Add(new StockData { id = "wind_checker", count = 3 });
            d.trailCam.placed = true;
            d.trailCam.rolls = 1;
            d.trailCam.placedUtc = 82000;
            d.trailCam.readyUtc = 96000;
            d.trailCam.roll.Add(new TrailPhoto { file = "cam_1.jpg", species = "fox", minute = 90 });
            d.pass.season = new PassSeasonData { number = 1, firstDay = 20261201, lastDay = 20261228, stepPoints = 100, points = 60 };
            d.ads.day = 20261201;
            d.ads.sessions = 4;
            d.ads.playSeconds = 2500;
            d.ads.watched.Add(new AdCountData { key = "double_hunt", count = 1 });
            d.FillNullsForTest();
            return d;
        }

        /// <summary>A week later: everything that can move has moved.</summary>
        static void Week(SaveData d)
        {
            d.wallet.coins = 130;        // earned a lot, spent more
            d.wallet.gems += 45;
            d.wallet.wood += 9;
            d.wallet.iron += 2;
            d.wallet.leather += 4;
            d.hunterXp += 900;
            d.story.MarkOpeningSeen("R01_H03");
            d.story.MarkTipDone("wind_checker");
            d.story.legendClues.Add("threetoes_1");
            d.story.legendRead.Add("threetoes_1");
            d.MarkHuntDone("R01_H03");
            d.AddStars("R01_H01", 4);
            d.AddStars("R01_H03", 5);
            d.Grant("scope_6x");
            d.Grant("weapon_bolt_rifle");
            d.huntWeapon = "weapon_bolt_rifle";
            d.entitlements.noAds = true;
            var fences = d.farm.Find("fences");
            fences.level = 2; fences.upgradeEndsUtc = fences.upgradeStartedUtc = 0;
            var pen = d.farm.Find("goat_pen");
            pen.upgradeStartedUtc = 690000; pen.upgradeEndsUtc = 700000;
            d.farm.upgradesStarted = 3;
            d.farm.upgradesDone = 2;
            d.farm.countedToUtc = 695000;
            d.farm.lastHuntWonUtc = 680000;
            d.farm.woodFromUtc = 685000;
            d.farm.trapUntilUtc = 710000;
            d.daily = new DailyData { day = 20261208, chestDay = 20261208, bonusClaimed = true, daysWithMissions = 8, missionsClaimed = 15, chestsOpened = 8 };
            d.daily.missions.Add(new MissionData { id = "tracks5", progress = 5, claimed = true });
            d.login.claimed = 7;
            d.login.lastDay = 20261208;
            d.dailyHunt.wins = 4;
            d.dailyHunt.lastWonDay = 20261207;
            d.dog.name = "Bella";
            d.dog.signsFound = 12;
            d.workshop.crafted = 2;
            d.workshop.crafting = "predator_call";
            d.workshop.craftStartUtc = 688000;
            d.workshop.craftEndsUtc = 699000;
            d.workshop.stock[0].count = 1;
            d.workshop.stock.Add(new StockData { id = "predator_call", count = 2 });
            d.trailCam.placed = false;    // collected
            d.trailCam.roll.Clear();
            d.surveys.Add(new HuntSurveyData { huntId = "R01_H06", setUtc = 690000 });
            d.store.starterFromUtc = 150000;
            d.store.starterSeen = true;
            d.store.bought.Add("no_ads");
            d.store.orders.Add("order1");
            d.store.purchases = 1;
            d.pass.season.points = 740;
            d.pass.season.freeTaken = 31;
            d.pass.season.premium = true;
            d.ads.day = 20261208;
            d.ads.watched[0].count = 3;
            d.ads.betweenToday = 2;
            d.ads.sessions = 20;
            d.ads.playSeconds = 9000;
            d.ads.watchedTotal = 25;
        }

        // ---------- money is counted once ----------

        [Test]
        public void BothPhonesEarnedAndSpent()
        {
            var (a, b) = Two(New(500, 20));
            a.wallet.coins += 300;                       // hunts on the first phone
            b.wallet.coins -= 200;                       // an upgrade on the second
            b.wallet.gems += 80;                         // and gems bought there
            a.hunterXp += 150;
            b.hunterXp += 100;
            SaveJoin.Stamp(b, "b1");
            var j = SaveJoin.Join(a, b);
            Assert.AreEqual(600, j.wallet.coins);
            Assert.AreEqual(100, j.wallet.gems);
            Assert.AreEqual(250, j.hunterXp);
        }

        [Test]
        public void MoneyNeverGoesBelowNothing()
        {
            var (a, b) = Two(New(500));
            a.wallet.coins = 100;
            b.wallet.coins = 50;                         // both spent the same coins
            SaveJoin.Stamp(b, "b1");
            Assert.AreEqual(0, SaveJoin.Join(a, b).wallet.coins);
        }

        [Test]
        public void TwoFarmsWithNothingInCommonKeepTheHigher()
        {
            SaveData phone = New(900, 5, 5000), cloud = New(300, 260, 1000);
            phone.hunterXp = 100;
            cloud.hunterXp = 2000;
            cloud.MarkHuntDone("R01_H05");
            phone.MarkHuntDone("R01_H01");
            SaveJoin.Stamp(cloud, "c1");
            var j = SaveJoin.Join(phone, cloud);
            Assert.AreEqual(900, j.wallet.coins);
            Assert.AreEqual(260, j.wallet.gems);
            Assert.AreEqual(2000, j.hunterXp);
            CollectionAssert.AreEquivalent(new[] { "R01_H01", "R01_H05" }, j.huntsDone);
            Assert.AreEqual(1000, j.createdUtc);         // the older farm: the day's missions go on as its own
        }

        [Test]
        public void ToolsAreCountedOnce()
        {
            var from = New();
            from.workshop.stock.Add(new StockData { id = "wind_checker", count = 5 });
            var (a, b) = Two(from);
            a.workshop.stock[0].count = 2;               // used three
            b.workshop.stock[0].count = 10;              // made five
            b.workshop.stock.Add(new StockData { id = "predator_call", count = 3 });
            SaveJoin.Stamp(b, "b1");
            var j = SaveJoin.Join(a, b);
            Assert.AreEqual(7, j.workshop.stock.Find(s => s.id == "wind_checker").count);
            Assert.AreEqual(3, j.workshop.stock.Find(s => s.id == "predator_call").count);
        }

        /// <summary>Two phones and the cloud, a hundred rounds: every coin that was earned or spent is counted once.</summary>
        [Test]
        public void ManyMeetingsNeverLoseOrDoubleACoin([NUnit.Framework.Range(1, 12)] int seed)
        {
            var rng = new System.Random(seed);
            string cloud = "";
            long truth = 5000, xp = 0;
            int ids = 0;
            var from = New(5000);
            var phones = new[] { from, null };

            void Meet(int i)
            {
                var problem = CloudText.Read(cloud, out var stored, out var id);
                if (problem == CloudText.Problem.None && !SaveJoin.Knows(phones[i], id)) phones[i] = SaveJoin.Join(phones[i], stored);
                string mine = "id" + ids++;
                SaveJoin.Stamp(phones[i], mine);
                if (rng.Next(6) == 0) return;            // it never got through, and the phone does not know that
                cloud = CloudText.Write(phones[i], mine);
            }

            cloud = CloudText.Write(Stamped(from, "first"), "first");
            phones[1] = Copy(from);
            for (int round = 0; round < 100; round++)
            {
                int i = rng.Next(2);
                for (int n = rng.Next(4); n > 0; n--)
                {
                    int earn = rng.Next(300), spend = rng.Next(80);
                    phones[i].wallet.coins += earn - spend;
                    phones[i].hunterXp += earn;
                    truth += earn - spend;
                    xp += earn;
                }
                Meet(i);
            }
            Meet(0); Meet(1); Meet(0); Meet(1); Meet(0); Meet(1); Meet(0);
            // the last of them got through with near certainty; compare once both agree
            CloudText.Read(cloud, out var last, out var lastId);
            foreach (var p in phones)
            {
                var j = SaveJoin.Knows(p, lastId) ? p : SaveJoin.Join(p, last);
                Assert.AreEqual(truth, j.wallet.coins);
                Assert.AreEqual(xp, j.hunterXp);
                Assert.LessOrEqual(j.cloud.marks.Count, SaveJoin.MaxMarks);
                Assert.LessOrEqual(j.cloud.grewFrom.Count, SaveJoin.MaxIds);
            }
        }

        static SaveData Stamped(SaveData d, string id) { SaveJoin.Stamp(d, id); return d; }

        /// <summary>A tablet lies in a drawer while the phone plays on for months: its last stored game is long gone from the
        /// phone's list of ids, and still nothing is counted twice.</summary>
        [Test]
        public void APhoneFromTheDrawerStillFindsWhatTheyShare()
        {
            var phone = New(1000);
            SaveJoin.Stamp(phone, "first");
            SaveJoin.Arrived(phone, "first");
            var tablet = Copy(phone);
            tablet.wallet.coins += 40;                   // one hunt without a connection, then the drawer
            for (int i = 0; i < 400; i++) { phone.wallet.coins += i % 2 == 0 ? 30 : -31; SaveJoin.Stamp(phone, "p" + i); }
            Assert.IsFalse(phone.cloud.grewFrom.Contains("first"));
            var j = SaveJoin.Join(tablet, phone);
            Assert.AreEqual(1000 - 200 + 40, j.wallet.coins);
        }

        /// <summary>The player deleted the stored game and another farm was stored instead: its games are no relatives.</summary>
        [Test]
        public void AnotherRowOfGamesHasNothingInCommon()
        {
            SaveData phone = New(900), other = New(200);
            other.MarkHuntDone("R01_H01");
            phone.MarkHuntDone("R01_H01");
            SaveJoin.Stamp(phone, "a1");
            SaveJoin.Arrived(phone, "a1");
            SaveJoin.Stamp(other, "b1");
            SaveJoin.Stamp(other, "b2");
            Assert.IsNull(SaveJoin.Common(phone, other));
            var j = SaveJoin.Join(phone, other);
            Assert.AreEqual(900, j.wallet.coins);
            Assert.AreEqual("b1", j.cloud.row);
            Assert.IsFalse(j.cloud.marks.Find(m => m.id == "a1").arrived);
        }

        // ---------- the farm ----------

        [Test]
        public void BuildingsKeepTheHigherLevel()
        {
            var (a, b) = Two(Played(New()));
            a.farm.Find("goat_pen").level = 4;
            b.farm.Find("fences").level = 3;
            b.farm.Find("fences").upgradeEndsUtc = 0;
            b.farm.buildings.Add(new BuildingData { id = "paddock", level = 1, upgradeStartedUtc = 5, upgradeEndsUtc = 50 });
            SaveJoin.Stamp(b, "b1");
            var f = SaveJoin.Join(a, b).farm;
            Assert.AreEqual(4, f.Find("goat_pen").level);
            Assert.AreEqual(3, f.Find("fences").level);
            Assert.IsFalse(f.Find("fences").Upgrading);  // the upgrade to 2 that still ran on the first phone is behind it
            Assert.IsTrue(f.Find("paddock").Upgrading);
        }

        [Test]
        public void TheSameIncomeIsNotPaidTwice()
        {
            var (a, b) = Two(Played(New()));
            a.farm.stored = 250; a.farm.countedToUtc = 200000;                            // waiting on the first phone
            b.farm.stored = 12; b.farm.countedToUtc = 201000; b.wallet.coins += 240;      // collected on the second
            SaveJoin.Stamp(b, "b1");
            var j = SaveJoin.Join(a, b);
            Assert.AreEqual(12, j.farm.stored, 1e-9);
            Assert.AreEqual(201000, j.farm.countedToUtc);

            // the phone that collected was looked at first: only counting both to one moment tells who collected last
            a.farm.stored = 0; a.farm.countedToUtc = 200000;                              // emptied a moment ago
            b.farm.stored = 260; b.farm.countedToUtc = 201000;                            // never collected
            void CountOn(FarmData f) { f.stored += (203600 - f.countedToUtc) * 100 / 3600.0; f.countedToUtc = 203600; }
            j = SaveJoin.Join(a, b, CountOn);
            Assert.AreEqual(100, j.farm.stored, 1e-6);                                    // an hour's income, not both storages
            Assert.AreEqual(203600, j.farm.countedToUtc);
            Assert.AreEqual(260, b.farm.stored, 1e-9);                                    // counted on copies
        }

        [Test]
        public void ANewPhoneGetsTheFarm()
        {
            var cloud = Played(New(700));
            SaveJoin.Stamp(cloud, "c1");
            var phone = New(800, 20, 999999);                                             // just installed
            var j = SaveJoin.Join(phone, cloud);
            Assert.AreEqual(700, j.wallet.coins);                                         // its start money is not added
            Assert.IsTrue(j.farm.started);
            Assert.AreEqual(2, j.farm.Find("goat_pen").level);
            Assert.AreEqual("Rex", j.dog.name);
            Assert.AreEqual("scope_6x", j.workshop.crafting);
            Assert.IsTrue(j.IsHuntDone("R01_H02"));
        }

        /// <summary>A player of the old game gets the reward once, on the farm that stays.</summary>
        [Test]
        public void TheVeteranRewardIsGivenOnce()
        {
            SaveData cloud = Played(New(700, 30)), phone = New(500, 220);                 // 200 of them are the reward
            phone.veteran.isVeteran = phone.veteran.rewardGiven = true;
            SaveJoin.Stamp(cloud, "c1");
            var j = SaveJoin.Join(phone, cloud);
            Assert.AreEqual(30, j.wallet.gems);
            Assert.IsTrue(j.veteran.isVeteran);
            Assert.IsFalse(j.veteran.rewardGiven);                                        // the farm gives it at its next start
            cloud.veteran.isVeteran = cloud.veteran.rewardGiven = true;
            j = SaveJoin.Join(phone, cloud);
            Assert.AreEqual(30, j.wallet.gems);
            Assert.IsTrue(j.veteran.rewardGiven);
        }

        // ---------- what there is only one of ----------

        [Test]
        public void ACollectedCraftIsNotMadeAgain()
        {
            var (a, b) = Two(Played(New()));
            b.Grant("scope_6x");
            b.workshop.crafting = ""; b.workshop.craftStartUtc = b.workshop.craftEndsUtc = 0; b.workshop.crafted = 1;
            SaveJoin.Stamp(b, "b1");
            Assert.AreEqual("", SaveJoin.Join(a, b).workshop.crafting);
        }

        [Test]
        public void APaidCraftIsNotLost()
        {
            var from = Played(New());
            from.workshop.crafting = ""; from.workshop.craftStartUtc = from.workshop.craftEndsUtc = 0;
            var (a, b) = Two(from);
            a.workshop.crafting = "cage_trap"; a.workshop.craftStartUtc = 100; a.workshop.craftEndsUtc = 9000;
            b.workshop.crafted = 3;                                                       // the other phone made other things
            SaveJoin.Stamp(b, "b1");
            var w = SaveJoin.Join(a, b).workshop;
            Assert.AreEqual("cage_trap", w.crafting);
            Assert.AreEqual(9000, w.craftEndsUtc);
            Assert.AreEqual(3, w.crafted);
        }

        [Test]
        public void TheCameraIsCollectedOnce()
        {
            var (a, b) = Two(Played(New()));
            b.trailCam.placed = false;
            b.trailCam.roll.Clear();
            b.trailCam.album.Add(new TrailPhoto { file = "cam_1.jpg", species = "fox" });
            a.trailCam.album.Add(new TrailPhoto { file = "mine.jpg", species = "wolf" });
            SaveJoin.Stamp(b, "b1");
            var cam = SaveJoin.Join(a, b).trailCam;
            Assert.IsFalse(cam.placed);
            Assert.AreEqual(1, cam.album.Count);                                          // the pictures on this phone
            Assert.AreEqual("mine.jpg", cam.album[0].file);
        }

        [Test]
        public void TheSameDaysMissionsAreJoined()
        {
            var (a, b) = Two(Played(New()));
            a.daily.missions.Add(new MissionData { id = "tracks5", progress = 2 });
            b.daily.missions.Add(new MissionData { id = "tracks5", progress = 5, claimed = true });
            a.daily.missions[0].claimed = true;
            SaveJoin.Stamp(b, "b1");
            var d = SaveJoin.Join(a, b).daily;
            Assert.IsTrue(d.missions.TrueForAll(x => x.claimed));
            Assert.AreEqual(5, d.missions[1].progress);
        }

        [Test]
        public void ARenamedDogKeepsTheNewName()
        {
            var (a, b) = Two(Played(New()));
            a.dog.name = "Sultan";                                                        // only this phone renamed it
            SaveJoin.Stamp(b, "b1");
            Assert.AreEqual("Sultan", SaveJoin.Join(a, b).dog.name);
            var (c, d) = Two(Played(New()));
            d.dog.name = "Moti";                                                          // only the other one did
            SaveJoin.Stamp(d, "d1");
            Assert.AreEqual("Moti", SaveJoin.Join(c, d).dog.name);
        }

        [Test]
        public void TheLoginLadderNeverSkipsADay()
        {
            var (a, b) = Two(Played(New()));
            a.login.claimed = 2; a.login.lastDay = 20261202;
            b.login.claimed = 2; b.login.lastDay = 20261203;                              // both took the second day's reward
            SaveJoin.Stamp(b, "b1");
            var l = SaveJoin.Join(a, b).login;
            Assert.AreEqual(2, l.claimed);
            Assert.AreEqual(20261203, l.lastDay);
        }

        // ---------- what was paid for ----------

        [Test]
        public void AnOrderGivenOnOnePhoneIsKnownOnBoth()
        {
            var (a, b) = Two(New());
            a.store.orders.Add("x1");
            b.store.orders.Add("y1");
            b.store.bought.Add("no_ads");
            b.entitlements.noAds = true;
            SaveJoin.Stamp(b, "b1");
            var j = SaveJoin.Join(a, b);
            CollectionAssert.AreEquivalent(new[] { "x1", "y1" }, j.store.orders);
            Assert.IsTrue(j.entitlements.noAds);
            CollectionAssert.Contains(j.store.bought, "no_ads");
        }

        [Test]
        public void ThePassAddsUpItsPointsAndKeepsPremium()
        {
            var (a, b) = Two(Played(New()));             // 60 points when they last met
            a.pass.season.points = 160;
            a.pass.season.freeTaken = 0b01;
            a.pass.season.premium = true;
            b.pass.season.points = 90;
            b.pass.season.freeTaken = 0b10;
            SaveJoin.Stamp(b, "b1");
            var s = SaveJoin.Join(a, b).pass.season;
            Assert.AreEqual(190, s.points);
            Assert.AreEqual(0b11, s.freeTaken);
            Assert.IsTrue(s.premium);
        }

        [Test]
        public void PremiumOfASeasonLeftBehindIsNotLost()
        {
            // bought on the first phone, while the second had already gone on to season 2
            var (a, b) = Two(Played(New()));
            a.pass.season.premium = true;
            b.pass.before = Copy(b).pass.season;
            b.pass.before.number = 7; b.pass.before.firstDay = 20270101;                  // not the season it was bought for
            b.pass.season = new PassSeasonData { number = 8, firstDay = 20270201, lastDay = 20270228, stepPoints = 100 };
            SaveJoin.Stamp(b, "b1");
            var j = SaveJoin.Join(a, b).pass;
            Assert.AreEqual(8, j.season.number);
            Assert.IsTrue(j.season.premium);
            Assert.AreEqual(0, j.premiumWaiting);
        }

        [Test]
        public void PremiumThatWasUsedIsNotGivenAgain()
        {
            var from = Played(New());
            from.pass.season.premium = true;             // both phones knew it
            var (a, b) = Two(from);
            b.pass.before = Copy(b).pass.season;
            b.pass.season = new PassSeasonData { number = 2, firstDay = 20270101, lastDay = 20270128, stepPoints = 100 };
            SaveJoin.Stamp(b, "b1");
            var j = SaveJoin.Join(a, b).pass;            // season 1 is the one before
            Assert.IsFalse(j.season.premium);
            Assert.AreEqual(0, j.premiumWaiting);
            b.pass.before = new PassSeasonData { number = 2, firstDay = 20270101, lastDay = 20270128 };
            b.pass.season = new PassSeasonData { number = 3, firstDay = 20270201, lastDay = 20270228, stepPoints = 100 };
            j = SaveJoin.Join(a, b).pass;                // and here long gone
            Assert.IsFalse(j.season.premium);
            Assert.AreEqual(0, j.premiumWaiting);
        }

        [Test]
        public void ASeasonThatIsOverIsFurtherThanTheSameOneRunning()
        {
            var (a, b) = Two(Played(New()));
            a.pass.before = a.pass.season;
            a.pass.season = new PassSeasonData();
            SaveJoin.Stamp(b, "b1");
            var j = SaveJoin.Join(a, b).pass;
            Assert.AreEqual(0, j.season.number);
            Assert.AreEqual(1, j.before.number);
        }

        // ---------- what belongs to the phone, and the inputs ----------

        [Test]
        public void PlannedAlertsStayThisPhones()
        {
            var (a, b) = Two(New());
            a.notify.plannedUtc.Add(111);
            b.notify.plannedUtc.Add(222);
            b.notify.asks = 2;
            SaveJoin.Stamp(b, "b1");
            var n = SaveJoin.Join(a, b).notify;
            CollectionAssert.AreEqual(new long[] { 111 }, n.plannedUtc);
            Assert.AreEqual(2, n.asks);
        }

        [Test]
        public void JoiningLeavesBothSavesAsTheyWere()
        {
            var (a, b) = Two(Played(New()));
            Week(b);
            SaveJoin.Stamp(b, "b1");
            string wasA = JsonUtility.ToJson(a), wasB = JsonUtility.ToJson(b);
            SaveJoin.Join(a, b);
            Assert.AreEqual(wasA, JsonUtility.ToJson(a));
            Assert.AreEqual(wasB, JsonUtility.ToJson(b));
        }

        // ---------- the ids ----------

        [Test]
        public void StoredGamesAreNumberedInTheirRow()
        {
            var d = New();
            SaveJoin.Stamp(d, "one");
            SaveJoin.Stamp(d, "two");
            Assert.AreEqual("one", d.cloud.row);
            Assert.AreEqual("two", d.cloud.marks[0].id);
            Assert.AreEqual(2, d.cloud.marks[0].number);
            Assert.IsTrue(SaveJoin.Knows(d, "one"));
        }

        /// <summary>A farm that moved to another account and back: what it stored there is not what the first account grew from.</summary>
        [Test]
        public void AFarmInAnotherAccountStartsARowOfItsOwn()
        {
            var phone = New(500);
            SaveJoin.Stamp(phone, "x1");
            SaveJoin.Arrived(phone, "x1");
            var other = Copy(phone);                     // a second phone stays with the first account
            SaveJoin.MoveTo(phone, "y");
            phone.wallet.coins += 100;
            SaveJoin.Stamp(phone, "y1");
            SaveJoin.Arrived(phone, "y1");
            Assert.AreEqual("y1", phone.cloud.row);
            other.wallet.coins += 10;
            SaveJoin.Stamp(other, "x2");
            SaveJoin.Stamp(other, "x3");
            Assert.AreEqual("x1", SaveJoin.Common(phone, other).id);
            Assert.AreEqual(610, SaveJoin.Join(phone, other).wallet.coins);
        }

        // ---------- the same progress ----------

        [Test]
        public void ThePrintLeavesOutWhatMovesByItself()
        {
            var d = Played(New());
            string was = SaveJoin.Print(d);
            d.farm.stored += 40; d.farm.countedToUtc += 900;
            d.ads.playSeconds += 60; d.ads.sessions++;
            d.saveCount += 7; d.savedUtc += 900;
            d.trailCam.album.Add(new TrailPhoto { file = "mine.jpg" });
            d.notify.plannedUtc.Add(5);
            SaveJoin.Stamp(d, "a");
            d.huntsDone.Reverse();
            Assert.AreEqual(was, SaveJoin.Print(d));
            d.wallet.coins++;
            Assert.AreNotEqual(was, SaveJoin.Print(d));
        }

        [Test]
        public void ThePlacesTwoPhonesMayMeetAtAreKept()
        {
            var d = New();
            SaveJoin.Stamp(d, "r0.1");
            SaveJoin.Stamp(d, "r0.2");
            SaveJoin.Arrived(d, "r0.2");
            Assert.AreEqual(1, d.cloud.marks.Count);                                      // nobody goes back before it
            for (int i = 0; i < 200; i++) SaveJoin.Stamp(d, "r" + (1 + i / 50) + "." + i);
            Assert.AreEqual(SaveJoin.MaxMarks, d.cloud.marks.Count);
            Assert.IsTrue(d.cloud.marks.Exists(m => m.id == "r0.2"));                     // the last one known to have arrived,
            Assert.IsTrue(d.cloud.marks.Exists(m => m.id == "r1.0"));                     // the one after it, which may have,
            Assert.AreEqual("r4.199", d.cloud.marks[0].id);                               // and the latest
            for (int i = 0; i < 300; i++) SaveJoin.Stamp(d, "more" + i + ".1");
            Assert.AreEqual(SaveJoin.MaxIds, d.cloud.grewFrom.Count);
        }

        [Test]
        public void TheLastGameOfARunStandsForAllBeforeIt()
        {
            var d = New();
            for (int i = 1; i <= 12; i++) SaveJoin.Stamp(d, "abc." + i);
            Assert.AreEqual(1, d.cloud.grewFrom.Count);
            Assert.IsTrue(SaveJoin.Knows(d, "abc.3"));
            Assert.IsTrue(SaveJoin.Knows(d, "abc.12"));
            Assert.IsFalse(SaveJoin.Knows(d, "abc.13"));
            Assert.IsFalse(SaveJoin.Knows(d, "ab.1"));
            var older = New();
            SaveJoin.Stamp(older, "abc.5");
            Assert.IsTrue(SaveJoin.Knows(SaveJoin.Join(older, d), "abc.12"));
            Assert.IsTrue(SaveJoin.Knows(SaveJoin.Join(d, older), "abc.12"));
        }

        // ---------- the stored text ----------

        [Test]
        public void AStoredGameReadsBack()
        {
            var d = Played(New());
            SaveJoin.Stamp(d, "abc");
            string text = CloudText.Write(d, "abc");
            StringAssert.StartsWith(CloudText.Start("abc"), text);
            Assert.AreEqual(CloudText.Problem.None, CloudText.Read(text, out var back, out var id));
            Assert.AreEqual("abc", id);
            Assert.AreEqual(JsonUtility.ToJson(d), JsonUtility.ToJson(back));
        }

        [Test]
        public void ADamagedOrNewerStoredGameIsNotTaken()
        {
            var d = Played(New());
            string text = CloudText.Write(d, "abc");
            Assert.AreEqual(CloudText.Problem.Empty, CloudText.Read("", out _, out _));
            Assert.AreEqual(CloudText.Problem.Damaged, CloudText.Read(text.Substring(0, text.Length - 9), out var none, out _));
            Assert.IsNull(none);
            Assert.AreEqual(CloudText.Problem.Damaged, CloudText.Read("something else\n{}", out _, out _));
            Assert.AreEqual(CloudText.Problem.Newer, CloudText.Read(text.Replace("FOTJC1", "FOTJC2"), out _, out _));
            d.version = SaveData.CurrentVersion + 1;
            Assert.AreEqual(CloudText.Problem.Newer, CloudText.Read(CloudText.Write(d, "abc"), out _, out _));
        }
    }

    static class SaveDataForTests
    {
        /// <summary>Fills what a hand-made save leaves out, as loading does.</summary>
        public static void FillNullsForTest(this SaveData d) => JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(SaveJoin.Copy(d)), d);
    }
}
