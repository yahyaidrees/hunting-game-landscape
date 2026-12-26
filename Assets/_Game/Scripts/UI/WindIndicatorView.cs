using Game.Core.Wind;
using Game.Hunt;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Top-centre wind needle (plan section 12, Hunt HUD): points where the wind blows, relative to where the hunter
    /// faces (up = straight ahead). The words say what it means (the first playtest's testers misread the bare
    /// arrow): green "Wind in your face" when it blows from the wolf (or from ahead, before the wolf is known) toward
    /// the hunter, red "Wind at your back" when it carries his scent to the wolf, amber in between.
    /// </summary>
    public sealed class WindIndicatorView : MonoBehaviour
    {
        [SerializeField] RectTransform arrow;
        [SerializeField] TMP_Text label;
        [Tooltip("Tinted with the verdict (optional).")]
        [SerializeField] Graphic arrowGraphic;

        static readonly Color Good = new Color32(0x9B, 0xD8, 0x74, 0xFF);
        static readonly Color Side = new Color32(0xF2, 0xB8, 0x55, 0xFF);
        static readonly Color Bad = new Color32(0xF5, 0x7D, 0x62, 0xFF);

        Transform view;
        int shown = -1;

        void OnEnable() => shown = -1;

        void Update()
        {
            var wind = WindSystem.Active;
            if (!wind) return;
            if (!view && Camera.main) view = Camera.main.transform;
            float facing = view ? view.eulerAngles.y : 0f;
            arrow.localEulerAngles = new Vector3(0f, 0f, -(wind.DirectionDegrees - facing));

            // what matters is the line to the wolf once it is known; before that, the way the hunter is going
            Vector3 ahead = view ? view.forward : Vector3.forward;
            var guide = HuntGuide.Active;
            if (guide && guide.HasTarget && guide.TargetIsAnimal && view) ahead = guide.TargetPosition - view.position;
            ahead.y = 0f;
            float along = ahead.sqrMagnitude > 1e-4f ? Vector3.Dot(wind.Direction, ahead.normalized) : 0f;
            int verdict = along < -0.35f ? 0 : along > 0.35f ? 2 : 1;   // blowing toward the hunter, across, away to the wolf
            if (verdict == shown) return;
            shown = verdict;
            label.text = (verdict == 0 ? UiStrings.WindInFace : verdict == 1 ? UiStrings.WindAcross : UiStrings.WindAtBack).Text;
            Color c = verdict == 0 ? Good : verdict == 1 ? Side : Bad;
            label.color = c;
            if (arrowGraphic) arrowGraphic.color = c;
        }
    }
}
