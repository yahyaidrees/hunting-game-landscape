using System;
using Game.Ads;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// A button that offers a reward for watching an ad (M5). Its screen says when the reward is wanted, what the button
    /// reads and what the reward does; the button shows itself only while an ad can really be watched for it, so there is
    /// never one that does nothing. An ad closed early or not to be had is told where its screen tells things, or on the
    /// button itself for a moment.
    /// This component sits on a holder that stays on; <see cref="button"/> is what is shown and hidden.
    /// </summary>
    public sealed class AdOfferButton : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] TMP_Text label;
        [Tooltip("The hunt screen's own kind of text, instead of the one above.")]
        [SerializeField] Text plainLabel;

        const float LookEvery = 0.25f, NoteSeconds = 2.5f;

        AdPlacement placement;
        Func<bool> wanted;
        Func<string> text;
        Action reward;
        Action<string> tell;
        string note;
        float noteUntil, nextLook;
        bool offered;

        public bool Shown => button.gameObject.activeSelf;
        /// <summary>It appeared or went: what is beside it makes room.</summary>
        public event Action ShownChanged;

        /// <summary>What it offers. <paramref name="reward"/> runs once the ad was watched to its end.
        /// <paramref name="tell"/> says that one was closed early or not to be had; without it the button does.</summary>
        public void Bind(AdPlacement placement, Func<bool> wanted, Func<string> text, Action reward, Action<string> tell = null)
        {
            this.placement = placement;
            this.wanted = wanted;
            this.text = text;
            this.reward = reward;
            this.tell = tell;
            button.onClick.AddListener(Tap);
            Look();
        }

        void OnEnable()
        {
            Ads.Ads.Changed += Look;
            offered = false;
            Look();
        }

        void OnDisable() => Ads.Ads.Changed -= Look;

        void Update()
        {
            if (Time.unscaledTime >= nextLook) Look();
        }

        /// <summary>Shows it or hides it, as things are now.</summary>
        public void Look()
        {
            nextLook = Time.unscaledTime + LookEvery;
            if (wanted == null || Ads.Ads.Showing) return;   // under an ad it stays as it was
            bool telling = Time.unscaledTime < noteUntil;
            bool on = telling || (wanted() && Ads.Ads.CanOffer(placement));
            bool changed = on != Shown;
            if (changed) button.gameObject.SetActive(on);
            if (on)
            {
                button.interactable = !telling;
                string s = telling ? note : text();
                if (label) label.text = s;
                if (plainLabel) plainLabel.text = s;
            }
            if (!on) offered = false;
            else if (!telling && !offered)
            {
                offered = true;
                Ads.Ads.Offered(placement);
            }
            if (changed) ShownChanged?.Invoke();
        }

        void Tap()
        {
            if (!Ads.Ads.Watch(placement, reward, Ended)) Tell(UiStrings.AdNone.Text);   // (gone in the moment since it was shown)
        }

        void Ended(AdResult result)
        {
            offered = false;   // still wanted: a new offer
            if (result == AdResult.ClosedEarly) Tell(UiStrings.AdClosedEarly.Text);
            else if (result == AdResult.Failed) Tell(UiStrings.AdNone.Text);
            else Look();
        }

        void Tell(string message)
        {
            if (tell != null) tell(message);
            else
            {
                note = message;
                noteUntil = Time.unscaledTime + NoteSeconds;
            }
            Look();
        }
    }
}
