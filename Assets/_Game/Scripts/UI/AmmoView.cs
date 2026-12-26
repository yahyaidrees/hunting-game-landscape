using Game.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>The Reload button: the rounds left on a tag at its rim (red when the magazine is empty), and its rim filling
    /// up while the hunter reloads.</summary>
    public sealed class AmmoView : MonoBehaviour
    {
        [SerializeField] TMP_Text count;
        [SerializeField] TMP_Text caption;
        [Tooltip("Fills while reloading.")]
        [SerializeField] Image ring;
        [SerializeField] Color countColor = new Color32(0xEF, 0xE4, 0xCC, 0xFF);
        [SerializeField] Color emptyColor = new Color32(0xFF, 0x8A, 0x6E, 0xFF);

        WeaponController weapon;
        int shownAmmo = -1, shownSize = -1;
        float reloadStarted;

        void OnEnable()
        {
            shownAmmo = -1;
            if (caption) caption.text = UiStrings.HudReload.Text;
        }

        void OnDestroy() { if (weapon) weapon.ReloadStarted -= OnReload; }

        void OnReload() => reloadStarted = Time.time;

        void Update()
        {
            if (!weapon)
            {
                weapon = FindFirstObjectByType<WeaponController>();
                if (!weapon) return;
                weapon.ReloadStarted += OnReload;
            }
            float f = weapon.IsReloading ? Mathf.Clamp01((Time.time - reloadStarted) / Mathf.Max(0.1f, weapon.Weapon.reloadSeconds)) : 0f;
            if (ring.fillAmount != f) ring.fillAmount = f;

            int size = weapon.Weapon.magazineSize;
            if (weapon.Ammo == shownAmmo && size == shownSize) return;
            shownAmmo = weapon.Ammo;
            shownSize = size;
            count.text = UiStrings.HudAmmo.Format(shownAmmo, size);
            count.color = shownAmmo == 0 ? emptyColor : countColor;
        }
    }
}
