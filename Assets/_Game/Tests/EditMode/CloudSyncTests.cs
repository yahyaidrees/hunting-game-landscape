using System;
using System.Collections.Generic;
using System.Linq;
using Game.Cloud;
using Game.Save;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The cloud save (Phase 2 plan, M6): several phones, one server that behaves like Google's saved games.</summary>
    public sealed class CloudSyncTests
    {
        /// <summary>A phone with the game on it: its save on the "disk", its part of the service, and a clock.</summary>
        sealed class TestPhone : ICloudPhone
        {
            public readonly StandInCloud.Server server;
            public readonly StandInCloud.Phone service = new StandInCloud.Phone();
            public StandInCloud cloud;
            public CloudSync sync;
            public CloudNotes notes = new CloudNotes();
            public SaveData save;
            string disk, notesOnDisk;
            readonly Queue<Action> answers = new Queue<Action>();
            readonly bool atOnce;

            public bool calm = true, diskFull;
            public double time = 1000;
            public int replaced, restoredTimes;
            public readonly List<string> log = new List<string>();

            public TestPhone(StandInCloud.Server server, SaveData save, bool atOnce = true)
            {
                this.server = server; this.save = save; this.atOnce = atOnce;
                Write();
                Start();
            }

            void Start()
            {
                cloud = new StandInCloud(server, service, a => { if (atOnce) a(); else answers.Enqueue(a); });
                sync = new CloudSync(cloud, this, notes);
            }

            /// <summary>Android ends the app: what was on the disk is there, answers on their way are lost.</summary>
            public void Restart()
            {
                answers.Clear();
                save = JsonUtility.FromJson<SaveData>(disk);
                notes = notesOnDisk == null ? new CloudNotes() : JsonUtility.FromJson<CloudNotes>(notesOnDisk);
                time += 5;
                Start();
            }

            public bool Pump() { if (answers.Count == 0) return false; answers.Dequeue()(); return true; }

            /// <summary>The farm stays open for a while.</summary>
            public void Wait(double seconds)
            {
                for (double t = 0; t < seconds; t += 10) { time += 10; sync.Tick(); while (Pump()) { } }
            }

            public void Earn(int coins) { save.wallet.coins += coins; if (coins > 0) save.hunterXp += coins; Write(); }
            public void Win(string hunt) { save.MarkHuntDone(hunt); Write(); }

            public SaveData Save => save;
            public bool MayReplace => calm;
            public long Now => (long)time;
            public double Seconds => time;
            public bool Write() { if (diskFull) return false; save.saveCount++; disk = JsonUtility.ToJson(save); sync?.Written(); return true; }
            public bool Replace(SaveData joined, bool restored) { if (diskFull) return false; save = joined; replaced++; if (restored) restoredTimes++; return Write(); }
            public void CountOn(FarmData farm) { }
            public CloudPage Page(SaveData d, string text) => new CloudPage { text = text, description = "test" };
            public void Keep(CloudNotes n) => notesOnDisk = JsonUtility.ToJson(n);
            public void Log(string evt, params (string, object)[] values) => log.Add(evt);
        }

        static SaveData Farm(int coins = 5000)
        {
            var d = new SaveData { createdUtc = 1000 };
            d.wallet.startGiven = true;
            d.wallet.coins = coins;
            d.MarkHuntDone("R01_H01");
            d.farm.started = true;
            d.farm.startedUtc = 1000;
            return SaveJoin.Copy(d);
        }

        static SaveData NewInstall()
        {
            var d = new SaveData { createdUtc = 9000 };
            d.wallet.startGiven = true;
            d.wallet.coins = 500;
            return SaveJoin.Copy(d);
        }

        static string Stored(TestPhone p) => p.server.Of(p.service.account).text;
        static int Versions(TestPhone p) => p.server.Of(p.service.account).version;

        static SaveData Read(TestPhone p)
        {
            Assert.AreEqual(CloudText.Problem.None, CloudText.Read(Stored(p), out var d, out _));
            return d;
        }

        // ---------- one phone, then a second ----------

        [Test]
        public void AFarmIsStoredAndCameToANewPhone()
        {
            var server = new StandInCloud.Server();
            var old = new TestPhone(server, Farm(4200));
            old.sync.Connect(false);
            Assert.AreEqual(CloudState.On, old.sync.State);
            Assert.AreEqual(4200, Read(old).wallet.coins);
            Assert.IsTrue(old.save.cloud.marks[0].arrived);

            var fresh = new TestPhone(server, NewInstall());
            fresh.sync.Connect(false);
            Assert.AreEqual(1, fresh.restoredTimes);
            Assert.AreEqual(4200, fresh.save.wallet.coins);
            Assert.IsTrue(fresh.save.IsHuntDone("R01_H01"));
            Assert.AreEqual(1, Versions(old), "the new phone had nothing to add, so it stored nothing");

            old.Wait(600); fresh.Wait(600);
            Assert.AreEqual(1, Versions(old), "nothing has changed");
            Assert.AreEqual(0, old.replaced);
        }

        [Test]
        public void ANewInstallStoresNothing()
        {
            var p = new TestPhone(new StandInCloud.Server(), NewInstall());
            p.sync.Connect(false);
            Assert.AreEqual(CloudState.On, p.sync.State);
            Assert.IsTrue(p.sync.Settled);
            p.Wait(600);
            Assert.AreEqual(0, Versions(p));
            p.Win("R01_H01");
            p.Wait(100);
            Assert.AreEqual(1, Versions(p));
        }

        [Test]
        public void ChangesAreStoredAfterAWhileAndOnTheWayOut()
        {
            var p = new TestPhone(new StandInCloud.Server(), Farm());
            p.sync.Connect(false);
            p.Earn(100);
            p.Wait(50);
            Assert.AreEqual(5000, Read(p).wallet.coins);
            p.Wait(60);
            Assert.AreEqual(5100, Read(p).wallet.coins);
            p.Earn(7);
            p.sync.Leaving();
            Assert.AreEqual(5107, Read(p).wallet.coins);
            int was = Versions(p);
            p.sync.Leaving();
            p.Wait(200);
            Assert.AreEqual(was, Versions(p));
        }

        // ---------- two phones ----------

        static (TestPhone a, TestPhone b) Two()
        {
            var server = new StandInCloud.Server();
            var a = new TestPhone(server, Farm());
            a.sync.Connect(false);
            var b = new TestPhone(server, NewInstall());
            b.sync.Connect(false);
            return (a, b);
        }

        [Test]
        public void WhatTheOtherPhoneDidWaitsForACalmMoment()
        {
            var (a, b) = Two();
            b.Earn(300); b.Win("R01_H02"); b.Wait(100);
            a.calm = false;
            a.sync.LookAgain();
            a.Wait(20);
            Assert.IsTrue(a.sync.NewsWaiting);
            Assert.AreEqual(5000, a.save.wallet.coins);
            a.Earn(5);                                   // and the player goes on meanwhile
            a.calm = true;
            a.Wait(20);
            Assert.IsFalse(a.sync.NewsWaiting);
            Assert.AreEqual(5305, a.save.wallet.coins);
            Assert.IsTrue(a.save.IsHuntDone("R01_H02"));
            Assert.AreEqual(5305, Read(a).wallet.coins);
        }

        [Test]
        public void TwoPhonesStoringAtOnceLoseNothing()
        {
            var (a, b) = Two();
            a.Earn(100); b.Earn(-40);
            b.Win("R01_H02");
            a.cloud.InBetween = () => b.sync.Now();      // the other phone is faster by a moment
            a.sync.Now();
            Assert.IsTrue(a.notes.waiting, "it could not take its place on the server");
            Assert.AreEqual(4960, Read(a).wallet.coins);
            a.Wait(100);
            Assert.AreEqual(5060, a.save.wallet.coins, "both were found, and joined");
            Assert.AreEqual(5060, Read(a).wallet.coins);
            b.sync.LookAgain(); b.Wait(10);
            Assert.AreEqual(5060, b.save.wallet.coins);
            int was = Versions(a);
            a.Wait(900); b.Wait(900);
            Assert.AreEqual(was, Versions(a), "both have the same farm: neither stores it again");
        }

        [Test]
        public void DaysWithoutAConnectionAreAddedUp()
        {
            var (a, b) = Two();
            a.service.online = b.service.online = false;
            a.Earn(100); a.Win("R01_H02"); a.Wait(100);
            Assert.IsTrue(a.notes.waiting);
            b.Earn(250); b.Win("R01_H03"); b.Wait(100);
            a.Earn(1); a.Wait(100);
            a.service.online = true; a.Wait(400);
            Assert.IsFalse(a.notes.waiting);
            Assert.AreEqual(5101, Read(a).wallet.coins);
            b.service.online = true; b.Wait(400);        // both changed: the service gives both, the game joins them
            Assert.AreEqual(5351, b.save.wallet.coins);
            Assert.IsTrue(b.save.IsHuntDone("R01_H02"));
            a.Wait(400);
            Assert.AreEqual(5351, a.save.wallet.coins);
            Assert.IsTrue(a.save.IsHuntDone("R01_H03"));
        }

        [Test]
        public void AGameOnItsWayIsAskedAfterSoon()
        {
            var p = new TestPhone(new StandInCloud.Server(), Farm());
            p.cloud.SendsLater = true;
            p.sync.Connect(false);
            Assert.IsTrue(p.notes.waiting, "stored on the phone, not known to have arrived");
            p.Wait(20);
            Assert.IsFalse(p.notes.waiting, "it has arrived meanwhile");
            Assert.AreEqual(1, Versions(p), "nothing was stored again for it");

            p.service.online = false;
            p.Earn(50);
            p.Wait(100);
            Assert.IsTrue(p.notes.waiting);
            p.Wait(100);
            Assert.IsTrue(p.notes.waiting, "still no connection");
            p.service.online = true;
            p.Wait(100);
            Assert.IsFalse(p.notes.waiting);
            Assert.AreEqual(5050, Read(p).wallet.coins);
            Assert.AreEqual(2, Versions(p));
        }

        [Test]
        public void OnTheWayOutItNeverWritesOverWhatItHasNotSeen()
        {
            var (a, b) = Two();
            b.Earn(500); b.Wait(100);
            a.Earn(20);
            a.sync.Leaving();
            Assert.AreEqual(5500, Read(a).wallet.coins);
            a.Wait(20);                                  // back again
            Assert.AreEqual(5520, a.save.wallet.coins);
            Assert.AreEqual(5520, Read(a).wallet.coins);
        }

        [Test]
        public void AnAppThatWasEndedKnowsItsOwnGameAgain()
        {
            var p = new TestPhone(new StandInCloud.Server(), Farm());
            p.sync.Connect(false);
            p.Earn(80);
            p.cloud.LoseAnswer = true;
            p.sync.Now();
            Assert.IsTrue(p.sync.Busy);
            p.Restart();
            p.Earn(-30);
            p.sync.Connect(false);
            Assert.AreEqual(5050, p.save.wallet.coins);
            Assert.AreEqual(5050, Read(p).wallet.coins);
            Assert.AreEqual(0, p.replaced);
        }

        // ---------- what must not happen ----------

        [Test]
        public void AFarmOfAnotherAccountIsLeftAlone()
        {
            var server = new StandInCloud.Server();
            var p = new TestPhone(server, Farm(900));
            p.sync.Connect(false);
            var brother = new TestPhone(server, Farm(40));
            brother.service.account = "player-2";
            brother.Win("R01_H05");
            brother.sync.Connect(false);

            p.service.account = "player-2";
            p.Restart();
            p.sync.Connect(false);
            Assert.AreEqual(CloudState.OtherAccount, p.sync.State);
            p.Earn(1);
            p.Wait(600);
            p.sync.Leaving();
            Assert.AreEqual(40, Read(p).wallet.coins);
            Assert.IsFalse(p.save.IsHuntDone("R01_H05"));

            p.sync.MoveHere();                           // the player says so: one farm of both
            Assert.AreEqual(CloudState.On, p.sync.State);
            Assert.IsTrue(p.save.IsHuntDone("R01_H05"));
            Assert.AreEqual(901, Read(p).wallet.coins);
            Assert.AreEqual(900, server.Of("player-1").text == "" ? 0 : ReadText(server.Of("player-1").text).wallet.coins);
        }

        static SaveData ReadText(string text) { CloudText.Read(text, out var d, out _); return d; }

        [Test]
        public void ANewerGamesFarmIsNotTouched()
        {
            var p = new TestPhone(new StandInCloud.Server(), Farm());
            var newer = Farm(1);
            newer.version = SaveData.CurrentVersion + 1;
            string text = CloudText.Write(newer, "n");
            p.cloud.OtherPhoneStores(text);
            p.sync.Connect(false);
            Assert.AreEqual(CloudState.NewerGame, p.sync.State);
            p.Earn(5); p.Wait(600); p.sync.Leaving();
            Assert.AreEqual(text, Stored(p));
        }

        [Test]
        public void ADamagedStoredGameIsReplaced()
        {
            var p = new TestPhone(new StandInCloud.Server(), Farm());
            p.cloud.OtherPhoneStores("FOTJC1 x 0000\n{ not this");
            p.sync.Connect(false);
            Assert.AreEqual(5000, Read(p).wallet.coins);
            CollectionAssert.Contains(p.log, "cloud_damaged");

            var fresh = new TestPhone(p.server, NewInstall());
            fresh.cloud.OtherPhoneStores("rubbish");
            int was = Versions(p);
            fresh.sync.Connect(false);
            Assert.AreEqual(was, Versions(p), "a new install has nothing to put in its place");
        }

        [Test]
        public void AFullDiskStoresNothing()
        {
            var p = new TestPhone(new StandInCloud.Server(), Farm());
            p.diskFull = true;
            p.sync.Connect(false);
            Assert.AreEqual(0, Versions(p));
            Assert.AreEqual(CloudErrors.NotWritten, p.sync.Problem);
            p.diskFull = false;
            p.Wait(30);
            Assert.AreEqual(1, Versions(p));
            Assert.AreEqual("", p.sync.Problem);
        }

        [Test]
        public void NoAnswerIsTriedAgain()
        {
            var p = new TestPhone(new StandInCloud.Server(), Farm(), false);
            p.sync.Connect(false);
            p.time += 61; p.sync.Tick();                 // it never comes
            Assert.AreEqual(CloudState.Off, p.sync.State);
            Assert.AreEqual(CloudErrors.TimedOut, p.sync.Problem);
            p.Pump();                                    // and now it does: too late
            Assert.AreEqual(CloudState.Off, p.sync.State);
            p.sync.Connect(false); p.Pump(); p.Pump(); p.Pump();
            Assert.AreEqual(1, Versions(p));
        }

        [Test]
        public void SignedOutIsNoProblem()
        {
            var p = new TestPhone(new StandInCloud.Server(), Farm());
            p.service.signedIn = false;
            p.sync.Connect(false);
            Assert.AreEqual(CloudState.Off, p.sync.State);
            Assert.AreEqual("", p.sync.Problem);
            p.sync.Connect(true);
            Assert.AreEqual(CloudState.On, p.sync.State);
            Assert.AreEqual("Test Hunter", p.notes.player);
        }

        [Test]
        public void TurnedOffItNeitherStoresNorListens()
        {
            var p = new TestPhone(new StandInCloud.Server(), Farm(), false);
            p.sync.Connect(false);
            p.Pump();                                    // signed in, and looking
            p.sync.TurnOff();
            while (p.Pump()) { }
            p.Earn(5); p.Wait(600); p.sync.Leaving();
            Assert.AreEqual(CloudState.Off, p.sync.State);
            Assert.AreEqual(0, Versions(p));
        }

        [Test]
        public void TheSaveHoldsNoAccountNumber()
        {
            var p = new TestPhone(new StandInCloud.Server(), Farm());
            p.service.account = "g123456789012345";
            p.sync.Connect(false);
            Assert.AreEqual(CloudSync.Code("g123456789012345"), p.save.cloud.owner);
            Assert.AreNotEqual("", p.save.cloud.owner);
            StringAssert.DoesNotContain("g123456789012345", Stored(p));
            StringAssert.DoesNotContain("Test Hunter", Stored(p));
        }

        // ---------- all of it at once ----------

        /// <summary>Three phones of one player, two thousand random steps: hunts, purchases, no connection, apps ended in the
        /// middle, answers that never come, two storing in the same moment. In the end all three have the same farm, and
        /// every coin was counted exactly once.</summary>
        [Test]
        public void ThreePhonesAndABadConnection([NUnit.Framework.Range(1, 15)] int seed)
        {
            var rng = new System.Random(seed);
            var server = new StandInCloud.Server();
            var phones = new[] { new TestPhone(server, Farm(100000), false), new TestPhone(server, NewInstall(), false), new TestPhone(server, NewInstall(), false) };
            foreach (var p in phones) { p.sync.Connect(false); p.Wait(20); }
            foreach (var p in phones) Assert.AreEqual(100000, p.save.wallet.coins);

            long coins = 100000, xp = 0;
            var hunts = new HashSet<string> { "R01_H01" };
            for (int step = 0; step < 2000; step++)
            {
                var p = phones[rng.Next(3)];
                switch (rng.Next(12))
                {
                    case 0: case 1:
                        int n = rng.Next(-60, 200);
                        p.Earn(n); coins += n; xp += Math.Max(0, n);
                        break;
                    case 2:
                        string hunt = "R0" + rng.Next(1, 9) + "_H" + rng.Next(10, 99);
                        p.Win(hunt); hunts.Add(hunt);
                        break;
                    case 3: p.service.online = rng.Next(3) > 0; break;
                    case 4: p.calm = rng.Next(3) > 0; break;
                    case 5: p.sync.Leaving(); break;
                    case 6: if (rng.Next(4) == 0) { p.Restart(); p.sync.Connect(false); } break;
                    case 7: if (rng.Next(6) == 0) p.cloud.LoseAnswer = true; break;
                    case 8: if (p.sync.State == CloudState.Off) p.sync.Connect(false); break;
                    default: p.time += rng.Next(5, 80); p.sync.Tick(); p.Pump(); break;
                }
            }

            foreach (var p in phones) { p.service.online = p.calm = true; p.cloud.LoseAnswer = false; if (p.sync.State == CloudState.Off) p.sync.Connect(false); }
            for (int i = 0; i < 4; i++) foreach (var p in phones) { p.sync.LookAgain(); p.Wait(500); }
            int versions = Versions(phones[0]), replaced = phones.Sum(p => p.replaced);
            foreach (var p in phones)
            {
                Assert.AreEqual(coins, p.save.wallet.coins);
                Assert.AreEqual(xp, p.save.hunterXp);
                CollectionAssert.AreEquivalent(hunts, p.save.huntsDone);
                Assert.AreEqual(SaveJoin.Print(phones[0].save), SaveJoin.Print(p.save));
            }
            Assert.AreEqual(coins, Read(phones[0]).wallet.coins);

            foreach (var p in phones) p.Wait(1000);      // and now it is quiet
            Assert.AreEqual(versions, Versions(phones[0]));
            Assert.AreEqual(replaced, phones.Sum(p => p.replaced));
            Assert.Less(Stored(phones[0]).Length, 60000);
        }
    }
}
