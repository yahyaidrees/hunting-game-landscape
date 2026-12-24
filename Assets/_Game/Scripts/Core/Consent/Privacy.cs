using System;
using Game.Core.Analytics;
using UnityEngine;

namespace Game.Core.Consent
{
    /// <summary>
    /// What this player allows (Phase 2 plan, M5): <see cref="PrivacyRules"/> on the player's own switches and on the
    /// answer to the consent form (<see cref="IConsentForm"/>). Ads and statistics ask here and nowhere else. Kept on
    /// the phone (PlayerPrefs), not in the save: a yes belongs to the phone it was given on. In the countries that ask
    /// for consent nothing is sent and no ad is loaded before the player has said yes.
    /// </summary>
    public static class Privacy
    {
        const string StatisticsKey = "privacy.statistics", PersonalAdsKey = "privacy.personal_ads", FormKey = "privacy.form";

        static IConsentForm form;
        static ConsentState state;           // from the form's service: this run's, or the last one it gave
        static OwnChoice statistics, personalAds;
        static bool loaded, checking, memoryOnly;
        static bool? careful;                // the phone's own hint, read once
        static string supportId;
        static PrivacyConfig config;

        /// <summary>Something here changed: an answer, a switch, or what the form's service says.</summary>
        public static event Action Changed;

        /// <summary>For the editor's menu and tests: whether players here have to be asked, instead of the phone's hint.</summary>
        public static Func<bool> RegionOverride;

        /// <summary>The form's service has answered in this run.</summary>
        public static bool Checked { get; private set; }

        /// <summary>The consent form covers the game.</summary>
        public static bool Asking { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            form = null; state = default; statistics = personalAds = OwnChoice.None;
            loaded = checking = memoryOnly = false;
            careful = null; supportId = null; config = null;
            Changed = SupportIdChanged = null; RegionOverride = null; Checked = Asking = false;
        }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            if (memoryOnly) return;
            statistics = (OwnChoice)Mathf.Clamp(PlayerPrefs.GetInt(StatisticsKey, 0), 0, 2);
            personalAds = (OwnChoice)Mathf.Clamp(PlayerPrefs.GetInt(PersonalAdsKey, 0), 0, 2);
            state = Unpack(PlayerPrefs.GetString(FormKey, ""));
        }

        static void Keep()
        {
            if (memoryOnly) return;
            PlayerPrefs.SetInt(StatisticsKey, (int)statistics);
            PlayerPrefs.SetInt(PersonalAdsKey, (int)personalAds);
            PlayerPrefs.SetString(FormKey, Pack(state));
            PlayerPrefs.Save();
        }

        // applies, due, then the four digits; empty while the service has never answered
        static string Pack(ConsentState s) => s.known ? $"{(s.applies ? 1 : 0)}{(s.due ? 1 : 0)}{s.values}" : "";

        static ConsentState Unpack(string s) => s != null && s.Length == 6
            ? new ConsentState { known = true, applies = s[0] == '1', due = s[1] == '1', values = ConsentValues.Parse(s.Substring(2)) }
            : default;

        /// <summary>For tests: starts empty and keeps everything in memory. False: back to what is on the disk.</summary>
        public static void UseMemory(bool on)
        {
            ResetStatics();
            memoryOnly = on;
        }

        /// <summary>Forgets every answer on this device (the editor's menu).</summary>
        public static void Forget()
        {
            Load();
            state = default; statistics = personalAds = OwnChoice.None;
            Checked = false;
            Keep();
            Changed?.Invoke();
        }

        // ---------- what is allowed ----------

        /// <summary>The player has to be asked before anything about them is used: the form's service says so, or until
        /// it has answered, the phone's own hints (<see cref="PrivacyRules.MayNeedConsent"/>).</summary>
        public static bool MustAsk
        {
            get
            {
                Load();
                if (state.known) return state.applies;
                if (RegionOverride != null) return RegionOverride();
                careful ??= PrivacyRules.MayNeedConsent(PhoneRegion.Read());
                return careful.Value;
            }
        }

        /// <summary>Statistics and crash reports may be sent. Set by the switch in Settings.</summary>
        public static bool Statistics
        {
            get { Load(); return PrivacyRules.Statistics(statistics, state.values.statistics, MustAsk); }
            set
            {
                if (Statistics == value && statistics != OwnChoice.None) return;
                statistics = value ? OwnChoice.On : OwnChoice.Off;
                if (!value) SupportId = null;
                Keep();
                Changed?.Invoke();
            }
        }

