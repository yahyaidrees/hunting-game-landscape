using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Analytics;
using Game.Core.Audio;
using Game.Economy;
using Game.Hunt;
using Game.Save;
using Game.UI.Farm;
using Game.UI.Kit;
using Game.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The gun rack (plan section 12, "Armory"; owner, 2026-12-25: more guns): every gun in a list on the left, the one looked
    /// at on the right with its picture, a line about it and five bars held against the gun in hand, and under them the one
    /// thing to do with it: take it along, buy it, or read how to get it. On the farm behind the Guns button; on a hunt's
    /// briefing behind the gun slip.
    /// </summary>
    public sealed class GunRackView : MonoBehaviour
    {
        [SerializeField] GunCatalog catalog;
        [SerializeField] KitPanel panel;
        [SerializeField] TMP_Text title;
        [Header("The list")]
        [SerializeField] ScrollRect scroll;
        [Tooltip("Copied for each gun.")]
        [SerializeField] GunRackRow template;
        [Tooltip("From one row to the next.")]
        [SerializeField] float pitch = 140f;
        [Header("The gun looked at")]
        [SerializeField] Image picture;
        [Tooltip("The picture of a gun that has none of its own.")]
        [SerializeField] Sprite anyGun;
        [SerializeField] TMP_Text gunName, facts, description;
        [Tooltip("Damage, range, steadiness, reloading, quietness.")]
        [SerializeField] GunStatBar[] bars = Array.Empty<GunStatBar>();
        [SerializeField] TMP_Text compare;
        [Header("What to do with it")]
        [SerializeField] Button action;
        [SerializeField] TMP_Text actionLabel;
        [SerializeField] Image actionBack;
        [SerializeField] GameObject actionCoin;
        [Tooltip("In the button's place: in your hands, or how to get it.")]
        [SerializeField] TMP_Text state;
        [SerializeField] Color takeColor = Color.yellow, buyColor = Color.green;
        [SerializeField] Color takeWords = Color.black, buyWords = Color.white;
        [Header("The rest")]
        [Tooltip("Leads to the store; only on the farm.")]
        [SerializeField] Button coinsPlus;
        [SerializeField] FarmToast toast;
        [SerializeField] SoundCue buyCue, takeCue;

        readonly List<GunRackRow> rows = new List<GunRackRow>();
        WeaponDefinition looked;

        public bool IsOpen => panel && panel.IsOpen;
        /// <summary>The player asks for coins: the farm opens the store.</summary>
        public event Action CoinsWanted;

        void Awake()
        {
            action.onClick.AddListener(Act);
            if (coinsPlus) coinsPlus.onClick.AddListener(() => CoinsWanted?.Invoke());
            template.gameObject.SetActive(false);
        }

        void OnEnable() => Wallet.Changed += OnWallet;
        void OnDisable() => Wallet.Changed -= OnWallet;
        void OnWallet(Currency c, int balance) { if (c == Currency.Coins && looked) Show(); }

        /// <summary>Something can be bought that could not when the rack was last looked at (the farm button's badge).</summary>
        public bool News => catalog && Guns.News(SaveGame.Data, catalog.guns, Progression.HunterLevel, Wallet.Get(Currency.Coins));

        /// <param name="from">What was tapped (analytics).</param>
        public void Open(string from)
        {
            var d = SaveGame.Data;
            panel.Open();
            title.text = UiStrings.GunsTitle.Text;
            compare.text = UiStrings.GunCompare.Text;
            var guns = Guns.OnRack(d, catalog.guns);
            Fill(guns);
            looked = Guns.InHand(d, guns);
            Guns.MarkSeen(d, guns, Progression.HunterLevel, Wallet.Get(Currency.Coins));
            AnalyticsEvents.Log("guns_open", ("from", from), ("weapon", Id(looked)), ("hunter_level", Progression.HunterLevel), ("coins", Wallet.Get(Currency.Coins)));
            Show();
            ShowRow(guns.IndexOf(looked), guns.Count);
        }

        public void Close() => panel.Close();

        static string Id(WeaponDefinition w) => !w || string.IsNullOrEmpty(w.itemId) ? "starter" : w.itemId;
        static string N(int n) => n.ToString("N0", CultureInfo.CurrentCulture);
        Sprite Picture(WeaponDefinition w) => w.picture ? w.picture : anyGun;

        // ---------- the list ----------

        void Fill(List<WeaponDefinition> guns)
        {
            while (rows.Count < guns.Count)
            {
                var r = Instantiate(template, template.transform.parent);
                var at = (RectTransform)r.transform;
                at.anchoredPosition = new Vector2(at.anchoredPosition.x, -rows.Count * pitch);
                r.Pressed += Look;
                rows.Add(r);
            }
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].gameObject.SetActive(i < guns.Count);
                if (i < guns.Count) rows[i].Bind(guns[i], Picture(guns[i]));
            }
            scroll.content.sizeDelta = new Vector2(scroll.content.sizeDelta.x, guns.Count * pitch);
        }

        // so that the gun in hand is in view when the rack opens
        void ShowRow(int row, int count)
        {
            float room = scroll.viewport.rect.height, more = Mathf.Max(0f, count * pitch - room);
            scroll.StopMovement();
            scroll.content.anchoredPosition = new Vector2(scroll.content.anchoredPosition.x, Mathf.Clamp((row + 0.5f) * pitch - room * 0.5f, 0f, more));
        }

        void Look(GunRackRow row)
        {
            looked = row.Gun;
            Show();
        }

        // ---------- what is on show ----------

        void Show()
        {
            var d = SaveGame.Data;
            int level = Progression.HunterLevel;
            var inHand = Guns.InHand(d, catalog.guns);
            foreach (var r in rows)
            {
                if (!r.gameObject.activeSelf) continue;
                var s = Guns.StateOf(d, r.Gun, inHand, level);
                r.Show(s, Short(r.Gun, s), Wallet.CanAfford(Currency.Coins, Guns.Price(r.Gun)), r.Gun == looked);
            }
            if (looked) ShowGun(d, inHand, level);
        }

        static string Short(WeaponDefinition w, GunState s) => s switch
        {
            GunState.InHand => UiStrings.GunInHand.Text,
            GunState.Owned => UiStrings.GunYours.Text,
            GunState.ForSale => N(Guns.Price(w)),
            GunState.LevelLow => UiStrings.HunterLevel.Format(Guns.Level(w)),
            _ => UiStrings.GunReward.Text,
        };

        void ShowGun(SaveData d, WeaponDefinition inHand, int level)
        {
            var w = looked;
            bool scope = WeaponLoadout.ScopeFitted(d, w);
            picture.sprite = Picture(w);
            gunName.text = w.displayName;
            facts.text = UiStrings.GunFacts.Format(GunStats.Zoom(w, scope), w.magazineSize);
            description.text = w.description;

            var mine = new GunStats(w, scope).Bars;
            var hand = inHand && inHand != w ? new GunStats(inHand, WeaponLoadout.ScopeFitted(d, inHand)).Bars : null;
            var words = UiStrings.GunBars;
            for (int i = 0; i < bars.Length; i++) bars[i].Show(words[i].Text, mine[i], hand != null ? hand[i] : -1f);
            compare.gameObject.SetActive(hand != null);

            var s = Guns.StateOf(d, w, inHand, level);
            bool take = s == GunState.Owned, buy = s == GunState.ForSale;
            action.gameObject.SetActive(take || buy);
            actionCoin.SetActive(buy);
            actionBack.color = UiPalette.TintFor(buy ? buyColor : takeColor);
            actionLabel.color = buy ? buyWords : takeWords;
            if (take || buy) actionLabel.text = take ? UiStrings.GunTake.Text : UiStrings.GunBuy.Format(N(Guns.Price(w)));
            state.gameObject.SetActive(!take && !buy);
            state.text = s == GunState.InHand ? UiStrings.GunInHand.Text
                       : s == GunState.LevelLow ? UiStrings.GunNeedLevel.Format(Guns.Level(w), level) : w.howToGet;
        }

        // ---------- taking and buying ----------

        void Act()
        {
            var w = looked;
            if (!w) return;
            if (Guns.Owns(SaveGame.Data, w))
            {
                if (!Guns.Take(w)) return;
                Sound(takeCue);
                toast.Show(UiStrings.GunTaken.Format(w.displayName));
            }
            else
            {
                int missing = Guns.Price(w) - Wallet.Get(Currency.Coins);
                if (missing > 0)
                {
                    AnalyticsEvents.Log("gun_coins_short", ("weapon", Id(w)), ("price", Guns.Price(w)), ("missing", missing));
                    toast.Show(UiStrings.GunCoinsShort.Format(N(missing)));
                    return;
                }
                if (!Guns.Buy(w)) return;
                Sound(buyCue);
                toast.Show(UiStrings.GunBought.Format(w.displayName));
            }
            Show();
        }

        static void Sound(SoundCue cue) { if (cue) AudioService.Play(cue, Vector3.zero); }
    }
}
