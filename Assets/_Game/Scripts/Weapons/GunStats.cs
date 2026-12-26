using UnityEngine;

namespace Game.Weapons
{
    /// <summary>
    /// How a gun handles, as five bars from 0 to 1 where longer is better (plan section 9: damage, range, stability,
    /// reload, noise), so that two guns can be held against each other. The ends of each bar leave room on both sides of the
    /// guns there are: a new gun fits in without moving the others.
    /// </summary>
    public readonly struct GunStats
    {
        public readonly float damage, range, steadiness, reload, quiet;

        /// <param name="betterScope">The workshop's scope is fitted to it.</param>
        public GunStats(WeaponDefinition w, bool betterScope)
        {
            damage = Mathf.InverseLerp(0.5f, 1.75f, w.damageMultiplier);
            range = Mathf.InverseLerp(100f, 900f, w.maxRange);
            steadiness = Mathf.InverseLerp(0.8f, 0.2f, betterScope ? w.upgradedScopeSwayDegrees : w.scopeSwayDegrees);
            reload = Mathf.InverseLerp(4.5f, 1f, w.reloadSeconds);
            quiet = Mathf.InverseLerp(400f, 40f, w.shotHeardRadius);
        }

        public float[] Bars => new[] { damage, range, steadiness, reload, quiet };

        /// <summary>How many times its scope brings things closer.</summary>
        public static int Zoom(WeaponDefinition w, bool betterScope) =>
            Mathf.RoundToInt(w.hipFieldOfView / Mathf.Max(1f, betterScope ? w.upgradedScopeFieldOfView : w.scopeFieldOfView));
    }
}
