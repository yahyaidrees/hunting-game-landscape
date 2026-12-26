using Game.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>The Fire button: a dark fill runs off it while the hunter works the bolt, and covers it while they reload or
    /// the magazine is empty.</summary>
    public sealed class FireButtonView : MonoBehaviour
    {
        [SerializeField] TMP_Text label;
        [Tooltip("Filled image over the button (Filled, Radial 360).")]
        [SerializeField] Image wait;

        WeaponController weapon;
        float firedAt = -99f;

        void OnEnable() { if (label) label.text = UiStrings.HudFire.Text; }
        void OnDestroy() { if (weapon) weapon.Fired -= OnFired; }
        void OnFired(ShotResult shot) => firedAt = Time.time;

        void Update()
        {
            if (!weapon)
            {
                weapon = FindFirstObjectByType<WeaponController>();
                if (!weapon) return;
                weapon.Fired += OnFired;
            }
            float left = weapon.IsReloading || weapon.Ammo == 0 ? 1f
                       : weapon.IsCycling ? 1f - Mathf.Clamp01((Time.time - firedAt) / Mathf.Max(0.1f, weapon.Weapon.cycleSeconds)) : 0f;
            if (wait.fillAmount != left) wait.fillAmount = left;
        }
    }
}
