using System;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>What a craft makes: a thing kept for good (SaveData.owned) or uses added to the stock.</summary>
    public enum CraftKind { Owned, Stock }

    /// <summary>One thing the workshop can make (Phase 2 plan, M4: the first scope and the first tools).</summary>
    [Serializable]
    public struct Recipe
    {
        [Tooltip("The item id it makes (owned or stock). Never change it once shipped.")]
        public string id;
        [Tooltip("English; moves to the string table with the other content text.")]
        public string title;
        [TextArea] public string description;
        public CraftKind kind;
        [Tooltip("Stock only: how many uses one craft adds.")]
        [Min(1)] public int gives;
        [Min(0)] public int coins;
        [Min(0)] public int wood;
        [Min(0)] public int iron;
        [Min(0)] public int leather;
        [Tooltip("How long it takes on the bench.")]
        [Min(0)] public int seconds;
        [Tooltip("Hunter level needed (0: none).")]
        [Min(0)] public int hunterLevel;
        [Tooltip("A hunt that must be won first (empty: none).")]
        public string afterHunt;
        [Tooltip("Shown while afterHunt is not won yet, e.g. \"Opens with the daily hunt\".")]
        public string afterHuntText;
    }

    /// <summary>
    /// The workshop's values (Phase 2 plan, M4; owner's choices of 2026-12-16), as one data asset under Resources:
    /// the recipes, the free wind checker puffs, the cage trap's hours and its effect.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Workshop Config", fileName = "WorkshopConfig")]
    public sealed class WorkshopConfig : ScriptableObject
    {
        public const string ResourceName = "WorkshopConfig";
        public const string Scope6x = "scope_6x";
        public const string CageTrap = "cage_trap";
        public const string PredatorCall = "predator_call";
        public const string WindChecker = "wind_checker";

        public Recipe[] recipes = Defaults();

        [Header("Given when the workshop opens")]
        [Min(0)] public int freeWindCheckers = 3;

        [Header("Cage trap")]
        [Tooltip("Hours it guards the paddock once set.")]
        [Min(0.1f)] public float trapHours = 8f;
        [Tooltip("A raid takes this share of what it would while the trap is set (0.5: half).")]
        [Range(0f, 1f)] public float trapRaidLossScale = 0.5f;

        public static Recipe[] Defaults() => new[]
        {
            new Recipe
            {
                id = Scope6x, title = "6x scope", kind = CraftKind.Owned, gives = 1,
                description = "A stronger scope for the hunting rifle: a closer view and a steadier aim.",
                coins = 250, wood = 2, iron = 1, seconds = 2 * 3600, hunterLevel = 3,
            },
            new Recipe
            {
                id = CageTrap, title = "Cage trap", kind = CraftKind.Owned, gives = 1,
                description = "Set it by the paddock: for 8 hours a raid takes half what it would. Set it again when it springs.",
                coins = 50, wood = 3, iron = 2, seconds = 3600,
            },
            new Recipe
            {
                id = PredatorCall, title = "Predator call", kind = CraftKind.Stock, gives = 3,
                description = "A reed call like a hurt rabbit. A fox or jackal that has not heard you comes to look. Three uses.",
                wood = 1, leather = 2, seconds = 600, afterHunt = "R01_H02", afterHuntText = "Opens with the daily hunt",
            },
            new Recipe
            {
                id = WindChecker, title = "Wind checker", kind = CraftKind.Stock, gives = 5,
                description = "A puff of powder: for a while it shows where your scent carries, and how far.",
                coins = 40, seconds = 600,
            },
        };

        public bool TryFind(string id, out Recipe recipe)
        {
            if (recipes != null)
                foreach (var r in recipes)
                    if (r.id == id) { recipe = r; return true; }
            recipe = default;
            return false;
        }
    }
}
