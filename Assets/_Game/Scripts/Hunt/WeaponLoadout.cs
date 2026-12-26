using System.Collections.Generic;
using Game.Save;
using Game.Weapons;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// The guns the hunter can take on a hunt (M4: the bolt-action rifle from the login ladder joins the starting
    /// rifle): the kits the scene knows, which of them the save owns, and the one chosen. The chosen gun is saved
    /// (SaveData.huntWeapon) and equipped when the hunt scene starts; the briefing can change it.
    /// </summary>
    public sealed class WeaponLoadout : MonoBehaviour
    {
        [SerializeField] WeaponViewModel viewModel;
        [Tooltip("Every gun this scene can equip; the first is the starting rifle (no item id).")]
        [SerializeField] WeaponKit[] kits;

        public static WeaponLoadout Active { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active = null; }

        public WeaponKit Current => viewModel ? viewModel.Kit : null;

        /// <summary>A gun is owned when it needs no item, or the save holds its item.</summary>
        public static bool Owns(SaveData d, WeaponKit k)
            => k && k.definition && (string.IsNullOrEmpty(k.definition.itemId) || d.Owns(k.definition.itemId));

        /// <summary>The saved choice when it is owned, otherwise the first owned gun.</summary>
        public static WeaponKit Pick(SaveData d, IList<WeaponKit> kits)
        {
            WeaponKit first = null;
            foreach (var k in kits)
            {
                if (!Owns(d, k)) continue;
                if (!first) first = k;
                if (k.definition.itemId == (d.huntWeapon ?? "")) return k;
            }
            return first;
        }

        public List<WeaponKit> Owned()
        {
            var list = new List<WeaponKit>();
            if (kits != null) foreach (var k in kits) if (Owns(SaveGame.Data, k)) list.Add(k);
            return list;
        }

        void Awake() => Active = this;
        void OnDestroy() { if (Active == this) Active = null; }

        void Start()
        {
            if (kits == null || !viewModel) return;
            var k = Pick(SaveGame.Data, kits);
            if (k && k != viewModel.Kit) viewModel.Equip(k);
            FitScope();
        }

        /// <summary>The workshop's scope, when the save holds the one made for the gun in hand.</summary>
        public static bool ScopeFitted(SaveData d, WeaponDefinition w) => w && d.Owns(w.scopeUpgradeItem);

        void FitScope()
        {
            var c = FindFirstObjectByType<WeaponController>();
            if (c && c.Weapon) c.ScopeUpgraded = ScopeFitted(SaveGame.Data, c.Weapon);
        }

        /// <summary>Takes the next owned gun (the briefing's gun button) and saves the choice.</summary>
        public WeaponKit Next()
        {
            var owned = Owned();
            if (owned.Count < 2) return Current;
            int i = owned.IndexOf(Current);
            var k = owned[(i + 1) % owned.Count];
            Choose(k);
            return k;
        }

        public void Choose(WeaponKit k)
        {
            if (!Owns(SaveGame.Data, k) || !viewModel) return;
            SaveGame.Data.huntWeapon = k.definition.itemId ?? "";
            SaveGame.Save();
            viewModel.Equip(k);
            FitScope();
            Game.Core.Analytics.AnalyticsEvents.Log("weapon_choose", ("weapon", string.IsNullOrEmpty(k.definition.itemId) ? "starter" : k.definition.itemId));
        }
    }
}
