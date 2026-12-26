using System.Collections.Generic;
using Game.Save;
using Game.Weapons;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// The guns a hunt scene can put into the hunter's hands: every kit it knows, each with its model. Which of them the
    /// player has and which one goes along are the gun rack's rules (<see cref="Guns"/>); the chosen one is equipped when the
    /// scene starts, and again when another is taken from the rack on the briefing.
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

        /// <summary>The kit of the gun in hand (<see cref="Guns.InHand"/>).</summary>
        public static WeaponKit Pick(SaveData d, IList<WeaponKit> kits)
        {
            var guns = new List<WeaponDefinition>();
            foreach (var k in kits) guns.Add(k ? k.definition : null);
            var inHand = Guns.InHand(d, guns);
            return inHand ? kits[guns.IndexOf(inHand)] : null;
        }

#if UNITY_EDITOR
        const string TryKey = "fotj.guns.try";

        /// <summary>The editor's trial (Game > Guns > Try): the item of the gun every hunt starts with, owned or not, until a
        /// gun is taken from the rack or Unity closes; "" = the save's own. The save is not touched.</summary>
        public static string Trying
        {
            get => UnityEditor.SessionState.GetString(TryKey, "");
            set { UnityEditor.SessionState.SetString(TryKey, value ?? ""); if (Active) Active.Equip(null); }
        }
#endif

        /// <summary>The player has more than one gun to choose from.</summary>
        public bool Choice
        {
            get
            {
                int owned = 0;
                if (kits != null) foreach (var k in kits) if (k && Guns.Owns(SaveGame.Data, k.definition)) owned++;
                return owned > 1;
            }
        }

        void Awake() => Active = this;
        void OnEnable() => Guns.Taken += Equip;
        void OnDisable() => Guns.Taken -= Equip;
        void OnDestroy() { if (Active == this) Active = null; }

        void Start() => Equip(null);

        // the gun in hand by the save, which the rack has just written
        void Equip(WeaponDefinition taken)
        {
            if (kits == null || !viewModel) return;
            var k = Pick(SaveGame.Data, kits);
#if UNITY_EDITOR
            if (Trying != "") foreach (var t in kits) if (t && t.definition.itemId == Trying) k = t;
#endif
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

        /// <summary>Puts the hands and the gun out of sight while a card covers the hunt, or takes them up again.</summary>
        public void Holster(bool away)
        {
            if (viewModel) viewModel.Away = away;
        }
    }
}
