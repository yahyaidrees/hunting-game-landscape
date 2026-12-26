using System;
using Game.Weapons;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// The guns of the game in the rack's order; the first is the starting rifle. It holds their data only, not the kits with
    /// their models, so that the farm can show the rack without loading every gun. The graybox builder writes it from the
    /// same list the hunt scene's loadout gets, so what is on the rack can also be taken on a hunt.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Weapons/Gun Catalog", fileName = "GunCatalog")]
    public sealed class GunCatalog : ScriptableObject
    {
        public WeaponDefinition[] guns = Array.Empty<WeaponDefinition>();
    }
}
