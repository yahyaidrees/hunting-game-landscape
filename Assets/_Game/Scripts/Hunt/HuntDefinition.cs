using Game.Save;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// One hunt as data (plan section 6, "The hunt chain"): what the player is told, what each step asks of them,
    /// how the result reads and what it pays. A new hunt is a new asset plus a scene that places its trail; the
    /// HuntSession in that scene runs the chain. Player-facing text moves to string tables with localisation.
    /// Detail lines may use {found} and {total} (clues).
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Hunt/Hunt Definition", fileName = "Hunt")]
    public sealed class HuntDefinition : ScriptableObject
    {
        [Tooltip("Stable id for saves and analytics, e.g. R01_H01.")]
        public string huntId = "R01_H01";
        public string title = "The goat pen";
        [Tooltip("Who or what attacked, for the result screen (\"the wolf\").")]
        public string targetName = "the wolf";

        [Tooltip("The mentor's lines for this hunt (tracking stage 1, hunts 1 to 5). Empty: no mentor.")]
        public MentorScript mentor;

        [Header("Hunt board and briefing (M3)")]
        [Tooltip("The suspected predator, as the board and the briefing name it (\"Wolf\").")]
        public string predator = "Wolf";
        public Sprite predatorIcon;
        [Tooltip("One line for the hunt board's card.")]
        [TextArea(2, 3)] public string summary = "Something broke into the goat pen and took a young goat.";
        [Tooltip("Three optional goals; each one met is a star (plan section 7).")]
        public HuntGoal[] goals =
        {
            new HuntGoal(GoalKind.CleanKill),
            new HuntGoal(GoalKind.OneShot),
            new HuntGoal(GoalKind.NoSense),
        };
        [Tooltip("Where its pin sits on the region map (0..1 from the bottom left). The farm builder writes it from the attack scene.")]
        public Vector2 boardPin = new Vector2(0.5f, 0.5f);

        [Header("Guidance")]
        [Tooltip("The tutorial hunt: a marker shows the next sign and then the animal, the current sign glows, and the " +
                 "HUD shows each control from the step that teaches it (first playtest: testers did not know what to do).")]
        public bool guided;
        [Tooltip("Unguided hunts: the marker points at the first sign only, and is gone once any sign is read (owner, " +
                 "2026-12-10: the first sign was hard to find without it).")]
        public bool pointFirstSign;
        [Tooltip("Walking into a sign's glowing ring reads it, without tapping Inspect (the tutorial).")]
        public bool readSignsOnStep;
        [Header("Briefing (1. Alert)")]
        [TextArea(3, 8)]
        public string briefing =
            "Something broke into the goat pen last night and took a young goat. The other goats are too scared to eat.\n\n" +
            "Look around the pen first: the marks will tell you what did it and which way it went. Then follow the trail, " +
            "keep the wind in your face, and end it with one clean shot.";

        [Header("Objectives")]
        public string investigateTitle = "Inspect the broken pen";
        public string investigateDetail = "Signs read {found} of {total}";
        public string trackTitle = "Follow the trail";
        public string trackDetail = "Clues found {found} of {total}";
        public string stalkTitle = "The wolf is close";
        public string stalkDetail = "Approach from downwind. Stay low and quiet.";
        public string followBloodTitle = "Follow the blood trail";
        public string followBloodDetail = "Find it before it recovers.";

        [Header("After the kill (the tutorial: rescue the goat, fetch the medicine, treat it)")]
        [Tooltip("The hunt goes on after the kill: carry the wounded animal home, fetch medicine, treat it (owner, 2026-12-04).")]
        public bool rescueAfterKill;
        public string rescueTitle = "Rescue the goat";
        public string rescueDetail = "Walk to it to carry it home.";
        public string medicineTitle = "Fetch the medicine";
        public string medicineDetail = "The box on the farmhouse porch.";
        public string treatTitle = "Treat the goat";
        public string treatDetail = "Take the medicine to the shelter.";
        [Tooltip("How close the hunter must come to the goat or the medicine (metres).")]
        public float reachDistance = 2.3f;
        [Tooltip("What the HUD marker names in the Rescue and Treat steps (the animal) and in the Medicine step.")]
        public string rescueLabel = "Goat";
        public string medicineLabel = "Medicine";
        [Header("Result")]
        public string cleanKillTitle = "Clean kill";
        [TextArea(2, 4)] public string cleanKillText = "One shot to the heart and lungs. The goats are safe, and the farm will hear about this.";
        public string killTitle = "The wolf is down";
        [TextArea(2, 4)] public string killText = "The farm is safe. A shot to the heart and lungs would have been quicker and earned more.";
        public string escapedTitle = "It got away";
        [TextArea(2, 4)] public string escapedText = "The wolf escaped. It will be back for the goats. Read the wind, move slowly and wait for a clear shot.";

        [Header("Trap and survey (hunt 6, the vixen)")]
        [Tooltip("Above 0: a two-part hunt. The first visit plays its set-up's partOne (set the cage trap and the trail " +
                 "camera); the hunt itself opens this many hours later, real time (remote key hunt_survey_wait_hours).")]
        public float surveyWaitHours;
        [Tooltip("Part one's steps (on part one's own definition): what the HUD asks, and what its marker says.")]
        public string setTrapTitle = "Set the cage trap";
        public string setTrapDetail = "Just outside her gap in the wire.";
        public string trapLabel = "Trap";
        public string setCameraTitle = "Strap on the trail camera";
        public string setCameraDetail = "On the trunk, facing her path.";
        public string cameraLabel = "Camera";
        [Tooltip("Part one's card. {0}: the hours until the hunt opens.")]
        public string setResultTitle = "The trap is set";
        [TextArea(2, 4)] public string setResultText = "The cage trap is at her gap and the camera is on her path. Come back in {0} hours.";
        [Tooltip("Part two's briefing: the caption under the camera's photo.")]
        public string photoCaption = "Trail camera, 2:14 a.m.";

        [Header("Mission types (hunts 7 to 10)")]
        [Tooltip("The objective lines of the mode stages. Detail lines may use {wave}, {waves}, {found}, {total} as each mode fills them.")]
        public string defendTitle = "Hold the paddock";
        public string defendDetail = "Wave {wave} of {waves}";
        public string hideTitle = "Choose a hide";
        public string hideDetail = "Downwind of the cache.";
        public string hideLabel = "Hide";
        public string waitTitle = "Wait quietly";
        public string waitDetail = "Stay still. Shoot when it starts to eat.";
        public string callTitle = "Get up high and call";
        public string callDetail = "From the rocks, blow the predator call.";
        public string callLabel = "High point";
        public string herdTitle = "Bring the goats home";
        public string herdDetail = "Goats home {found} of {total}";
        public string herdLabel = "Goat";
        public string penLabel = "Pen";
        public string heldTitle = "The paddock held";
        [TextArea(2, 4)] public string heldText = "The pack broke off and ran. The sheep are safe tonight.";
        public string overrunTitle = "The pack broke in";
        [TextArea(2, 4)] public string overrunText = "Too many got through to the flock. Watch every side, and shoot the ones closest to the fence first.";
        [Tooltip("How far a full-strength crosswind pushes the bullet over 100 m (metres). 0: no drift (hunt 9 teaches it).")]
        public float windDriftAt100m;

        [Header("Rewards")]
        [Tooltip("The material a kill pays, besides the coins (the amounts are in the EconomyConfig): a predator's hide gives leather.")]
        public Currency rewardMaterial = Currency.Leather;

        [Header("Pacing")]
        [Tooltip("The wolf counts as close (stalk step) within this distance, even before the kill site is found.")]
        public float stalkDistance = 25f;
        [Tooltip("Seconds between the end (kill or escape) and the result screen.")]
        public float resultDelay = 2.5f;
    }
}
