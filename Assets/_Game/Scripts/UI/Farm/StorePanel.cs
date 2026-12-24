using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Analytics;
using Game.Core.Audio;
using Game.Economy;
using Game.Save;
using Game.Store;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// The store (Phase 2 plan, M5; plan sections 11 and 12): one screen with tabs along the top, opening on Offers.
    /// Prices in money are Google Play's own and pay through <see cref="Shop"/>; prices in gems take a second tap,
    /// so nothing is spent by accident. Tabs come with their content: the pass and style items join later.
    /// </summary>
    public sealed class StorePanel : MonoBehaviour
    {
        [Serializable]
        public struct Page
        {
            public StoreTab tab;
            public Button button;
            public Image back;
            public TMP_Text label;
            public GameObject root;
            public StoreCard[] cards;
        }

        [SerializeField] KitPanel panel;
        [SerializeField] TMP_Text title;
        [SerializeField] Page[] pages = Array.Empty<Page>();
        [Header("Offers: the starter pack or the best gem pack, and no ads")]
        [SerializeField] StoreCard mainOffer;
        [SerializeField] StoreCard noAds;
        [Header("Under the cards")]
        [SerializeField] TMP_Text note;
        [SerializeField] Button noteButton;
        [SerializeField] TMP_Text noteButtonLabel;
        [SerializeField] Button coinsPlus, gemsPlus;
        [SerializeField] FarmToast toast;
        [Tooltip("After a purchase with money.")]
        [SerializeField] StoreThanks thanks;
        [Header("Pictures")]
        [Tooltip("A picture per product, good or item id, in the same order as pictures.")]
        [SerializeField] string[] pictureIds = Array.Empty<string>();
        [SerializeField] Sprite[] pictures = Array.Empty<Sprite>();
        [SerializeField] Sprite coinIcon, gemIcon, woodIcon, ironIcon, leatherIcon, noAdsIcon;
        [SerializeField] SoundCue buyCue;

        /// <summary>The second tap on a price in gems must come within this long.</summary>
        const float ConfirmSeconds = 4f;

        StoreTab tab;
        string confirmId;
        float confirmUntil, nextTick;

        public bool IsOpen => (panel && panel.IsOpen) || Thanking;
        /// <summary>A thank-you is on the screen.</summary>
        public bool Thanking => thanks && thanks.IsOpen;

        void Awake()
        {
            foreach (var p in pages)
            {
                var t = p.tab;
                p.button.onClick.AddListener(() => Select(t, true));
                foreach (var c in p.cards) c.Pressed += Press;
            }
            noteButton.onClick.AddListener(NoteButton);
            if (coinsPlus) coinsPlus.onClick.AddListener(() => Select(StoreTab.Coins, true));
            if (gemsPlus) gemsPlus.onClick.AddListener(() => Select(StoreTab.Gems, true));
        }

        void OnEnable()
        {
            Shop.Changed += Show;
            Shop.Restored += OnRestored;
            Wallet.Changed += OnWallet;
            Workshop.Changed += Show;
        }

        void OnDisable()
        {
            Shop.Changed -= Show;
            Shop.Restored -= OnRestored;
            Wallet.Changed -= OnWallet;
            Workshop.Changed -= Show;
        }

        void OnWallet(Currency c, int balance) { if (c == Currency.Gems) Show(); }

        /// <summary>Opens on a tab. <paramref name="from"/> says what was tapped (analytics).</summary>
        public void Open(StoreTab first, string from)
        {
            panel.Open();
            title.text = UiStrings.StoreTitle.Text;
            confirmId = null;
            Shop.Retry();
            AnalyticsEvents.Log("store_open", ("from", from), ("tab", first), ("starter", Shop.StarterOpen),
                                ("coins", Wallet.Get(Currency.Coins)), ("gems", Wallet.Get(Currency.Gems)), ("shop", Shop.State));
            Select(first, false);
        }

        public void Close() => panel.Close();

        void Select(StoreTab t, bool tapped)
        {
            if (tapped && t != tab) AnalyticsEvents.Log("store_tab", ("tab", t));
            tab = t;
            confirmId = null;
            Show();
            if (tab == StoreTab.Offers) Shop.MarkStarterSeen();
        }

        void Update()
        {
            if (confirmId != null && Time.unscaledTime > confirmUntil) { confirmId = null; Show(); }
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            Show();   // the offer's time left
        }

        // ---------- what is on show ----------

        void Show()
        {
            if (!gameObject.activeInHierarchy) return;
            foreach (var p in pages)
            {
                bool on = p.tab == tab;
                p.label.text = UiStrings.StoreTabName(p.tab);
                p.label.color = on ? UiPalette.Ink : UiPalette.Parchment;
                p.back.color = UiPalette.TintFor(on ? UiPalette.Parchment : UiPalette.Leather);
                p.root.SetActive(on);
                if (!on) continue;
                switch (p.tab)
                {
                    case StoreTab.Offers: ShowOffers(); break;
                    case StoreTab.Gems: ShowProducts(p); break;
                    default: ShowGoods(p); break;
                }
            }
            ShowNote();
        }

        void ShowOffers()
        {
            // the starter pack for its 48 hours, else the gem pack that gives the most for the money
            var packs = Shop.ProductsOn(StoreTab.Gems);
            string best = Shop.BestValueId ?? (packs.Count > 0 ? packs[packs.Count - 1].id : "");
            string main = Shop.StarterOpen || Shop.Waits(StoreConfig.Starter) ? StoreConfig.Starter : best;
            if (Shop.TryProduct(main, out var p))
            {
                var v = Product(p);
                bool starter = main == StoreConfig.Starter;
                v.amount = "";
                v.highlight = true;
                v.tag = starter ? UiStrings.StoreOnce.Text : v.tag;
                v.timeLeft = starter && Shop.StarterOpen ? UiStrings.StoreEnds.Format(UiStrings.Duration(Shop.StarterSecondsLeft)) : "";
                v.lines = Lines(Shop.GoodsFor(p), out v.linePictures);
                mainOffer.Show(v);
            }
            if (Shop.TryProduct(StoreConfig.NoAds, out var n))
            {
                var v = Product(n);
                v.description = UiStrings.StoreNoAdsBody.Text;
                v.amount = "";
                noAds.Show(v);
            }
        }

        void ShowProducts(Page page)
        {
            var list = Shop.ProductsOn(page.tab);
            string best = Shop.BestValueId;
            for (int i = 0; i < page.cards.Length; i++)
            {
                page.cards[i].gameObject.SetActive(i < list.Count);
                if (i >= list.Count) continue;
                var v = Product(list[i]);
                v.highlight = list[i].id == best;
                page.cards[i].Show(v);
            }
        }

        /// <summary>A product's card: its price from Google Play, or why it cannot be bought now.</summary>
        StoreCardView Product(StoreProduct p)
        {
            string price = Shop.PriceText(p.id);
            int extra = Shop.ExtraPercent(p);
            return new StoreCardView
            {
                id = p.id, title = p.title, picture = Picture(p.id),
                amount = p.goods.gems > 0 ? UiStrings.DailyAmountGems.Format(N(p.goods.gems)) : "",
                tag = p.id == Shop.BestValueId ? UiStrings.StoreBestValueExtra.Format(extra) : extra > 0 ? UiStrings.StoreExtra.Format(extra) : "",
                price = Shop.Buying == p.id ? UiStrings.StoreBuying.Text : price ?? UiStrings.StoreNoPrice.Text,
                canPress = Shop.CanBuy(p.id),
                state = Shop.Owns(p) ? UiStrings.StoreOwned.Text : Shop.Waits(p.id) ? UiStrings.StoreWaiting.Text : "",
            };
        }

        void ShowGoods(Page page)
        {
            var list = Shop.GoodsOn(page.tab);
            for (int i = 0; i < page.cards.Length; i++)
            {
                page.cards[i].gameObject.SetActive(i < list.Count);
                if (i >= list.Count) continue;
                var g = list[i];
                Recipe recipe = default;
                bool gear = !string.IsNullOrEmpty(g.recipe) && Workshop.TryRecipe(g.recipe, out recipe);
                var why = Shop.LockOf(g);
                int have = g.goods.HasTool ? Workshop.Stock(g.goods.toolId) : 0;
                bool confirming = confirmId == g.id;
                page.cards[i].Show(new StoreCardView
                {
                    id = g.id, title = g.title, picture = Picture(g.id),
                    amount = g.goods.HasTool ? UiStrings.StoreUses.Format(g.goods.toolUses) : gear ? "" : string.Join("\n", Lines(g.goods, out _)),
                    description = gear ? recipe.description : "",
                    stock = have > 0 ? UiStrings.WorkshopInStock.Format(have) : "",
                    price = confirming ? UiStrings.StoreConfirm.Format(N(g.price)) : N(g.price),
                    priceInGems = true, confirming = confirming, canPress = true,
                    state = why switch
                    {
                        GoodLock.Owned => UiStrings.StoreOwned.Text,
                        GoodLock.OnBench => UiStrings.StoreOnBench.Text,
                        GoodLock.Workshop => UiStrings.StoreNeedWorkshop.Text,
                        GoodLock.HunterLevel => UiStrings.WorkshopNeedLevel.Format(recipe.hunterLevel),
                        GoodLock.Hunt => recipe.afterHuntText,
                        _ => "",
                    },
                    faded = why != GoodLock.None && why != GoodLock.Owned,
                });
            }
        }

        /// <summary>Under the cards: how the shop is doing, and "Try again" or "Restore purchases".</summary>
        void ShowNote()
        {
            bool money = tab == StoreTab.Offers || tab == StoreTab.Gems;
            bool lost = Shop.State == ShopState.Lost;
            note.gameObject.SetActive(money);
            noteButton.gameObject.SetActive(money && (lost || Shop.State == ShopState.Ready));
            if (!money) return;
            note.text = Shop.State switch
            {
                ShopState.Ready => Shop.BillingName == "test" ? UiStrings.StoreTestShop.Text : "",
                ShopState.Connecting => UiStrings.StoreConnecting.Text,
                ShopState.Lost => UiStrings.StoreLost.Text,
                _ => UiStrings.StoreNotHere.Text,
            };
            noteButtonLabel.text = lost ? UiStrings.StoreTryAgain.Text : UiStrings.StoreRestore.Text;
        }

        void NoteButton()
        {
            if (Shop.State == ShopState.Lost) Shop.Retry();
            else if (Shop.Restore()) toast.Show(UiStrings.StoreRestoring.Text);
        }

        void OnRestored(bool ok, int count) =>
            toast.Show((!ok ? UiStrings.StoreRestoreFailed : count > 0 ? UiStrings.StoreRestored : UiStrings.StoreRestoredNone).Text);

        // ---------- buying ----------

        void Press(StoreCard card)
        {
            if (Shop.TryGood(card.Id, out var g)) { PressGood(g); return; }
            Shop.Buy(card.Id);
        }

        void PressGood(GemGood g)
        {
            int have = Wallet.Get(Currency.Gems);
            if (have < g.price)
            {
                AnalyticsEvents.Log("store_gems_short", ("good", g.id), ("price", g.price), ("have", have));
                Select(StoreTab.Gems, false);
                toast.Show(UiStrings.StoreGemsShort.Format(N(g.price - have)));
                return;
            }
            if (confirmId != g.id)
            {
                confirmId = g.id;
                confirmUntil = Time.unscaledTime + ConfirmSeconds;
                Show();
                return;
            }
            confirmId = null;
            if (Shop.BuyGood(g.id, out var goods) == GoodResult.Bought)
            {
                if (buyCue) AudioService.Play(buyCue, Vector3.zero);
                toast.Show(GotText(goods));
            }
            Show();
        }

        /// <summary>A purchase with money ended: thanks with what it gave, or a line saying why not. The farm calls it,
        /// also for a payment that came through while the store was closed (then the line is the farm's).
        /// One thank-you at a time: <see cref="Thanking"/>.</summary>
        public void Report(PurchaseReport r, FarmToast farmToast)
        {
            var lineStrip = panel.IsOpen ? toast : farmToast;
            switch (r.result)
            {
                case BillingResult.Paid:
                    var what = Lines(r.goods, out var icons);
                    thanks.Open((r.restored ? UiStrings.StoreBackTitle : UiStrings.StoreThanksTitle).Text,
                                (r.restored ? UiStrings.StoreBackBody : UiStrings.StoreThanksBody).Text, Picture(r.productId), what, icons);
                    if (buyCue) AudioService.Play(buyCue, Vector3.zero);
                    break;
                case BillingResult.Pending: lineStrip.Show(UiStrings.StorePending.Text); break;
                case BillingResult.Unavailable: lineStrip.Show(UiStrings.StoreUnavailable.Text); break;
                case BillingResult.Failed: lineStrip.Show(UiStrings.StoreFailed.Text); break;
                // cancelled: the player closed it and knows
            }
        }

        // ---------- words and pictures ----------

        static string N(int n) => n.ToString("N0", CultureInfo.CurrentCulture);

        /// <summary>"You got 300 coins", "You got 5 wood, 5 iron, 5 leather".</summary>
        string GotText(StoreGoods g) => UiStrings.DailyGot.Format(string.Join(", ", Lines(g, out _)));

        /// <summary>What a purchase holds, a line each, the best first.</summary>
        string[] Lines(StoreGoods g, out Sprite[] icons)
        {
            var text = new List<string>();
            var pics = new List<Sprite>();
            void Line(string s, Sprite icon) { text.Add(s); pics.Add(icon); }
            if (g.HasItem) Line(string.IsNullOrEmpty(g.itemTitle) ? g.itemId : g.itemTitle, Picture(g.itemId));
            if (g.moreItems != null) foreach (var id in g.moreItems) Line(Workshop.TryRecipe(id, out var m) ? m.title : id, Picture(id));
            if (g.HasTool) Line($"{(Workshop.TryRecipe(g.toolId, out var r) ? r.title : g.toolId)} ×{g.toolUses}", Picture(g.toolId));
            if (g.gems > 0) Line(UiStrings.DailyAmountGems.Format(N(g.gems)), gemIcon);
            if (g.coins > 0) Line(UiStrings.DailyAmountCoins.Format(N(g.coins)), coinIcon);
            void Material(int n, Currency c, Sprite icon) { if (n > 0) Line(UiStrings.DailyAmountMaterial.Format(N(n), UiStrings.Currency(c).Text), icon); }
            Material(g.wood, Currency.Wood, woodIcon);
            Material(g.iron, Currency.Iron, ironIcon);
            Material(g.leather, Currency.Leather, leatherIcon);
            if (g.noAds) Line(UiStrings.StoreNoAdsLine.Text, noAdsIcon);
            icons = pics.ToArray();
            return text.ToArray();
        }

        Sprite Picture(string id)
        {
            int i = Array.IndexOf(pictureIds, id);
            return i >= 0 && i < pictures.Length ? pictures[i] : null;
        }
    }
}
