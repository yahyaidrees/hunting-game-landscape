using Game.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The noise the hunter makes (plan section 12, Hunt HUD): a ring that fills round the move stick, where the noise comes
    /// from, and a word beside it (Quiet, Noticeable, Loud). Colours follow the style guide: slate for quiet, lantern amber
    /// for noticeable, alert red for loud.
    /// </summary>
    public sealed class NoiseMeterView : MonoBehaviour
    {
        [SerializeField] PlayerNoise noise;
        [Tooltip("Filled (Radial 360).")]
        [SerializeField] Image ring;
        [SerializeField] TMP_Text label;
        [Tooltip("What the ring fills at the loudest: a little of it stays open.")]
        [SerializeField] float fullAt = 0.92f;
        [SerializeField] Color quietColor = new Color32(0x8F, 0xB3, 0xC4, 0xFF);
        [SerializeField] Color noticeableColor = new Color32(0xE9, 0xA2, 0x3B, 0xFF);
        [SerializeField] Color loudColor = new Color32(0xE4, 0x5B, 0x41, 0xFF);

        int band = -1;
        float shown;

        void OnEnable() => band = -1;

        void Update()
        {
            if (!noise)
            {
                noise = FindFirstObjectByType<PlayerNoise>();
                if (!noise) return;
            }
            float level = noise.Level;
            shown = Mathf.Lerp(shown, Mathf.Clamp01(level), 1f - Mathf.Exp(-14f * Time.deltaTime));
            ring.fillAmount = shown * fullAt;

            var s = noise.Settings;
            int newBand = level < s.quietBelow ? 0 : level < s.loudFrom ? 1 : 2;
            if (newBand == band) return;
            band = newBand;
            Color c = band == 0 ? quietColor : band == 1 ? noticeableColor : loudColor;
            ring.color = c;
            label.color = c;
            label.text = (band == 0 ? UiStrings.NoiseQuiet : band == 1 ? UiStrings.NoiseNoticeable : UiStrings.NoiseLoud).Text;
        }
    }
}
