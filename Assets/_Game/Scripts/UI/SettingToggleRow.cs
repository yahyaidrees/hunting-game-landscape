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
        [Tooltip("On or Off.")]
        [SerializeField] TMP_Text stateText;
        [SerializeField] Image background;
        [SerializeField] Color onColor = new Color(0.91f, 0.64f, 0.23f), offColor = new Color(0.37f, 0.49f, 0.54f);
        [Tooltip("Of the text.")]
        [SerializeField] Color onText = Color.black, offText = Color.white;

        void Awake() => button.onClick.AddListener(() => SettingAccess.SetBool(key, !SettingAccess.GetBool(key)));
        void OnEnable() { GameSettings.Changed += Refresh; Privacy.Changed += Refresh; Refresh(); }
        void OnDisable() { GameSettings.Changed -= Refresh; Privacy.Changed -= Refresh; }

        void Refresh()
        {
            bool on = SettingAccess.GetBool(key);
            stateText.text = (on ? UiStrings.SettingOn : UiStrings.SettingOff).Text;
            stateText.color = on ? onText : offText;
            background.color = on ? onColor : offColor;
        }
    }
}
