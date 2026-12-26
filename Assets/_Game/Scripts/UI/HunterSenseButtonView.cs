using Game.Tracking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Left-edge Hunter Sense button; a dark fill shows the cooldown draining, with the seconds left.</summary>
    public sealed class HunterSenseButtonView : MonoBehaviour
    {
        [SerializeField] Button button;
        [Tooltip("Filled image over the button (Filled, Radial 360).")]
        [SerializeField] Image cooldownFill;
        [SerializeField] TMP_Text label;
        [Tooltip("Seconds left, over the button.")]
        [SerializeField] TMP_Text seconds;

        int shownSeconds = -1;

        void Awake() => button.onClick.AddListener(OnClick);

        void OnClick()
        {
            var sys = TrackingSystem.Active;
            if (sys) sys.ActivateSense();
        }

        void Update()
        {
            var sys = TrackingSystem.Active;
            float f = sys ? sys.SenseCooldownFraction : 0f;
            cooldownFill.fillAmount = f;
            bool ready = f <= 0f;
            if (button.interactable != ready) button.interactable = ready;
            Count(seconds, ref shownSeconds, ready || !sys ? 0 : Mathf.CeilToInt(sys.SenseCooldownRemaining));
        }

        /// <summary>The seconds of a wait over its button; nothing at none. The text changes only with the number.</summary>
        internal static void Count(TMP_Text t, ref int shown, int seconds)
        {
            if (seconds == shown || !t) return;
            shown = seconds;
            t.text = seconds > 0 ? seconds.ToString(System.Globalization.CultureInfo.CurrentCulture) : "";
        }

        void OnEnable() { if (label) label.text = UiStrings.HudSense.Text; }
    }
}
