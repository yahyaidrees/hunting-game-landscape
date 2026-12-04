using System;
using System.Collections;
using Game.Animals;
using Game.Core.Analytics;
using Game.Tracking;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// The intro (owner's idea, 2026-12-02): night on the hill farm. The farmer leaves the camp fire to look in on the
    /// cows, a wolf slips out of the trees, jumps into the goat pen and carries off a young goat; the farmer runs back
    /// too late, takes up his rifle and waits for first light. Then the tutorial hunt's briefing, at dawn.
    /// Played the first time the game starts, skippable at any moment; the hunt session waits for it. The wolf leaves
    /// the pen where the tutorial's pen marks and drag line are, and runs off along the trail the player will follow.
    /// Shots and actors are driven from code, in spawn-relative metres (x right, z forward), like the farm the R01
    /// builder lays out: pen centre (7, 6), camp fire (0.5, 7.1), the wolf trail from (2, 4) to the south-west.
    /// </summary>
    public sealed class IntroCutscene : MonoBehaviour
    {
        public const string SeenKey = "intro_seen";

        [Tooltip("The hunter's spawn point and facing: every position below is relative to it.")]
        [SerializeField] Vector3 origin;
        [SerializeField] float yaw;

        [Header("Cameras")]
        [SerializeField] Camera shotCamera;
        [SerializeField] Camera playerCamera;

        [Header("Actors")]
        [SerializeField] Animator farmer;
        [SerializeField] Transform farmerHand;
        [Tooltip("The rifle lies between the hands: grip in the right, barrel toward the left.")]
        [SerializeField] Transform farmerLeftHand;
        [SerializeField] Transform rifle;
        [Tooltip("How far in front of the hands the rifle lies (metres, along the farmer's facing), and its roll about the barrel.")]
        [SerializeField] float rifleForward = 0.06f;
        [SerializeField] float rifleRoll;
        [SerializeField] Animator wolf;
        [SerializeField] Transform wolfJaw;
        [SerializeField] Animator goat;
        [Tooltip("Where the teeth close: offset from the jaw bone in the wolf's own axes (x right, y up, z forward).")]
        [SerializeField] Vector3 biteOffset = new Vector3(0f, -0.04f, 0.07f);
        [Tooltip("The kid's neck, held in the jaws.")]
        [SerializeField] Transform goatNeck;
        [Tooltip("The kid's four leg roots: they hang loose while it is carried.")]
        [SerializeField] Transform[] goatLegs;
        [Tooltip("The goats in the pen: they scatter when the wolf jumps in.")]
        [SerializeField] Livestock[] penGoats;

        [Header("Scene")]
        [Tooltip("Only there at night (the camp fire); gone at first light.")]
        [SerializeField] GameObject[] nightOnly;
        [Tooltip("Hidden while the intro plays (the hunt HUD).")]
        [SerializeField] Canvas[] hiddenCanvases;
        [Tooltip("Off while the intro plays (the hunter's controls, the day ambience).")]
        [SerializeField] Behaviour[] pausedBehaviours;

        [Header("Sound")]
        [SerializeField] AudioSource nightAmbience;
        [Tooltip("Copied to where each sound comes from.")]
        [SerializeField] AudioSource soundTemplate;
        [SerializeField] AudioClip goatBleat;
        [SerializeField] AudioClip owl;
        [SerializeField] AudioClip wolfHowl;

        [Header("Words")]
        [SerializeField] string farmerName = "Farmer";
        [SerializeField] Sprite farmerPortrait;
        [SerializeField] string place = "Night, on the hill farm";
        [SerializeField] string lineQuiet = "All quiet. I'll look in on the cows.";
        [SerializeField] string lineShout = "Hey! Get away from them!";
        [SerializeField] string lineTaken = "It took one of the young goats...";
        [SerializeField] string lineVow = "It can't have gone far. I'm going after it.";
        [Tooltip("Shown at the end of the intro when the hunt is played at another time of day (empty at night).")]
        [SerializeField] string dawn = "First light";

        [Header("Testing")]
        [Tooltip("Editor only: play it every time, even after it was seen.")]
        [SerializeField] bool alwaysInEditor;

        /// <summary>Speaker, portrait, line, seconds on screen.</summary>
        public event Action<string, Sprite, string, float> Subtitle;
        /// <summary>A caption in the middle of the screen (place, time of day), seconds on screen.</summary>
        public event Action<string, float> Caption;
        /// <summary>The black screen's target opacity and how long the fade takes (unscaled seconds).</summary>
        public event Action<float, float> Fade;
        public event Action Started, Finished;

        /// <summary>Will play or is playing: the hunt waits for Finished before its briefing. Decided on first use, so
        /// it is right whichever Awake runs first.</summary>
        public bool Pending
        {
            get
            {
                if (pending == null)
                {
                    bool seen = PlayerPrefs.GetInt(SeenKey, 0) == 1;
                    // the night intro opens the tutorial (the goat pen); the day raid opens the sheep thief
                    var session = HuntSession.Active;
                    bool tutorial = !session || !session.Hunt || session.Hunt.guided;
                    bool sheepThief = session && session.Hunt && session.Hunt.huntId == raidHuntId && raidSheep;
                    raidMode = !tutorial && sheepThief;
                    if (raidMode) pending = !playedThisRun && (PlayerPrefs.GetInt(RaidSeenKey, 0) == 0 || (Application.isEditor && alwaysInEditor));
                    else pending = tutorial && !playedThisRun && (!seen || (Application.isEditor && alwaysInEditor));
                }
                return pending.Value;
            }
            private set => pending = value;
        }
        bool? pending;
        public bool IsPlaying => playing;
        public bool CanSkip => playing && !ending;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int MoveScaleId = Animator.StringToHash("MoveScale");
        const float WolfRunClipSpeed = 5.625f;   // the wolf controller's run threshold
        const float FarmerWalkClipSpeed = 1.45f, FarmerRunClipSpeed = 3.1f, FarmerCarryClipSpeed = 1.1f;   // Mixamo walk, slow run, holding walk

        static bool playedThisRun;   // "hunt again" reloads the scene: no second intro
        bool playing, ending, holding;

        // movement: each actor keeps its speed between moves, so it eases from one gait into the next
        readonly System.Collections.Generic.Dictionary<Transform, float> speeds = new System.Collections.Generic.Dictionary<Transform, float>();
        float wolfSpeed, wolfSpeedTarget;
        string wolfState;

        // the kid in the jaws: a pendulum hanging from the bite, legs loose
        bool carrying;
        float carryTime;
        Vector3 grabFromPos, neckLocal, hang, hangVel, lastBite, lastBiteVel;
        Quaternion grabFromRot;
        Transform[] legTips;
        Coroutine kidRun;
        float startTime;
        Coroutine shot;
        Clue[] clues;
        AudioListener playerListener;
        readonly RaycastHit[] hits = new RaycastHit[8];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => playedThisRun = false;

        Quaternion Frame => Quaternion.Euler(0f, yaw, 0f);
        float Elapsed => Time.time - startTime;

        /// <summary>A spawn-relative point on the ground.</summary>
        Vector3 W(float x, float z) => Ground(origin + Frame * new Vector3(x, 0f, z));
        /// <summary>A spawn-relative point at a height above the spawn (cameras).</summary>
        Vector3 C(float x, float y, float z) => origin + Frame * new Vector3(x, y, z);
        /// <summary>A spawn-relative point at a height above the ground there (cameras on slopes).</summary>
        Vector3 G(float x, float y, float z) => W(x, z) + Vector3.up * y;

        void Awake()
        {
            ShowActors(Pending);
            if (shotCamera) shotCamera.gameObject.SetActive(false);
            // each leg's tip: three bones down (thigh, calf, hock, foot; upper arm, forearm, hand, toe)
            legTips = new Transform[goatLegs != null ? goatLegs.Length : 0];
            for (int i = 0; i < legTips.Length; i++)
            {
                var t = goatLegs[i];
                for (int d = 0; d < 3 && t && t.childCount > 0; d++) t = t.GetChild(0);
                legTips[i] = t;
            }
        }

        void Start()
        {
            if (Pending) StartCoroutine(raidMode ? PlayRaid() : Play());
            else if (NightHunt) SetUpNightHunt();
        }

        void Update()
        {
            // the wolf's gait follows its real speed, eased, so walk, trot and run blend instead of popping
            if (!playing || !wolf || !wolf.isActiveAndEnabled) return;
            wolfSpeed = Mathf.MoveTowards(wolfSpeed, wolfSpeedTarget, 9f * Time.deltaTime);
            wolf.SetFloat(SpeedId, wolfSpeed);
            wolf.SetFloat(MoveScaleId, Mathf.Max(1f, wolfSpeed / WolfRunClipSpeed));
        }

        void LateUpdate()
        {
            if (armsKid) UpdateArmsKid();
            if (syringe && syringe.gameObject.activeSelf && farmerHand) syringe.SetPositionAndRotation(
                farmerHand.position + farmer.transform.forward * 0.04f, Quaternion.LookRotation(farmer.transform.forward - Vector3.up * 0.6f));
            if (carrying) UpdateCarry();
            // no glowing signs in the story: the tracking system lights them by distance every frame
            if (playing && clues != null) foreach (var c in clues) if (c) c.SetGlow(0f);
            // the rifle follows the hands' pose (after the animation)
            if (holding && farmerHand && farmerLeftHand)
            {
                Vector3 ahead = farmer.transform.forward * rifleForward;
                Vector3 grip = farmerHand.position + ahead;
                Vector3 along = farmerLeftHand.position + ahead - grip;
                Vector3 up = Vector3.ProjectOnPlane(Vector3.up, along);
                rifle.SetPositionAndRotation(grip, Quaternion.LookRotation(along, up) * Quaternion.Euler(0f, 0f, rifleRoll));
            }
        }

        void ShowActors(bool on)
        {
            if (raidSheep) raidSheep.gameObject.SetActive(false);
            foreach (var a in new Component[] { farmer, wolf, goat, rifle }) if (a) a.gameObject.SetActive(on);
            foreach (var g in nightOnly) if (g) g.SetActive(on || NightHunt);
        }

        /// <summary>The skip button.</summary>
        public void Skip()
        {
            if (!CanSkip) return;
            if (story)
            {
                AnalyticsEvents.Log("story_skip", ("seconds", Mathf.RoundToInt(Elapsed)));
                StopAllCoroutines();
                shot = null;
                StartCoroutine(StoryEnd(skipped: true));
                return;
            }
            AnalyticsEvents.Log(raidMode ? "raid_skip" : "intro_skip", ("seconds", Mathf.RoundToInt(Elapsed)));
            StopAllCoroutines();
            shot = null;
            StartCoroutine(End(skipped: true));
        }

        // ---------- the story ----------

        IEnumerator Play()
        {
            playing = true;
            playedThisRun = true;
            startTime = Time.time;
            Begin();
            AnalyticsEvents.Log("intro_start");
            Started?.Invoke();
            Fade?.Invoke(1f, 0f);
            Fade?.Invoke(0f, 1.6f);
            Caption?.Invoke(place, 3.6f);

            // the cast in their places
            Place(farmer.transform, W(-0.2f, 6.4f), W(0.5f, 7.1f));
            farmer.CrossFadeInFixedTime("Idle", 0f);
            Place(goat.transform, W(6.7f, 5.6f), W(7.8f, 5.0f));   // grazing, side-on to the torn rails
            goat.CrossFadeInFixedTime("IdleBreathe", 0f);
            Place(wolf.transform, W(-10f, 11.5f), W(-2f, 10.5f));   // out of the trees west of the camp
            wolf.gameObject.SetActive(false);

            // A: the farm at night, the farmer by his fire
            Shot(C(14f, 8f, -6f), C(11f, 6f, -3.5f), 6.6f, C(2f, 1f, 6f), C(2f, 1f, 6.5f), fov: 45f);
            yield return At(3.6f);
            Say(lineQuiet, 2.8f);

            // B: he leaves the fire for the paddock
            yield return At(6.6f);
            Shot(C(6.5f, 1.5f, -3.5f), C(6.5f, 1.5f, -3.5f), 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.4f, 40f);
            StartCoroutine(FarmerTo(1.5f, "Walk", W(3.2f, 2.2f), W(11f, -1.8f)));

            // C: something comes out of the trees
            yield return At(11.6f);
            wolf.gameObject.SetActive(true);
            WolfGait("Locomotion", 0f);
            Shot(C(3.5f, 0.7f, 11.5f), C(3.5f, 0.7f, 11.5f), 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.5f, 40f);
            PlayAt(owl, C(-6f, 8f, 25f), 0.8f);
            yield return Move(wolf.transform, 3.2f, new[] { W(-2f, 10.5f), W(2.6f, 8f) }, stop: false, onSpeed: v => wolfSpeedTarget = v);

            // D: it slows and creeps to the pen
            Shot(C(1.2f, 0.7f, 2.8f), C(1.4f, 0.7f, 3.1f), 3.4f, Vector3.zero, Vector3.zero, wolf.transform, 0.4f, 40f);
            WolfGait("Sneak", 0f, 0.4f);
            yield return Move(wolf.transform, 0.9f, new[] { W(3.9f, 5.6f) }, onSpeed: v => wolf.speed = Mathf.Clamp(v / 0.47f, 1f, 2.2f));
            wolf.speed = 1f;

            // E: into the pen; the goats scatter, the kid bolts, the wolf runs it down and seizes it by the neck
            Shot(C(10.6f, 2.5f, 2.4f), C(10.2f, 2.3f, 2.6f), 5.0f, C(6.0f, 0.8f, 5.4f), C(7.4f, 0.6f, 4.9f), fov: 42f);   // over the rails
            WolfGait("Attack", 0f);
            StartCoroutine(Leap(wolf.transform, W(5.3f, 5.4f), 0.9f, 0.9f));   // clear of the rails
            yield return Wait(0.25f);
            // the grown goats scatter to the far corner, leaving the kid alone in the near one, in view
            foreach (var g in penGoats) if (g) g.Startle(W(5.6f, 3.2f));
            PlayAt(goatBleat, goat.transform.position, 1f);
            kidRun = StartCoroutine(KidBolts());
            yield return Wait(0.65f);
            WolfGait("Locomotion", 0f);
            yield return Chase(wolf.transform, goat.transform, 4.5f, 1.25f, 1.3f);
            Vector3 toKid = Flat(goat.transform.position - wolf.transform.position).normalized;
            WolfGait("Attack", 0f);
            StartCoroutine(Leap(wolf.transform, Ground(goat.transform.position - toKid * 0.5f), 0.45f, 0.18f));   // the lunge
            yield return Wait(0.28f);
            StartGrab();
            PlayAt(goatBleat, goat.transform.position, 1f, 1.15f);
            yield return Wait(0.3f);
            WolfGait("Alert", 0f);
            yield return Wait(0.35f);
            // back to the torn side with it, while we see the farmer
            StartCoroutine(WolfToGap());

            // F: the farmer hears it
            Shot(C(13.2f, 1.6f, -3.0f), C(13.2f, 1.6f, -3.0f), 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.5f, 40f);
            yield return Turn(farmer.transform, W(6f, 5f), 0.7f);
            Say(lineShout, 2.4f);
            farmer.CrossFadeInFixedTime("Yell", 0.2f);   // Mixamo "Yelling Out"
            yield return Wait(0.9f);
            StartCoroutine(FarmerTo(FarmerRunClipSpeed, "Run", W(5.8f, 2.9f)));
            yield return Wait(1.3f);

            // G: the wolf is out and away with the goat, along the trail the player will follow
            Shot(C(0.5f, 1.2f, -1.5f), C(0.5f, 1.2f, -1.5f), 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.5f, 50f);
            WolfGait("Attack", 0f);
            yield return Leap(wolf.transform, W(3.4f, 4.5f), 0.95f, 0.85f);
            WolfGait("Locomotion", 6f);
            StartCoroutine(WolfAway());
            yield return Wait(3.2f);

            // H: too late
            Shot(C(3.0f, 1.5f, -1.0f), C(3.0f, 1.5f, -1.0f), 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.45f, 42f);
            yield return Turn(farmer.transform, W(-3f, -2f), 0.9f);
            Say(lineTaken, 2.6f);
            yield return Wait(2.8f);
            yield return FarmerTo(1.5f, "Walk", W(2.3f, 5.6f));   // to the rifle by the fire

            // I: rifle in hand behind the fire, looking where it went (cut: he has taken it up)
            Place(farmer.transform, W(0.2f, 8.4f), W(-6f, -7f));
            Vector3 dir = farmer.transform.forward;
            farmer.CrossFadeInFixedTime("Idle", 0f);
            HoldRifle();
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Vector3 head = farmer.transform.position + Vector3.up * 1.5f;
            Vector3 camAt = farmer.transform.position + dir * 3.9f + side * 0.7f + Vector3.up * 0.6f;
            Shot(camAt, camAt - dir * 0.5f, 5.5f, head, head, fov: 38f);   // low, across the fire, a slow push in   // a slow push in
            yield return Wait(0.7f);
            Say(lineVow, 3.0f);
            yield return Wait(2.6f);
            PlayAt(wolfHowl, farmer.transform.position + dir * 30f + Vector3.up * 6f, 0.9f);
            yield return Wait(2.4f);

            yield return End(skipped: false);
        }

        IEnumerator WolfAway()
        {
            yield return Move(wolf.transform, 6f, new[] { W(2f, 4f), W(-3f, -2f), W(-6f, -7f), W(-13f, -4f), W(-20f, 2f) },
                              stop: false, onSpeed: v => wolfSpeedTarget = v);
            wolf.gameObject.SetActive(false);
        }

        // with the kid in its jaws, back to the torn side of the pen at a trot
        IEnumerator WolfToGap()
        {
            WolfGait("Locomotion", 0f, 0.35f);
            yield return Move(wolf.transform, 2.2f, new[] { W(6.6f, 5.2f), W(5.6f, 5.0f) }, onSpeed: v => wolfSpeedTarget = v);
            WolfGait("Alert", 0f, 0.3f);
            yield return Turn(wolf.transform, W(3.4f, 4.5f), 0.5f);
        }

        // the kid turns from the wolf and bolts for the far corner
        IEnumerator KidBolts() => Bolt(W(7.3f, 5.0f), W(8.1f, 4.6f));   // the near corner, in view

        // the prey turns from the wolf and runs for a corner
        IEnumerator Bolt(params Vector3[] path)
        {
            yield return Wait(0.15f);
            goat.CrossFadeInFixedTime("Run", 0.15f);
            yield return Move(goat.transform, 2.4f, path, onSpeed: v => goat.speed = Mathf.Clamp(v / 2.4f, 0.6f, 1.2f));
            goat.CrossFadeInFixedTime("IdleLookAround", 0.2f);
            goat.speed = 1f;
        }

        // ---------- the day raid before the second hunt (owner, 2026-12-04) ----------

        public const string RaidSeenKey = "raid_seen";

        [Header("Day raid (before the sheep thief)")]
        [Tooltip("The hunt the raid opens.")]
        [SerializeField] string raidHuntId = "R01_H02";
        [SerializeField] Animator raidSheep;
        [SerializeField] Transform raidSheepNeck;
        [SerializeField] Transform[] raidSheepLegs;
        [SerializeField] string raidPlace = "Two days later";
        [SerializeField] string lineRaidShout = "No! Not the sheep! Get away!";
        [SerializeField] string lineRaidVow = "Not this time. I'll find you.";

        bool raidMode;

        // By day: a wolf comes up the slope, jumps the paddock's east fence, runs down a sheep and carries it off while
        // the farmer runs at it shouting. It leaves along the trail the second hunt follows.
        IEnumerator PlayRaid()
        {
            playing = true;
            playedThisRun = true;
            startTime = Time.time;
            // the carried animal is the sheep this time
            goat.gameObject.SetActive(false);
            goat = raidSheep;
            goatNeck = raidSheepNeck;
            goatLegs = raidSheepLegs;
            legTips = new Transform[goatLegs.Length];
            for (int i = 0; i < legTips.Length; i++)
            {
                var t = goatLegs[i];
                for (int d = 0; d < 3 && t && t.childCount > 0; d++) t = t.GetChild(0);
                legTips[i] = t;
            }
            rifle.gameObject.SetActive(false);
            raidSheep.gameObject.SetActive(true);
            farmer.gameObject.SetActive(true);
            wolf.gameObject.SetActive(true);

            clues = FindObjectsByType<Clue>(FindObjectsSortMode.None);
            foreach (var c in hiddenCanvases) if (c) c.enabled = false;
            foreach (var b in pausedBehaviours) if (b && b is not Game.Core.Audio.AmbienceLoop) b.enabled = false;
            if (playerCamera)
            {
                playerCamera.enabled = false;
                playerListener = playerCamera.GetComponent<AudioListener>();
                if (playerListener) playerListener.enabled = false;
            }
            shotCamera.gameObject.SetActive(true);
            AnalyticsEvents.Log("raid_start");
            Started?.Invoke();
            Fade?.Invoke(1f, 0f);
            Fade?.Invoke(0f, 1.2f);
            Caption?.Invoke(raidPlace, 3.0f);

            var paddockSheep = System.Array.FindAll(FindObjectsByType<Livestock>(FindObjectsSortMode.None), l => l.name.StartsWith("Sheep"));
            Place(raidSheep.transform, W(28.5f, -9.5f), W(27f, -7f));
            raidSheep.CrossFadeInFixedTime("IdleGraze", 0f);
            Place(wolf.transform, W(50f, -30f), W(44f, -22f));
            Place(farmer.transform, W(21.5f, 6.5f), W(23f, 2f));
            farmer.CrossFadeInFixedTime("Idle", 0f);

            // A: the paddock by day, the sheep grazing
            Shot(G(15f, 4f, -23f), G(16f, 3.6f, -21.5f), 4.5f, G(25f, 0.6f, -8f), G(27f, 0.6f, -9f), fov: 45f);
            yield return At(3.2f);

            // B: a wolf comes up the slope at a run (the camera low on the slope, beside its path)
            WolfGait("Locomotion", 0f);
            Vector3 low = G(38.5f, 0.9f, -20f);
            Shot(low, low, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.5f, 40f);
            yield return Move(wolf.transform, 5.5f, new[] { W(44f, -22f), W(34.5f, -12.6f) }, stop: false, onSpeed: v => wolfSpeedTarget = v);

            // C: over the fence; the flock scatters; it runs one down (from high on the south side, over the animals)
            Vector3 high = G(26f, 5f, -20f);
            Shot(high, high + new Vector3(-0.4f, 0f, 0.6f), 3.5f, G(30f, 0.6f, -10.5f), G(27f, 0.5f, -8.5f), fov: 42f);
            WolfGait("Attack", 0f);
            StartCoroutine(Leap(wolf.transform, W(30f, -10.8f), 0.9f, 1.0f));
            yield return Wait(0.3f);
            foreach (var s in paddockSheep) if (s) s.Startle(W(31f, -11f));
            PlayAt(goatBleat, raidSheep.transform.position, 1f, 0.8f);
            kidRun = StartCoroutine(Bolt(W(25.5f, -7.5f), W(23f, -6.5f)));
            yield return Wait(0.6f);
            WolfGait("Locomotion", 0f);
            yield return Chase(wolf.transform, raidSheep.transform, 6f, 1.3f, 2.2f);
            Vector3 toSheep = Flat(raidSheep.transform.position - wolf.transform.position).normalized;
            WolfGait("Attack", 0f);
            StartCoroutine(Leap(wolf.transform, Ground(raidSheep.transform.position - toSheep * 0.55f), 0.45f, 0.2f));
            yield return Wait(0.28f);
            StartGrab();
            PlayAt(goatBleat, raidSheep.transform.position, 1f, 0.75f);
            yield return Wait(0.5f);

            // D: the farmer runs at it, shouting
            Vector3 yard = G(19f, 1.6f, 9f);
            Shot(yard, yard, 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.5f, 45f);
            Say(lineRaidShout, 2.2f);
            farmer.CrossFadeInFixedTime("Yell", 0.2f);
            StartCoroutine(YellThenRun(0.9f, W(24.5f, 1f), W(28f, -3.2f)));
            WolfGait("Locomotion", 0f);
            StartCoroutine(Move(wolf.transform, 4f, new[] { W(31f, -11.5f) }, onSpeed: v => wolfSpeedTarget = v));
            yield return Wait(2.4f);

            // E: out over the east fence and away along the trail
            Vector3 outside = G(41f, 1.3f, -9f);
            Shot(outside, outside, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.5f, 48f);
            WolfGait("Attack", 0f);
            yield return Leap(wolf.transform, W(34.5f, -12.8f), 0.95f, 1.0f);
            WolfGait("Locomotion", 6f);
            StartCoroutine(RaidWolfAway());
            yield return Wait(2.8f);

            // F: the farmer at the fence, too late
            Place(farmer.transform, W(30.2f, -4.5f), W(46f, -22f));
            farmer.CrossFadeInFixedTime("Idle", 0f);
            Vector3 dir = farmer.transform.forward, side = Vector3.Cross(Vector3.up, dir);
            Vector3 head = farmer.transform.position + Vector3.up * 1.5f;
            Vector3 camAt = farmer.transform.position + dir * 3.4f + side * 0.8f + Vector3.up * 1.0f;
            Shot(camAt, camAt - dir * 0.4f, 4f, head, head, fov: 40f);
            yield return Wait(0.5f);
            Say(lineRaidVow, 2.6f);
            yield return Wait(3.0f);
            yield return End(skipped: false);
        }

        IEnumerator RaidWolfAway()
        {
            yield return Move(wolf.transform, 6f, new[] { W(40f, -16f), W(46f, -22f), W(49.5f, -30f), W(47f, -38f) },
                              stop: false, onSpeed: v => wolfSpeedTarget = v);
            wolf.gameObject.SetActive(false);
        }

        // runs at the quarry, steering with a limited turn rate, until it is close enough to lunge
        IEnumerator Chase(Transform hunter, Transform quarry, float speed, float catchDistance, float maxSeconds)
        {
            speeds.TryGetValue(hunter, out float v);
            for (float t = 0f; t < maxSeconds; t += Time.deltaTime)
            {
                Vector3 to = Flat(quarry.position - hunter.position);
                if (to.magnitude <= catchDistance) break;
                v = Mathf.MoveTowards(v, speed, 9f * Time.deltaTime);
                hunter.rotation = Quaternion.RotateTowards(hunter.rotation, Quaternion.LookRotation(to), 320f * Time.deltaTime);
                hunter.position = Ground(hunter.position + hunter.forward * v * Time.deltaTime);
                wolfSpeedTarget = v;
                yield return null;
            }
            speeds[hunter] = v;
        }

        // ---------- the tutorial's later story: the rescue and the treatment (owner, 2026-12-04) ----------

        [Header("Rescue and treatment")]
        [Tooltip("The syringe the farmer holds in the treatment cutscene.")]
        [SerializeField] Transform syringe;
        [SerializeField] string lineLift = "Easy, little one. I've got you.";
        [SerializeField] string lineHome = "There. You're home now.";
        [SerializeField] string lineInject = "Hold still. This will help.";
        [SerializeField] string lineRecovered = "There you go. You'll be fine now.";

        bool story;
        Action storyDone, storySkipped;
        Transform storyKid;
        Animator storyKidAnim;
        bool armsKid;
        Vector3 kidCentreLocal;

        /// <summary>The farmer lifts the wounded goat and carries it home to the shelter.</summary>
        public void PlayRescue(Action done) => StartStory(RescueStory(), done, null);

        /// <summary>The farmer kneels, gives the injection, and the goat gets up.</summary>
        public void PlayTreat(Action done) => StartStory(TreatStory(), done, () => { if (storyKid) StandKid(1f); });

        void StartStory(IEnumerator body, Action done, Action skipped)
        {
            storyDone = done;
            storySkipped = skipped;
            var setup = HuntSession.Active ? HuntSession.Active.Setup : null;
            storyKid = setup ? setup.rescueAnimal : null;
            storyKidAnim = storyKid ? storyKid.GetComponentInChildren<Animator>() : null;
            if (!storyKid) { done?.Invoke(); return; }
            StartCoroutine(StoryRoutine(body));
        }

        IEnumerator StoryRoutine(IEnumerator body)
        {
            story = true;
            playing = true;
            ending = false;
            startTime = Time.time;
            Started?.Invoke();
            Fade?.Invoke(1f, 0.4f);
            yield return new WaitForSeconds(0.45f);
            clues = FindObjectsByType<Clue>(FindObjectsSortMode.None);
            foreach (var c in hiddenCanvases) if (c) c.enabled = false;
            foreach (var b in pausedBehaviours) if (b && b is not Game.Core.Audio.AmbienceLoop) b.enabled = false;   // the day's sounds go on
            if (playerCamera)
            {
                playerCamera.enabled = false;
                playerListener = playerCamera.GetComponent<AudioListener>();
                if (playerListener) playerListener.enabled = false;
            }
            shotCamera.gameObject.SetActive(true);
            farmer.gameObject.SetActive(true);
            rifle.gameObject.SetActive(false);
            Fade?.Invoke(0f, 0.6f);
            yield return body;
            yield return StoryEnd(skipped: false);
        }

        IEnumerator StoryEnd(bool skipped)
        {
            ending = true;
            Fade?.Invoke(1f, skipped ? 0.3f : 0.5f);
            yield return new WaitForSecondsRealtime(skipped ? 0.35f : 0.55f);
            if (skipped) storySkipped?.Invoke();
            armsKid = false; hold = KidHold.None; handsWeight = 0f; farmer.speed = 1f; if (handsIK) handsIK.weight = 0f;
            holding = false;
            farmer.CrossFadeInFixedTime("Idle", 0f);
            if (syringe) syringe.gameObject.SetActive(false);
            farmer.gameObject.SetActive(false);
            shotCamera.gameObject.SetActive(false);
            if (playerCamera) playerCamera.enabled = true;
            if (playerListener) playerListener.enabled = true;
            ResumeBehaviours();
            foreach (var c in hiddenCanvases) if (c) c.enabled = true;
            playing = false;
            story = false;
            var done = storyDone;
            storyDone = null;
            done?.Invoke();   // the hunt moves the hunter and takes the next step while the screen is still black
            Fade?.Invoke(0f, 0.7f);
        }

        IEnumerator RescueStory()
        {
            var setup = HuntSession.Active.Setup;
            Vector3 kid = KidCentre();
            // he comes to the goat from the side away from the dead wolf, which lies on its other side
            var deadWolf = HuntSession.Active.Target;
            var hunterBody = playerCamera ? playerCamera.transform.root : null;
            Vector3 from = deadWolf ? kid + Flat(kid - deadWolf.transform.position).normalized * 3f
                         : hunterBody ? hunterBody.position : kid - Vector3.forward * 2f;
            Vector3 to = Flat(kid - from).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, to);

            // by the wolf's kill: he walks up, stoops, gathers the goat in both arms and stands up with it
            Place(farmer.transform, Ground(kid - to * 2.4f), kid);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            // in front of him and a little to the side, high enough to see over the wolf: the goat lies across his arms side-on
            Vector3 cam = kid + to * 2.6f + side * 1.5f + Vector3.up * 1.6f;
            Shot(cam, cam + side * 0.3f, 7f, kid + Vector3.up * 0.4f, kid - to * 0.4f + Vector3.up * 1.0f, fov: 42f);
            yield return FarmerTo(1.1f, "Walk", Ground(kid - to * 0.5f));
            yield return Turn(farmer.transform, kid, 0.25f);
            yield return PickUpKid();
            Say(lineLift, 2.6f);
            yield return Wait(1.6f);

            // home: in through the gap in the shelter's front, where he lays it down on the straw
            Fade?.Invoke(1f, 0.35f);
            yield return Wait(0.4f);
            Vector3 home = setup.homeSpot.position;
            Vector3 start = setup.returnSpot ? Ground(setup.returnSpot.position) : home - Vector3.forward * 4f;
            Vector3 inDir = Flat(home - start).normalized;
            Vector3 inSide = Vector3.Cross(Vector3.up, inDir);
            Place(farmer.transform, start, home);
            farmer.CrossFadeInFixedTime("CarryIdle", 0f);
            carrySmoothed = false;
            // behind him, a little to his right, through the gap (clear of the middle post and the side wall)
            Vector3 cam2 = start - inDir * 1.6f + inSide * 0.7f + Vector3.up * 1.7f;
            Shot(cam2, cam2 + inDir * 2.4f, 6f, start + inDir * 1.2f + Vector3.up * 1.0f, home + Vector3.up * 0.6f, fov: 45f);
            Fade?.Invoke(0f, 0.4f);
            yield return FarmerTo(0.95f, "CarryWalk", Ground(home - inDir * 0.62f));
            // the put-down seen from inside, by the back wall, facing him over the straw bed
            Vector3 cam3 = home + inDir * 0.95f - inSide * 0.55f + Vector3.up * 1.25f;
            Shot(cam3, cam3, 0f, home + Vector3.up * 0.5f - inDir * 0.4f, home + Vector3.up * 0.5f - inDir * 0.4f, fov: 55f);
            yield return Turn(farmer.transform, home, 0.25f);
            yield return PutDownKid();
            Say(lineHome, 2.4f);
            yield return Wait(2.0f);
        }

        IEnumerator TreatStory()
        {
            var setup = HuntSession.Active.Setup;
            Vector3 kid = setup.homeSpot.position;
            // "out" points from the bed to the shelter's opening, where the farmer kneels and the camera looks in
            Vector3 outward = setup.returnSpot ? Flat(setup.returnSpot.position - kid).normalized : -Flat(setup.homeSpot.right);
            Vector3 side = Vector3.Cross(Vector3.up, outward);
            Vector3 spot = Ground(kid + outward * 0.62f);
            Place(farmer.transform, spot, kid);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            // through the gap, from the opening's far side, clear of the posts
            Vector3 cam = kid + outward * 2.4f - side * 1.0f + Vector3.up * 0.95f;
            Shot(cam, cam - outward * 0.4f, 7f, kid + outward * 0.3f + Vector3.up * 0.4f, kid + outward * 0.25f + Vector3.up * 0.3f, fov: 42f);
            farmer.CrossFadeInFixedTime("KneelDown", 0.2f);
            yield return Wait(ClipLength("KneelDown") * 0.9f);
            farmer.CrossFadeInFixedTime("KneelWork", 0.3f);
            if (syringe) syringe.gameObject.SetActive(true);
            Say(lineInject, 2.4f);
            yield return Wait(2.6f);
            if (syringe) syringe.gameObject.SetActive(false);
            PlayAt(goatBleat, kid, 0.9f, 1.15f);

            // the goat gets up and steps out toward the opening; the farmer stands
            Vector3 wide = kid + outward * 3.3f + side * 0.9f + Vector3.up * 1.2f;
            Shot(wide, wide - outward * 0.4f, 4f, kid + Vector3.up * 0.3f, kid + outward * 0.6f + Vector3.up * 0.2f, fov: 48f);
            for (float t = 0f; t < 1.2f; t += Time.deltaTime) { StandKid(Mathf.SmoothStep(0f, 1f, t / 1.2f)); yield return null; }
            StandKid(1f);
            if (storyKidAnim) storyKidAnim.CrossFadeInFixedTime("IdleLookAround", 0.2f);
            farmer.CrossFadeInFixedTime("Idle", 0.8f);
            Say(lineRecovered, 2.6f);
            if (storyKidAnim) storyKidAnim.CrossFadeInFixedTime("walk", 0.25f);
            yield return Move(storyKid, 0.45f, new[] { Ground(kid + outward * 0.4f - side * 0.9f) });
            if (storyKidAnim) storyKidAnim.CrossFadeInFixedTime("IdleBreathe", 0.25f);
            yield return Wait(1.2f);
        }

        // ---------- carrying the goat ----------
        // Mixamo's "Picking Up" and "Putting Down" reach with one hand and its carry clips keep the hands at the sides,
        // so the goat leads: its place is set here, and both hands are bent onto it with IK (FarmerHandsIK) under its
        // chest and its belly. The body clips still give the stoop, the steps and the breathing.

        const float PickSpeed = 1.6f;      // the Mixamo pick-up and put-down are slow (9.6 s and 10.3 s)

        enum KidHold { None, Lifting, Carried, Lowering }
        KidHold hold;
        float holdBlend;                   // 0: where it lay (ground or bed), 1: in his arms
        Vector3 holdFromPos, carryPos;
        Quaternion holdFromRot, carryRot;
        bool carrySmoothed;
        Transform[] kidLegs, kidLegTips;

        // the goat's middle, in the goat's own space (where the hands hold it)
        Vector3 KidCentre()
        {
            var r = storyKid.GetComponentInChildren<Renderer>();
            if (r) kidCentreLocal = storyKid.InverseTransformPoint(r.bounds.center);
            return storyKid.TransformPoint(kidCentreLocal);
        }

        float StateTime(string state)
        {
            var info = farmer.GetCurrentAnimatorStateInfo(0);
            return info.IsName(state) ? info.normalizedTime : 0f;
        }

        IEnumerator WaitStateTime(string state, float t)
        {
            for (float guard = 0f; guard < 12f && StateTime(state) < t; guard += Time.deltaTime) yield return null;
        }

        IEnumerator PickUpKid()
        {
            KidCentre();
            holdFromPos = storyKid.position; holdFromRot = storyKid.rotation;
            holdBlend = 0f;
            hold = KidHold.Lifting;
            armsKid = true;
            carrySmoothed = false;
            FindKidLegs();
            farmer.CrossFadeInFixedTime("PickUp", 0.2f);
            farmer.speed = PickSpeed;
            yield return null;
            // stoops (the hands come to it), then rises with it in his arms
            for (float guard = 0f; guard < 12f; guard += Time.deltaTime)
            {
                float n = StateTime("PickUp");
                handsWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.2f, n));
                holdBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.62f, n));
                if (n >= 0.7f) break;
                yield return null;
            }
            holdBlend = 1f; handsWeight = 1f;
            hold = KidHold.Carried;
            farmer.speed = 1f;
            farmer.CrossFadeInFixedTime("CarryIdle", 0.4f);
            if (storyKidAnim) storyKidAnim.speed = 0.6f;
        }

        IEnumerator PutDownKid()
        {
            var setup = HuntSession.Active.Setup;
            holdFromPos = setup.homeSpot.position; holdFromRot = setup.homeSpot.rotation;
            hold = KidHold.Lowering;
            farmer.CrossFadeInFixedTime("PutDown", 0.25f);
            farmer.speed = PickSpeed;
            yield return null;
            // bends and lowers it onto the straw, lets go, straightens up
            for (float guard = 0f; guard < 12f; guard += Time.deltaTime)
            {
                float n = StateTime("PutDown");
                holdBlend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.5f, n));
                handsWeight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.56f, 0.7f, n));
                if (n >= 0.8f) break;
                yield return null;
            }
            holdBlend = 0f; handsWeight = 0f;
            hold = KidHold.None;
            armsKid = false;
            if (handsIK) handsIK.weight = 0f;
            storyKid.SetPositionAndRotation(setup.homeSpot.position, setup.homeSpot.rotation);
            if (storyKidAnim) storyKidAnim.speed = 0.35f;
            farmer.speed = 1f;
            farmer.CrossFadeInFixedTime("Idle", 0.4f);
        }

        float handsWeight;
        FarmerHandsIK handsIK;

        // Every frame while it is held: in his arms it lies across his forearms in front of his chest, head to his left,
        // back up, rising and falling with his chest; its legs hang; his hands hold it from below.
        void UpdateArmsKid()
        {
            var t = farmer.transform;
            var chest = farmer.GetBoneTransform(HumanBodyBones.Chest);
            Vector3 cradle = (chest ? chest.position : t.position + Vector3.up * 1.25f) + t.forward * 0.34f - Vector3.up * 0.22f;
            // across his chest, head to his left, back up; rolled a little toward him, the rear a little lower
            Quaternion want = Quaternion.LookRotation(-t.right, Vector3.up) * Quaternion.Euler(-8f, 0f, -12f);
            Vector3 wantPos = cradle - want * Vector3.Scale(kidCentreLocal, storyKid.lossyScale);
            // a little weight: the goat follows his chest with a soft lag instead of being nailed to it
            float k = 1f - Mathf.Exp(-14f * Time.deltaTime);
            if (!carrySmoothed) { carryPos = wantPos; carryRot = want; carrySmoothed = true; }
            carryPos = Vector3.Lerp(carryPos, wantPos, k);
            carryRot = Quaternion.Slerp(carryRot, want, k);
            float e = holdBlend;
            Vector3 pos = Vector3.Lerp(holdFromPos, carryPos, e);
            pos += Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.06f;   // lifted, not slid, off the ground
            storyKid.SetPositionAndRotation(pos, Quaternion.Slerp(holdFromRot, carryRot, e));

            // both hands under it: the left under its chest, the right under its belly, a little toward him
            if (!handsIK) handsIK = farmer.GetComponent<FarmerHandsIK>();
            if (handsIK)
            {
                Vector3 centre = storyKid.TransformPoint(kidCentreLocal);
                Vector3 along = storyKid.forward, under = -storyKid.up * 0.1f, toward = -t.forward * 0.04f;
                handsIK.weight = handsWeight;
                handsIK.rotationWeight = 0f;
                handsIK.leftPosition = centre + along * 0.15f + under + toward;
                handsIK.rightPosition = centre - along * 0.17f + under + toward;
            }
            HangKidLegs(e);
        }

        // loose legs: turned most of the way toward the ground while it is off the ground
        void HangKidLegs(float amount)
        {
            if (kidLegs == null) return;
            for (int i = 0; i < kidLegs.Length; i++)
            {
                var leg = kidLegs[i]; var tip = kidLegTips[i];
                if (!leg || !tip) continue;
                Vector3 dir = tip.position - leg.position;
                leg.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(dir, Vector3.down), 0.65f * amount) * leg.rotation;
            }
        }

        void FindKidLegs()
        {
            var bones = storyKid.GetComponentsInChildren<Transform>(true);
            var names = new[] { "GOAT_ L Thigh", "GOAT_ R Thigh", "GOAT_ L UpperArm", "GOAT_ R UpperArm" };
            kidLegs = new Transform[names.Length];
            kidLegTips = new Transform[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                kidLegs[i] = Array.Find(bones, b => b.name == names[i]);
                var tip = kidLegs[i];
                for (int d = 0; d < 3 && tip && tip.childCount > 0; d++) tip = tip.GetChild(0);
                kidLegTips[i] = tip;
            }
        }

        float ClipLength(string state)
        {
            if (farmer.runtimeAnimatorController)
                foreach (var c in farmer.runtimeAnimatorController.animationClips) if (c && c.name == state) return c.length;
            return 1.5f;
        }

        // 0: lying on its side where it was laid; 1: standing on its feet on the same spot
        void StandKid(float e)
        {
            var setup = HuntSession.Active ? HuntSession.Active.Setup : null;
            if (!setup || !setup.homeSpot) return;
            Quaternion lying = setup.homeSpot.rotation;
            Quaternion standing = Quaternion.LookRotation(Flat(setup.homeSpot.forward), Vector3.up);
            Vector3 feet = setup.homeSpot.position - Vector3.up * 0.18f;   // on its straw bed (the builder's LyingLift)
            storyKid.SetPositionAndRotation(Vector3.Lerp(setup.homeSpot.position, feet, e), Quaternion.Slerp(lying, standing, e));
            if (storyKidAnim) storyKidAnim.speed = 1f;
        }

        // ---------- start and end ----------

        /// <summary>The hunt is played at night (the tutorial, straight on from the night intro).</summary>
        static bool NightHunt => HuntSession.Active && HuntSession.Active.TimeOfDay == EnvTimeOfDay.Mode.Night;

        // the hunter's controls back on; the day's sound bed stays off at night (the crickets play instead)
        void ResumeBehaviours()
        {
            bool night = NightHunt;
            foreach (var b in pausedBehaviours)
                if (b) b.enabled = !(night && b is Game.Core.Audio.AmbienceLoop);
        }

        // a night hunt without the intro (seen before, Hunt again): the fire burns and the crickets sing from the start
        void SetUpNightHunt()
        {
            foreach (var g in nightOnly) if (g) g.SetActive(true);
            foreach (var b in pausedBehaviours) if (b is Game.Core.Audio.AmbienceLoop) b.enabled = false;
            if (nightAmbience && !nightAmbience.isPlaying) nightAmbience.Play();
        }

        void Begin()
        {
            clues = FindObjectsByType<Clue>(FindObjectsSortMode.None);
            foreach (var c in hiddenCanvases) if (c) c.enabled = false;
            foreach (var b in pausedBehaviours) if (b) b.enabled = false;
            if (playerCamera)
            {
                playerCamera.enabled = false;
                playerListener = playerCamera.GetComponent<AudioListener>();
                if (playerListener) playerListener.enabled = false;
            }
            shotCamera.gameObject.SetActive(true);
            if (EnvTimeOfDay.Active) EnvTimeOfDay.Active.SetMode(EnvTimeOfDay.Mode.Night);
            if (nightAmbience) nightAmbience.Play();
        }

        IEnumerator End(bool skipped)
        {
            ending = true;
            Fade?.Invoke(1f, skipped ? 0.35f : 1.2f);
            yield return new WaitForSecondsRealtime(skipped ? 0.4f : 1.3f);
            // the hunt goes on in the intro's own time (owner, 2026-12-04): at night the fire and the crickets carry on
            bool night = NightHunt;
            if (!night && nightAmbience) nightAmbience.Stop();
            if (!night && !raidMode) Caption?.Invoke(dawn, skipped ? 0.9f : 1.6f);   // a later time of day is named
            carrying = false;
            ShowActors(false);
            if (EnvTimeOfDay.Active) EnvTimeOfDay.Active.SetMode(HuntSession.Active ? HuntSession.Active.TimeOfDay : EnvTimeOfDay.Mode.Day);
            shotCamera.gameObject.SetActive(false);
            if (playerCamera) playerCamera.enabled = true;
            if (playerListener) playerListener.enabled = true;
            ResumeBehaviours();
            yield return new WaitForSecondsRealtime(skipped ? 1.4f : 2.4f);

            foreach (var c in hiddenCanvases) if (c) c.enabled = true;
            PlayerPrefs.SetInt(raidMode ? RaidSeenKey : SeenKey, 1);
            PlayerPrefs.Save();
            if (!skipped) AnalyticsEvents.Log(raidMode ? "raid_complete" : "intro_complete", ("seconds", Mathf.RoundToInt(Elapsed)));
            playing = false;
            Pending = false;
            Fade?.Invoke(0f, 1.0f);
            Finished?.Invoke();
        }

        // ---------- actors ----------

        /// <summary>Changes the wolf's animation state (blended) and the speed its gait eases toward.</summary>
        void WolfGait(string state, float speed, float blend = 0.2f)
        {
            wolfSpeedTarget = speed;
            if (state == wolfState) return;
            wolfState = state;
            wolf.CrossFadeInFixedTime(state, blend);
        }

        IEnumerator YellThenRun(float yell, params Vector3[] path)
        {
            yield return Wait(yell);
            yield return FarmerTo(FarmerRunClipSpeed, "Run", path);
        }

        IEnumerator FarmerTo(float speed, string state, params Vector3[] path)
        {
            float clip = state == "Run" ? FarmerRunClipSpeed : state == "CarryWalk" ? FarmerCarryClipSpeed : FarmerWalkClipSpeed;
            farmer.CrossFadeInFixedTime(state, 0.3f);
            // the steps keep pace with his real speed as he sets off and slows down
            yield return Move(farmer.transform, speed, path, onSpeed: v => farmer.speed = Mathf.Clamp(v / clip, 0.55f, 1.2f));
            farmer.speed = 1f;
            farmer.CrossFadeInFixedTime(state == "CarryWalk" ? "CarryIdle" : "Idle", 0.35f);
        }

        // the teeth close on the kid's neck; it is drawn into the jaws over a moment, not snapped there
        void StartGrab()
        {
            if (kidRun != null) StopCoroutine(kidRun);
            carrying = true;
            carryTime = 0f;
            var t = goat.transform;
            grabFromPos = t.position;
            grabFromRot = t.rotation;
            neckLocal = goatNeck ? t.InverseTransformPoint(goatNeck.position) : new Vector3(0f, 0.6f, 0.6f);
            lastBite = BitePoint();
            lastBiteVel = Vector3.zero;
            hang = (Vector3.down + wolf.transform.right * 0.45f).normalized;
            hangVel = Vector3.zero;
            goat.CrossFadeInFixedTime("IdleBaaa", 0.25f);   // the head and mouth move: it bleats
            goat.speed = 1f;
        }

        Vector3 BitePoint() => wolfJaw.position + wolf.transform.rotation * biteOffset;

        // The kid hangs from the bite like a pendulum: gravity pulls it down, the wolf's moves swing it, it drags
        // back when the wolf runs and drapes to the wolf's right, clear of its chest. The legs hang loose and kick
        // for a moment after the grab.
        void UpdateCarry()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            carryTime += dt;
            Vector3 bite = BitePoint();
            Vector3 vel = (bite - lastBite) / dt;
            Vector3 acc = Vector3.ClampMagnitude((vel - lastBiteVel) / dt, 40f);
            lastBite = bite; lastBiteVel = vel;

            Vector3 right = wolf.transform.right, fwd = wolf.transform.forward;
            Vector3 target = (Vector3.down * 9.81f - acc * 0.35f - vel * 1.2f).normalized + right * 0.5f;
            hangVel += (target.normalized - hang) * 45f * dt;
            hangVel *= Mathf.Exp(-4.5f * dt);
            hang = (hang + hangVel * dt).normalized;

            var t = goat.transform;
            Quaternion want = Quaternion.LookRotation(-hang, Vector3.ProjectOnPlane(right, hang));   // head up at the bite, back outward
            Vector3 wantPos = bite - want * Vector3.Scale(neckLocal, t.lossyScale);
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(carryTime / 0.3f));
            t.SetPositionAndRotation(Vector3.Lerp(grabFromPos, wantPos, e), Quaternion.Slerp(grabFromRot, want, e));

            // loose legs: each leg turned most of the way toward the ground, swinging with the body, kicking at first
            float limp = 0.8f * Mathf.Clamp01(carryTime / 0.5f);
            float kick = Mathf.Clamp01(1f - (carryTime - 0.2f) / 1.4f) * Mathf.Sin(carryTime * 17f);
            for (int i = 0; i < goatLegs.Length; i++)
            {
                var leg = goatLegs[i]; var tip = legTips[i];
                if (!leg || !tip) continue;
                Vector3 dir = tip.position - leg.position;
                Vector3 down = (Vector3.down + fwd * (0.45f * kick * (i % 2 == 0 ? 1f : -1f)) - hangVel * 0.06f).normalized;
                leg.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(dir, down), limp) * leg.rotation;
            }
        }

        void HoldRifle()
        {
            holding = true;
            farmer.CrossFadeInFixedTime("RifleIdle", 0.2f);   // Mixamo "Rifle Idle": both hands on the rifle
        }

        void Place(Transform t, Vector3 at, Vector3 facing)
        {
            t.SetPositionAndRotation(at, Quaternion.LookRotation(Flat(facing - at)));
        }

        IEnumerator Move(Transform actor, float speed, params Vector3[] path) => Move(actor, speed, path, true, null);

        /// <summary>
        /// Walks the actor along a smooth curve through the points: the curve leaves in the direction it already faces
        /// and bends through each point, so it turns gradually instead of snapping from one heading to the next. It
        /// speeds up from its current speed, slows over the last metres when it stops, and reports its speed each frame
        /// (for the animation's pace). A start facing well away from the path is a turn on the spot first.
        /// </summary>
        IEnumerator Move(Transform actor, float speed, Vector3[] path, bool stop = true, System.Action<float> onSpeed = null)
        {
            if (path.Length == 0) yield break;
            Vector3 first = Flat(path[0] - actor.position);
            float angle = Vector3.Angle(Flat(actor.forward), first);
            if (angle > 110f) yield return Turn(actor, path[0], angle / 200f);

            var line = Curve(actor.position, Flat(actor.forward).normalized, path);
            var along = new float[line.Count];
            for (int i = 1; i < line.Count; i++)
                along[i] = along[i - 1] + new Vector2(line[i].x - line[i - 1].x, line[i].z - line[i - 1].z).magnitude;
            float total = along[line.Count - 1];
            speeds.TryGetValue(actor, out float v);
            float s = 0f, y = actor.position.y;
            int seg = 0;
            while (s < total - 1e-3f)
            {
                float dt = Time.deltaTime;
                float remaining = total - s;
                float want = stop ? Mathf.Min(speed, Mathf.Max(0.3f * speed, remaining * 1.5f)) : speed;
                v = Mathf.MoveTowards(v, want, (v > want ? 6f : Mathf.Max(3f, speed * 1.6f)) * dt);
                s = Mathf.Min(total, s + Mathf.Max(v, 0.05f) * dt);
                while (seg < line.Count - 2 && along[seg + 1] < s) seg++;
                float u = Mathf.InverseLerp(along[seg], along[seg + 1], s);
                Vector3 p = Vector3.Lerp(line[seg], line[seg + 1], u);
                y = Mathf.Lerp(y, Ground(p).y, 1f - Mathf.Exp(-18f * dt));
                actor.position = new Vector3(p.x, y, p.z);
                Vector3 heading = Flat(line[seg + 1] - line[seg]);
                actor.rotation = Quaternion.RotateTowards(actor.rotation, Quaternion.LookRotation(heading), 240f * dt);
                onSpeed?.Invoke(v);
                yield return null;
            }
            speeds[actor] = stop ? 0f : v;
            onSpeed?.Invoke(stop ? 0f : v);
        }

        // A Hermite curve through the points on the ground plane, leaving along startDir, sampled about every 25 cm.
        static System.Collections.Generic.List<Vector3> Curve(Vector3 start, Vector3 startDir, Vector3[] path)
        {
            var p = new System.Collections.Generic.List<Vector3> { start };
            p.AddRange(path);
            var line = new System.Collections.Generic.List<Vector3> { start };
            for (int i = 0; i < p.Count - 1; i++)
            {
                Vector3 a = p[i], b = p[i + 1];
                float len = new Vector2(b.x - a.x, b.z - a.z).magnitude;
                Vector3 ta = i == 0 ? startDir * len : (p[i + 1] - p[i - 1]) * 0.5f;
                Vector3 tb = i + 2 < p.Count ? (p[i + 2] - p[i]) * 0.5f : b - a;
                int n = Mathf.Max(3, Mathf.CeilToInt(len * 4f));
                for (int k = 1; k <= n; k++)
                {
                    float t = k / (float)n, t2 = t * t, t3 = t2 * t;
                    line.Add((2f * t3 - 3f * t2 + 1f) * a + (t3 - 2f * t2 + t) * ta + (-2f * t3 + 3f * t2) * b + (t3 - t2) * tb);
                }
            }
            return line;
        }

        // a jump along an arc; the body swings round to the jump's direction in its first third, not in one frame
        IEnumerator Leap(Transform actor, Vector3 to, float seconds, float height)
        {
            Vector3 from = actor.position;
            Quaternion r0 = actor.rotation, r1 = Quaternion.LookRotation(Flat(to - from));
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float u = t / seconds;
                Vector3 p = Vector3.Lerp(from, to, u);
                p.y += Mathf.Sin(u * Mathf.PI) * height;
                actor.SetPositionAndRotation(p, Quaternion.Slerp(r0, r1, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.35f))));
                yield return null;
            }
            actor.SetPositionAndRotation(to, r1);
            speeds[actor] = Vector3.Distance(Flat(from), Flat(to)) / Mathf.Max(0.1f, seconds);   // it lands running
        }

        IEnumerator Turn(Transform actor, Vector3 toward, float seconds)
        {
            Quaternion from = actor.rotation, to = Quaternion.LookRotation(Flat(toward - actor.position));
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                actor.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            actor.rotation = to;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v : Vector3.forward; }

        // the lowest solid surface under the point: the ground, not a fence rail or the top of a rock
        Vector3 Ground(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, p.y + 6f, p.z), Vector3.down, hits, 20f, ~0, QueryTriggerInteraction.Ignore);
            if (n == 0) return p;
            float y = float.MaxValue;
            for (int i = 0; i < n; i++) y = Mathf.Min(y, hits[i].point.y);
            return new Vector3(p.x, y, p.z);
        }

        // ---------- camera, words, sound ----------

        /// <summary>A camera move from one place to another (or a fixed place when they match), looking from one
        /// point to another, or keeping a moving actor in frame. It holds the last frame until the next shot.</summary>
        void Shot(Vector3 fromPos, Vector3 toPos, float seconds, Vector3 fromLook, Vector3 toLook,
                  Transform follow = null, float followHeight = 0.5f, float fov = 45f)
        {
            if (shot != null) StopCoroutine(shot);
            shot = StartCoroutine(ShotRoutine(fromPos, toPos, seconds, fromLook, toLook, follow, followHeight, fov));
        }

        IEnumerator ShotRoutine(Vector3 fromPos, Vector3 toPos, float seconds, Vector3 fromLook, Vector3 toLook,
                                Transform follow, float followHeight, float fov)
        {
            var cam = shotCamera.transform;
            shotCamera.fieldOfView = fov;
            Vector3 Target(float e) => follow ? follow.position + Vector3.up * followHeight : Vector3.Lerp(fromLook, toLook, e);
            Vector3 look = Target(0f);
            for (float t = 0f; ; t += Time.deltaTime)
            {
                float e = seconds > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds)) : 1f;
                Vector3 pos = Vector3.Lerp(fromPos, toPos, e);
                Vector3 want = Target(e);
                look = follow ? Vector3.Lerp(look, want, 1f - Mathf.Exp(-5f * Time.deltaTime)) : want;
                cam.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
                yield return null;
            }
        }

        void Say(string line, float seconds) => Subtitle?.Invoke(farmerName, farmerPortrait, line, seconds);

        void PlayAt(AudioClip clip, Vector3 at, float volume, float pitch = 1f)
        {
            if (!clip || !soundTemplate) return;
            var s = Instantiate(soundTemplate, at, Quaternion.identity, transform);
            s.pitch = pitch;
            s.PlayOneShot(clip, volume);
            Destroy(s.gameObject, clip.length / pitch + 0.2f);
        }

        IEnumerator At(float seconds) { while (Elapsed < seconds) yield return null; }
        static IEnumerator Wait(float seconds) { yield return new WaitForSeconds(seconds); }
    }
}
