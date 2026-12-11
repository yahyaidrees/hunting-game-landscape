using System.Collections.Generic;
using UnityEngine;

namespace Game.Farm
{
    /// <summary>The farm's buildings, in the order the farm screen lists them.</summary>
    [CreateAssetMenu(menuName = "Game/Farm Catalog", fileName = "FarmCatalog")]
    public sealed class FarmCatalog : ScriptableObject
    {
        public List<BuildingDefinition> buildings = new List<BuildingDefinition>();

        [Tooltip("The raid's share of the income when the farm has no defence building, in percent.")]
        [Range(0, 100)] public int raidLossWithoutDefence = 60;

        public BuildingDefinition Find(string id)
        {
            foreach (var b in buildings) if (b && b.id == id) return b;
            return null;
        }
    }
}
