using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Analytics;
using Game.Economy;
using Game.Save;
using UnityEngine;

namespace Game.Store
{
    public enum ShopState
    {
        /// <summary>No billing on this build or not connected yet.</summary>
        Off,
        Connecting,
        Ready,
        /// <summary>No connection; it is tried again by itself.</summary>
        Lost,
    }

    /// <summary>How a purchase ended, for the screens to say so.</summary>
    public struct PurchaseReport
    {
        public string productId;
        public BillingResult result;
        /// <summary>What was given (empty unless paid).</summary>
        public Goods goods;
        /// <summary>The account had it already: a new phone, a new install, the old game.</summary>
        public bool restored;
        /// <summary>The hunter pass, paid for when this season had it already or had ended: the next one begins with it.</summary>
        public bool forNextSeason;
    }

    public enum GoodResult { Bought, NotEnoughGems, Locked, Unknown }

    /// <summary>
    /// The store in the running game (Phase 2 plan, M5): <see cref="StoreRules"/> on the player's save, the billing
    /// behind <see cref="IBilling"/>, the wallet and the workshop. A paid order is given and saved first and only
    /// then confirmed to the shop, so a crash in between delivers it again and never loses it; its order id in the
    /// save makes sure it is not given twice.
    /// </summary>
    public static class Shop
    {
        /// <summary>A payment sheet that never answered stops blocking the other buttons after this long.</summary>
        const float BuyTimeout = 180f;
        /// <summary>A connection that never answers counts as lost after this long.</summary>
        const float ConnectTimeout = 30f;
        static readonly float[] retrySeconds = { 5f, 15f, 60f, 300f };

        static StoreConfig config;
        static IBilling billing;
        static readonly Dictionary<string, BillingPrice> prices = new Dictionary<string, BillingPrice>();
        /// <summary>Given, but the save could not be written: confirmed when it is.</summary>
        static readonly List<BillingOrder> unsaved = new List<BillingOrder>();
        /// <summary>Products whose payment is on its way: the shop takes no second order for them meanwhile.</summary>
        static readonly HashSet<string> waiting = new HashSet<string>();
        /// <summary>Paid and given, but the player has not been told yet.</summary>
        static readonly Queue<PurchaseReport> untold = new Queue<PurchaseReport>();
        static float buyingSince, connectingSince, retryAt;
        static int lostTimes, restoredNow;
        static bool starterWasOpen, restoring;

        public static ShopState State { get; private set; }
        /// <summary>The product whose payment is under way (null: none).</summary>
        public static string Buying { get; private set; }

        /// <summary>Prices, the connection, the starter offer, or what is owned changed.</summary>
        public static event Action Changed;
        /// <summary>A purchase ended, one way or another.</summary>
        public static event Action<PurchaseReport> Finished;
        /// <summary>"Restore purchases" answered: whether the shop did, and how many purchases this account has.</summary>
        public static event Action<bool, int> Restored;

        /// <summary>For tests: moves the starter offer's clock (Unix seconds).</summary>
        public static Func<long> ClockOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            config = null;
            UseBilling(null);
            untold.Clear();
            Changed = null; Finished = null; Restored = null; ClockOverride = null;
        }

        public static StoreConfig Config
        {
            get
            {
                if (config) return config;
                config = Resources.Load<StoreConfig>(StoreConfig.ResourceName);
                if (!config)
                {
                    Debug.LogWarning("[store] no StoreConfig under Resources; using the defaults in code");
                    config = ScriptableObject.CreateInstance<StoreConfig>();
                }
                return config;
            }
        }

        static StoreData Data => SaveGame.Data.store;
        static long Now => ClockOverride != null ? ClockOverride() : SaveGame.Now;

        // ---------- the connection ----------

        /// <summary>The farm opens: connects to the shop if it is not, and looks at the starter offer.</summary>
        public static void Begin()
        {
            KeepOldUnlock();
            if (billing == null) UseBilling(CreateBilling());
            if (billing == null) return;
            if (State == ShopState.Off || State == ShopState.Lost) Connect();
            else if (State == ShopState.Ready) billing.Refresh();
            Tick();
        }

        static IBilling CreateBilling()
        {
#if UNITY_EDITOR
            return new TestBilling();
#elif UNITY_ANDROID
            try { return new GoogleBilling(new UnityPlayStore(), Config.googlePlayKey, Application.identifier); }
            catch (Exception e) { Debug.LogException(e); return null; }   // the game plays on without a shop
#else
            return null;
#endif
        }

