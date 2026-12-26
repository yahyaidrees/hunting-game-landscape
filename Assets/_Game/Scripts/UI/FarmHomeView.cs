using System.Collections.Generic;
using System.Globalization;
using Game.Ads;
using Game.Core.Analytics;
using Game.Core.Audio;
using Game.Core.Consent;
using Game.Core.Flow;
using Game.Economy;
using Game.Farm;
using Game.Hunt;
using Game.Save;
using Game.Store;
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
    public sealed partial class FarmHomeView : MonoBehaviour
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
        [Tooltip("Sound, graphics, controls and privacy (M5).")]
        [SerializeField] SettingsPanel settings;
        [SerializeField] Button coinsPlus, gemsPlus;

        [Header("Income (left)")]
        [SerializeField] TMP_Text incomeTitle;
        [SerializeField] TMP_Text incomeAmount;
        [SerializeField] TMP_Text incomeRate;
        [SerializeField] RectTransform storageFill;
        [SerializeField] Button collectButton;
        [SerializeField] TMP_Text collectLabel;
        [Tooltip("Beside Collect: twice as much, for an ad (M5).")]
        [SerializeField] AdOfferButton doubleOffer;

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

        [Header("The legend's sign (Gate C)")]
        [SerializeField] LegendPanel legend;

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

        [Header("The workshop and the cage trap (M4)")]
        [SerializeField] WorkshopPanel workshopPanel;
        [SerializeField] FarmWorkshop farmWorkshop;
        [SerializeField] FarmTrap farmTrap;
        [SerializeField] WorldTag tagPrefab;
        [SerializeField] Sprite workshopIcon;
        [SerializeField] Sprite trapIcon;
        [SerializeField] FarmWoodpile farmWoodpile;
        [SerializeField] Sprite woodIcon;
        [SerializeField] SoundCue woodCue;
        [Tooltip("Over the raid alert while a raid is on and the cage trap is not set: a tap sets it.")]
        [SerializeField] Button raidTrapHint;
        [SerializeField] TMP_Text raidTrapHintLabel;

        [Header("The store (M5)")]
        [SerializeField] StorePanel store;
        [SerializeField] Button storeButton;
        [SerializeField] TMP_Text storeLabel;
        [Tooltip("The starter pack's tag under the store button, for the 48 hours it is on offer.")]
        [SerializeField] Button starterTag;
        [SerializeField] TMP_Text starterTitle, starterTime;
        [Tooltip("Shown until the player has looked at the offer.")]
        [SerializeField] GameObject starterDot;

        [Header("The gun rack")]
        [SerializeField] GunRackView gunRack;
        [SerializeField] Button gunsButton;
        [SerializeField] TMP_Text gunsLabel;
        [Tooltip("Shown while a gun can be bought that the player has not seen on the rack since.")]
        [SerializeField] GameObject gunsBadge;

        [Header("The hunter pass (M5)")]
        [SerializeField] PassPanel pass;
        [Tooltip("There from the player's first season on.")]
        [SerializeField] Button passButton;
        [SerializeField] TMP_Text passTitle, passLine;
        [Tooltip("A badge with the number of rewards waiting.")]
        [SerializeField] GameObject passBadge;
        [SerializeField] TMP_Text passBadgeCount;

        [Header("Buildings")]
        [SerializeField] BuildingPanel buildingPanel;
        [SerializeField] BuildingMarker markerPrefab;
        [SerializeField] FarmTags tags;
        [SerializeField] FarmToast toast;

        [Header("Veteran welcome")]
        [SerializeField] KitPanel welcome;
        [SerializeField] TMP_Text welcomeTitle;
        [SerializeField] TMP_Text welcomeBody;
        [SerializeField] Button welcomeOk;
        [SerializeField] TMP_Text welcomeOkLabel;

        [Header("A question to the player: farm alerts (M4), the cloud save (M6)")]
        [SerializeField] KitPanel ask;
        [SerializeField] TMP_Text askTitle, askBody, askYesLabel, askNoLabel;
        [SerializeField] Button askYes, askNo;
        [SerializeField] Image askIcon;
        [SerializeField] Sprite alertsIcon, cloudIcon;

        [Header("Loading")]
        [SerializeField] GameObject loadingCover;
        [SerializeField] TMP_Text loadingText;

        HuntCatalog.Entry next;
        readonly List<BuildingMarker> markers = new List<BuildingMarker>();
        float nextTick;
        /// <summary>Messages waiting for the panels to close (the farm's toast sits behind them), told one after the other.
        /// Kept over scenes: what a player who left at once did not see is told at the next visit. So each is worded when its
        /// turn comes, from the game's state alone, and gives nothing if it is no longer true by then.</summary>
        static readonly Queue<System.Func<string>> news = new Queue<System.Func<string>>();
        /// <summary>A season of the pass that is over, with rewards that were still waiting: its card comes when nothing else
        /// is open. Kept over scenes too.</summary>
        static PassNews seasonOver;
        bool craftWasReady;
        void Awake()
        {
            huntButton.onClick.AddListener(OpenBoard);
            raidButton.onClick.AddListener(OpenBoard);
            if (board) board.Hunt += GoHunting;
            if (legend) legend.ToBoard += () => { if (board) board.Open(catalog, true); };
            if (legend && board) board.ReadClue += () => { board.Close(); legend.Open("board"); };
            collectButton.onClick.AddListener(Collect);
            settingsButton.onClick.AddListener(OpenSettings);
            if (coinsPlus) coinsPlus.onClick.AddListener(() => OpenStore(StoreTab.Coins, "coins_plus"));
            if (gemsPlus) gemsPlus.onClick.AddListener(() => OpenStore(StoreTab.Gems, "gems_plus"));
            if (storeButton) storeButton.onClick.AddListener(() => OpenStore(StoreTab.Offers, "button"));
            if (starterTag) starterTag.onClick.AddListener(() => OpenStore(StoreTab.Offers, "starter_tag"));
            if (gunsButton) gunsButton.onClick.AddListener(OpenGuns);
            if (gunRack) gunRack.CoinsWanted += CoinsFromRack;
            if (passButton) passButton.onClick.AddListener(() => OpenPass("button"));
            if (store) store.PassWanted += PassFromStore;
            if (welcomeOk) welcomeOk.onClick.AddListener(CloseWelcome);
            if (askYes) askYes.onClick.AddListener(() => Answer(true));
            if (askNo) askNo.onClick.AddListener(() => Answer(false));
            if (dailyButton) dailyButton.onClick.AddListener(OpenDaily);
            if (loginButton) loginButton.onClick.AddListener(() => OpenLogin(false));
            if (cameraButton) cameraButton.onClick.AddListener(OpenCamera);
            if (loadingCover) loadingCover.SetActive(false);
            if (dogPanel) dogPanel.Adopted += OnDogAdopted;
            if (workshopPanel) workshopPanel.Collected += OnCrafted;
            if (raidTrapHint) raidTrapHint.onClick.AddListener(() => { if (farmTrap) OnTrapTapped(farmTrap); });
            doubleOffer.ShownChanged += MakeRoom;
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
            Shop.Changed += ShowStarter;
            Shop.Finished += OnPurchase;
            HunterPass.Changed += ShowPass;
            CloudOn();
            buildingPanel.Started += OnUpgradeStarted;
            if (farmCamera) farmCamera.BuildingTapped += OpenBuilding;
            if (farmCamera) farmCamera.DogTapped += OnDogTapped;
            if (farmCamera) farmCamera.WorkshopTapped += OnWorkshopTapped;
            if (farmCamera) farmCamera.TrapTapped += OnTrapTapped;
            if (farmCamera) farmCamera.WoodpileTapped += OnWoodpileTapped;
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
            Shop.Changed -= ShowStarter;
            Shop.Finished -= OnPurchase;
            HunterPass.Changed -= ShowPass;
            CloudOff();
            buildingPanel.Started -= OnUpgradeStarted;
            if (farmCamera) farmCamera.BuildingTapped -= OpenBuilding;
            if (farmCamera) farmCamera.DogTapped -= OnDogTapped;
            if (farmCamera) farmCamera.WorkshopTapped -= OnWorkshopTapped;
            if (farmCamera) farmCamera.TrapTapped -= OnTrapTapped;
            if (farmCamera) farmCamera.WoodpileTapped -= OnWoodpileTapped;
        }

        void Start()
        {
            var save = SaveGame.Data;
            Wallet.GiveOnceGrants();   // a farm opened straight from the editor
            Daily.CheckClock();        // before anything asks what day it is
            Game.Farm.Farm.Open(farmCatalog);

            // the tags over the farm stand beside the screen's buttons
            tags.Bind(farmCamera ? farmCamera.GetComponent<Camera>() : Camera.main, (RectTransform)huntButton.transform.parent);
            foreach (var b in FindObjectsByType<FarmBuilding>(FindObjectsSortMode.None))
            {
                if (!b.Definition) continue;
                var m = Instantiate(markerPrefab, tags.transform);
                m.gameObject.SetActive(true);
                m.Bind(b);
                m.Tapped += OpenBuilding;
                markers.Add(m);
                tags.Add(m);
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
            if (storeLabel) storeLabel.text = UiStrings.StoreTitle.Text;
            if (gunsLabel) gunsLabel.text = UiStrings.GunsButton.Text;
            Login.Begin();   // the ladder's first reward comes the day after the first farm visit
            CloudOpened();   // M6: what another phone stored, and this farm for it
            BeginShop();     // M5: connects to Google Play; the starter pack's offer opens the day after too
            Ads.Ads.Prepare();   // M5: from the first won hunt on; where players must be asked first, AskConsent does
            Dog.Begin();     // so does the dog
            ShowWorkshopVisit(Workshop.Visit());   // M4: the workshop goes up the day after the first visit
            craftWasReady = Workshop.Ready;
            PassVisit();     // M5: the pass opens with it
            AddWorldTags();
            doubleOffer.Bind(AdPlacement.DoubleIncome, () => Game.Farm.Farm.Waiting >= Ads.Ads.IncomeFrom,
                             () => UiStrings.AdDoubleIncome.Text, CollectDoubled, toast.Show);
            GuideOpened();   // Gate C: the ranger's words on a new player's first visit
            ShowFarm();
            ShowDaily();
            ShowStarter();
            ShowPass();
            ShowGuns();

            var v = save.veteran;
            bool showWelcome = welcome && v.isVeteran && !v.welcomeSeen;
            if (showWelcome)
            {
                welcomeTitle.text = UiStrings.WelcomeTitle.Text;
                var body = UiStrings.WelcomeBody.Format(EconomyValues.VeteranGems);
                if (save.entitlements.unlockAll) body += "\n\n" + UiStrings.WelcomeUnlockKept.Text;
                else if (save.entitlements.noAds) body += "\n\n" + UiStrings.WelcomeAdsKept.Text;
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

        /// <summary>The farm has said that the starter pack is on offer (per run).</summary>
        static bool starterTold;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { autoLoginDay = 0; starterTold = false; news.Clear(); seasonOver = default; }

        void Update()
        {
            if (farmCamera) farmCamera.InputEnabled = !AnyPanelOpen && !SceneFlow.Loading && !Ads.Ads.Showing;
            Guide();
            if (Ads.Ads.Showing || Privacy.Asking) return;   // nothing is told under an ad or the consent form
            ShowPurchase();
            ShowSeasonOver();
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            Daily.CheckClock();
            Game.Farm.Farm.Tick();
            ShowIncome();
            ShowDaily();   // a new day at midnight
            ShowRaid();    // a raid can start, and the trap spring, while the farm is open
            BeginShop();
            Shop.Tick();
            ShowStarter();   // its time left
            WorkshopTick();
            PassVisit();     // a season can end, and the next begin, at midnight
            ShowPass();
            ShowGuns();      // the coins are there, or a new level is
            CloudTick();
            TellNews();
            ShowSign();
            AskConsent();
            AskNotify();
            AskCloud();
        }

        /// <summary>The next waiting message, once nothing covers the strip and the last one has been read.</summary>
        void TellNews()
        {
            if (toast.Showing || AnyPanelOpen || SceneFlow.Loading || loginComing || (guide && guide.Speaking)) return;
            while (news.Count > 0)
            {
                string message = news.Dequeue()();
                if (string.IsNullOrEmpty(message)) continue;
                toast.Show(message);
                return;
            }
        }

        /// <summary>The last hunt ended beside a sign of the legend (Gate C): its page in the journal, once the farm has settled.</summary>
        void ShowSign()
        {
            if (!legend || !LegendClues.Unread || !Calm) return;
            asked = true;   // the story stands alone: no question after it in this visit
            legend.Open("farm");
        }

        bool AnyPanelOpen => OtherPanelOpen || (store && store.IsOpen) || (pass && pass.IsOpen);

        /// <summary>Any panel but the store's and the pass's: the two that sell for money, and may say thanks.</summary>
        bool OtherPanelOpen => buildingPanel.IsOpen || (welcome && welcome.IsOpen) || (board && board.IsOpen) || (daily && daily.IsOpen)
                             || (login && login.IsOpen) || (trailCam && trailCam.IsOpen) || (dogPanel && dogPanel.IsOpen)
                             || (workshopPanel && workshopPanel.IsOpen) || (ask && ask.IsOpen) || (settings && settings.IsOpen)
                             || (legend && legend.IsOpen) || (gunRack && gunRack.IsOpen)
                             || Privacy.Asking;

        void ShowDaily()
        {
            if (loginBadge) loginBadge.SetActive(Login.Ready);
            if (cameraBadge) cameraBadge.SetActive(TrailCam.Ready);   // the photos are ready (checked each second)
            if (!dailyBadge) return;
            int waiting = Daily.Waiting;
            dailyBadge.SetActive(waiting > 0);
            if (dailyBadgeCount) dailyBadgeCount.text = waiting.ToString(CultureInfo.CurrentCulture);
        }

        void OpenSettings()
        {
            if (!settings || SceneFlow.Loading || AnyPanelOpen) return;
            settings.Open();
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

        // ---------- the store (M5) ----------

        void OpenStore(StoreTab tab, string from)
        {
            if (!store || SceneFlow.Loading || AnyPanelOpen) return;
            BeginShop(true);
            store.Open(tab, from);
        }

        /// <summary>A purchase that was not paid gets a line at once; paid ones wait for their turn (<see cref="ShowPurchase"/>).</summary>
        void OnPurchase(PurchaseReport r) { if (store && r.result != BillingResult.Paid) store.Report(r, Strip); }

        /// <summary>The message strip that can be seen now, unless the store is open (it has its own).</summary>
        FarmToast Strip => pass && pass.IsOpen ? pass.Toast : toast;

        /// <summary>Thanks for a paid purchase: one after another when several came back at once, and never over
        /// another panel than the store or the pass.</summary>
        void ShowPurchase()
        {
            if (!store || SceneFlow.Loading || store.Thanking || OtherPanelOpen) return;
            if (Shop.TryTell(out var r)) store.Report(r, Strip);
        }

        /// <summary>The starter pack's tag: there only while it is really on offer, with the time it has left.</summary>
        void ShowStarter()
        {
            if (!starterTag) return;
            bool on = Shop.StarterOpen && !Shop.Waits(StoreConfig.Starter);
            if (starterTag.gameObject.activeSelf != on) starterTag.gameObject.SetActive(on);
            if (!on) return;
            starterTitle.text = Shop.TryProduct(StoreConfig.Starter, out var p) ? p.title : "";
            starterTime.text = UiStrings.StoreEnds.Format(UiStrings.Duration(Shop.StarterSecondsLeft));
            starterDot.SetActive(Shop.StarterNew);
            if (starterTold || !Shop.StarterNew) return;
            starterTold = true;
            news.Enqueue(() => Shop.StarterOpen && !Shop.Waits(StoreConfig.Starter)
                ? UiStrings.StoreStarterToast.Format(Mathf.CeilToInt(Shop.StarterSecondsLeft / 3600f)) : null);
        }

        // ---------- the gun rack ----------

        void OpenGuns()
        {
            if (!gunRack || SceneFlow.Loading || AnyPanelOpen) return;
            gunRack.Open("farm");
            ShowGuns();
        }

        void ShowGuns()
        {
            if (gunsBadge) gunsBadge.SetActive(gunRack && gunRack.News);
        }

        void CoinsFromRack()
        {
            if (!store || SceneFlow.Loading) return;
            gunRack.Close();
            BeginShop(true);
            store.Open(StoreTab.Coins, "guns");
        }

        // ---------- the hunter pass (M5) ----------

        void OpenPass(string from)
        {
            if (!pass || SceneFlow.Loading || AnyPanelOpen) return;
            pass.Open(from);
        }

        void PassFromStore()
        {
            if (!pass || SceneFlow.Loading) return;
            store.Close();
            pass.Open("store");
        }

        /// <summary>Begins the player's season on the day the workshop is open, and ends one that is over.</summary>
        void PassVisit()
        {
            var n = HunterPass.Visit();
            if (n.ended > 0 || n.began > 0) TellSeason(n, Daily.Today);
        }

        void TellSeason(PassNews n, int today)
        {
            if (n.ended > 0)
            {
                if (pass && n.paid.Count > 0) seasonOver = n;
                else news.Enqueue(() => UiStrings.PassOver.Format(n.ended, n.endedStep));
            }
            if (n.began == 1) news.Enqueue(() => UiStrings.PassNew.Text);
            else if (n.began > 1) news.Enqueue(() => Daily.Today == today ? UiStrings.PassNextSeason.Format(n.began) : null);
        }

        void ShowSeasonOver()
        {
            if (seasonOver.ended == 0 || SceneFlow.Loading || AnyPanelOpen) return;
            pass.TellOver(seasonOver);
            seasonOver = default;
        }

        /// <summary>The button: the step the player is on (the time left on the last days), and how many rewards wait.</summary>
        void ShowPass()
        {
            if (!passButton) return;
            if (passButton.gameObject.activeSelf != HunterPass.Open) passButton.gameObject.SetActive(HunterPass.Open);
            if (!HunterPass.Open) return;
            passTitle.text = UiStrings.PassTitle.Text;
            long left = HunterPass.SecondsLeft;
            passLine.text = left < 3 * 86400 ? UiStrings.StoreEnds.Format(UiStrings.LongDuration(left)) : UiStrings.PassStep.Format(HunterPass.Reached, HunterPass.Steps);
            int waiting = HunterPass.Waiting;
            passBadge.SetActive(waiting > 0);
            passBadgeCount.text = waiting.ToString(CultureInfo.CurrentCulture);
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

        bool loginComing;

        System.Collections.IEnumerator OpenLoginLater(float seconds)
        {
            loginComing = true;   // the farm's other messages and questions come after it, not under it
            yield return new WaitForSecondsRealtime(seconds);
            while (AnyPanelOpen) yield return null;
            loginComing = false;
            if (Login.Ready) OpenLogin(true);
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

        // ---------- the workshop and the cage trap (M4) ----------

        void ShowWorkshopVisit(WorkshopVisit v)
        {
            if (v == WorkshopVisit.BuildStarted) news.Enqueue(() => Workshop.Built ? null : UiStrings.WorkshopBuilding.Text);
            else if (v == WorkshopVisit.Opened) news.Enqueue(() => UiStrings.WorkshopOpened.Text);
        }

        void WorkshopTick()
        {
            // past midnight on the building day the workshop is up; and a craft can finish while the farm is open
            ShowWorkshopVisit(Workshop.Visit());
            bool ready = Workshop.Ready;
            if (ready && !craftWasReady && !(workshopPanel && workshopPanel.IsOpen)
                && Workshop.TryRecipe(Workshop.CraftingId, out var r))
                TellCraft(Workshop.CraftingId, r.title);
            craftWasReady = ready;
        }

        static void TellCraft(string id, string title)
            => news.Enqueue(() => Workshop.Ready && Workshop.CraftingId == id ? UiStrings.WorkshopCraftDone.Format(title) : null);

        void AddWorldTags()
        {
            if (!tagPrefab) return;
            WorldTag Add(string name)
            {
                var t = Instantiate(tagPrefab, tags.transform);
                t.gameObject.SetActive(true);
                t.name = name;
                tags.Add(t);
                return t;
            }
            if (farmWorkshop)
            {
                var t = Add("WorkshopTag");
                t.Bind(workshopIcon, () => farmWorkshop.MarkerPoint, () => farmWorkshop.Shown, WorkshopTag);
                t.Tapped += () => OnWorkshopTapped(farmWorkshop);
            }
            if (farmTrap)
            {
                var t = Add("TrapTag");
                t.Bind(trapIcon, () => farmTrap.MarkerPoint, () => farmTrap.Shown, TrapTag);
                t.Tapped += () => OnTrapTapped(farmTrap);
            }
            if (farmWoodpile)
            {
                var t = Add("WoodpileTag");
                t.Bind(woodIcon, () => farmWoodpile.MarkerPoint, null, WoodpileTag);
                t.Tapped += () => OnWoodpileTapped(farmWoodpile);
            }
        }

        static void WoodpileTag(WorldTag t)
        {
            int n = Game.Farm.Farm.WoodReady;
            if (n > 0) t.Set(UiStrings.WoodpileReady.Format(n), -1f, true);
            else t.Set(UiStrings.WoodpileNext.Format(UiStrings.Duration(Game.Farm.Farm.WoodNextSeconds)), Game.Farm.Farm.WoodProgress, false);
        }

        void OnWoodpileTapped(FarmWoodpile pile)
        {
            if (SceneFlow.Loading || AnyPanelOpen) return;
            int n = Game.Farm.Farm.CollectWood();
            if (n > 0)
            {
                if (woodCue) AudioService.Play(woodCue, pile.transform.position + Vector3.up * 0.5f);
                toast.Show(UiStrings.WoodpileCollected.Format(n));
            }
            else toast.Show(UiStrings.WoodpileWait.Format(EconomyValues.WoodpileHours.ToString("0.#", CultureInfo.CurrentCulture),
                                                           UiStrings.Duration(Game.Farm.Farm.WoodNextSeconds)));
        }

        static void WorkshopTag(WorldTag t)
        {
            if (!Workshop.Built)
            {
                // the building day: the time to midnight, and the day's share gone
                long left = Daily.SecondsToNewDay;
                t.Set(UiStrings.Duration(left), 1f - left / 86400f, false);
            }
            else if (Workshop.Ready && Workshop.TryRecipe(Workshop.CraftingId, out var r)) t.Set(UiStrings.WorkshopReady.Format(r.title), -1f, true);
            else if (Workshop.Crafting) t.Set(UiStrings.Duration(Workshop.SecondsLeft), Workshop.Progress, false);
            else t.Set(UiStrings.WorkshopTitle.Text, -1f, false);
        }

        static void TrapTag(WorldTag t)
        {
            if (Game.Farm.Farm.TrapActive) t.Set(UiStrings.TrapLeft.Format(UiStrings.Duration(Game.Farm.Farm.TrapSecondsLeft)), -1f, false);
            else t.Set(Game.Farm.Farm.TrapEverSet ? UiStrings.TrapSprung.Text : UiStrings.TrapReady.Text, -1f, true);
        }

        /// <summary>The cage trap just made: close the bench and show where it stands, so the player sees what to tap.</summary>
        void OnCrafted(Recipe r)
        {
            if (r.id != WorkshopConfig.CageTrap || !farmTrap) return;
            workshopPanel.Close();
            if (farmCamera) farmCamera.FocusOn(farmTrap.transform.position, 0.25f);
            toast.Show(UiStrings.WorkshopTrapMade.Text);
        }

        void OnWorkshopTapped(FarmWorkshop w)
        {
            if (!workshopPanel || SceneFlow.Loading || AnyPanelOpen) return;
            if (!Workshop.Built) { toast.Show(UiStrings.WorkshopBuilding.Text); return; }
            workshopPanel.Open();
        }

        void OnTrapTapped(FarmTrap trap)
        {
            if (SceneFlow.Loading || AnyPanelOpen) return;
            if (Game.Farm.Farm.TrapActive)
                toast.Show(UiStrings.TrapStillSet.Format(UiStrings.Duration(Game.Farm.Farm.TrapSecondsLeft)));
            else if (Game.Farm.Farm.SetTrap())
                toast.Show(UiStrings.TrapSet.Format(Workshop.Config.trapHours.ToString("0.#", CultureInfo.CurrentCulture)));
        }

        // collecting income can finish a mission while the player is on the farm
        void OnMissionDone(MissionDef def) => toast.Show(UiStrings.DailyMissionDone.Format(UiStrings.Mission(def)));

        void ShowFarm()
        {
            farmLevel.text = Game.Farm.Farm.FarmLevel.ToString(CultureInfo.CurrentCulture);
            levelFill.anchorMax = new Vector2(Mathf.Max(0.04f, Game.Farm.Farm.FarmLevelProgress), 1f);
            if (hunterLevel) hunterLevel.text = UiStrings.HunterLevel.Format(Game.Economy.Progression.HunterLevel);
            ShowRaid();
            ShowIncome();
        }

        /// <summary>The raid alert, its loss (halved while the trap is set), and the hint to set the trap.</summary>
        void ShowRaid()
        {
            bool raid = Game.Farm.Farm.RaidActive, trapSet = Game.Farm.Farm.TrapActive;
            if (raidAlert.activeSelf != raid) raidAlert.SetActive(raid);
            HearRaid(raid);
            if (raid)
            {
                int pct = Mathf.RoundToInt((float)(Game.Farm.Farm.RaidLoss * 100));
                raidLoss.text = (trapSet ? UiStrings.FarmRaidLossTrap : UiStrings.FarmRaidLoss).Format(pct);
            }
            if (!raidTrapHint) return;
            bool hint = raid && Game.Farm.Farm.HasTrap && !trapSet;
            if (raidTrapHint.gameObject.activeSelf != hint) raidTrapHint.gameObject.SetActive(hint);
            if (hint && raidTrapHintLabel) raidTrapHintLabel.text = UiStrings.RaidTrapHint.Text;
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
            if (n > 0) Sound(collectCue);
            if (n > 0) toast.Show(UiStrings.FarmCollected.Format(n.ToString("N0", CultureInfo.CurrentCulture)));
            ShowIncome();
            doubleOffer.Look();
        }

        // an ad was watched for it
        void CollectDoubled()
        {
            int n = Game.Farm.Farm.Collect(true);
            if (n > 0) Sound(collectCue);
            if (n > 0) toast.Show(UiStrings.AdIncomeDoubled.Format(n.ToString("N0", CultureInfo.CurrentCulture)));
            ShowIncome();
        }

        // Collect moves over for the offer beside it
        void MakeRoom()
        {
            bool two = doubleOffer.Shown;
            var r = (RectTransform)collectButton.transform;
            r.sizeDelta = new Vector2(two ? 226f : 300f, r.sizeDelta.y);
            r.anchoredPosition = new Vector2(two ? -93f : 0f, r.anchoredPosition.y);
        }

        void OpenBuilding(FarmBuilding b)
        {
            if (!b || !b.Definition || AnyPanelOpen || SceneFlow.Loading) return;
            if (farmCamera) farmCamera.FocusOn(b.FocusPoint);
            buildingPanel.Show(b.Definition);
            AnalyticsEvents.Log("farm_building_open", ("building", b.Definition.id), ("level", Game.Farm.Farm.State(b.Definition)?.level ?? 0));
        }

        string lastUpgrade;

        // a finished upgrade is told where the player looks: on the building's own panel while it is open
        void TellUpgrade(string message)
        {
            if (buildingPanel.IsOpen) buildingPanel.Tell(message); else toast.Show(message);
        }

        void OnUpgradeFinished(BuildingDefinition def, int level)
        {
            lastUpgrade = UiStrings.FarmUpgradeDone.Format(def.title, level);
            TellUpgrade(lastUpgrade);
            RingBell();
            ShowFarm();
            LookAtNew(def, level);
        }

        // the view goes to what the level brought, unless the player is busy with something else
        void LookAtNew(BuildingDefinition def, int level)
        {
            if (!farmCamera || farmCamera.Held || AnyPanelOpen || Guiding || SceneFlow.Loading || Time.timeSinceLevelLoad < SettleSeconds) return;
            var tag = markers.Find(m => m.Building.Definition == def);
            if (tag && tag.Building.NewAt(level, out var point)) farmCamera.FocusOn(point);
        }

        // comes right after the upgrade that caused it: one toast with both
        void OnFarmLevelUp(int before, int after)
        {
            string line = UiStrings.FarmLevelUp.Format(after);
            var opened = Game.Economy.Progression.UnlocksBetween(Game.Economy.UnlockTrack.Farm, before, after);
            if (opened.Count > 0) line += "  " + UiStrings.LevelUnlocked.Format(string.Join(", ", opened.ConvertAll(u => u.title)));
            TellUpgrade(string.IsNullOrEmpty(lastUpgrade) ? line : lastUpgrade + "\n" + line);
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

        // ---------- questions to the player ----------

        bool asked;   // one question a visit, and no second one on top of it
        System.Action<bool> onAnswer;

        /// <summary>The view has come to rest over the farm (s after it loaded).</summary>
        const float SettleSeconds = 3f;

        /// <summary>The farm has settled and nothing else is going on.</summary>
        bool Settled => Time.timeSinceLevelLoad >= SettleSeconds && !SceneFlow.Loading && !AnyPanelOpen && news.Count == 0 && !toast.Showing
                        && seasonOver.ended == 0 && !loginComing;

        /// <summary>And the ranger has nothing to say either.</summary>
        bool Calm => Settled && !Guiding;

        /// <summary>After the first win, where the law asks for it: the consent form (M5). Ads wait for the answer.</summary>
        void AskConsent()
        {
            if (asked || !Privacy.FormDue || !Calm) return;
            asked = true;
            Privacy.Ask();
        }

        void Ask(Sprite icon, Str title, Str body, Str yes, Str no, System.Action<bool> answer)
        {
            asked = true;
            onAnswer = answer;
            askIcon.sprite = icon;
            askTitle.text = title.Text;
            askBody.text = body.Text;
            askYesLabel.text = yes.Text;
            askNoLabel.text = no.Text;
            ask.Open();
        }

        void Answer(bool yes)
        {
            ask.Close();
            var answer = onAnswer;
            onAnswer = null;
            answer?.Invoke(yes);
        }

        // ---------- farm alerts (M4; owner, 2026-12-16) ----------

        // after the first win: may we send farm alerts?
        void AskNotify()
        {
            if (!ask || asked || !Calm || !PhoneNotifications.ShouldAsk) return;
            PhoneNotifications.Asked();
            Ask(alertsIcon, UiStrings.NotifyAskTitle, UiStrings.NotifyAskBody, UiStrings.NotifyAskYes, UiStrings.NotifyAskNo, AnswerNotify);
        }

        void AnswerNotify(bool yes)
        {
            if (!yes)
            {
                PhoneNotifications.Answer(false, null);
                toast.Show(UiStrings.NotifyLaterToast.Text);
                return;
            }
            PhoneNotifications.Answer(true, r => toast.Show(r == NotifyPermission.Allowed ? UiStrings.NotifyOnToast.Text : UiStrings.NotifyDeniedToast.Text));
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
