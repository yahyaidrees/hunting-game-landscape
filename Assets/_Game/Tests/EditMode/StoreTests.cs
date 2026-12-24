using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Economy;
using Game.Save;
using Game.Store;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// The store (Phase 2 plan, M5): an order pays out exactly once whatever happens between the payment and the
    /// confirmation, the starter pack's 48 hours, what is bought with gems, and labels that are true.
    /// </summary>
    public sealed class StoreTests
    {
        /// <summary>A shop that answers when the test says so.</summary>
        sealed class FakeBilling : IBilling
        {
            public string Name => "fake";
            public event Action<IReadOnlyList<BillingPrice>> Priced;
            public event Action<string> Lost;
            public event Action<BillingOrder> Paid;
            public event Action<string, BillingResult, string> NotPaid;
            public event Action<IReadOnlyList<string>> Waiting;

            public readonly List<string> confirmed = new List<string>();
            public string asked;
            public int connects;
            public List<string> owned = new List<string>();

            public void Connect(IReadOnlyList<StoreProduct> products) => connects++;
            public void Buy(string productId) => asked = productId;
            public void Confirm(BillingOrder order) => confirmed.Add(order.orderId);
            public void Restore(Action<bool> done)
            {
                foreach (var id in owned) Deliver(id, "OLD-" + id, true);
                done(true);
            }

            public void Open(params string[] without) => Priced?.Invoke(StoreConfig.DefaultProducts()
                .Where(p => !p.restoreOnly && !without.Contains(p.id))
                .Select(p => new BillingPrice { id = p.id, text = "$" + p.plannedUsd, amount = Math.Round(p.plannedUsd, 2), currency = "USD" }).ToList());
            public void Lose() => Lost?.Invoke("test");
            public void Deliver(string productId, string orderId, bool restored = false) =>
                Paid?.Invoke(new BillingOrder { productId = productId, orderId = orderId, restored = restored });
            public void Refuse(string productId, BillingResult why) => NotPaid?.Invoke(productId, why, "test");
            public void NameWaiting(params string[] products) => Waiting?.Invoke(products);
        }

        const long T0 = 1_800_000_000;
        string dir;
        long now;
        FakeBilling shop;
        readonly List<PurchaseReport> reports = new List<PurchaseReport>();

        static int Gems => Wallet.Get(Currency.Gems);
        static int Coins => Wallet.Get(Currency.Coins);

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "fotj-store-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveGame.UsePath(Path.Combine(dir, SaveGame.FileName));
            NewSave();
            now = T0;
            Shop.ClockOverride = () => now;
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
            Shop.ClockOverride = null;
            Daily.ClockOverride = null;
            SaveGame.UsePath(null);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        /// <summary>A new player's save, on their first farm day.</summary>
        static void NewSave()
        {
            SaveGame.DeleteFiles();
            SaveGame.Data.wallet = new WalletData();
            SaveGame.Data.entitlements = new EntitlementData();
            SaveGame.Data.huntsDone.Clear();   // the editor's own PlayerPrefs may bring some in
            Login.Begin();
        }

        static void Tomorrow(int days = 1) => Daily.ClockOverride = () => DateTime.Now.AddDays(days);

        void OpenShop()
        {
            Shop.Begin();
            shop.Open();
        }

        // ---------- the starter pack ----------

        [Test]
        public void TheStarterPackIsOfferedFor48HoursFromTheSecondDayOnce()
        {
            OpenShop();
            Assert.IsFalse(Shop.StarterOpen, "not on the first day");
            Assert.IsFalse(Shop.CanBuy(StoreConfig.Starter));

            Tomorrow();
            Shop.Tick();
            Assert.IsTrue(Shop.StarterOpen);
            Assert.IsTrue(Shop.StarterNew);
            Assert.AreEqual(48 * 3600, Shop.StarterSecondsLeft);
            Assert.IsTrue(Shop.CanBuy(StoreConfig.Starter));
            Shop.MarkStarterSeen();
            Assert.IsFalse(Shop.StarterNew);

            now += 47 * 3600;
            Assert.AreEqual(3600, Shop.StarterSecondsLeft);
            now = T0 - 5 * 3600;
            Assert.AreEqual(48 * 3600, Shop.StarterSecondsLeft, "a clock moved back never shows more than 48 hours");

            now = T0 + 48 * 3600;
            Shop.Tick();
            Assert.IsFalse(Shop.StarterOpen, "over");
            Assert.IsFalse(Shop.CanBuy(StoreConfig.Starter));
            Tomorrow(5);
            Shop.Tick();
            Assert.IsFalse(Shop.StarterOpen, "it does not come back");
        }

        [Test]
        public void TheStarterPacksHoursDoNotRunWhileItCannotBeBought()
        {
            Tomorrow();
            Shop.Begin();
            Shop.Tick();
            Assert.AreEqual(0, SaveGame.Data.store.starterFromUtc, "no connection yet");
            shop.Open(StoreConfig.Starter);
            Assert.AreEqual(0, SaveGame.Data.store.starterFromUtc, "not on sale in this country yet");
            shop.Open();
            Assert.AreEqual(T0, SaveGame.Data.store.starterFromUtc);
        }

        [Test]
        public void TheStarterPackGivesTheScopeOrGemsForOneAlreadyMade()
        {
            OpenShop();
            shop.Deliver(StoreConfig.Starter, "A1");
            Assert.IsTrue(SaveGame.Data.Owns(WorkshopConfig.Scope6x));
            Assert.AreEqual(250, Gems);
            Assert.AreEqual(1000, Coins);
            Assert.IsFalse(Shop.StarterOpen);

            NewSave();
            SaveGame.Data.Grant(WorkshopConfig.Scope6x);
            shop.Deliver(StoreConfig.Starter, "A2");
            Assert.AreEqual(290, Gems, "40 gems for the scope the player has");
            Assert.IsFalse(reports.Last().goods.HasItem);

            NewSave();
            SaveGame.Data.workshop.crafting = WorkshopConfig.Scope6x;
            shop.Deliver(StoreConfig.Starter, "A3");
            Assert.AreEqual(290, Gems, "and for one on the bench, which stays there");
            Assert.AreEqual(WorkshopConfig.Scope6x, SaveGame.Data.workshop.crafting);
        }

        // ---------- orders ----------

        [Test]
        public void AnOrderPaysOnceHoweverOftenItIsDelivered()
        {
            OpenShop();
            Assert.IsTrue(Shop.Buy("gems_1"));
            Assert.AreEqual("gems_1", Shop.Buying);
            Assert.IsFalse(Shop.Buy("gems_2"), "one payment at a time");
            shop.Deliver("gems_1", "A1");
            Assert.IsNull(Shop.Buying);
            Assert.AreEqual(80, Gems);
            CollectionAssert.AreEqual(new[] { "A1" }, shop.confirmed);

            shop.Deliver("gems_1", "A1");   // the confirmation got lost, so the shop sends it again
            Assert.AreEqual(80, Gems);
            Assert.AreEqual(2, shop.confirmed.Count, "confirmed again");
            Assert.AreEqual(1, reports.Count, "and nobody is thanked twice");

            // the same after the game was closed and opened: the order id is in the file
            SaveGame.UsePath(SaveGame.FilePath);
            shop.Deliver("gems_1", "A1");
            Assert.AreEqual(80, Gems);

            shop.Deliver("gems_1", "A2");
            Assert.AreEqual(160, Gems, "a second purchase is its own order");
            Assert.AreEqual(2, SaveGame.Data.store.purchases);
        }

        [Test]
        public void AnOrderIsConfirmedOnlyOnceTheSaveIsWritten()
        {
            OpenShop();
            string blocker = SaveGame.FilePath + ".tmp";
            Directory.CreateDirectory(blocker);   // the disk refuses the write
            LogAssert.Expect(LogType.Error, new Regex("write failed"));
            shop.Deliver("gems_1", "A1");
            Assert.AreEqual(80, Gems, "the player has them now");
            Assert.AreEqual(0, shop.confirmed.Count, "but the shop is not told, so a crash here loses nothing");
            LogAssert.Expect(LogType.Error, new Regex("write failed"));
            shop.Deliver("gems_1", "A1");   // the connection came back and the shop sends it again
            Assert.AreEqual(80, Gems);
            Assert.AreEqual(0, shop.confirmed.Count, "still only in memory, so still not told");
            Directory.Delete(blocker);
            SaveGame.Save();
            CollectionAssert.AreEqual(new[] { "A1" }, shop.confirmed);
        }

        [Test]
        public void NothingIsSoldOverASaveThisBuildMayNotWrite()
        {
            OpenShop();
            Assert.IsTrue(Shop.CanBuy("gems_1"));
            string path = Path.Combine(dir, "newer.json");
            SaveFile.Write(path, JsonUtility.ToJson(new SaveData { version = SaveData.CurrentVersion + 1 }));
            LogAssert.Expect(LogType.Warning, new Regex("newer than this build"));
            SaveGame.UsePath(path);
            Assert.IsFalse(Shop.CanBuy("gems_1"));
            Assert.IsFalse(Shop.Buy("gems_1"));
            Assert.IsNull(shop.asked);
        }

        [Test]
        public void ACancelledOrFailedPurchaseGivesNothingAndAWaitingOnePaysLater()
        {
            OpenShop();
            foreach (var why in new[] { BillingResult.Cancelled, BillingResult.Failed, BillingResult.Unavailable, BillingResult.Pending })
            {
                Assert.IsTrue(Shop.Buy("gems_2"));
                shop.Refuse("gems_2", why);
                Assert.IsNull(Shop.Buying);
                Assert.AreEqual(why, reports.Last().result);
                Assert.AreEqual(0, Gems);
            }
            Assert.IsTrue(Shop.Waits("gems_2"));
            Assert.IsFalse(Shop.Buy("gems_2"), "Google Play takes no second order for it meanwhile");
            Assert.IsTrue(Shop.CanBuy("gems_1"), "anything else can be bought");
            shop.Deliver("gems_2", "SLOW");   // paid at the counter two days later
            Assert.AreEqual(260, Gems);
            Assert.IsTrue(Shop.CanBuy("gems_2"));
        }

        [Test]
        public void AWaitingPaymentThatWasDroppedCanBeTriedAgain()
        {
            OpenShop();
            shop.NameWaiting("gems_3", StoreConfig.NoAds);   // from an earlier day
            Assert.IsFalse(Shop.CanBuy("gems_3"));
            Assert.IsFalse(Shop.CanBuy(StoreConfig.NoAds));
            shop.NameWaiting(StoreConfig.NoAds);
            Assert.IsTrue(Shop.CanBuy("gems_3"), "the shop no longer lists it");
            Assert.IsFalse(Shop.CanBuy(StoreConfig.NoAds));
            Assert.AreEqual(0, reports.Count, "nothing is said about it at each start");
        }

        [Test]
        public void EveryPaidPurchaseIsToldOnceEvenWhenSeveralComeAtOnce()
        {
            while (Shop.TryTell(out _)) { }   // from the other tests
            OpenShop();
            shop.Deliver(StoreConfig.Starter, "A1", true);
            shop.Deliver(StoreConfig.NoAds, "A2", true);
            shop.Refuse("gems_1", BillingResult.Failed);
            Assert.IsTrue(Shop.TryTell(out var first));
            Assert.AreEqual(StoreConfig.Starter, first.productId);
            Assert.IsTrue(first.restored);
            Assert.AreEqual(250, first.goods.gems);
            Assert.IsTrue(Shop.TryTell(out var second));
            Assert.AreEqual(StoreConfig.NoAds, second.productId);
            Assert.IsFalse(Shop.TryTell(out _), "a failed one is said at once, not kept");
        }

        [Test]
        public void NoAdsIsBoughtOnceAndComesBackOnANewPhone()
        {
            OpenShop();
            Assert.IsTrue(Shop.Buy(StoreConfig.NoAds));
            shop.Deliver(StoreConfig.NoAds, "A1");
            Assert.IsTrue(SaveGame.Data.entitlements.noAds);
            Assert.IsFalse(Shop.CanBuy(StoreConfig.NoAds));

            shop.Deliver(StoreConfig.NoAds, "A1", true);   // each start, the shop names what the account owns
            Assert.AreEqual(1, reports.Count);

            NewSave();
            Assert.IsFalse(SaveGame.Data.entitlements.noAds);
            shop.Deliver(StoreConfig.NoAds, "A1", true);
            Assert.IsTrue(SaveGame.Data.entitlements.noAds, "a new phone");
            Assert.IsTrue(reports.Last().restored);
        }

        [Test]
        public void TheOldGamesPurchasesAreHonouredAndNeverSold()
        {
            shop.owned = new List<string> { StoreConfig.OldRemoveAds, StoreConfig.OldUnlockAll };
            OpenShop();
            foreach (StoreTab tab in Enum.GetValues(typeof(StoreTab)))
                Assert.IsFalse(Shop.ProductsOn(tab).Any(p => p.id == StoreConfig.OldRemoveAds || p.id == StoreConfig.OldUnlockAll));
            Assert.IsFalse(Shop.CanBuy(StoreConfig.OldRemoveAds));

            int found = -1;
            void Done(bool ok, int n) => found = n;
            Shop.Restored += Done;
            Assert.IsTrue(Shop.Restore());
            Shop.Restored -= Done;
            Assert.AreEqual(2, found);
            CollectionAssert.AreEqual(new[] { WorkshopConfig.Scope6x }, reports.Last().goods.moreItems, "the thank-you can name it");
            Assert.IsTrue(SaveGame.Data.entitlements.noAds);
            Assert.IsTrue(SaveGame.Data.Owns(LoginRules.RifleId));
            Assert.IsTrue(SaveGame.Data.Owns(WorkshopConfig.Scope6x));

            NewSave();
            SaveGame.Data.Grant(WorkshopConfig.Scope6x);
            shop.Deliver(StoreConfig.OldUnlockAll, "OLD", true);
            Assert.IsEmpty(reports.Last().goods.moreItems, "a scope the player made is not named as given back");
            Assert.IsTrue(SaveGame.Data.Owns(LoginRules.RifleId));

            // and from the old game's own flag, when Google Play no longer lists the purchase
            NewSave();
            SaveGame.Data.entitlements.unlockAll = true;
            Shop.Begin();
            Assert.IsTrue(SaveGame.Data.entitlements.noAds);
            Assert.IsTrue(SaveGame.Data.Owns(LoginRules.RifleId));
        }

        [Test]
        public void AnOrderThisBuildDoesNotKnowIsLeftForOneThatDoes()
        {
            OpenShop();
            LogAssert.Expect(LogType.Warning, new Regex("does not know"));
            shop.Deliver("season_9_pass", "A1");
            Assert.AreEqual(0, shop.confirmed.Count);
            Assert.AreEqual(0, SaveGame.Data.store.purchases);
        }

        [Test]
        public void NothingIsForSaleWithoutAConnection()
        {
            Shop.Begin();
            Assert.AreEqual(ShopState.Connecting, Shop.State);
            Assert.IsFalse(Shop.CanBuy("gems_1"));
            shop.Lose();
            Assert.AreEqual(ShopState.Lost, Shop.State);
            Assert.IsFalse(Shop.Buy("gems_1"));
            Assert.IsNull(shop.asked);
            int before = shop.connects;
            Shop.Retry();
            Assert.AreEqual(before + 1, shop.connects);
            shop.Open();
            Assert.IsTrue(Shop.CanBuy("gems_1"));
        }

        // ---------- for gems ----------

        [Test]
        public void GemsBuyCoinsAndMaterialsWhenThereAreEnough()
        {
            Wallet.Add(Currency.Gems, 50, "test");
            Assert.AreEqual(GoodResult.Bought, Shop.BuyGood("coins_1", out var goods));
            Assert.AreEqual(300, goods.coins);
            Assert.AreEqual(35, Gems);
            Assert.AreEqual(300, Coins);
            Assert.AreEqual(GoodResult.Bought, Shop.BuyGood("builders_load", out _));
            Assert.AreEqual(0, Gems);
            Assert.AreEqual(5, Wallet.Get(Currency.Wood));
            Assert.AreEqual(5, Wallet.Get(Currency.Iron));
            Assert.AreEqual(5, Wallet.Get(Currency.Leather));
            Assert.AreEqual(GoodResult.NotEnoughGems, Shop.BuyGood("coins_1", out _));
            Assert.AreEqual(300, Coins);
            Assert.AreEqual(GoodResult.Unknown, Shop.BuyGood("coins_9", out _));
        }

        [Test]
        public void GearOpensInTheStoreWhenItsRecipeOpensInTheWorkshop()
        {
            Wallet.Add(Currency.Gems, 500, "test");
            GoodLock Lock(string id) { Assert.IsTrue(Shop.TryGood(id, out var g)); return Shop.LockOf(g); }

            Assert.AreEqual(GoodLock.Workshop, Lock("cage_trap"));
            Assert.AreEqual(GoodResult.Locked, Shop.BuyGood("cage_trap", out _));
            Assert.AreEqual(500, Gems, "a locked thing takes nothing");

            SaveGame.Data.workshop.buildDay = 20200101;
            Assert.AreEqual(GoodLock.None, Lock("cage_trap"));
            Assert.AreEqual(GoodLock.None, Lock("wind_checker"));
            Assert.AreEqual(GoodLock.HunterLevel, Lock("scope_6x"));
            Assert.AreEqual(GoodLock.Hunt, Lock("predator_call"));
            SaveGame.Data.MarkHuntDone("R01_H02");
            Assert.AreEqual(GoodLock.None, Lock("predator_call"));

            Assert.AreEqual(GoodResult.Bought, Shop.BuyGood("cage_trap", out _));
            Assert.IsTrue(SaveGame.Data.Owns(WorkshopConfig.CageTrap));
            Assert.AreEqual(GoodLock.Owned, Lock("cage_trap"));
            int have = Workshop.Stock(WorkshopConfig.WindChecker);
            Assert.AreEqual(GoodResult.Bought, Shop.BuyGood("wind_checker", out _));
            Assert.AreEqual(have + 5, Workshop.Stock(WorkshopConfig.WindChecker));

            SaveGame.Data.hunterXp = 1_000_000;
            Assert.AreEqual(GoodLock.None, Lock("scope_6x"));
            SaveGame.Data.workshop.crafting = WorkshopConfig.Scope6x;
            Assert.AreEqual(GoodLock.OnBench, Lock("scope_6x"));
        }

        // ---------- honest labels ----------

        [Test]
        public void TheLabelsComeFromTheRealPrices()
        {
            OpenShop();
            Assert.AreEqual("gems_5", Shop.BestValueId);
            var packs = Shop.ProductsOn(StoreTab.Gems);
            Assert.AreEqual(5, packs.Count);
            Assert.AreEqual(0, Shop.ExtraPercent(packs[0]));
            int last = 0;
            foreach (var p in packs.Skip(1))
            {
                int extra = Shop.ExtraPercent(p);
                Assert.Greater(extra, last, p.id + " gives more for the money than the one before");
                last = extra;
            }
            Assert.AreEqual(48, last);   // 2,400 for 19.99 against 80 for 0.99

            Assert.AreEqual(0, StoreRules.ExtraPercent(100, 2, 50, 1), "the same rate is no extra");
            Assert.AreEqual(0, StoreRules.ExtraPercent(90, 2, 50, 1), "a worse rate is never called extra");
            Assert.AreEqual(0, StoreRules.ExtraPercent(100, 0, 50, 1), "nor an unknown price");
            Assert.AreEqual(-1, StoreRules.BestValue(new[] { (80, 0.0), (260, 0.0) }));
            Assert.AreEqual(0, StoreRules.BestValue(new[] { (300, 1.0), (300, 2.0) }));
        }

        [Test]
        public void TheConfigHoldsTogether()
        {
            foreach (var c in new[] { ScriptableObject.CreateInstance<StoreConfig>(), Resources.Load<StoreConfig>(StoreConfig.ResourceName) })
            {
                if (!c) continue;   // the asset is made by the farm builder
                Assert.AreEqual(c.products.Length, c.products.Select(p => p.id).Distinct().Count());
                Assert.AreEqual(c.gemGoods.Length, c.gemGoods.Select(g => g.id).Distinct().Count());
                foreach (var p in c.products)
                {
                    StringAssert.IsMatch("^[a-z0-9][a-z0-9_.]*$", p.id, "Play Console's rule for product ids");
                    if (!p.restoreOnly) Assert.Greater(p.plannedUsd, 0f, p.id);
                }
                foreach (var g in c.gemGoods)
                {
                    Assert.Greater(g.price, 0, g.id);
                    if (!string.IsNullOrEmpty(g.recipe)) Assert.IsTrue(WorkshopConfig.Defaults().Any(r => r.id == g.recipe), g.id);
                    if (g.goods.HasItem) Assert.IsTrue(WorkshopConfig.Defaults().Any(r => r.id == g.goods.itemId && r.kind == CraftKind.Owned), g.id);
                }
                foreach (var old in new[] { StoreConfig.OldRemoveAds, StoreConfig.OldUnlockAll })
                    Assert.IsTrue(c.TryProduct(old, out var p) && p.restoreOnly && p.oneTime && p.goods.noAds, old);
                Assert.IsTrue(c.TryProduct(StoreConfig.Starter, out _) && c.TryProduct(StoreConfig.NoAds, out _));
            }
        }

        [Test]
        public void ASaveFromBeforeTheStoreLoads()
        {
            string path = Path.Combine(dir, "older.json");
            SaveFile.Write(path, "{\"version\":2,\"wallet\":{\"coins\":7,\"startGiven\":true},\"store\":{\"bought\":null}}");
            SaveGame.UsePath(path);
            Assert.AreEqual(7, SaveGame.Data.wallet.coins);
            Assert.IsNotNull(SaveGame.Data.store.orders);
            Assert.IsNotNull(SaveGame.Data.store.bought);
            Assert.AreEqual(0, SaveGame.Data.store.starterFromUtc);
        }
    }
}
