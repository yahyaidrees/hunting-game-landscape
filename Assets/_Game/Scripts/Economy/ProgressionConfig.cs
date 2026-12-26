using System;
using UnityEngine;

namespace Game.Economy
{
    // In its own file: Unity links a ScriptableObject asset to its class only when the file has the class's name
    // (inside Progression.cs the asset was saved with no script and never loaded).
    /// <summary>Which level opens an unlock.</summary>
    public enum UnlockTrack
    {
        /// <summary>Earned from hunts; opens gear and weapons (plan section 9).</summary>
        Hunter,
        /// <summary>Earned from buildings and livestock; opens regions (plan section 9).</summary>
        Farm,
    }

    /// <summary>Something a level opens: an item id the store, workshop or hunt board checks.</summary>
    [Serializable]
    public struct LevelUnlock
    {
        public UnlockTrack track;
        [Min(2)] public int level;
        [Tooltip("Checked by the system that owns it (region_r02, gear_binoculars...). Never change it once shipped.")]
        public string id;
        [Tooltip("Shown on the level-up line (English; moves to the string table with the other content text).")]
        public string title;
        [Tooltip("Not in the game yet: no level-up promises it. Take the tick away in the update that brings it.")]
        public bool later;
    }

    /// <summary>
    /// Hunter level and farm level (Phase 2 plan, M3; plan section 9, "Player progression"), as one data asset under
    /// Resources. Each value can be overridden from Remote Config under the key in its tooltip.
    /// <para>Levels are a curve: going from level L to L+1 takes <c>stepBase + stepAdd × (L − 1)</c> XP.</para>
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Progression Config", fileName = "ProgressionConfig")]
    public sealed class ProgressionConfig : ScriptableObject
    {
        public const string ResourceName = "ProgressionConfig";

        [Header("Hunter XP (from hunts)")]
        [Tooltip("prog_hunter_xp_win: a hunt won")] public int hunterXpWin = 100;
        [Tooltip("prog_hunter_xp_star: each star of that play")] public int hunterXpPerStar = 50;
        [Tooltip("prog_hunter_xp_escape: the animal got away (the hunter still learned something)")] public int hunterXpEscape = 25;
        [Tooltip("prog_hunter_step_base: XP from level 1 to 2")] public int hunterStepBase = 150;
        [Tooltip("prog_hunter_step_add: extra XP for each level after that")] public int hunterStepAdd = 100;

        [Header("Farm XP (from buildings and livestock)")]
        [Tooltip("prog_farm_xp_per_level: a building reaching level L gives this × L")] public int farmXpPerLevel = 40;
        [Tooltip("prog_farm_xp_per_animal: each animal on the farm beyond the starting herd")] public int farmXpPerAnimal = 10;
        [Tooltip("prog_farm_step_base: XP from level 1 to 2")] public int farmStepBase = 300;
        [Tooltip("prog_farm_step_add: extra XP for each level after that")] public int farmStepAdd = 300;

        [Header("What the levels open")]
        public LevelUnlock[] unlocks =
        {
            new LevelUnlock { track = UnlockTrack.Hunter, level = 2, id = "gear_binoculars", title = "Binoculars", later = true },
            new LevelUnlock { track = UnlockTrack.Hunter, level = 3, id = "scope_6x", title = "6x scope (workshop)" },
            new LevelUnlock { track = UnlockTrack.Hunter, level = 4, id = "gear_scent_jacket", title = "Scent-cover jacket", later = true },
            new LevelUnlock { track = UnlockTrack.Hunter, level = 4, id = "weapon_oak_classic", title = "Oak Classic rifle (gun rack)" },
            new LevelUnlock { track = UnlockTrack.Hunter, level = 5, id = "gear_quiet_boots", title = "Quiet boots", later = true },
            new LevelUnlock { track = UnlockTrack.Hunter, level = 6, id = "weapon_ammo_stock", title = "Ammo Stock rifle (gun rack)" },
            new LevelUnlock { track = UnlockTrack.Hunter, level = 8, id = "weapon_camo_silencer", title = "Camo Silencer rifle (gun rack)" },
            new LevelUnlock { track = UnlockTrack.Hunter, level = 10, id = "weapon_stag_hunter", title = "Stag Hunter rifle (gun rack)" },
            new LevelUnlock { track = UnlockTrack.Farm, level = 3, id = "region_r02", title = "Pine forest", later = true },
            new LevelUnlock { track = UnlockTrack.Farm, level = 6, id = "region_r03", title = "Dense jungle", later = true },
            new LevelUnlock { track = UnlockTrack.Farm, level = 9, id = "region_r04", title = "Rocky highlands", later = true },
            new LevelUnlock { track = UnlockTrack.Farm, level = 12, id = "region_r05", title = "Dry grassland border", later = true },
        };
    }
}
