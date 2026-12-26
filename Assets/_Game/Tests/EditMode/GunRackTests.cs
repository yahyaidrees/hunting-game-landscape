using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Economy;
using Game.Hunt;
using Game.Save;
using Game.UI;
using Game.Weapons;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests
{
    /// <summary>The gun rack (2026-12-25): what a gun is to the player, buying and taking one, the bars that compare two guns,
    /// and that the rack as built shows only guns that can be carried.</summary>
    public sealed class GunRackTests
    {
        /// <summary>An id some hunter level opens (3), for a gun made up here.</summary>
        const string LevelThree = "scope_6x";

        string dir;
        WeaponDefinition starter, forSale, reward, thanks;
        WeaponDefinition[] guns;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "fotj-gun-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveGame.UsePath(Path.Combine(dir, SaveGame.FileName));
            starter = Gun("", 0);
            forSale = Gun(LevelThree, 1000);
            reward = Gun("gun_from_the_ladder", 0);
            thanks = Gun("gun_for_veterans", 0);
            thanks.ownersOnly = true;
            guns = new[] { starter, thanks, reward, forSale };
        }

        [TearDown]
        public void TearDown()
        {
            SaveGame.UsePath(null);
            foreach (var g in guns) Object.DestroyImmediate(g);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        static WeaponDefinition Gun(string id, int coins)
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            w.itemId = w.name = id;
            w.coins = coins;
            return w;
        }

        static void Has(int coins, int level)
        {
            SaveGame.Data.wallet = new WalletData { coins = coins };
            SaveGame.Data.hunterXp = (int)Progression.HunterCurve.Start(level);
            Assert.AreEqual(level, Progression.HunterLevel);
        }

        GunState State(WeaponDefinition w) => Guns.StateOf(SaveGame.Data, w, Guns.InHand(SaveGame.Data, guns), Progression.HunterLevel);

        // ---------- the rules ----------

        [Test]
        public void ANewHunterHasTheStartingRifleAndSeesWhatIsToCome()
        {
            Has(500, 1);
            Assert.AreSame(starter, Guns.InHand(SaveGame.Data, guns));
            Assert.AreEqual(GunState.InHand, State(starter));
            Assert.AreEqual(GunState.Elsewhere, State(reward));
            Assert.AreEqual(GunState.LevelLow, State(forSale));
            Assert.AreEqual(3, Guns.Level(forSale));
            CollectionAssert.AreEqual(new[] { starter, reward, forSale }, Guns.OnRack(SaveGame.Data, guns), "a thank-you is shown only to those who have it");
            SaveGame.Data.Grant(thanks.itemId);
            CollectionAssert.AreEqual(guns, Guns.OnRack(SaveGame.Data, guns));
        }

        [Test]
        public void AGunIsBoughtOnceAtItsLevelForItsPriceAndGoesAlong()
        {
            var taken = new List<WeaponDefinition>();
            Guns.Taken += taken.Add;
            try
            {
                Has(5000, 2);
                Assert.IsFalse(Guns.Buy(forSale), "the level is too low");
                Has(999, 3);
                Assert.AreEqual(GunState.ForSale, State(forSale));
                Assert.IsFalse(Guns.Buy(forSale), "a coin short");
                Assert.AreEqual(999, Wallet.Get(Currency.Coins));
                Assert.IsEmpty(taken);

                Has(1500, 3);
                Assert.IsTrue(Guns.Buy(forSale));
                Assert.AreEqual(500, Wallet.Get(Currency.Coins));
                Assert.AreEqual(GunState.InHand, State(forSale));
                Assert.AreEqual(GunState.Owned, State(starter));
                CollectionAssert.AreEqual(new[] { forSale }, taken);

                Has(5000, 3);
                Assert.IsFalse(Guns.Buy(forSale), "it is the player's already");
                Assert.IsFalse(Guns.Buy(reward), "not for sale");
                Assert.IsFalse(Guns.Buy(starter));
                Assert.AreEqual(5000, Wallet.Get(Currency.Coins));

                SaveGame.UsePath(SaveGame.FilePath);   // read again from the file: it was all saved
                Assert.IsTrue(SaveGame.Data.Owns(forSale.itemId));
                Assert.AreSame(forSale, Guns.InHand(SaveGame.Data, guns));
            }
            finally { Guns.Taken -= taken.Add; }
        }

        [Test]
        public void OnlyAnOwnedGunIsTakenAlong()
        {
            Has(0, 5);
            Assert.IsFalse(Guns.Take(reward));
            Assert.AreSame(starter, Guns.InHand(SaveGame.Data, guns));
            SaveGame.Data.Grant(reward.itemId);
            Assert.IsTrue(Guns.Take(reward));
            Assert.AreSame(reward, Guns.InHand(SaveGame.Data, guns));
            Assert.IsTrue(Guns.Take(starter));
            Assert.AreEqual("", SaveGame.Data.huntWeapon);
        }

        [Test]
        public void TheBadgeShowsAGunUntilItWasLookedAt()
        {
            bool News() => Guns.News(SaveGame.Data, guns, Progression.HunterLevel, Wallet.Get(Currency.Coins));
            void Look() => Guns.MarkSeen(SaveGame.Data, guns, Progression.HunterLevel, Wallet.Get(Currency.Coins));
            Has(999, 3);
            Assert.IsFalse(News(), "not enough coins yet");
            Look();
            Has(1000, 3);
            Assert.IsTrue(News(), "a look before it could be bought does not count");
            Look();
            Assert.IsFalse(News());
            Has(5000, 3);
            Assert.IsFalse(News(), "seen and left on the rack");
        }

        // ---------- the bars ----------

        [Test]
        public void ALongerBarIsABetterGun()
        {
            void Longer(int bar, Action<WeaponDefinition> better, string what)
            {
                var a = new GunStats(starter, false).Bars;
                var w = Object.Instantiate(starter);
                better(w);
                var b = new GunStats(w, false).Bars;
                Object.DestroyImmediate(w);
                for (int i = 0; i < a.Length; i++)
                    if (i == bar) Assert.Greater(b[i], a[i], what); else Assert.AreEqual(a[i], b[i], what + " changes only its own bar");
            }
            Longer(0, w => w.damageMultiplier += 0.2f, "damage");
            Longer(1, w => w.maxRange += 100f, "range");
            Longer(2, w => w.scopeSwayDegrees -= 0.1f, "steadiness");
            Longer(3, w => w.reloadSeconds -= 0.5f, "reloading");
            Longer(4, w => w.shotHeardRadius -= 100f, "quietness");
            Assert.AreEqual(UiStrings.GunBars.Length, new GunStats(starter, false).Bars.Length);
            Assert.AreEqual(4, GunStats.Zoom(starter, false));
            Assert.AreEqual(6, GunStats.Zoom(starter, true));
        }

        // ---------- the rack as built ----------

        static GunCatalog Built => AssetDatabase.LoadAssetAtPath<GunCatalog>("Assets/_Game/Data/Weapons/GunCatalog.asset");

        [Test]
        public void EveryGunOnTheRackCanBeCarriedAndGotten()
        {
            var catalog = Built;
            Assert.IsNotNull(catalog);
            Assert.GreaterOrEqual(catalog.guns.Length, 3);
            Assert.AreEqual("", catalog.guns[0].itemId, "the starting rifle comes first");
            CollectionAssert.AllItemsAreUnique(catalog.guns.Select(g => g.itemId));

            var loadout = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player/Player.prefab").GetComponentInChildren<WeaponLoadout>(true);
            var kits = new SerializedObject(loadout).FindProperty("kits");
            var carried = Enumerable.Range(0, kits.arraySize).Select(i => ((WeaponKit)kits.GetArrayElementAtIndex(i).objectReferenceValue).definition);
            CollectionAssert.AreEqual(catalog.guns, carried, "the hunter's loadout");

            foreach (var g in catalog.guns)
            {
                Assert.IsNotNull(g.picture, g.displayName + " has no picture");
                Assert.IsNotEmpty(g.description, g.displayName);
                foreach (float bar in new GunStats(g, false).Bars) Assert.That(bar, Is.InRange(0.05f, 0.97f), g.displayName + ": room on both ends of the bar");
                if (g.itemId == "" || g.ownersOnly) continue;
                if (g.coins <= 0) { Assert.IsNotEmpty(g.howToGet, g.displayName + ": how does the player get it?"); continue; }
                var unlock = Resources.Load<ProgressionConfig>(ProgressionConfig.ResourceName).unlocks.Where(u => u.id == g.itemId).ToArray();
                Assert.AreEqual(1, unlock.Length, g.displayName + ": the hunter level that opens it");
                Assert.IsFalse(unlock[0].later, g.displayName + " is announced at its level");
                Assert.AreEqual(UnlockTrack.Hunter, unlock[0].track);
                StringAssert.StartsWith(g.displayName, unlock[0].title);
            }
        }

        [Test]
        public void TheWordsFitTheRack()
        {
            var hud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/UI/HUD_Hunt.prefab"));
            try
            {
                var rackPanel = hud.transform.Find("GunRack");
                for (var t = rackPanel; t; t = t.parent) t.gameObject.SetActive(true);
                var body = rackPanel.Find("Card/Body");
                var row = body.Find("Guns/Content/Gun");
                row.gameObject.SetActive(true);
                foreach (var g in Built.guns)
                {
                    Fits(body.Find("Name"), g.displayName, 40f);
                    Fits(row.Find("Title"), g.displayName, 26f);
                    Fits(body.Find("Description"), g.description, 25f);
                    if (g.howToGet != "") Fits(body.Find("State"), g.howToGet, 28f);
                    Fits(body.Find("Facts"), UiStrings.GunFacts.Format(GunStats.Zoom(g, false), g.magazineSize), 25f);
                }
                Fits(body.Find("State"), UiStrings.GunNeedLevel.Format(10, 9), 28f);
                Fits(row.Find("State"), UiStrings.GunInHand.Text, 24f);
                Fits(row.Find("State"), UiStrings.HunterLevel.Format(10), 24f);
                Fits(body.Find("Action/Label"), UiStrings.GunTake.Text, 34f);
                Fits(body.Find("Action/Label"), UiStrings.GunBuy.Format("12,000"), 34f);
                Fits(body.Find("Compare"), UiStrings.GunCompare.Text, 20f);
                for (int i = 0; i < UiStrings.GunBars.Length; i++) Fits(body.Find("Bar" + i + "/Label"), UiStrings.GunBars[i].Text, 25f);
            }
            finally { Object.DestroyImmediate(hud); }
        }

        static void Fits(Transform at, string words, float least)
        {
            Assert.IsNotNull(at, words);
            var t = at.GetComponent<TMP_Text>();
            t.text = words;
            t.ForceMeshUpdate(true, true);
            Assert.IsFalse(t.isTextOverflowing, $"{at.name} is cut: {words}");
            Assert.GreaterOrEqual(t.fontSize, least, $"{at.name} has small letters: {words}");
        }
    }
}
