using System;
using UnityEngine;

namespace Game.Farm
{
    /// <summary>What a building does for the farm (plan section 8).</summary>
    public enum BuildingKind
    {
        /// <summary>Livestock that earn coins while healthy (goat pen, paddock).</summary>
        Livestock,
        /// <summary>Lowers what a raid takes from the income (fences).</summary>
        Defence,
    }

    /// <summary>One level of a building. Costs are what it takes to reach this level (unused on level 1).</summary>
    [Serializable]
    public struct BuildingLevel
    {
        [Tooltip("Coins an hour while healthy (livestock buildings).")]
        public int incomePerHour;
        [Tooltip("Animals living there at this level (livestock buildings).")]
        public int animals;
        [Tooltip("Share of the income a raid takes, in percent (defence buildings).")]
        [Range(0, 100)] public int raidLossPercent;
        [Tooltip("Coins and materials to reach this level. Hunts pay leather today; wood and iron sources come with M3.")]
        public int coins, leather, wood, iron;
        [Tooltip("What can be seen on the farm from this level on, in a sentence (empty: only its figures change).")]
        public string brings;
    }

    /// <summary>
    /// A farm building and its levels (Phase 2 plan, M2). Upgrade timers come from the economy's timer list
    /// (1 min, 5 min, 30 min, 2 h, 8 h), so every building rises at the same pace and Remote Config tunes them all.
    /// The text here is English; it moves to the string table with the other screen text.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Farm Building", fileName = "Building")]
    public sealed class BuildingDefinition : ScriptableObject
    {
        [Tooltip("Saved in the player's file: never change it once shipped.")]
        public string id = "";
        public string title = "";
        [TextArea] public string description = "";
        public BuildingKind kind;
        public Sprite icon;
        [Tooltip("What the animal count is called in the panel (Goats, Sheep).")]
        public string animalsLabel = "";
        public Sprite animalsIcon;
        [Tooltip("Level 1 first.")]
        public BuildingLevel[] levels = Array.Empty<BuildingLevel>();

        public int MaxLevel => Mathf.Max(1, levels.Length);

        /// <summary>The stats of a level (1-based), clamped to the levels there are.</summary>
        public BuildingLevel Level(int level) =>
            levels.Length == 0 ? default : levels[Mathf.Clamp(level, 1, levels.Length) - 1];
    }
}
