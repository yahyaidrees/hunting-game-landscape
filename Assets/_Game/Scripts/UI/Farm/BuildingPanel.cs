using System.Globalization;
using Game.Ads;
using Game.Economy;
using Game.Farm;
using Game.Save;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// A building's panel (the approved field-journal design): its picture and level, what the next level
    /// changes and brings, and either the price with the Upgrade button, or the running upgrade with its time left
    /// and a gem button to finish it now, or the top level.
    /// </summary>
    public sealed class BuildingPanel : MonoBehaviour
    {
        [SerializeField] KitPanel panel;
        [SerializeField] TMP_Text title;
        [SerializeField] Image picture;
        [SerializeField] TMP_Text level;
        [SerializeField] KitStatRow[] stats = new KitStatRow[3];
        [SerializeField] TMP_Text note;
        [SerializeField] Sprite incomeIcon, shieldIcon, timerIcon;

        [Header("Price and Upgrade")]
        [SerializeField] GameObject costGroup;
        [SerializeField] TMP_Text costLabel;
        [SerializeField] GameObject coinCost, leatherCost, woodCost, ironCost;
        [SerializeField] TMP_Text coinAmount, leatherAmount, woodAmount, ironAmount;
        [SerializeField] Button upgradeButton;
        [SerializeField] TMP_Text upgradeLabel;

        [Header("Running upgrade")]
        [SerializeField] GameObject progressGroup;
        [SerializeField] TMP_Text progressTitle;
        [SerializeField] RectTransform progressFill;
        [SerializeField] TMP_Text timeLeft;
        [SerializeField] Button finishButton;
        [SerializeField] TMP_Text finishAmount;
        [Tooltip("Time off the upgrade, for an ad (M5).")]
        [SerializeField] AdOfferButton cutOffer;

        [Header("Top level")]
        [SerializeField] TMP_Text maxNote;

        [Tooltip("What happens to the building, told on the panel itself (the farm's toast is behind it).")]
        [SerializeField] FarmToast toast;

        static readonly Color Short = new Color32(0xC8, 0x45, 0x2F, 0xFF);

        BuildingDefinition def;
        float nextRefresh;

        /// <summary>Raised when an upgrade begins.</summary>
        public event System.Action<BuildingDefinition> Started;

        public bool IsOpen => panel && panel.IsOpen;
        public BuildingDefinition Showing => IsOpen ? def : null;

        void Awake()
        {
            upgradeButton.onClick.AddListener(Upgrade);
            finishButton.onClick.AddListener(FinishNow);
            cutOffer.Bind(AdPlacement.CutTimer, () => Upgrading && Ads.Ads.WorthCutting(Game.Farm.Farm.SecondsLeft(def)),
                          () => UiStrings.CutTimer(Game.Farm.Farm.SecondsLeft(def), Ads.Ads.CutSeconds), CutTimer, Tell);
        }

        bool Upgrading => def && (Game.Farm.Farm.State(def)?.Upgrading ?? false);

        void OnEnable()
        {
            Game.Farm.Farm.Changed += Refresh;
            Wallet.Changed += OnWallet;
        }

        void OnDisable()
        {
            Game.Farm.Farm.Changed -= Refresh;
            Wallet.Changed -= OnWallet;
        }

        void OnWallet(Currency c, int balance) => Refresh();

        public void Show(BuildingDefinition building)
        {
            def = building;
            toast.Clear();   // what it last said was about another building
            panel.Open();
            Refresh();
        }

        public void Close() => panel.Close();

        /// <summary>A message on the panel's own strip.</summary>
        public void Tell(string message) => toast.Show(message);

        void Update()
        {
            if (!def || Time.unscaledTime < nextRefresh) return;
            Refresh();
        }

        public void Refresh()
        {
            if (!def) return;
            nextRefresh = Time.unscaledTime + 0.5f;
            var state = Game.Farm.Farm.State(def);
            if (state == null) return;
            int lv = state.level;
            bool top = lv >= def.MaxLevel;
            var now = def.Level(lv);
            var nx = def.Level(lv + 1);

            title.text = def.title;
            if (def.icon) picture.sprite = def.icon;
            level.text = top || state.Upgrading ? UiStrings.BuildingLevel.Format(lv) : UiStrings.BuildingLevelNext.Format(lv, lv + 1);

            // what the next level changes
            int row = 0;
            string N(int v) => v.ToString("N0", CultureInfo.CurrentCulture);
            string PerHour(int v) => UiStrings.FarmPerHour.Format(N(v));
            string Next(string s) => top ? "" : s;
            if (def.kind == BuildingKind.Livestock)
            {
                SetRow(row++, incomeIcon, UiStrings.BuildingIncome.Text, PerHour(now.incomePerHour), Next(PerHour(nx.incomePerHour)));
                SetRow(row++, def.animalsIcon ? def.animalsIcon : def.icon, def.animalsLabel, N(now.animals), Next(N(nx.animals)));
            }
            else
            {
                SetRow(row++, shieldIcon, UiStrings.BuildingRaidLoss.Text, now.raidLossPercent + "%", Next(nx.raidLossPercent + "%"));
            }
            if (!top && !state.Upgrading)
                SetRow(row++, timerIcon, UiStrings.BuildingBuildTime.Text, UiStrings.Duration(Game.Farm.Farm.UpgradeSeconds(def)), null);
            for (int i = row; i < stats.Length; i++) if (stats[i]) stats[i].gameObject.SetActive(false);

            bool free = Game.Farm.Farm.NextIsFree && !top && !state.Upgrading;
            string brings = top || string.IsNullOrEmpty(nx.brings) ? def.description : nx.brings;
            note.text = free ? UiStrings.BuildingFreeNote.Text + "\n" + brings : brings;

            costGroup.SetActive(!top && !state.Upgrading);
            progressGroup.SetActive(state.Upgrading);
            maxNote.gameObject.SetActive(top && !state.Upgrading);
            maxNote.text = UiStrings.BuildingMaxLevel.Text;

            if (!top && !state.Upgrading)
            {
                var cost = Game.Farm.Farm.Cost(def);
                costLabel.text = UiStrings.BuildingCost.Text;
                Price(coinCost, coinAmount, cost.coins, Currency.Coins, free);
                Price(leatherCost, leatherAmount, cost.leather, Currency.Leather, false);
                Price(woodCost, woodAmount, cost.wood, Currency.Wood, false);
                Price(ironCost, ironAmount, cost.iron, Currency.Iron, false);
                upgradeLabel.text = (free ? UiStrings.BuildingUpgradeFree : UiStrings.BuildingUpgrade).Text;
                var block = Game.Farm.Farm.Block(def);
                upgradeButton.interactable = block == UpgradeBlock.None;
                if (block == UpgradeBlock.BuildersBusy) note.text = UiStrings.BuildingBusy.Text;
            }
            if (state.Upgrading)
            {
                progressTitle.text = UiStrings.BuildingUpgrading.Format(lv + 1);
                progressFill.anchorMax = new Vector2(Mathf.Max(0.04f, Game.Farm.Farm.Progress(def)), 1f);
                timeLeft.text = UiStrings.BuildingTimeLeft.Format(UiStrings.Duration(Game.Farm.Farm.SecondsLeft(def)));
                int gems = Game.Farm.Farm.FinishNowGems(def);
                finishAmount.text = $"{UiStrings.BuildingFinishNow.Text}  {N(gems)}";
            }
            cutOffer.Look();
        }

        void SetRow(int i, Sprite icon, string label, string value, string next)
        {
            if (i >= stats.Length || !stats[i]) return;
            stats[i].gameObject.SetActive(true);
            stats[i].Set(icon, label, value, next);
        }

        void Price(GameObject group, TMP_Text text, int amount, Currency c, bool free)
        {
            bool show = amount > 0 || (free && c == Currency.Coins);
            group.SetActive(show);
            if (!show) return;
            text.text = free ? "0" : amount.ToString("N0", CultureInfo.CurrentCulture);
            text.color = Wallet.CanAfford(c, amount) ? UiPalette.Ink : Short;
        }

        void Upgrade()
        {
            if (!def) return;
            switch (Game.Farm.Farm.TryUpgrade(def))
            {
                case UpgradeResult.Started:
                case UpgradeResult.Free:
                    Tell(UiStrings.FarmUpgradeStarted.Format(UiStrings.Duration(Game.Farm.Farm.SecondsLeft(def))));
                    Started?.Invoke(def);
                    break;
                case UpgradeResult.NotEnough:
                    var c = Game.Farm.Farm.ShortOf(Game.Farm.Farm.Cost(def));
                    Tell(UiStrings.FarmNotEnough.Format(UiStrings.Currency(c).Text));
                    break;
                default:
                    if (Game.Farm.Farm.Block(def) == UpgradeBlock.BuildersBusy) Tell(UiStrings.FarmBuilderBusy.Text);
                    break;
            }
            Refresh();
        }

        void FinishNow()
        {
            if (!def) return;
            if (!Game.Farm.Farm.TryFinishNow(def)) Tell(UiStrings.FarmNotEnoughGems.Text);
            Refresh();
        }

        // an ad was watched for it (an upgrade it finishes is told by the farm)
        void CutTimer()
        {
            if (Game.Farm.Farm.CutTimer(def, Ads.Ads.CutSeconds) && Upgrading)
                Tell(UiStrings.AdTimerCut.Format(UiStrings.Duration(Ads.Ads.CutSeconds)));
            Refresh();
        }
    }
}
