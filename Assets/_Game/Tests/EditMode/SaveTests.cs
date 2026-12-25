using System.Collections.Generic;
using System.IO;
using Game.Economy;
using Game.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>The save file, the PlayerPrefs import and the wallet's once-only grants (Phase 2 plan, M1).</summary>
    public sealed class SaveTests
    {
        sealed class FakePrefs : IPrefsReader
        {
            readonly Dictionary<string, int> values = new Dictionary<string, int>();
            public FakePrefs Set(string key, int value) { values[key] = value; return this; }
            public bool HasKey(string key) => values.ContainsKey(key);
            public int GetInt(string key, int fallback) => values.TryGetValue(key, out var v) ? v : fallback;
        }

        string dir, path;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "fotj-save-tests-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            path = Path.Combine(dir, SaveGame.FileName);
            SaveGame.UsePath(path);
        }

        [TearDown]
        public void TearDown()
        {
            SaveGame.UsePath(null);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        // ---------- the file ----------

        [Test]
        public void File_RoundTrips_AndKeepsTheOldCopyAsBackup()
        {
            SaveFile.Write(path, "{\"a\":1}");
            SaveFile.Write(path, "{\"a\":2}");
            Assert.IsTrue(SaveFile.TryRead(path, out var json, out var source, out var damaged));
            Assert.AreEqual("{\"a\":2}", json);
            Assert.AreEqual(SaveFile.Source.Main, source);
            Assert.IsNull(damaged);
            StringAssert.Contains("{\"a\":1}", File.ReadAllText(SaveFile.BackupPath(path)));
            Assert.IsFalse(File.Exists(path + ".tmp"));
        }

        [Test]
        public void File_CutOff_FallsBackToTheBackup()
        {
            SaveFile.Write(path, "{\"a\":1}");
            SaveFile.Write(path, "{\"a\":2,\"long\":\"enough to cut\"}");
            var text = File.ReadAllText(path);
            File.WriteAllText(path, text.Substring(0, text.Length - 10));   // the battery died mid-write

            Assert.IsTrue(SaveFile.TryRead(path, out var json, out var source, out var damaged));
            Assert.AreEqual("{\"a\":1}", json);
            Assert.AreEqual(SaveFile.Source.Backup, source);
            Assert.AreEqual(path, damaged);
        }

        [Test]
        public void File_Missing_ReadsNothing()
        {
            Assert.IsFalse(SaveFile.TryRead(path, out _, out var source, out var damaged));
            Assert.AreEqual(SaveFile.Source.None, source);
            Assert.IsNull(damaged);
        }

        // ---------- the save ----------

        [Test]
        public void NewPlayer_GetsAFreshSave_WrittenToDisk()
        {
            SaveGame.Load(new FakePrefs());
            Assert.IsTrue(SaveGame.CreatedThisLaunch);
            Assert.IsFalse(SaveGame.Data.veteran.isVeteran);
            Assert.IsTrue(File.Exists(path));
        }

        [Test]
        public void Save_SurvivesARestart()
        {
            SaveGame.Load(new FakePrefs());
            SaveGame.Data.wallet.coins = 250;
            SaveGame.Data.MarkHuntDone("R01_H01");
            SaveGame.Save();

            SaveGame.UsePath(path);   // the app is closed and opened again
            SaveGame.Load(new FakePrefs().Set("Coins", 9999));   // keys found now must not matter: the save exists
            Assert.IsFalse(SaveGame.CreatedThisLaunch);
            Assert.AreEqual(250, SaveGame.Data.wallet.coins);
            Assert.IsTrue(SaveGame.Data.IsHuntDone("R01_H01"));
            Assert.IsFalse(SaveGame.Data.veteran.isVeteran);
        }

        [Test]
        public void PlaytestProgress_IsImportedFromPlayerPrefs()
        {
            SaveGame.Load(new FakePrefs().Set("intro_seen", 1).Set("raid_seen", 1).Set("hunt_done_R01_H01", 1));
            var d = SaveGame.Data;
            Assert.IsTrue(d.story.introSeen);
            Assert.IsTrue(d.story.raidSeen);
            Assert.IsTrue(d.IsHuntDone("R01_H01"));
            Assert.IsFalse(d.IsHuntDone("R01_H02"));
            Assert.IsFalse(d.veteran.isVeteran, "the relaunch's own keys do not make a veteran");
        }

        [Test]
        public void OldGamePlayer_IsAVeteran_WithTheirPurchasesHonoured()
        {
            SaveGame.Load(new FakePrefs().Set("Coins", 1200).Set("ShowAds", 0).Set("BuyEverything", 1));
            var d = SaveGame.Data;
            Assert.IsTrue(d.veteran.isVeteran);
            Assert.AreEqual(1200, d.veteran.oldCoins);
            Assert.IsTrue(d.entitlements.noAds);
            Assert.IsTrue(d.entitlements.unlockAll);
        }

        [Test]
        public void OldGamePlayer_WhoDidNotBuy_KeepsAds()
        {
            SaveGame.Load(new FakePrefs().Set("levelno", 4).Set("ShowAds", 1));
            Assert.IsTrue(SaveGame.Data.veteran.isVeteran);
            Assert.IsFalse(SaveGame.Data.entitlements.noAds);
            Assert.IsFalse(SaveGame.Data.entitlements.unlockAll);
        }

        [Test]
        public void SaveFromANewerBuild_IsReadButNeverOverwritten()
        {
            var newer = new SaveData { version = SaveData.CurrentVersion + 1 };
            newer.wallet.gems = 7;
            SaveFile.Write(path, UnityEngine.JsonUtility.ToJson(newer));
            var before = File.ReadAllText(path);

            SaveGame.Load(new FakePrefs());
            Assert.AreEqual(7, SaveGame.Data.wallet.gems);
            SaveGame.Data.wallet.gems = 0;
            SaveGame.Save();
            Assert.AreEqual(before, File.ReadAllText(path));
        }

        [Test]
        public void DamagedSave_ComesBackFromTheBackup()
        {
            SaveGame.Load(new FakePrefs());
            SaveGame.Data.wallet.coins = 100;
            SaveGame.Save();
            SaveGame.Data.wallet.coins = 300;
            SaveGame.Save();
            File.WriteAllText(path, "garbage");

            SaveGame.UsePath(path);
            SaveGame.Load(new FakePrefs());
            Assert.IsFalse(SaveGame.CreatedThisLaunch);
            Assert.AreEqual(100, SaveGame.Data.wallet.coins);
            Assert.AreEqual(1, Directory.GetFiles(dir, "save-damaged-*.json").Length, "the damaged file is kept for support");
        }

        // ---------- the wallet ----------

        [Test]
        public void VeteranReward_IsGivenOnce()
        {
            SaveGame.Load(new FakePrefs().Set("Coins", 50));
            Wallet.GiveOnceGrants();
            Wallet.GiveOnceGrants();
            Assert.AreEqual(EconomyValues.VeteranGems, Wallet.Get(Currency.Gems));
            Assert.IsTrue(SaveGame.Data.Owns(EconomyValues.VeteranSkin));

            SaveGame.UsePath(path);
            SaveGame.Load(new FakePrefs().Set("Coins", 50));
            Wallet.GiveOnceGrants();
            Assert.AreEqual(EconomyValues.VeteranGems, Wallet.Get(Currency.Gems), "not again after a restart");
        }

        /// <summary>The veteran's rifle comes straight into the hands; the starting rifle chosen afterwards stays chosen.</summary>
        [Test]
        public void VeteransRifle_IsCarriedFromTheFirstHunt()
        {
            SaveGame.Load(new FakePrefs().Set("Coins", 50));
            Wallet.GiveOnceGrants();
            Assert.AreEqual(EconomyValues.VeteranSkin, SaveGame.Data.huntWeapon);

            SaveGame.Data.huntWeapon = "";   // the briefing's gun button: back to the starting rifle
            SaveGame.Save();
            SaveGame.UsePath(path);
            SaveGame.Load(new FakePrefs().Set("Coins", 50));
            Wallet.GiveOnceGrants();
            Assert.AreEqual("", SaveGame.Data.huntWeapon);
        }

        [Test]
        public void VeteransRifle_DoesNotReplaceAChosenGun()
        {
            SaveGame.Load(new FakePrefs().Set("Coins", 50));
            SaveGame.Data.Grant("weapon_bolt_rifle");
            SaveGame.Data.huntWeapon = "weapon_bolt_rifle";
            Wallet.GiveOnceGrants();
            Assert.IsTrue(SaveGame.Data.Owns(EconomyValues.VeteranSkin));
            Assert.AreEqual("weapon_bolt_rifle", SaveGame.Data.huntWeapon);
        }

        [Test]
        public void NewPlayer_GetsNoVeteransRifle()
        {
            SaveGame.Load(new FakePrefs());
            Wallet.GiveOnceGrants();
            Assert.IsFalse(SaveGame.Data.Owns(EconomyValues.VeteranSkin));
            Assert.IsTrue(string.IsNullOrEmpty(SaveGame.Data.huntWeapon));
        }

        [Test]
        public void Wallet_SpendsOnlyWhatIsThere()
        {
            SaveGame.Load(new FakePrefs());
            Wallet.Add(Currency.Coins, 120, "test");
            Assert.IsFalse(Wallet.TrySpend(Currency.Coins, 200, "too_much"));
            Assert.IsTrue(Wallet.TrySpend(Currency.Coins, 100, "fence"));
            Assert.AreEqual(20, Wallet.Get(Currency.Coins));

            SaveGame.UsePath(path);
            SaveGame.Load(new FakePrefs());
            Assert.AreEqual(20, Wallet.Get(Currency.Coins), "every change is on disk at once");
        }

        [Test]
        public void HuntReward_FollowsThePlanValues()
        {
            Assert.AreEqual((0, 0), EconomyValues.HuntReward(false, 3));
            var zero = EconomyValues.HuntReward(true, 0);
            var three = EconomyValues.HuntReward(true, 3);
            Assert.AreEqual(EconomyValues.HuntCoins, zero.coins);
            Assert.AreEqual(EconomyValues.HuntCoins + 3 * EconomyValues.HuntCoinsPerStar, three.coins);
            Assert.AreEqual(EconomyValues.HuntMaterialsMin, zero.materials);
            Assert.AreEqual(EconomyValues.HuntMaterialsMax, three.materials);
        }
    }
}
