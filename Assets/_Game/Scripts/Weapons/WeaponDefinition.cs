using UnityEngine;

namespace Game.Weapons
{
    /// <summary>One weapon's handling and ballistics (plan section 9: damage, range, stability, reload, noise). Starting values.</summary>
    [CreateAssetMenu(menuName = "Game/Weapons/Weapon", fileName = "Weapon")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        public string displayName = "Hunting rifle";
        [Tooltip("The item that unlocks this gun (SaveData.owned); empty for the starting rifle. Never change it once shipped.")]
        public string itemId = "";
        [Tooltip("The gun from the side, for the briefing and the gun rack.")]
        public Sprite picture;
        [Tooltip("This gun's own shot; empty uses the hunt's standard shot.")]
        public Game.Core.Audio.SoundCue shotSound;
        [Tooltip("The flash at the muzzle, as a part of the usual one. A silencer keeps most of it inside.")]
        [Range(0f, 1f)] public float flashSize = 1f;

        [Header("On the gun rack")]
        [Tooltip("What it is good for, in a line (English; moves to the string table with the other content text).")]
        [TextArea(2, 3)] public string description = "";
        [Tooltip("Its price in coins (remote key: price_ and the item id). 0: not for sale, it comes another way. The hunter " +
                 "level that opens it stands in ProgressionConfig, under its item id.")]
        [Min(0)] public int coins;
        [Tooltip("For a gun that is not for sale: how to get it.")]
        public string howToGet = "";
        [Tooltip("On the rack only once it is owned (the veteran's rifle).")]
        public bool ownersOnly;

        [Header("Ammunition")]
        public int magazineSize = 5;
        [Tooltip("Seconds between shots (working the bolt).")]
        public float cycleSeconds = 1.1f;
        public float reloadSeconds = 2.6f;

        [Header("Ballistics")]
        [Tooltip("Muzzle velocity, metres per second. Bullet drop comes from gravity over the flight time.")]
        public float muzzleVelocity = 820f;
        public float maxRange = 400f;
        [Tooltip("Damage multiplier (upgraded calibres hit harder).")]
        public float damageMultiplier = 1f;

        [Header("Optics")]
        public float hipFieldOfView = 60f;
        [Tooltip("Field of view through the scope (60 / 15 = 4x).")]
        public float scopeFieldOfView = 15f;
        public float scopeInSeconds = 0.2f;
        [Tooltip("The workshop's better scope for this gun (an owned item id; empty: none). Fitted for good once crafted.")]
        public string scopeUpgradeItem = "";
        [Tooltip("Field of view through the upgraded scope (60 / 10 = 6x).")]
        public float upgradedScopeFieldOfView = 10f;
        [Tooltip("Sway through the upgraded scope, standing still.")]
        public float upgradedScopeSwayDegrees = 0.5f;

        [Header("Stability")]
        [Tooltip("Sway in degrees while aiming through the scope, standing still.")]
        public float scopeSwayDegrees = 0.55f;
        public float hipSwayDegrees = 1.5f;
        public float swaySpeed = 0.45f;
        [Tooltip("Sway multiplier right after moving at full speed (heavy breathing); it settles over a few seconds.")]
        public float movementSwayMultiplier = 2.5f;
        [Tooltip("Crouching multiplies sway by this.")]
        public float crouchSwayMultiplier = 0.7f;
        [Tooltip("Holding breath multiplies sway by this.")]
        public float holdBreathSwayMultiplier = 0.15f;
        public float holdBreathSeconds = 4f;
        [Tooltip("Shaky recovery after breath runs out.")]
        public float breathRecoverSeconds = 3f;
        public float recoilDegrees = 5f;

        [Header("Noise")]
        [Tooltip("Animals within this distance hear the shot.")]
        public float shotHeardRadius = 250f;
    }
}