        /// <summary>Which shop to buy from (null: none). Tests give their own.</summary>
        public static void UseBilling(IBilling b)
        {
            if (billing != null)
            {
                billing.Priced -= OnPriced; billing.Lost -= OnLost; billing.Paid -= OnPaid; billing.NotPaid -= OnNotPaid; billing.Waiting -= OnWaiting;
            }
            SaveGame.Saved -= OnSaved;
            Application.focusChanged -= OnFocus;
            billing = b;
            State = ShopState.Off;
            Buying = null;
            prices.Clear(); unsaved.Clear(); waiting.Clear();
            lostTimes = restoredNow = 0;
            starterWasOpen = restoring = false;
            if (b == null) return;
            b.Priced += OnPriced; b.Lost += OnLost; b.Paid += OnPaid; b.NotPaid += OnNotPaid; b.Waiting += OnWaiting;
            SaveGame.Saved += OnSaved;
            Application.focusChanged += OnFocus;
        }

        /// <summary>The player comes back to the game, perhaps from paying at a counter.</summary>
        static void OnFocus(bool focused)
        {
            if (focused && State == ShopState.Ready) billing.Refresh();
        }

        /// <summary>For analytics and the editor's note: "google", "test" (empty: none).</summary>
        public static string BillingName => billing?.Name ?? "";

        static void Connect()
        {
            State = ShopState.Connecting;
            connectingSince = Time.realtimeSinceStartup;
            Changed?.Invoke();
            billing.Connect(Config.products);
        }

        /// <summary>The player asks to try the connection again.</summary>
        public static void Retry()
        {
            if (billing != null && (State == ShopState.Lost || State == ShopState.Off)) Connect();
        }

        /// <summary>Once a second while the farm is open: tries a lost connection again, starts and ends the starter offer.</summary>
        public static void Tick()
        {
            if (billing == null) return;
            float t = Time.realtimeSinceStartup;
            if (State == ShopState.Lost && t >= retryAt) Connect();
            if (State == ShopState.Connecting && t - connectingSince > ConnectTimeout) OnLost("no_answer");
            if (Buying != null && t - buyingSince > BuyTimeout) { Buying = null; Changed?.Invoke(); }
            LookAtStarter();
        }

        static void OnPriced(IReadOnlyList<BillingPrice> list)
        {
            prices.Clear();
            foreach (var p in list) if (!string.IsNullOrEmpty(p.id)) prices[p.id] = p;
            State = ShopState.Ready;
            lostTimes = 0;
            LookAtStarter();
            Changed?.Invoke();
        }

        static void OnLost(string reason)
        {
            if (lostTimes == 0) AnalyticsEvents.Log("store_lost", ("billing", BillingName), ("reason", reason ?? ""));
            State = ShopState.Lost;
            retryAt = Time.realtimeSinceStartup + retrySeconds[Mathf.Min(lostTimes, retrySeconds.Length - 1)];
            lostTimes++;
            Changed?.Invoke();
        }

        // ---------- what is on sale ----------

        /// <summary>A product with its Remote Config amount: <c>store_gems_1</c>, <c>store_starter_pack</c>... (gems).</summary>
        public static bool TryProduct(string id, out StoreProduct p)
        {
            if (!Config.TryProduct(id, out p)) return false;
            if (p.goods.gems > 0) p.goods.gems = Math.Max(1, RemoteTuning.GetInt("store_" + p.id, p.goods.gems));
            return true;
        }

        /// <summary>Something for gems with its Remote Config price: <c>store_price_coins_1</c>...</summary>
        public static bool TryGood(string id, out GemGood g)
        {
            if (!Config.TryGood(id, out g)) return false;
            g.price = Math.Max(1, RemoteTuning.GetInt("store_price_" + g.id, g.price));
            return true;
        }

        /// <summary>The products on a tab, in the config's order (never the old game's).</summary>
        public static List<StoreProduct> ProductsOn(StoreTab tab)
        {
            var list = new List<StoreProduct>();
            foreach (var p in Config.products)
                if (p.tab == tab && !p.restoreOnly && TryProduct(p.id, out var tuned)) list.Add(tuned);
            return list;
        }

        public static List<GemGood> GoodsOn(StoreTab tab)
        {
            var list = new List<GemGood>();
            foreach (var g in Config.gemGoods)
                if (g.tab == tab && TryGood(g.id, out var tuned)) list.Add(tuned);
            return list;
        }

        /// <summary>What a product would give this player now (gems for the scope they already have).</summary>
        public static Goods GoodsFor(StoreProduct p) => p.goods.For(Payout.Has);

        /// <summary>The price as Google Play writes it for this player (null while it is not known).</summary>
        public static string PriceText(string productId) => prices.TryGetValue(productId, out var p) ? p.text : null;

        /// <summary>The same price without a money sign, "INR 85.00", for a sign our fonts lack (null while it is not known).</summary>
        public static string PlainPrice(string productId) =>
            prices.TryGetValue(productId, out var p) && !string.IsNullOrEmpty(p.currency)
                ? p.currency + " " + p.amount.ToString(p.amount == Math.Floor(p.amount) ? "N0" : "N2", CultureInfo.InvariantCulture) : null;

