using System.Collections.Generic;
using System.Globalization;
using Game.Core.Analytics;
using Game.Core.Flow;
using Game.Economy;
using Game.Farm;
using Game.Hunt;
using Game.Save;
using Game.UI.Farm;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The farm home screen (Phase 2 plan, M2; plan section 12): over the live 3D farm, the top bar (farm level,
    /// coins, gems, settings), the livestock income to collect on the left, the raid alert and the big Hunt
    /// button on the right, a tag over each building, and the building panel when one is tapped. Players of the
    /// old game see the veteran welcome first (decision 7).
    /// </summary>
    public sealed class FarmHomeView : MonoBehaviour
    {
        [SerializeField] HuntCatalog catalog;
        [SerializeField] FarmCatalog farmCatalog;
        [SerializeField] FarmCamera farmCamera;

        [Header("Top bar")]
        [SerializeField] TMP_Text farmLevel;
        [SerializeField] TMP_Text farmName;
        [SerializeField] RectTransform levelFill;
        [SerializeField] Button settingsButton;
        [SerializeField] Button coinsPlus, gemsPlus;

        [Header("Income (left)")]
        [SerializeField] TMP_Text incomeTitle;
        [SerializeField] TMP_Text incomeAmount;
        [SerializeField] TMP_Text incomeRate;
        [SerializeField] RectTransform storageFill;
        [SerializeField] Button collectButton;
        [SerializeField] TMP_Text collectLabel;

        [Header("Raid and hunt (right)")]
        [SerializeField] GameObject raidAlert;
        [SerializeField] Button raidButton;
        [SerializeField] TMP_Text raidTitle;
        [SerializeField] TMP_Text raidLoss;
        [SerializeField] Button huntButton;
        [SerializeField] TMP_Text huntLabel;
        [SerializeField] TMP_Text huntNext;

        [Header("Buildings")]
        [SerializeField] BuildingPanel buildingPanel;
        [SerializeField] BuildingMarker markerPrefab;
        [SerializeField] RectTransform markerLayer;
        [SerializeField] FarmToast toast;

        [Header("Veteran welcome")]
        [SerializeField] KitPanel welcome;
        [SerializeField] TMP_Text welcomeTitle;
        [SerializeField] TMP_Text welcomeBody;
        [SerializeField] Button welcomeOk;
        [SerializeField] TMP_Text welcomeOkLabel;

        [Header("Loading")]
        [SerializeField] GameObject loadingCover;
        [SerializeField] TMP_Text loadingText;

        HuntCatalog.Entry next;
        readonly List<BuildingMarker> markers = new List<BuildingMarker>();
        float nextTick;

        void Awake()
        {
            huntButton.onClick.AddListener(GoHunting);
            raidButton.onClick.AddListener(GoHunting);
            collectButton.onClick.AddListener(Collect);
            settingsButton.onClick.AddListener(() => toast.Show(UiStrings.FarmSettingsSoon.Text));
            if (coinsPlus) coinsPlus.onClick.AddListener(() => toast.Show(UiStrings.FarmStoreSoon.Text));
            if (gemsPlus) gemsPlus.onClick.AddListener(() => toast.Show(UiStrings.FarmStoreSoon.Text));
            if (welcomeOk) welcomeOk.onClick.AddListener(CloseWelcome);
            if (loadingCover) loadingCover.SetActive(false);
            buildingPanel.Message += toast.Show;
        }

        void OnEnable()
        {
            SceneFlow.Leaving += OnLeaving;
            Game.Farm.Farm.Changed += ShowFarm;
            Game.Farm.Farm.UpgradeFinished += OnUpgradeFinished;
            if (farmCamera) farmCamera.BuildingTapped += OpenBuilding;
        }

        void OnDisable()
        {
            SceneFlow.Leaving -= OnLeaving;
            Game.Farm.Farm.Changed -= ShowFarm;
            Game.Farm.Farm.UpgradeFinished -= OnUpgradeFinished;
            if (farmCamera) farmCamera.BuildingTapped -= OpenBuilding;
        }

        void Start()
        {
            var save = SaveGame.Data;
            Wallet.GiveOnceGrants();   // a farm opened straight from the editor
            Game.Farm.Farm.Open(farmCatalog);

            foreach (var b in FindObjectsByType<FarmBuilding>(FindObjectsSortMode.None))
            {
                if (!b.Definition) continue;
                var m = Instantiate(markerPrefab, markerLayer);
                m.gameObject.SetActive(true);
                m.Bind(b, farmCamera ? farmCamera.GetComponent<Camera>() : Camera.main);
                m.Tapped += OpenBuilding;
                markers.Add(m);
            }

            farmName.text = UiStrings.FarmName.Text;
            incomeTitle.text = UiStrings.FarmIncomeTitle.Text;
            collectLabel.text = UiStrings.FarmCollect.Text;
            raidTitle.text = UiStrings.FarmRaidAlert.Text;
            huntLabel.text = UiStrings.FarmHunt.Text;
            next = catalog ? catalog.Next(save) : default;
            huntNext.text = next.hunt ? next.hunt.title : "";
            huntButton.interactable = next.hunt;
            ShowFarm();

            var v = save.veteran;
            bool showWelcome = welcome && v.isVeteran && !v.welcomeSeen;
            if (showWelcome)
            {
                welcomeTitle.text = UiStrings.WelcomeTitle.Text;
                var body = UiStrings.WelcomeBody.Format(EconomyValues.VeteranGems);
                if (save.entitlements.noAds) body += "\n\n" + UiStrings.WelcomeAdsKept.Text;
                welcomeBody.text = body;
                welcomeOkLabel.text = UiStrings.WelcomeOk.Text;
                welcome.Open();
            }
            else if (welcome) welcome.gameObject.SetActive(false);

            AnalyticsEvents.Log("farm_open", ("next", next.hunt ? next.hunt.huntId : ""), ("coins", Wallet.Get(Currency.Coins)),
                                ("gems", Wallet.Get(Currency.Gems)), ("waiting", Game.Farm.Farm.Waiting), ("raid", Game.Farm.Farm.RaidActive),
                                ("farm_level", Game.Farm.Farm.FarmLevel), ("welcome", showWelcome));
        }

        void Update()
        {
            if (farmCamera) farmCamera.InputEnabled = !buildingPanel.IsOpen && !(welcome && welcome.IsOpen) && !SceneFlow.Loading;
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            Game.Farm.Farm.Tick();
            ShowIncome();
        }

        void ShowFarm()
        {
            farmLevel.text = Game.Farm.Farm.FarmLevel.ToString(CultureInfo.CurrentCulture);
            levelFill.anchorMax = new Vector2(Mathf.Max(0.04f, Game.Farm.Farm.FarmLevelProgress), 1f);
            bool raid = Game.Farm.Farm.RaidActive;
            raidAlert.SetActive(raid);
            if (raid) raidLoss.text = UiStrings.FarmRaidLoss.Format(Mathf.RoundToInt((float)(Game.Farm.Farm.RaidLoss * 100)));
            ShowIncome();
        }

        void ShowIncome()
        {
            int waiting = Game.Farm.Farm.Waiting;
            double cap = Game.Farm.Farm.Capacity;
            incomeAmount.text = waiting.ToString("N0", CultureInfo.CurrentCulture);
            bool full = cap > 0 && waiting >= Mathf.FloorToInt((float)cap);
            incomeRate.text = full ? UiStrings.FarmStorageFull.Text
                                   : UiStrings.FarmPerHour.Format(Mathf.RoundToInt((float)Game.Farm.Farm.IncomePerHour).ToString("N0", CultureInfo.CurrentCulture));
            incomeRate.color = full ? UiPalette.Alert : UiPalette.Slate;
            storageFill.anchorMax = new Vector2(cap > 0 ? Mathf.Clamp(waiting / (float)cap, 0.04f, 1f) : 0.04f, 1f);
            collectButton.interactable = waiting > 0;
        }

        void Collect()
        {
            int n = Game.Farm.Farm.Collect();
            if (n > 0) toast.Show(UiStrings.FarmCollected.Format(n.ToString("N0", CultureInfo.CurrentCulture)));
            ShowIncome();
        }

        void OpenBuilding(FarmBuilding b)
        {
            if (!b || !b.Definition || buildingPanel.IsOpen || SceneFlow.Loading) return;
            if (farmCamera) farmCamera.FocusOn(b.FocusPoint);
            buildingPanel.Show(b.Definition);
            AnalyticsEvents.Log("farm_building_open", ("building", b.Definition.id), ("level", Game.Farm.Farm.State(b.Definition)?.level ?? 0));
        }

        void OnUpgradeFinished(BuildingDefinition def, int level)
        {
            toast.Show(UiStrings.FarmUpgradeDone.Format(def.title, level));
            ShowFarm();
        }

        void GoHunting()
        {
            if (!next.hunt || SceneFlow.Loading) return;
            AnalyticsEvents.Log("farm_hunt", ("hunt", next.hunt.huntId), ("raid", Game.Farm.Farm.RaidActive));
            SceneFlow.ToHunt(next.scene, next.hunt.huntId);
        }

        void CloseWelcome()
        {
            SaveGame.Data.veteran.welcomeSeen = true;
            SaveGame.Save();
            AnalyticsEvents.Log("veteran_welcome_seen");
            welcome.Close();
        }

        void OnLeaving(string scene)
        {
            Game.Farm.Farm.Tick();   // income counted up to the moment the farm is left
            if (!loadingCover) return;
            loadingCover.SetActive(true);
            if (loadingText) loadingText.text = UiStrings.Loading.Text;
        }
    }
}
