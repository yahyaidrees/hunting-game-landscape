using Game.Core.Analytics;
using Game.Core.Flow;
using Game.Economy;
using Game.Hunt;
using Game.Save;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The farm home screen, M1 version (Phase 2 plan): the wallet along the top, the next story hunt with its
    /// Go hunting button, and the veteran welcome for players of the old game. M2 replaces the plain background
    /// with the 3D farm scene and the field-journal UI kit; the flow (farm, hunt, result, farm) stays.
    /// </summary>
    public sealed class FarmHomeView : MonoBehaviour
    {
        [SerializeField] HuntCatalog catalog;

        [Header("Top bar")]
        [SerializeField] Text coins;
        [SerializeField] Text gems;
        [SerializeField] Text materials;

        [Header("Middle")]
        [SerializeField] Text title;
        [SerializeField] Text comingSoon;
        [SerializeField] Text huntLabel;
        [SerializeField] Text huntTitle;
        [SerializeField] Text huntBody;
        [SerializeField] Button huntButton;

        [Header("Veteran welcome")]
        [SerializeField] GameObject welcome;
        [SerializeField] Text welcomeTitle;
        [SerializeField] Text welcomeBody;
        [SerializeField] Button welcomeOk;

        [Header("Loading")]
        [SerializeField] GameObject loadingCover;
        [SerializeField] Text loadingText;

        HuntCatalog.Entry next;

        void Awake()
        {
            huntButton.onClick.AddListener(GoHunting);
            if (welcomeOk) welcomeOk.onClick.AddListener(CloseWelcome);
            if (loadingCover) loadingCover.SetActive(false);
        }

        void OnEnable()
        {
            Wallet.Changed += OnWallet;
            SceneFlow.Leaving += OnLeaving;
        }

        void OnDisable()
        {
            Wallet.Changed -= OnWallet;
            SceneFlow.Leaving -= OnLeaving;
        }

        void Start()
        {
            var save = SaveGame.Data;
            Wallet.GiveOnceGrants();   // a farm opened straight from the editor
            ShowWallet();

            title.text = UiStrings.FarmTitle.Text;
            comingSoon.text = UiStrings.FarmComingSoon.Text;
            bool allDone = catalog && catalog.AllDone(save);
            next = catalog ? catalog.Next(save) : default;
            huntLabel.text = (allDone ? UiStrings.FarmReplayHunt : UiStrings.FarmNextHunt).Text;
            huntTitle.text = next.hunt ? next.hunt.title : "";
            huntBody.text = allDone ? UiStrings.FarmAllDone.Text : next.hunt ? FirstParagraph(next.hunt.briefing) : "";
            var label = huntButton.GetComponentInChildren<Text>(true);
            if (label) label.text = UiStrings.FarmGoHunting.Text;
            huntButton.interactable = next.hunt;

            var v = save.veteran;
            bool showWelcome = welcome && v.isVeteran && !v.welcomeSeen;
            if (welcome) welcome.SetActive(showWelcome);
            if (showWelcome)
            {
                welcomeTitle.text = UiStrings.WelcomeTitle.Text;
                var body = UiStrings.WelcomeBody.Format(EconomyValues.VeteranGems);
                if (save.entitlements.noAds) body += "\n\n" + UiStrings.WelcomeAdsKept.Text;
                welcomeBody.text = body;
                var ok = welcomeOk.GetComponentInChildren<Text>(true);
                if (ok) ok.text = UiStrings.WelcomeOk.Text;
            }

            AnalyticsEvents.Log("farm_open", ("next", next.hunt ? next.hunt.huntId : ""), ("coins", Wallet.Get(Currency.Coins)),
                                ("gems", Wallet.Get(Currency.Gems)), ("welcome", showWelcome));
        }

        static string FirstParagraph(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int cut = s.IndexOf("\n\n", System.StringComparison.Ordinal);
            return cut > 0 ? s.Substring(0, cut) : s;
        }

        void OnWallet(Currency c, int balance) => ShowWallet();

        void ShowWallet()
        {
            coins.text = $"{Wallet.Get(Currency.Coins):N0} {UiStrings.Coins.Text}";
            gems.text = $"{Wallet.Get(Currency.Gems):N0} {UiStrings.Gems.Text}";
            materials.text = $"{Wallet.Get(Currency.Wood)} {UiStrings.Wood.Text}   {Wallet.Get(Currency.Iron)} {UiStrings.Iron.Text}   " +
                             $"{Wallet.Get(Currency.Leather)} {UiStrings.Leather.Text}";
        }

        void GoHunting()
        {
            if (!next.hunt || SceneFlow.Loading) return;
            AnalyticsEvents.Log("farm_hunt", ("hunt", next.hunt.huntId));
            SceneFlow.ToHunt(next.scene, next.hunt.huntId);
        }

        void CloseWelcome()
        {
            SaveGame.Data.veteran.welcomeSeen = true;
            SaveGame.Save();
            AnalyticsEvents.Log("veteran_welcome_seen");
            welcome.SetActive(false);
        }

        void OnLeaving(string scene)
        {
            if (!loadingCover) return;
            loadingCover.SetActive(true);
            if (loadingText) loadingText.text = UiStrings.Loading.Text;
        }
    }
}
