using Game.Hunt;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// A workshop tool on the hunt HUD (M4), beside Sense and the dog: the predator call (daily hunts) or the wind
    /// checker. Shown while the tool can be used and some are left; the count shows what is left. While the wind
    /// checker's scent cone is out, a dark fill drains with its time.
    /// </summary>
    public sealed class ToolButtonView : MonoBehaviour
    {
        [SerializeField] HuntTools.Tool tool;
        [SerializeField] GameObject visual;
        [SerializeField] Button button;
        [Tooltip("Filled image over the button (Filled, Vertical, from the top).")]
        [SerializeField] Image fill;
        [SerializeField] Text count;

        void Awake() => button.onClick.AddListener(OnClick);

        void OnClick()
        {
            var t = HuntTools.Active;
            if (!t) return;
            if (tool == HuntTools.Tool.Call) t.Call();
            else t.Puff();
        }

        void Update()
        {
            var t = HuntTools.Active;
            bool show = t && (tool == HuntTools.Tool.Call ? t.CallShown : t.PuffShown || t.ConeShowing);
            if (visual.activeSelf != show) visual.SetActive(show);
            if (!show) return;
            int n = tool == HuntTools.Tool.Call ? t.Calls : t.Puffs;
            if (count) count.text = "×" + n;
            if (fill) fill.fillAmount = tool == HuntTools.Tool.WindChecker ? t.ConeFraction : 0f;
            button.interactable = tool == HuntTools.Tool.Call || !t.ConeShowing;
        }
    }
}
