using Game.Core.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>A line under the graphics options: the tier in use, what Auto picked for this phone, and the frame rate.</summary>
    public sealed class SettingsInfoView : MonoBehaviour
    {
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
            text.text = UiStrings.SettingsInUse.Format(Tier(QualityTiers.Current), Application.targetFrameRate, Mathf.RoundToInt(fps)) + "   "
                          + (GameSettings.TierMeasured ? UiStrings.SettingsAutoMeasured : UiStrings.SettingsAutoGuess).Format(Tier(GameSettings.DetectedTier));
        }
    }
}