        /// <summary>Ads may be picked for this player. Set by the switch in Settings, where there is no form to ask.</summary>
        public static bool PersonalAds
        {
            get { Load(); return PrivacyRules.PersonalAds(personalAds, state.values.personalAds, MustAsk); }
            set
            {
                Load();
                personalAds = value ? OwnChoice.On : OwnChoice.Off;
                Keep();
                Changed?.Invoke();
            }
        }

        /// <summary>Ads may be loaded: the player was asked, or does not have to be. (A "no" to personal ads still allows
        /// ads; they just know nothing of the player.)</summary>
        public static bool AdsAllowed
        {
            get { Load(); return form != null ? state.known && !state.due : !MustAsk; }
        }

        /// <summary>Everything above as the libraries want it.</summary>
        public static ConsentValues Effective
        {
            get { Load(); return PrivacyRules.Effective(statistics, personalAds, state.values, MustAsk); }
        }

        // ---------- the form ----------

        /// <summary>Where the form comes from (null: none on this device).</summary>
        public static void UseForm(IConsentForm f)
        {
            Load();
            form = f;
            Checked = checking = Asking = false;
        }

        /// <summary>The form has to be shown before ads can start. Whoever shows it picks a calm moment.</summary>
        public static bool FormDue { get { Load(); return form != null && Checked && state.due && !Asking; } }

        /// <summary>The player has answered the form here and can open it again from Settings.</summary>
        public static bool CanAskAgain { get { Load(); return form != null && state.known && state.applies && !state.due; } }

        /// <summary>Asks the form's service about this player, once a run; again later when it could not be reached.</summary>
        public static void Check()
        {
            Load();
            if (form == null || Checked || checking || Asking) return;
            checking = true;
            var asked = form;
            form.Check(s =>
            {
                if (asked != form || !checking) return;
                checking = false;
                if (!s.known) return;   // no connection: what it said last time holds
                Checked = true;
                Take(s, false);
            });
        }

        /// <summary>Shows the form that is due.</summary>
        public static void Ask(Action ended = null) { if (FormDue) Open(form.Show, "due", ended); }

        /// <summary>Shows the form again to a player who wants to change the answer.</summary>
        public static void AskAgain(Action ended = null) { if (CanAskAgain && !Asking) Open(form.ShowAgain, "settings", ended); }

        static void Open(Action<Action<ConsentState>> show, string from, Action ended)
        {
            Asking = true;
            var asked = form;
            bool answered = false;
            show(s =>
            {
                if (answered || asked != form) return;
                answered = true;
                Asking = false;
                if (s.known) Take(s, true);
                AnalyticsEvents.Log("consent_answer", ("from", from), ("statistics", Statistics), ("personal_ads", PersonalAds), ("due", state.due));
                ended?.Invoke();
            });
        }

        static void Take(ConsentState s, bool answered)
        {
            state = s;
            // the form is the later word on statistics, when it asks about them
            if (answered && s.values.statistics is ConsentAnswer.Granted or ConsentAnswer.Denied)
            {
                statistics = s.values.statistics == ConsentAnswer.Granted ? OwnChoice.On : OwnChoice.Off;
                if (statistics == OwnChoice.Off) SupportId = null;
            }
            Keep();
            Changed?.Invoke();
        }

        // ---------- for the Privacy page ----------

        static PrivacyConfig Config
        {
            get
            {
                if (!config) config = Resources.Load<PrivacyConfig>(PrivacyConfig.ResourceName);
                if (!config) config = ScriptableObject.CreateInstance<PrivacyConfig>();
                return config;
            }
        }

        /// <summary>The privacy policy's web address, or "" while there is none. Remote Config can move it, so that a
        /// version already on phones never points at a dead page.</summary>
        public static string PolicyUrl
        {
            get
            {
                string url = RemoteTuning.GetString("privacy_policy_url", Config.policyUrl)?.Trim();
                return PrivacyConfig.IsWebAddress(url) ? url : "";
            }
        }

        /// <summary>The number the statistics know this phone by (null while there is none): a player who asks what is
        /// kept, or wants it deleted, sends it along.</summary>
        public static string SupportId
        {
            get => supportId;
            set
            {
                if (supportId == value) return;
                supportId = value;
                SupportIdChanged?.Invoke();
            }
        }

        public static event Action SupportIdChanged;
    }
}
