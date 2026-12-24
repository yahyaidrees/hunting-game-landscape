using System;
using Game.Core.Analytics;
using Game.Core.Consent;
using Game.Core.Settings;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    public enum SettingsTab { Sound, Graphics, Controls, Privacy }

    /// <summary>
    /// Settings on the farm, behind the gear (Phase 2 plan, M5; plan section 12): four pages of rows, the same options
    /// as in the hunt's pause menu. The Privacy page says in plain words what is sent, and a yes given anywhere can be
    /// taken back there. A row that has nothing to offer in this version or at this place is left out. Language,
    /// account and credits join with their content.
    /// </summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        [Serializable]
        public struct Page
        {
            public SettingsTab tab;
            public Button button;
            public Image back;
            public TMP_Text label;
            public GameObject root;
        }

        [SerializeField] KitPanel panel;
        [SerializeField] TMP_Text title;
        [SerializeField] Page[] pages = Array.Empty<Page>();

        [Header("Controls")]
        [SerializeField] Button reset;
        [SerializeField] TMP_Text resetLabel;

        [Header("Privacy")]
        [SerializeField] TMP_Text intro;
        [Tooltip("The switch for personal ads, where no consent form asks about them.")]
        [SerializeField] GameObject personalAds;
        [Tooltip("The way back to the form, where there is one.")]
        [SerializeField] GameObject adChoices;
        [SerializeField] TMP_Text adChoicesTitle, adChoicesNote, adChoicesLabel;
        [SerializeField] Button adChoicesButton;
        [SerializeField] GameObject policy;
        [SerializeField] TMP_Text policyTitle, policyNote, policyLabel;
        [SerializeField] Button policyButton;
        [SerializeField] GameObject support;
        [SerializeField] TMP_Text supportTitle, supportNote, supportLabel;
        [SerializeField] Button supportButton;

        const float CopiedSeconds = 2f;

        SettingsTab tab;
        float copiedUntil;

        public bool IsOpen => panel && panel.IsOpen;

        void Awake()
        {
            foreach (var p in pages)
            {
                var t = p.tab;
                p.button.onClick.AddListener(() => Select(t));
            }
            reset.onClick.AddListener(GameSettings.ResetControls);
            adChoicesButton.onClick.AddListener(() => Privacy.AskAgain(Show));
            policyButton.onClick.AddListener(ReadPolicy);
            supportButton.onClick.AddListener(CopySupportId);
        }

        void OnEnable()
        {
            Privacy.Changed += Show;
            Privacy.SupportIdChanged += Show;
        }

        void OnDisable()
        {
            Privacy.Changed -= Show;
            Privacy.SupportIdChanged -= Show;
            GameSettings.Flush();
        }

        /// <summary>Opens on the page that was looked at last.</summary>
        public void Open()
        {
            panel.Open();
            Privacy.Check();   // it may not have been reached at the start of the game
            AnalyticsEvents.Log("settings_open");
            Select(tab);
        }

        public void Close() => panel.Close();

        void Select(SettingsTab t)
        {
            tab = t;
            copiedUntil = 0f;
            Show();
        }

        void Update()
        {
            if (copiedUntil <= 0f || Time.unscaledTime < copiedUntil) return;
            copiedUntil = 0f;
            Show();
        }

        void Show()
        {
            title.text = UiStrings.SettingsTitle.Text;
            foreach (var p in pages)
            {
                bool on = p.tab == tab;
                p.label.text = UiStrings.SettingsTabName(p.tab);
                p.label.color = on ? UiPalette.Ink : UiPalette.Parchment;
                p.back.color = UiPalette.TintFor(on ? UiPalette.Parchment : UiPalette.Leather);
                p.root.SetActive(on);
            }
            resetLabel.text = UiStrings.SettingsResetControls.Text;
            ShowPrivacy();
        }

        void ShowPrivacy()
        {
            intro.text = UiStrings.PrivacyIntro.Text;
            personalAds.SetActive(Ads.Ads.Present && !Privacy.MustAsk);
            adChoices.SetActive(Privacy.CanAskAgain);
            adChoicesTitle.text = UiStrings.PrivacyAdChoices.Text;
            adChoicesNote.text = UiStrings.PrivacyAdChoicesNote.Text;
            adChoicesLabel.text = UiStrings.PrivacyAdChoicesOpen.Text;
            policy.SetActive(Privacy.PolicyUrl != "");
            policyTitle.text = UiStrings.PrivacyPolicy.Text;
            policyNote.text = UiStrings.PrivacyPolicyNote.Text;
            policyLabel.text = UiStrings.PrivacyPolicyOpen.Text;
            string id = Privacy.SupportId;
            support.SetActive(!string.IsNullOrEmpty(id));
            supportTitle.text = UiStrings.PrivacySupportId.Text;
            supportNote.text = UiStrings.PrivacySupportIdNote.Format(id);
            supportLabel.text = (copiedUntil > 0f ? UiStrings.PrivacyCopied : UiStrings.PrivacyCopy).Text;
        }

        void ReadPolicy()
        {
            string url = Privacy.PolicyUrl;
            if (url != "") Application.OpenURL(url);
        }

        void CopySupportId()
        {
            if (string.IsNullOrEmpty(Privacy.SupportId)) return;
            GUIUtility.systemCopyBuffer = Privacy.SupportId;
            copiedUntil = Time.unscaledTime + CopiedSeconds;
            Show();
        }
    }
}
