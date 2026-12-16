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
        [Tooltip("The hunter level under the farm's level bar (M3).")]
        [SerializeField] TMP_Text hunterLevel;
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

        [Tooltip("The hunt board (M3): the Hunt button and the raid alert open it.")]
        [SerializeField] HuntBoardPanel board;

        [Header("Daily missions and chest (M4)")]
        [SerializeField] DailyPanel daily;
        [SerializeField] Button dailyButton;
        [SerializeField] TMP_Text dailyLabel;
        [Tooltip("A badge with the number of things waiting: missions to claim, the chest, the bonus.")]
        [SerializeField] GameObject dailyBadge;
        [SerializeField] TMP_Text dailyBadgeCount;

        [Header("Trail camera (M4)")]
        [SerializeField] TrailCamPanel trailCam;
        [SerializeField] Button cameraButton;
        [SerializeField] TMP_Text cameraLabel;
        [Tooltip("Shown while the camera's photos are ready.")]
        [SerializeField] GameObject cameraBadge;

        [Header("Login ladder (M4)")]
        [SerializeField] LoginPanel login;
        [SerializeField] Button loginButton;
        [SerializeField] TMP_Text loginLabel;
        [Tooltip("Shown while today's reward is waiting.")]
        [SerializeField] GameObject loginBadge;

        [Header("The hunting dog (M4)")]
        [SerializeField] DogPanel dogPanel;
        [SerializeField] Game.Farm.FarmDog farmDog;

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
            huntButton.onClick.AddListener(OpenBoard);
            raidButton.onClick.AddListener(OpenBoard);
            if (board) board.Hunt += GoHunting;
            collectButton.onClick.AddListener(Collect);
            settingsButton.onClick.AddListener(() => toast.Show(UiStrings.FarmSettingsSoon.Text));
            if (coinsPlus) coinsPlus.onClick.AddListener(() => toast.Show(UiStrings.FarmStoreSoon.Text));
            if (gemsPlus) gemsPlus.onClick.AddListener(() => toast.Show(UiStrings.FarmStoreSoon.Text));
            if (welcomeOk) welcomeOk.onClick.AddListener(CloseWelcome);
            if (dailyButton) dailyButton.onClick.AddListener(OpenDaily);
            if (loginButton) loginButton.onClick.AddListener(() => OpenLogin(false));
            if (cameraButton) cameraButton.onClick.AddListener(OpenCamera);
            if (loadingCover) loadingCover.SetActive(false);
            buildingPanel.Message += toast.Show;
            if (dogPanel) dogPanel.Adopted += OnDogAdopted;
        }

        void OnEnable()
        {
            SceneFlow.Leaving += OnLeaving;
            Game.Farm.Farm.Changed += ShowFarm;
            Game.Farm.Farm.UpgradeFinished += OnUpgradeFinished;
            Game.Farm.Farm.FarmLevelUp += OnFarmLevelUp;
            Daily.Changed += ShowDaily;
            Daily.MissionDone += OnMissionDone;
            Login.Changed += ShowDaily;
            TrailCam.Changed += ShowDaily;
            if (farmCamera) farmCamera.BuildingTapped += OpenBuilding;
            if (farmCamera) farmCamera.DogTapped += OnDogTapped;
        }

        void OnDisable()
        {
            SceneFlow.Leaving -= OnLeaving;
            Game.Farm.Farm.Changed -= ShowFarm;
            Game.Farm.Farm.UpgradeFinished -= OnUpgradeFinished;
            Game.Farm.Farm.FarmLevelUp -= OnFarmLevelUp;
            Daily.Changed -= ShowDaily;
            Daily.MissionDone -= OnMissionDone;
            Login.Changed -= ShowDaily;
            TrailCam.Changed -= ShowDaily;
            if (farmCamera) farmCamera.BuildingTapped -= OpenBuilding;
            if (farmCamera) farmCamera.DogTapped -= OnDogTapped;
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
            if (dailyLabel) dailyLabel.text = UiStrings.DailyButton.Text;
            if (loginLabel) loginLabel.text = UiStrings.LoginButton.Text;
            if (cameraLabel) cameraLabel.text = UiStrings.CamButton.Text;
            Login.Begin();   // the ladder's first reward comes the day after the first farm visit
            Dog.Begin();     // so does the dog
            ShowFarm();
            ShowDaily();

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

            // the dog comes the day after the first visit (the veteran welcome goes first); the login reward follows its naming
            bool dogShown = !showWelcome && dogPanel && Dog.Due;
            if (dogShown) dogPanel.OpenArrival();

            // today's login reward, once a run per day (the veteran welcome goes first; the reward waits for the next visit)
            bool loginShown = false;
            if (!showWelcome && !dogShown && login && Login.Ready && autoLoginDay != Daily.Today)
            {
                autoLoginDay = Daily.Today;
                login.Open(true);
                loginShown = true;
            }

            AnalyticsEvents.Log("farm_open", ("next", next.hunt ? next.hunt.huntId : ""), ("coins", Wallet.Get(Currency.Coins)),
                                ("gems", Wallet.Get(Currency.Gems)), ("waiting", Game.Farm.Farm.Waiting), ("raid", Game.Farm.Farm.RaidActive),
                                ("farm_level", Game.Farm.Farm.FarmLevel), ("welcome", showWelcome), ("login", loginShown), ("dog", dogShown));
        }

        /// <summary>The day the login panel last opened by itself (per run: a farm visit after a hunt does not reopen it).</summary>
        static int autoLoginDay;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => autoLoginDay = 0;

        void Update()
        {
            if (farmCamera) farmCamera.InputEnabled = !AnyPanelOpen && !SceneFlow.Loading;
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            Game.Farm.Farm.Tick();
            ShowIncome();
            ShowDaily();   // a new day at midnight
        }

        bool AnyPanelOpen => buildingPanel.IsOpen || (welcome && welcome.IsOpen) || (board && board.IsOpen) || (daily && daily.IsOpen)
                             || (login && login.IsOpen) || (trailCam && trailCam.IsOpen) || (dogPanel && dogPanel.IsOpen);

        void ShowDaily()
        {
            if (loginBadge) loginBadge.SetActive(Login.Ready);
            if (cameraBadge) cameraBadge.SetActive(TrailCam.Ready);   // the photos are ready (checked each second)
            if (!dailyBadge) return;
            int waiting = Daily.Waiting;
            dailyBadge.SetActive(waiting > 0);
            if (dailyBadgeCount) dailyBadgeCount.text = waiting.ToString(CultureInfo.CurrentCulture);
        }

        void OpenDaily()
        {
            if (!daily || SceneFlow.Loading || AnyPanelOpen) return;
            daily.Open();
        }

        void OpenCamera()
        {
            if (!trailCam || SceneFlow.Loading || AnyPanelOpen) return;
            trailCam.Open();
        }

        void OpenLogin(bool automatic)
        {
            if (!login || SceneFlow.Loading || AnyPanelOpen) return;
            login.Open(automatic);
        }

        // ---------- the dog (M4) ----------

        void OnDogAdopted()
        {
            if (farmDog)
            {
                farmDog.Arrive();
                if (farmCamera) farmCamera.FocusOn(farmDog.Body.position, 0.25f);
            }
            toast.Show(UiStrings.DogArrived.Format(Dog.Name));
            // the login reward waited for the dog
            if (login && Login.Ready && autoLoginDay != Daily.Today)
            {
                autoLoginDay = Daily.Today;
                StartCoroutine(OpenLoginLater(4f));
            }
        }

        System.Collections.IEnumerator OpenLoginLater(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            OpenLogin(true);
        }

        void OnDogTapped(Game.Farm.FarmDog dog)
        {
            if (!dogPanel || SceneFlow.Loading || AnyPanelOpen) return;
            if (!Dog.Arrived)
            {
                if (Dog.Due) dogPanel.OpenArrival();
                else toast.Show(UiStrings.DogComing.Text);
                return;
            }
            dog.Greet(farmCamera ? farmCamera.transform.position : Camera.main.transform.position);
            StartCoroutine(OpenDogLater());
        }

        System.Collections.IEnumerator OpenDogLater()
        {
            yield return new WaitForSecondsRealtime(0.9f);   // the wag and the bark first
            if (!AnyPanelOpen && !SceneFlow.Loading) dogPanel.OpenInfo();
        }

        // collecting income can finish a mission while the player is on the farm
        void OnMissionDone(MissionDef def) => toast.Show(UiStrings.DailyMissionDone.Format(UiStrings.Mission(def)));

        void ShowFarm()
        {
            farmLevel.text = Game.Farm.Farm.FarmLevel.ToString(CultureInfo.CurrentCulture);
            levelFill.anchorMax = new Vector2(Mathf.Max(0.04f, Game.Farm.Farm.FarmLevelProgress), 1f);
            if (hunterLevel) hunterLevel.text = UiStrings.HunterLevel.Format(Game.Economy.Progression.HunterLevel);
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
            if (!b || !b.Definition || AnyPanelOpen || SceneFlow.Loading) return;
            if (farmCamera) farmCamera.FocusOn(b.FocusPoint);
            buildingPanel.Show(b.Definition);
            AnalyticsEvents.Log("farm_building_open", ("building", b.Definition.id), ("level", Game.Farm.Farm.State(b.Definition)?.level ?? 0));
        }

        string lastUpgrade;

        void OnUpgradeFinished(BuildingDefinition def, int level)
        {
            lastUpgrade = UiStrings.FarmUpgradeDone.Format(def.title, level);
            toast.Show(lastUpgrade);
            ShowFarm();
        }

        // comes right after the upgrade that caused it: one toast with both
        void OnFarmLevelUp(int before, int after)
        {
            string line = UiStrings.FarmLevelUp.Format(after);
            var opened = Game.Economy.Progression.UnlocksBetween(Game.Economy.UnlockTrack.Farm, before, after);
            if (opened.Count > 0) line += "  " + UiStrings.LevelUnlocked.Format(string.Join(", ", opened.ConvertAll(u => u.title)));
            toast.Show(string.IsNullOrEmpty(lastUpgrade) ? line : lastUpgrade + "\n" + line);
            lastUpgrade = null;
            ShowFarm();
        }

        void OpenBoard()
        {
            if (SceneFlow.Loading || AnyPanelOpen) return;
            // a farm built before the board: straight to the next hunt, as in M2
            if (!board) { GoHunting(next); return; }
            board.Open(catalog);
        }

        void GoHunting(HuntCatalog.Entry e)
        {
            if (!e.hunt || SceneFlow.Loading) return;
            AnalyticsEvents.Log("farm_hunt", ("hunt", e.hunt.huntId), ("raid", Game.Farm.Farm.RaidActive),
                                ("replay", SaveGame.Data.IsHuntDone(e.hunt.huntId)));
            SceneFlow.ToHunt(e.scene, e.hunt.huntId);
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
