using System;
using System.Collections.Generic;
using Game.Tracking;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// What the daily hunt is made from (Phase 2 plan, M4; owner, 2026-12-15: a prowler, nothing taken): the
    /// predators the player has met, the farm's pens it came sniffing round, the routes from each pen to a resting
    /// spot (worked out on the navigation mesh by the Meadow builder), the signs' words, the optional goals and the
    /// reward. Each day <see cref="DailyHuntRules.Plan"/> picks one of each from the date. Player-facing words may use
    /// {predator} ("wolf"), {Predator} ("Wolf"), {the} ("the wolf"), {The} ("The wolf"), {place} ("the goat pen")
    /// and {animals} ("goats").
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Hunt/Daily Hunt Config", fileName = "DailyHuntConfig")]
    public sealed class DailyHuntConfig : ScriptableObject
    {
        public const string ResourceName = "DailyHuntConfig";

        [Serializable]
        public sealed class Species
        {
            [Tooltip("As the board and briefing name it: \"Wolf\".")]
            public string name = "Wolf";
            public Sprite icon;
            [Tooltip("It comes to the daily hunt once this story hunt is won (where the player meets it). Empty: always.")]
            public string metAfterHunt = "";
            [Tooltip("The sign it left where it tried to get in.")]
            public ClueKind fenceKind = ClueKind.ClawMarks;
            [TextArea(2, 4)] public string[] fenceSigns = Array.Empty<string>();
            [Tooltip("The prints where it left the pen.")]
            [TextArea(2, 4)] public string[] leavingPrints = Array.Empty<string>();
            [TextArea(2, 4)] public string[] trailPrints = Array.Empty<string>();
            [TextArea(2, 4)] public string[] scats = Array.Empty<string>();
            [TextArea(2, 4)] public string[] furs = Array.Empty<string>();
            [Tooltip("Where it lay up, close to where it rests now.")]
            [TextArea(2, 4)] public string[] beds = Array.Empty<string>();
        }

        [Serializable]
        public sealed class Route
        {
            [Tooltip("Index in restSpots.")]
            public int spot;
            [Tooltip("The way on the navigation mesh, from the pen to the resting spot (world space).")]
            public Vector3[] points = Array.Empty<Vector3>();
            public float length;
            [Tooltip("The hunt board's pin (0..1 from the map's bottom left), toward where it lies; the farm builder writes it.")]
            public Vector2 boardPin = new Vector2(0.5f, 0.5f);
        }

        [Serializable]
        public sealed class Pen
        {
            public string place = "the goat pen";
            public string animals = "goats";
            [Tooltip("Where it tried to get in: the first sign.")]
            public Vector3 fence;
            [Tooltip("Where its trail leaves the pen.")]
            public Vector3 start;
            public List<Route> routes = new List<Route>();
        }

        [Tooltip("The daily hunt's text, with the placeholders above. Its id is the daily hunt's id.")]
        public HuntDefinition hunt;
        [Tooltip("The region scene it is played in.")]
        public string scene = "R01_Meadow_Graybox";
        [Tooltip("The daily hunt opens once this story hunt is won (plan: day 2).")]
        public string opensAfterHunt = "R01_H02";

        public Species[] species = Array.Empty<Species>();
        public Pen[] pens = Array.Empty<Pen>();
        [Tooltip("Where a prowler may lie up (world space), kept clear of grass and bushes by the builder.")]
        public Vector3[] restSpots = Array.Empty<Vector3>();

        [Header("Each day")]
        [Tooltip("The first goal is always this one; two more come from the pool.")]
        public HuntGoal firstGoal = new HuntGoal(GoalKind.CleanKill);
        public HuntGoal[] goalPool =
        {
            new HuntGoal(GoalKind.OneShot), new HuntGoal(GoalKind.NoSense), new HuntGoal(GoalKind.Unseen),
            new HuntGoal(GoalKind.NoMiss), new HuntGoal(GoalKind.AllSigns), new HuntGoal(GoalKind.UnderTime, 300f),
        };
        [Range(0f, 1f)] public float dawnChance = 0.35f;
        [Tooltip("Signs along the trail, between the pen's two and the bed.")]
        public int trailSignsMin = 3, trailSignsMax = 4;
        [Tooltip("Hours since it walked the trail (it came in the night).")]
        public Vector2 trailAgeHours = new Vector2(3f, 8f);

        [Header("Reward (besides a story hunt's coins and material)")]
        public int gems = 3;
        [Tooltip("Coins added for each streak day after the first (day 7: six times this).")]
        public int streakPercentPerDay = 10;
        [Tooltip("Extra gems on the streak's seventh day.")]
        public int weekGems = 12;
    }
}
