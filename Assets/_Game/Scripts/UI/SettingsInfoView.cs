using Game.Core.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>A line under the graphics options: the tier in use, what Auto picked for this phone, and the frame rate.</summary>
    public sealed class SettingsInfoView : MonoBehaviour
    {
        [Tooltip("The old text in the hunt's menu, the kit's on the farm.")]
        [SerializeField] Text label;
        [SerializeField] TMP_Text text;
        float nextUpdate;
        int frames;
        float frameTime;

        void Update()
        {
            frames++;
            frameTime += Time.unscaledDeltaTime;
            if (Time.unscaledTime < nextUpdate) return;
            nextUpdate = Time.unscaledTime + 0.5f;
            float fps = frameTime > 0f ? frames / frameTime : 0f;
            frames = 0; frameTime = 0f;
            string Tier(QualityTier t) => UiStrings.SettingOption(SettingKey.QualityTier, (int)t);
            string line = UiStrings.SettingsInUse.Format(Tier(QualityTiers.Current), Application.targetFrameRate, Mathf.RoundToInt(fps)) + "   "
                          + (GameSettings.TierMeasured ? UiStrings.SettingsAutoMeasured : UiStrings.SettingsAutoGuess).Format(Tier(GameSettings.DetectedTier));
            if (label) label.text = line;
            if (text) text.text = line;
        }
    }
}
