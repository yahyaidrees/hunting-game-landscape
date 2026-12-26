using Game.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Hold breath: there only while the hunter looks through the scope, where it does something. Its rim shows the
    /// breath that is left; it turns red while the hunter gets it back.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class BreathButtonView : MonoBehaviour
    {
        [SerializeField] Image ring;
        [SerializeField] TMP_Text label;
        [SerializeField] Color breathColor = new Color32(0xE9, 0xA2, 0x3B, 0xFF);
        [SerializeField] Color recoverColor = new Color32(0xC8, 0x45, 0x2F, 0xFF);

        CanvasGroup group;
        WeaponController weapon;

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            Show(0f, false);
        }

        void OnEnable() { if (label) label.text = UiStrings.HudBreath.Text; }

        void Update()
        {
            if (!weapon) weapon = FindFirstObjectByType<WeaponController>();
            bool on = weapon && weapon.IsScoped;
            Show(Mathf.MoveTowards(group.alpha, on ? 1f : 0f, Time.unscaledDeltaTime * 7f), on);
            if (!on) return;
            ring.fillAmount = weapon.BreathFraction;
            ring.color = weapon.RecoveringBreath ? recoverColor : breathColor;
        }

        void Show(float alpha, bool touch)
        {
            group.alpha = alpha;
            group.blocksRaycasts = group.interactable = touch;
        }
    }
}
