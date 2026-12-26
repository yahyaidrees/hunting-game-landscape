using Game.Player;
using Game.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// A thumb control that switches something on and off (crouching, looking through the scope): while it is on, its rim
    /// is lit, and its picture and word can say what the next tap does.
    /// </summary>
    public sealed class HudStateButton : MonoBehaviour
    {
        public enum State { Crouched, Scoped }

        [SerializeField] State state;
        [Tooltip("Shown while it is on.")]
        [SerializeField] GameObject lit;
        [SerializeField] Image icon;
        [SerializeField] Sprite off, on;
        [SerializeField] TMP_Text label;

        FirstPersonController hunter;
        WeaponController weapon;
        int shown = -1;

        void OnEnable() => shown = -1;

        bool Now()
        {
            if (state == State.Crouched)
            {
                if (!hunter) hunter = FindFirstObjectByType<FirstPersonController>();
                return hunter && hunter.IsCrouched;
            }
            if (!weapon) weapon = FindFirstObjectByType<WeaponController>();
            return weapon && weapon.IsScoped;
        }

        void Update()
        {
            int now = Now() ? 1 : 0;
            if (now == shown) return;
            shown = now;
            lit.SetActive(now == 1);
            var picture = now == 1 ? on : off;
            if (icon && picture) icon.sprite = picture;
            label.text = (state == State.Scoped ? UiStrings.HudScope : now == 1 ? UiStrings.HudStand : UiStrings.HudCrouch).Text;
        }
    }
}
