using Game.Ads;
using Game.Tracking;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Hunter Sense without its wait, for an ad (M5): while the button cools down a small badge stands over it. A tap
    /// asks first, on a card, with the hunt standing still; "Not now" puts the badge away for the rest of the hunt.
    /// </summary>
    public sealed class SenseOfferView : MonoBehaviour
    {
        [Tooltip("The badge over the Sense button.")]
        [SerializeField] Button badge;
        [Tooltip("The question: a dim over the whole screen and the card on it.")]
        [SerializeField] GameObject card;
        [SerializeField] AdOfferButton watch;
        [SerializeField] Button notNow;
        [SerializeField] TMP_Text title, body, notNowLabel;
        [Tooltip("With less of the wait left than this, it is not worth an ad (s).")]
        [SerializeField] float worthSeconds = 5f;

        static SenseOfferView active;
        bool declined;
        int closedOn = -1;
        float timeScaleWas = 1f;

        /// <summary>The card is open: the hunt stands still under it, and it alone lets it go on.</summary>
        public static bool IsOpen => active && active.card.activeSelf;

        /// <summary>The Back button belongs to the card while it is open (and in the frame it closes it).</summary>
        public static bool TakesBack => IsOpen || (active && active.closedOn == Time.frameCount);

        void Awake()
        {
            active = this;
            card.SetActive(false);
            badge.gameObject.SetActive(false);
            badge.onClick.AddListener(Open);
            notNow.onClick.AddListener(() => { declined = true; Close(); });
            watch.Bind(AdPlacement.Sense, () => card.activeSelf, () => UiStrings.AdWatch.Text, () =>
            {
                if (TrackingSystem.Active) TrackingSystem.Active.RefillSense();
                Close();
            });
        }

        void OnDestroy()
        {
            if (active == this) active = null;
        }

        void Update()
        {
            if (card.activeSelf)
            {
                var keyboard = Keyboard.current;
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !Ads.Ads.Showing) Close();
                return;
            }
            var sense = TrackingSystem.Active;
            bool on = !declined && sense && !sense.SenseRefilled && sense.SenseCooldownRemaining > worthSeconds && Ads.Ads.CanOffer(AdPlacement.Sense);
            if (badge.gameObject.activeSelf != on) badge.gameObject.SetActive(on);
        }

        void Open()
        {
            if (Time.timeScale < 0.99f) return;   // the shot's slow motion, or already standing still
            title.text = UiStrings.AdSenseTitle.Text;
            body.text = UiStrings.AdSenseBody.Text;
            notNowLabel.text = UiStrings.AdNotNow.Text;
            timeScaleWas = Time.timeScale;
            Time.timeScale = 0f;
            badge.gameObject.SetActive(false);
            card.SetActive(true);
            watch.Look();
        }

        void Close()
        {
            if (!card.activeSelf) return;
            card.SetActive(false);
            closedOn = Time.frameCount;
            Time.timeScale = timeScaleWas;
        }
    }
}
