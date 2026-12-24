using Game.Core.Consent;
using Game.Core.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>An on/off row: one button that flips the option and shows On or Off.</summary>
    public sealed class SettingToggleRow : MonoBehaviour
    {
        [SerializeField] SettingKey key;
        [SerializeField] Button button;
        [Tooltip("On or Off: the old text in the hunt's menu, the kit's on the farm.")]
        [SerializeField] Text stateLabel;
        [SerializeField] TMP_Text stateText;
        [SerializeField] Image background;
        [SerializeField] Color onColor = new Color(0.91f, 0.64f, 0.23f), offColor = new Color(0.37f, 0.49f, 0.54f);
        [Tooltip("Of the kit's text.")]
        [SerializeField] Color onText = Color.black, offText = Color.white;

        void Awake() => button.onClick.AddListener(() => SettingAccess.SetBool(key, !SettingAccess.GetBool(key)));
        void OnEnable() { GameSettings.Changed += Refresh; Privacy.Changed += Refresh; Refresh(); }
        void OnDisable() { GameSettings.Changed -= Refresh; Privacy.Changed -= Refresh; }

        void Refresh()
        {
            bool on = SettingAccess.GetBool(key);
            string state = (on ? UiStrings.SettingOn : UiStrings.SettingOff).Text;
            if (stateLabel) stateLabel.text = state;
            if (stateText) { stateText.text = state; stateText.color = on ? onText : offText; }
            background.color = on ? onColor : offColor;
        }
    }
}