        /// <summary>The player has it: bought here or before, for good; the hunter pass for this season.</summary>
        public static bool Owns(StoreProduct p) => p.goods.pass ? HunterPass.Premium
            : p.oneTime && (Data.bought.Contains(p.id) || (p.goods.noAds && !p.goods.HasItem && SaveGame.Data.entitlements.noAds));

        /// <summary>Its payment is on its way (cash at a shop, a slow card).</summary>
        public static bool Waits(string productId) => waiting.Contains(productId);

        public static bool CanBuy(string productId)
        {
            if (State != ShopState.Ready || Buying != null || Waits(productId) || !prices.ContainsKey(productId) || !SaveGame.CanWrite) return false;
            if (!Config.TryProduct(productId, out var p) || p.restoreOnly || Owns(p) || (p.goods.pass && !HunterPass.OnSale)) return false;
            return productId != StoreConfig.Starter || StarterOpen;
        }

        /// <summary>How many percent more gems a pack gives for the money than the smallest pack, at today's prices.</summary>
        public static int ExtraPercent(StoreProduct p)
        {
            var packs = ProductsOn(StoreTab.Gems);
            if (packs.Count == 0 || packs[0].id == p.id) return 0;
            return StoreRules.ExtraPercent(p.goods.gems, Amount(p.id), packs[0].goods.gems, Amount(packs[0].id));
        }

        /// <summary>The gem pack that gives the most for the money at today's prices (null: not known).</summary>
        public static string BestValueId
        {
            get
            {
                var packs = ProductsOn(StoreTab.Gems);
                int i = StoreRules.BestValue(packs.ConvertAll(p => (p.goods.gems, Amount(p.id))));
                return i < 0 ? null : packs[i].id;
            }
        }

        static double Amount(string id) => prices.TryGetValue(id, out var p) ? p.amount : 0;

        // ---------- the starter pack ----------

        static float StarterHours => Mathf.Max(1f, RemoteTuning.GetFloat("store_starter_hours", Config.starterHours));
        public static long StarterSecondsLeft => StoreRules.StarterSecondsLeft(Data, Now, StarterHours);
        public static bool StarterOpen => StarterSecondsLeft > 0;
        /// <summary>On offer and the player has not looked at it yet.</summary>
        public static bool StarterNew => !Data.starterSeen && StarterOpen;

        public static void MarkStarterSeen()
        {
            if (!StarterNew) return;
            Data.starterSeen = true;
            AnalyticsEvents.Log("starter_offer_seen", ("minutes_left", (int)(StarterSecondsLeft / 60)));
            SaveGame.MarkDirty();
            Changed?.Invoke();
        }

        /// <summary>Its 48 hours begin only once it can really be bought, so nobody loses hours to a missing connection.</summary>
        static void LookAtStarter()
        {
            if (State == ShopState.Ready && prices.ContainsKey(StoreConfig.Starter)
                && StoreRules.BeginStarter(Data, SaveGame.Data.login.startDay, Daily.Today, Now))
            {
                AnalyticsEvents.Log("starter_offer_start", ("hours", StarterHours), ("price", PriceText(StoreConfig.Starter)));
                SaveGame.Save();
            }
            bool open = StarterOpen;
            if (open == starterWasOpen) return;
            starterWasOpen = open;
            Changed?.Invoke();
        }

        // ---------- buying with money ----------

        /// <summary>Opens the payment for a product. <see cref="Finished"/> says how it ended.</summary>
        public static bool Buy(string productId)
        {
            if (!CanBuy(productId)) return false;
            Buying = productId;
            buyingSince = Time.realtimeSinceStartup;
            AnalyticsEvents.Log("store_buy_tap", ("product", productId), ("price", PriceText(productId)));
            Changed?.Invoke();
            billing.Buy(productId);
            return true;
        }

        static void OnPaid(BillingOrder order)
        {
            if (Buying == order.productId) Buying = null;
            waiting.Remove(order.productId);
            if (!TryProduct(order.productId, out var p))
            {
                // sold by a newer build: not confirmed, so a build that knows it gives it
                Debug.LogWarning("[store] an order for a product this build does not know: " + order.productId);
                AnalyticsEvents.Log("store_order_unknown", ("product", order.productId));
                Changed?.Invoke();
                return;
            }
            if (restoring && order.restored) restoredNow++;

            bool before = StoreRules.AlreadyPaid(Data, p, order.orderId, order.restored);
            // given earlier, but the write failed then: the file does not have it yet
            bool toWrite = !string.IsNullOrEmpty(order.orderId) && unsaved.RemoveAll(o => o.orderId == order.orderId) > 0;
            Goods goods = default;
            bool forNextSeason = p.goods.pass && !HunterPass.TakesPremium;
            if (before) toWrite |= Payout.KeepForGood(p.goods, "store_restore");
            else
            {
                goods = GoodsFor(p);
                Payout.Give(goods, "store_" + p.id);
                StoreRules.Note(Data, p, order.orderId);
                toWrite = true;
                prices.TryGetValue(p.id, out var price);
                AnalyticsEvents.Log("store_paid", ("product", p.id), ("value", price.amount), ("currency", price.currency ?? ""),
                                    ("restored", order.restored), ("purchases", Data.purchases), ("billing", BillingName));
            }
            // the shop hears of it only when it is in the file: it uses the purchase up
            if (!toWrite || SaveGame.Save()) billing.Confirm(order);
            else unsaved.Add(order);
            if (before) { Changed?.Invoke(); return; }

            var report = new PurchaseReport { productId = p.id, result = BillingResult.Paid, goods = goods, restored = order.restored, forNextSeason = forNextSeason };
            untold.Enqueue(report);
            Changed?.Invoke();
            Finished?.Invoke(report);
        }

        /// <summary>The next paid purchase the player has not been told of. They wait here for a screen that can show
        /// them: several can come at once (a new phone), and one can come through in the middle of a hunt.</summary>
        public static bool TryTell(out PurchaseReport r)
        {
            r = untold.Count > 0 ? untold.Dequeue() : default;
            return r.productId != null;
        }

        static void OnNotPaid(string productId, BillingResult result, string detail)
        {
            if (Buying == productId) Buying = null;
            if (result == BillingResult.Pending && !string.IsNullOrEmpty(productId)) waiting.Add(productId);
            AnalyticsEvents.Log("store_not_paid", ("product", productId ?? ""), ("result", result), ("detail", detail ?? ""));
            Changed?.Invoke();
            Finished?.Invoke(new PurchaseReport { productId = productId, result = result });
        }

        static void OnWaiting(IReadOnlyList<string> products)
        {
            waiting.Clear();
            foreach (var id in products) if (!string.IsNullOrEmpty(id)) waiting.Add(id);
            Changed?.Invoke();
        }

        static void OnSaved()
        {
            if (unsaved.Count == 0 || billing == null) return;
            var orders = unsaved.ToArray();
            unsaved.Clear();
            foreach (var o in orders) billing.Confirm(o);
        }

        /// <summary>Asks the shop again for what this account bought ("Restore purchases").</summary>
        public static bool Restore()
        {
            if (billing == null || State != ShopState.Ready || restoring) return false;
            restoring = true;
            restoredNow = 0;
            billing.Restore(ok =>
            {
                restoring = false;
                AnalyticsEvents.Log("store_restore", ("ok", ok), ("purchases", restoredNow));
                Changed?.Invoke();
                Restored?.Invoke(ok, restoredNow);
            });
            return true;
        }

        /// <summary>A player whose old game had "unlock all" (read once from its settings) gets what it stands for here,
        /// whether or not Google Play still lists that purchase.</summary>
        static void KeepOldUnlock()
        {
            if (!SaveGame.Data.entitlements.unlockAll || !Config.TryProduct(StoreConfig.OldUnlockAll, out var p)) return;
            if (!Payout.KeepForGood(p.goods, "old_unlockall")) return;
            AnalyticsEvents.Log("old_unlock_kept");
            SaveGame.Save();
        }

        // ---------- buying with gems ----------

        public static GoodLock LockOf(GemGood g)
        {
            Recipe recipe = default;
            if (!string.IsNullOrEmpty(g.recipe) && !Workshop.TryRecipe(g.recipe, out recipe)) return GoodLock.Workshop;
            return StoreRules.LockOf(g, recipe, SaveGame.Data.workshop, Daily.Today, SaveGame.Data.Owns, Progression.HunterLevel, SaveGame.Data.IsHuntDone);
        }

        /// <summary>Pays gems and gives the goods at once.</summary>
        public static GoodResult BuyGood(string goodId, out Goods goods)
        {
            goods = default;
            if (!TryGood(goodId, out var g)) return GoodResult.Unknown;
            if (LockOf(g) != GoodLock.None) return GoodResult.Locked;
            string item = "store_" + g.id;
            if (!Wallet.TrySpend(Currency.Gems, g.price, item, false))
            {
                AnalyticsEvents.Log("store_gems_short", ("good", g.id), ("price", g.price), ("have", Wallet.Get(Currency.Gems)));
                return GoodResult.NotEnoughGems;
            }
            goods = g.goods;
            Payout.Give(goods, item);
            SaveGame.Save();
            Changed?.Invoke();
            return GoodResult.Bought;
        }
    }
}
