using System;
using System.Collections;
using Game.Animals;
using Game.Core.Analytics;
using Game.Save;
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
    public sealed partial class IntroCutscene : MonoBehaviour
    {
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
                    var story = SaveGame.Data.story;
                    bool seen = story.introSeen;
                    // the night intro opens the tutorial (the goat pen); the day raid opens the sheep thief
                    var session = HuntSession.Active;
                    bool tutorial = !session || !session.Hunt || session.Hunt.guided;
                    bool sheepThief = session && session.Hunt && session.Hunt.huntId == raidHuntId && raidSheep;
                    raidMode = !tutorial && sheepThief;
                    // hunts 3 to 5 open on their own attack, once (owner, 2026-12-11)
                    opening = !tutorial && session && session.Hunt ? session.Opening : OpeningKind.None;
                    if (opening != OpeningKind.None)
                    {
                        string id = session.Hunt.huntId;
                        pending = !openingsPlayedThisRun.Contains(id) && (!story.OpeningSeen(id) || (Application.isEditor && alwaysInEditor));
                    }
                    else if (raidMode) pending = !raidPlayedThisRun && (!story.raidSeen || (Application.isEditor && alwaysInEditor));
                    else pending = tutorial && !introPlayedThisRun && (!seen || (Application.isEditor && alwaysInEditor));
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
        const float FarmerWalkClipSpeed = 1.45f, FarmerRunClipSpeed = 3.1f, FarmerCarryClipSpeed = 1.67f;   // Mixamo walk, slow run, carrying-someone walk (its stride measured against the walk's)

        // "hunt again" reloads the scene: no second intro. One flag each: with a single one, the night intro played
        // earlier blocked the raid when "next hunt" opened the sheep thief (owner, 2026-12-08)
        static bool introPlayedThisRun, raidPlayedThisRun;
        bool playing, ending, holding, trailing;   // (holding, trailing: the rifle in both hands, or in one at his side)

        // movement: each actor keeps its speed between moves, so it eases from one gait into the next
        readonly System.Collections.Generic.Dictionary<Transform, float> speeds = new System.Collections.Generic.Dictionary<Transform, float>();
        float wolfSpeed, wolfSpeedTarget, wolfBlend, wolfPlayback = 1f;
        float predatorWalkClip;   // 0: the grey wolf (and the tutorial's), with a trot
        float predatorSneakClip, predatorTrotClip;   // the fox's own two gaits (0: it has none)
        Vector3 railAt, railAcross;     // the hole under the fence: where, and across the fence line
        float railDip, railDipApplied;  // how low the body goes there (0: no hole)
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
        static void ResetStatics() { introPlayedThisRun = raidPlayedThisRun = false; openingsPlayedThisRun.Clear(); }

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
            if (Pending) StartCoroutine(opening != OpeningKind.None ? PlayOpening() : raidMode ? PlayRaid() : Play());
            else
            {
                if (NightHunt) SetUpNightHunt();
                if (StoryHunt == OpeningKind.GoatRaid) HideGoats();
            }
        }

        void Update()
        {
            // last frame's dip under the fence rail taken off again (the walk sets the body's height afresh, or not)
            if (railDipApplied != 0f && wolf) wolf.transform.position += Vector3.up * railDipApplied;
            railDipApplied = 0f;
            // the wolf's gait follows its real speed, eased, so walk, trot and run blend instead of popping
            if (!playing || !wolf || !wolf.isActiveAndEnabled) return;
            wolfSpeed = Mathf.MoveTowards(wolfSpeed, wolfSpeedTarget, 9f * Time.deltaTime);
            // (the fox and the jackal: a walk or a run, whole, never the two mixed)
            Game.Animals.PureGait.For(wolfSpeed, predatorWalkClip, predatorRunClip, 2.2f, out float blend, out float playback);
            // (the fox's stalk and trot are one clip each, played as fast as it goes: a stalk that stops, stops in mid-step)
            float own = wolfState == "Sneak" ? predatorSneakClip : wolfState == "Trot" ? predatorTrotClip : 0f;
            if (own > 0f) playback = Mathf.Min(wolfSpeed / own, 1.8f);
            float k = 1f - Mathf.Exp(-10f * Time.deltaTime);
            wolfBlend = Mathf.Lerp(wolfBlend, blend, k);
            wolfPlayback = Mathf.Lerp(wolfPlayback, playback, k);
            wolf.SetFloat(SpeedId, wolfBlend);
            wolf.SetFloat(MoveScaleId, wolfPlayback);
        }

        void LateUpdate()
        {
            // the jackal through its hole under the paddock's bottom rail: low, its body down in the hollow it dug
            // (owner, 2026-12-14: it walked through the rail)
            if (railDip > 0f && wolf && wolf.isActiveAndEnabled)
            {
                float across = Mathf.Abs(Vector3.Dot(Flat(wolf.transform.position - railAt), railAcross));
                railDipApplied = railDip * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.75f, across)));
                wolf.transform.position -= Vector3.up * railDipApplied;
            }
            if (armsKid) UpdateArmsKid();
            if (treating) UpdateTreat();
            if (syringe && syringe.gameObject.activeSelf && farmerHand)
            {
                // in his palm, the needle toward the site. With a site, the needle points at it and its tip is held to
                // the skin, in a little at the push (owner's review, 2026-12-15: it hung in the air short of the calf);
                // the barrel slides in his fingers by at most a few centimetres to make up what the arm is short
                syringe.localScale = Vector3.one * SyringeScale;
                Vector3 aim = syringeAim.sqrMagnitude > 0.5f && (treating || syringeSite != Vector3.zero) ? syringeAim
                            : (farmer.transform.forward - Vector3.up * 0.6f).normalized;
                Vector3 at = farmerHand.position + aim * SyringeGrip;
                if (syringeSite != Vector3.zero)
                {
                    Vector3 toSite = syringeSite - farmerHand.position;
                    if (toSite.sqrMagnitude > 1e-4f) aim = Vector3.Slerp(aim, toSite.normalized, 0.7f).normalized;
                    Vector3 tip = syringeSite + aim * Mathf.Lerp(-0.035f, 0.015f, syringePush);
                    Vector3 want = tip - aim * (SyringeTip - SyringeGrip);
                    Vector3 slide = want - at;
                    at += Vector3.ClampMagnitude(slide, 0.06f);
                }
                syringe.SetPositionAndRotation(at, Quaternion.LookRotation(aim));
            }
            if (carrying) UpdateCarry();
            if (bucketHold != BucketHold.None) UpdateBucket();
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
            else if (trailing && rifle && farmerHand)
            {
                // at the end of his arm, in the hand where it balances, the muzzle ahead and a little down
                Vector3 along = Quaternion.AngleAxis(9f, farmer.transform.right) * farmer.transform.forward;
                Vector3 palm = farmerHand.position + Vector3.down * 0.085f;
                rifle.SetPositionAndRotation(palm - along * RifleBalance, Quaternion.LookRotation(along));
            }
        }
        const float RifleBalance = 0.2f;   // ahead of its grip (m)

        void ShowActors(bool on)
        {
            if (raidSheep) raidSheep.gameObject.SetActive(false);
            HideCasts();
            bool intro = opening == OpeningKind.None;
            foreach (var a in new Component[] { farmer, wolf, goat, rifle }) if (a) a.gameObject.SetActive(on && intro);
            // the camp fire burns in the night intro (the jackal's opening is at first light now)
            foreach (var g in nightOnly) if (g) g.SetActive((on && intro) || NightHunt);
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
            AnalyticsEvents.Log(opening != OpeningKind.None ? "opening_skip" : raidMode ? "raid_skip" : "intro_skip",
                                ("seconds", Mathf.RoundToInt(Elapsed)), ("hunt", HuntId));
            StopAllCoroutines();
            shot = null;
            StartCoroutine(End(skipped: true));
        }

        // ---------- the story ----------

        IEnumerator Play()
        {
            playing = true;
            introPlayedThisRun = true;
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
            Hold(penGoats, new[] { "IdleLookAround", "IdleBreathe", "IdleBaaa" }, (W(5.94f, 6.99f), 52f), (W(5.86f, 6.16f), 59f), (W(7.83f, 5.7f), 357f));
            Place(wolf.transform, W(-10f, 11.5f), W(-2f, 10.5f));   // out of the trees west of the camp
            wolf.gameObject.SetActive(false);

            // A: the farm at night, the farmer by his fire
            Shot(C(14f, 8f, -6f), C(11f, 6f, -3.5f), 6.6f, C(2f, 1f, 6f), C(2f, 1f, 6.5f), fov: 45f);
            yield return At(3.6f);
            Say(lineQuiet, 2.8f, farmerVoice.quiet);

            // B: he leaves the fire for the paddock
            yield return At(6.6f);
            Shot(C(6.5f, 1.5f, -3.5f), C(6.5f, 1.5f, -3.5f), 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.4f, 40f);
            StartCoroutine(FarmerTo(1.5f, "Walk", W(3.2f, 2.2f), W(11f, -1.8f)));

            // C: something comes out of the trees
            yield return At(11.6f);
            wolf.gameObject.SetActive(true);
            WolfGait("Locomotion", 0f);
            Shot(C(4.4f, 0.7f, 12.2f), C(4.4f, 0.7f, 12.2f), 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.5f, 40f);
            PlayAt(owl, C(-6f, 8f, 25f), 0.8f);
            // round the end of the camp's log pile (x 0.5..2.3, z 8.8..9.5)
            yield return Move(wolf.transform, 3.2f, new[] { W(-2f, 10.8f), W(1.8f, 10.6f), W(3.6f, 9.3f) }, stop: false, onSpeed: v => wolfSpeedTarget = v);

            // D: it slows and creeps to the pen
            Shot(C(1.2f, 0.7f, 2.8f), C(1.4f, 0.7f, 3.1f), 3.4f, Vector3.zero, Vector3.zero, wolf.transform, 0.4f, 40f);
            Place(wolf.transform, W(3.75f, 8.3f), W(3.9f, 5.6f));
            WolfGait("Sneak", 0f, 0.4f);
            yield return Move(wolf.transform, 0.9f, new[] { W(3.9f, 5.6f) }, onSpeed: v => wolf.speed = Mathf.Clamp(v / 0.47f, 1f, 2.2f));
            wolf.speed = 1f;

            // E: into the pen; the goats scatter, the kid bolts, the wolf runs it down and seizes it by the neck
            Shot(C(10.6f, 2.5f, 2.4f), C(10.2f, 2.3f, 2.6f), 5.0f, C(6.0f, 0.8f, 5.4f), C(7.4f, 0.6f, 4.9f), fov: 42f);   // over the rails
            WolfGait("Attack", 0f);
            StartCoroutine(Leap(wolf.transform, W(5.3f, 5.4f), 0.9f, 0.9f));   // clear of the rails
            yield return Wait(0.25f);
            // the grown goats bolt for the far corner, leaving the kid alone in the near one, in view (left to themselves,
            // one ran there too and hid it as the wolf caught it)
            Vector3[] far = { W(6.77f, 7.29f), W(7.27f, 6.83f), W(8.23f, 6.55f) };
            for (int i = 0; i < penGoats.Length && i < far.Length; i++) if (penGoats[i]) StartCoroutine(GoatBolts(penGoats[i], far[i], 0.08f * i));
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
            Say(lineShout, 2.4f, farmerVoice.shout);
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
            Say(lineTaken, 2.6f, farmerVoice.taken);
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
            Say(lineVow, 3.0f, farmerVoice.vow);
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

        // a grown goat bolts from the wolf and stands there
        IEnumerator GoatBolts(Livestock grown, Vector3 to, float after)
        {
            var body = grown.GetComponentInChildren<Animator>();
            yield return Wait(after);
            Anim(body, 0.12f, "Run");
            yield return Move(grown.transform, 2.8f, new[] { to }, onSpeed: v => body.speed = Mathf.Clamp(v / GoatRunClipSpeed, 0.6f, 1.2f));
            Anim(body, 0.25f, "IdleLookAround");
            body.speed = 1f;
        }

        // the prey turns from the wolf and runs for a corner
        IEnumerator Bolt(params Vector3[] path)
        {
            yield return Wait(0.15f);
            Anim(goat, 0.15f, "Run");
            yield return Move(goat.transform, boltSpeed, path, onSpeed: v => goat.speed = Mathf.Clamp(v / boltSpeed, 0.6f, 1.2f));
            Anim(goat, 0.2f, "IdleLookAround", "Idle2");
            goat.speed = 1f;
        }

        // ---------- the day raid before the second hunt (owner, 2026-12-04) ----------

        [Header("Day raid (before the sheep thief)")]
        [Tooltip("The hunt the raid opens.")]
        [SerializeField] string raidHuntId = "R01_H02";
        [SerializeField] Animator raidSheep;
        [SerializeField] Transform raidSheepNeck;
        [SerializeField] Transform[] raidSheepLegs;
        [SerializeField] string raidPlace = "Two days later";
        [SerializeField] string lineRaidShout = "No! Not the lamb! Get away!";
        [SerializeField] string lineRaidVow = "Not this time. I'll find you.";
        [SerializeField] RaidSounds raidSounds = new RaidSounds();
        [SerializeField] FarmerVoice farmerVoice = new FarmerVoice();

        /// <summary>The farmer's spoken lines (ElevenLabs voice "Bill"), one per subtitle. An empty one leaves that line silent.</summary>
        [System.Serializable]
        public class FarmerVoice
        {
            public AudioClip quiet, shout, taken, vow;          // the night intro
            public AudioClip raidShout, raidVow;                // the day raid
            public AudioClip lift, home, inject, recovered, lambHome;   // the rescues and the treatment
            public AudioClip foxShout, foxVow, jackalShout, jackalVow, wolfShout, wolfVow;   // the openings of hunts 3 to 5
            public AudioClip henLift, henHome, bucketFill, lambDrink;                       // the hen and the lamb's water
            public AudioClip calfRope, calfDown, calfInject, calfHome;                       // the calf
            public AudioClip vixenBack, vixenTrap;                                           // hunt 6's two openings
            public AudioClip packShout, packVow;                                             // hunt 7's opening
            public AudioClip cacheFind, cacheVow;                                            // hunt 8's opening
            public AudioClip grassShout, grassVow;                                           // hunt 9's opening
            public AudioClip goatShout, goatVow;                                             // hunt 10's opening
        }

        /// <summary>The day raid's and the lamb's sounds (ElevenLabs sound effects). Any left empty falls back to the goat bleat or silence.</summary>
        [System.Serializable]
        public class RaidSounds
        {
            public AudioClip wolfRun, wolfGrowl, wolfSnarl, wolfPant, fenceLeap;
            public AudioClip flockPanic, lambCry, lambCryCarried, eweBleat, lambCall;
            public AudioClip farmerRun;
        }

        bool raidMode;
        const float RaidDragSpeed = 4.5f;   // the wolf dragging the sheep: a run, slower than with the kid (6)

        // By day: a wolf comes up the slope, jumps the paddock's east fence, runs down a sheep and carries it off while
        // the farmer runs at it shouting. It leaves along the trail the second hunt follows.
        IEnumerator PlayRaid()
        {
            playing = true;
            raidPlayedThisRun = true;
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

            // A: the paddock by day, then close on the sheep grazing (from the wide shot alone it was a speck)
            Shot(G(15f, 4f, -23f), G(16f, 3.6f, -21.5f), 4.5f, G(25f, 0.6f, -8f), G(27f, 0.6f, -9f), fov: 45f);
            yield return At(2.2f);
            Shot(G(29.6f, 0.75f, -12.9f), G(29.4f, 0.7f, -12.4f), 2.6f, G(28.5f, 0.4f, -9.5f), G(28.4f, 0.38f, -9.4f), fov: 38f);
            yield return At(4.4f);

            // B: a wolf comes up the slope at a run (the camera low on the slope, beside its path)
            WolfGait("Locomotion", 0f);
            Vector3 low = G(38.5f, 0.9f, -20f);
            Shot(low, low, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.5f, 40f);
            PlayOn(raidSounds.wolfRun, wolf.transform, 0.9f);
            StartCoroutine(After(1.3f, () => PlayOn(raidSounds.wolfGrowl, wolf.transform, 1f)));   // as it passes the camera
            yield return Move(wolf.transform, 5.5f, new[] { W(44f, -22f), W(34.5f, -12.6f) }, stop: false, onSpeed: v => wolfSpeedTarget = v);

            // C: over the fence; the flock scatters; it runs one down (from high on the south side, over the animals)
            Vector3 high = G(26f, 5f, -20f);
            Shot(high, high + new Vector3(-0.4f, 0f, 0.6f), 3.5f, G(30f, 0.6f, -10.5f), G(27f, 0.5f, -8.5f), fov: 42f);
            WolfGait("Attack", 0f);
            StartCoroutine(Leap(wolf.transform, W(30f, -10.8f), 0.9f, 1.0f));
            StartCoroutine(After(0.4f, () => PlayAt(raidSounds.fenceLeap, wolf.transform.position, 1f)));   // its paws on the rail
            yield return Wait(0.3f);
            foreach (var s in paddockSheep) if (s) s.Startle(W(31f, -11f));
            if (raidSounds.flockPanic) PlayAt(raidSounds.flockPanic, W(28f, -9f), 1f);
            else PlayAt(goatBleat, raidSheep.transform.position, 1f, 0.8f);
            kidRun = StartCoroutine(Bolt(W(25.5f, -7.5f), W(23f, -6.5f)));
            yield return Wait(0.6f);
            WolfGait("Locomotion", 0f);
            PlayOn(raidSounds.wolfRun, wolf.transform, 0.8f);
            yield return Chase(wolf.transform, raidSheep.transform, 6f, 1.3f, 2.2f);
            Vector3 toSheep = Flat(raidSheep.transform.position - wolf.transform.position).normalized;
            // close on the lunge, from beside it, low (from the high shot alone, the grab was too small to read)
            Vector3 lunge = raidSheep.transform.position + Vector3.Cross(Vector3.up, toSheep) * 3.2f - toSheep * 0.6f;
            lunge = Ground(lunge) + Vector3.up * 0.9f;
            Shot(lunge, lunge + toSheep * 0.4f, 1.6f, Vector3.zero, Vector3.zero, wolf.transform, 0.4f, 40f);
            WolfGait("Attack", 0f);
            StartCoroutine(Leap(wolf.transform, Ground(raidSheep.transform.position - toSheep * 0.55f), 0.45f, 0.2f));
            yield return Wait(0.28f);
            StartGrab();
            PlayOn(raidSounds.wolfSnarl, wolf.transform, 1f);
            if (raidSounds.lambCry) PlayOn(raidSounds.lambCry, raidSheep.transform, 1f);
            else PlayAt(goatBleat, raidSheep.transform.position, 1f, 0.75f);
            yield return Wait(0.9f);   // long enough to see it lift the lamb

            // D: the farmer runs at it, shouting: seen from ahead of him and to the side (from behind, his yell was
            // lost), he runs past the camera
            Vector3 f0 = farmer.transform.position, runDir = Flat(W(24.5f, 1f) - f0).normalized;
            Vector3 yard = f0 + runDir * 3.4f + Vector3.Cross(Vector3.up, runDir) * 2.6f + Vector3.up * 1.5f;
            Shot(yard, yard, 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.45f, 42f);
            Say(lineRaidShout, 2.2f, farmerVoice.raidShout);
            farmer.CrossFadeInFixedTime("Yell", 0.2f);
            StartCoroutine(YellThenRun(0.9f, W(24.5f, 1f), W(28f, -3.2f)));
            StartCoroutine(After(0.9f, () => PlayOn(raidSounds.farmerRun, farmer.transform, 0.8f)));
            StartCoroutine(After(1.1f, () => PlayOn(raidSounds.lambCryCarried, raidSheep.transform, 1f)));   // still crying, far off
            WolfGait("Locomotion", 0f);
            // the sheep is heavy: it drags it at a trot
            StartCoroutine(Move(wolf.transform, RaidDragSpeed * 0.8f, new[] { W(31f, -11.5f) }, onSpeed: v => wolfSpeedTarget = v));
            yield return Wait(2.4f);

            // E: out over the east fence and away along the trail
            Vector3 outside = G(41f, 1.3f, -9f);
            Shot(outside, outside, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.5f, 48f);
            WolfGait("Attack", 0f);
            StartCoroutine(After(0.42f, () => PlayAt(raidSounds.fenceLeap, wolf.transform.position, 0.9f, 0.92f)));
            yield return Leap(wolf.transform, W(34.5f, -12.8f), 0.95f, 1.0f);
            WolfGait("Locomotion", RaidDragSpeed);
            PlayOn(raidSounds.wolfRun, wolf.transform, 0.8f, 0.9f);   // heavier with the lamb
            PlayOn(raidSounds.wolfPant, wolf.transform, 0.8f);
            StartCoroutine(RaidWolfAway());
            yield return Wait(2.8f);

            // F: the farmer at the fence, too late
            Place(farmer.transform, W(30.2f, -4.5f), W(46f, -22f));
            farmer.CrossFadeInFixedTime("Idle", 0f);
            // from his side, along the fence, his face turned to where it went (from the far side, the rails crossed
            // his face; from behind, we saw only his back)
            Vector3 dir = farmer.transform.forward, side = Vector3.Cross(Vector3.up, dir);
            Vector3 head = farmer.transform.position + Vector3.up * 1.5f;
            Vector3 camAt = farmer.transform.position + side * 2.3f + dir * 0.35f + Vector3.up * 1.55f;
            Vector3 lookAt = head + dir * 0.5f;
            Shot(camAt, camAt - side * 0.45f, 4f, lookAt, lookAt, fov: 40f);
            yield return Wait(0.5f);
            Say(lineRaidVow, 2.6f, farmerVoice.raidVow);
            yield return Wait(farmerVoice.raidVow ? 3.4f : 3.0f);   // his spoken vow is about 3.9 s, and the fade takes the rest
            yield return End(skipped: false);
        }

        IEnumerator RaidWolfAway()
        {
            yield return Move(wolf.transform, RaidDragSpeed, new[] { W(40f, -16f), W(46f, -22f), W(49.5f, -30f), W(47f, -38f) },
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
        [SerializeField] string lineLambHome = "There you go. Back to your mother.";

        bool story;
        Action storyDone, storySkipped;
        Transform storyKid;
        Animator storyKidAnim;
        bool armsKid;

        /// <summary>The farmer lifts the wounded goat and carries it home to the shelter (the lamb: to its mother).</summary>
        public void PlayRescue(Action done) => StartStory(RescueStory(), done, RescueSkipped);

        void RescueSkipped()
        {
            var setup = HuntSession.Active ? HuntSession.Active.Setup : null;
            if (setup && setup.medicine && setup.rescueKind == RescueKind.Carry) LayKidOnTable();   // the goat
            else LambSkipped();
        }

        // on its side on the table's blanket, where the carry leaves it (and where its treatment starts)
        void LayKidOnTable()
        {
            var setup = HuntSession.Active ? HuntSession.Active.Setup : null;
            if (!setup || !setup.homeSpot || !storyKid) return;
            storyKid.SetPositionAndRotation(LyingPose(setup.homeSpot, out var restRot), restRot);
            if (CanLie) { storyLying.LieNow(); kidLie = 1f; }
        }

        /// <summary>The farmer, standing at the table, gives the injection, and the goat gets up and hops down.</summary>
        public void PlayTreat(Action done) => StartStory(TreatStory(), done, () => { if (storyKid) StandKid(1f); });

        void StartStory(IEnumerator body, Action done, Action skipped)
        {
            storyDone = done;
            storySkipped = skipped;
            var setup = HuntSession.Active ? HuntSession.Active.Setup : null;
            storyKid = setup ? setup.rescueAnimal : null;
            storyKidAnim = storyKid ? storyKid.GetComponentInChildren<Animator>() : null;
            if (!storyKid) { done?.Invoke(); return; }
            storyLying = storyKid.GetComponent<LyingAnimal>();
            kidStand = kidOnSide = null;   // measured again for this animal
            kidLie = CanLie && storyLying.IsLying ? 1f : 0f;
            ClearCarcass(storyKid.position);
            StartCoroutine(StoryRoutine(body));
        }

        // a predator shot on its kill lies over the prey: slide the body clear so the rescue can be seen
        // (the cut into the cutscene hides the move)
        void ClearCarcass(Vector3 prey)
        {
            var hs = HuntSession.Active;
            Component body = hs ? hs.Target : null;
            if (!body) return;
            Transform t = body.transform;
            Vector3 away = t.position - prey; away.y = 0f;
            if (away.magnitude >= 2.3f) return;
            if (away.sqrMagnitude < 0.01f) away = -t.forward;
            float lift = t.position.y - Ground(t.position).y;
            t.position = Ground(prey + away.normalized * 2.5f) + Vector3.up * lift;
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
            armsKid = false; treating = false; hold = KidHold.None; handsWeight = 0f; farmer.speed = 1f; if (handsIK) handsIK.Clear();
            // a bucket still in his hands goes with him (one set down by the lamb stays)
            if (bucketHold != BucketHold.None && storyBucket) storyBucket.gameObject.SetActive(false);
            bucketHold = BucketHold.None; bucketBlend = 0f; following = false;
            ReturnBucket();   // the carry back to the bucket (hunt 6 lends it the cage trap and the camera)
            holding = false;
            if (farmer.gameObject.activeInHierarchy) farmer.CrossFadeInFixedTime("Idle", 0f);   // (hunt 6's camera story hides him for the night)
            if (syringe) syringe.gameObject.SetActive(false);
            syringeSite = Vector3.zero;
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
            if (CanLie && storyLying.IsLying)
            {
                // owner's review, 2026-12-15: lifted off its side, it turned over whole in his arms. As he comes, it
                // struggles up onto its feet (the pack's lying clip backward); he steps to its flank, stoops and lifts
                // it standing, square across his arms
                var getUp = StartCoroutine(GetUp(storyKid, storyKidAnim, 1.9f));
                // its own kind's call as it gets up (hunt 9's hen bleated like a goat here; owner, 2026-12-22)
                if (HenStory && openingSounds.henCluck) StartCoroutine(After(0.5f, () => PlayAt(openingSounds.henCluck, kid, 0.8f)));
                else StartCoroutine(After(0.5f, () => PlayAt(goatBleat, kid, 0.7f, 1.2f)));
                yield return FarmerTo(1.0f, "Walk", Ground(kid - to * 1.15f));
                yield return getUp;
                Vector3 centre = KidCentre();
                // at its left flank, so it already lies across his arms head to his left, as he carries it: from its
                // right side the lift swung it round end over end into the carry (owner's review, 2026-12-15)
                Vector3 kidFwd = Flat(storyKid.forward).normalized;
                Vector3 flank = -Vector3.Cross(Vector3.up, kidFwd);
                Vector3 off = Flat(farmer.transform.position - centre);
                if (Vector3.Dot(flank, off) < 0.1f)
                {
                    // on its other side: round its head or its tail, whichever is nearer, keeping clear of it
                    float end = Vector3.Dot(kidFwd, off) >= 0f ? 1f : -1f;
                    yield return FarmerTo(0.7f, "Walk", Ground(centre + kidFwd * (end * 0.75f) + flank * 0.35f));
                }
                yield return FarmerTo(0.8f, "Walk", Ground(centre + flank * 0.36f));   // squatting, his hands are 0.3 m ahead
                // across the goat from him, a little toward its head: from behind him his back hid the lift
                Vector3 look = centre + Vector3.up * 0.45f;
                Vector3 lc = ClearShot(look,
                    centre - flank * 2.3f + kidFwd * 1.1f + Vector3.up * 1.2f,
                    centre - flank * 2.3f - kidFwd * 1.1f + Vector3.up * 1.2f,
                    centre - flank * 2.0f + Vector3.up * 1.5f);
                Shot(lc, lc + (look - lc) * 0.08f, 5f, look, centre + flank * 0.36f + Vector3.up * 1.05f, fov: 44f);
                yield return Turn(farmer.transform, centre, 0.3f);
            }
            else
            {
                yield return FarmerTo(1.1f, "Walk", Ground(kid - to * 0.36f));   // close: squatting, his hands are 0.3 m ahead
                yield return Turn(farmer.transform, kid, 0.25f);
            }
            yield return PickUpKid();
            var (liftLine, liftVoice) = LiftLine();
            Say(liftLine, 2.6f, liftVoice);
            yield return Wait(1.6f);
            // the sheep thief's lamb is not treated: it goes back to its mother in the paddock
            if (setup.mother) { yield return LambHome(setup); yield break; }

            // home: in through the gap in the shelter's front, where he lays it down on the treatment table
            Fade?.Invoke(1f, 0.35f);
            yield return Wait(0.4f);
            Vector3 home = setup.homeSpot.position;
            Vector3 floor = Ground(home);
            Vector3 start = setup.returnSpot ? Ground(setup.returnSpot.position) : home - Vector3.forward * 4f;
            Vector3 inDir = Flat(home - start).normalized;
            Vector3 inSide = Vector3.Cross(Vector3.up, inDir);
            Place(farmer.transform, start, home);
            farmer.CrossFadeInFixedTime("CarryIdle", 0f);
            carrySmoothed = false;
            // behind him, a little to his right, through the gap (clear of the middle post and the side wall)
            Vector3 cam2 = start - inDir * 1.6f + inSide * 0.7f + Vector3.up * 1.7f;
            Shot(cam2, cam2 + inDir * 2.4f, 6f, start + inDir * 1.2f + Vector3.up * 1.0f, floor + Vector3.up * 0.95f, fov: 45f);
            Fade?.Invoke(0f, 0.4f);
            yield return FarmerTo(0.95f, "CarryWalk", Ground(home - inDir * 0.47f));   // against the table's edge
            // the put-down seen from inside, by the back wall, facing him across the table (under the low back roof)
            Vector3 cam3 = floor + inDir * 0.95f - inSide * 0.6f + Vector3.up * 1.45f;
            Vector3 look3 = floor + Vector3.up * 0.88f - inDir * 0.3f;   // (the table top at 0.68 m)
            Shot(cam3, cam3, 0f, look3, look3, fov: 52f);
            yield return Turn(farmer.transform, home - inSide * 0.12f, 0.25f);   // a little to his left: his left hand reaches it
            yield return PutDownKid();
            Say(lineHome, 2.4f, farmerVoice.home);
            yield return Wait(2.0f);
        }

        // ---------- the sheep thief's lamb: home to its mother (owner, 2026-12-08) ----------

        // The places, from the hunt's spots: he walks in from the return spot (outside the paddock's gate) to the home
        // spot, where it is set down on its feet; its mother grazes a few steps further on, the way the home spot faces.
        void LambSpots(HuntSetup setup, out Vector3 home, out Vector3 start, out Vector3 inDir, out Vector3 eweAt)
        {
            home = Ground(setup.homeSpot.position);
            start = setup.returnSpot ? Ground(setup.returnSpot.position) : home - Flat(setup.homeSpot.forward) * 6f;
            inDir = Flat(home - start).normalized;
            eweAt = Ground(home + Flat(setup.homeSpot.forward).normalized * LambToEwe * HomeScale(setup));
        }

        // The hen's run is a quarter of the paddock's size: her story's distances and cameras are drawn in to fit it.
        static float HomeScale(HuntSetup setup) => setup && setup.mother && setup.mother.name.StartsWith("Chicken") ? 0.62f : 1f;

        const float LambToEwe = 2.4f;        // from where it is set down to its mother
        const float LambAtEwe = 0.75f;       // where it stops, short of her

        // the lamb by its mother, as the story leaves them (also when the story is skipped)
        void LambWithEwe(HuntSetup setup, Vector3 eweAt, Vector3 lambAt)
        {
            var herd = setup.mother.GetComponent<Livestock>();
            if (herd) herd.enabled = false;   // she stays with it
            setup.mother.SetPositionAndRotation(eweAt, Quaternion.LookRotation(Flat(lambAt - eweAt)));
            storyKid.SetPositionAndRotation(lambAt, Quaternion.LookRotation(Flat(eweAt - lambAt)));
            if (storyKidAnim) { storyKidAnim.speed = 1f; Anim(storyKidAnim, 0.3f, "IdleGraze", "Idle1"); }
        }

        void LambSkipped()
        {
            var setup = HuntSession.Active ? HuntSession.Active.Setup : null;
            if (!setup || !setup.mother || !setup.homeSpot || !storyKid) return;
            LambSpots(setup, out var home, out _, out _, out var eweAt);
            LambWithEwe(setup, eweAt, Ground(eweAt + Flat(home - eweAt).normalized * LambAtEwe * HomeScale(setup)));
            ReleaseHerd();
        }

        // The paddock's other animals, grazing at its far end behind the cameras and held there for the story (it is
        // black when they move): left to wander, a sheep walked through both shots (owner's review, 2026-12-10).
        readonly System.Collections.Generic.List<Livestock> heldStill = new System.Collections.Generic.List<Livestock>();

        void HoldHerdAway(Vector3 home, Vector3 inDir, Transform keep)
        {
            Vector3 side = Vector3.Cross(Vector3.up, inDir);
            int i = 0;
            foreach (var l in FindObjectsByType<Livestock>(FindObjectsSortMode.None))
            {
                bool hens = keep && keep.name.StartsWith("Chicken");   // the hen house's run is small
                if (!l || l.transform == keep) continue;
                if (hens ? !l.name.StartsWith("Chicken") : !(l.name.StartsWith("Sheep") || l.name.StartsWith("Cow"))) continue;   // the pen's own
                l.enabled = false;
                heldStill.Add(l);
                // the hens wait on the far side of the mother hen, to his left, out of the cameras (which are to his right)
                Vector3 at = hens ? Ground(home + inDir * (1.9f + (i / 2) * 0.3f) - side * (0.3f + (i % 2) * 0.45f))
                                  : Ground(home + inDir * (7.5f + (i / 2) * 1.8f) + side * ((i % 2) * 3f - 1.5f));
                l.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Flat(side * ((i % 2) * 2f - 1f) + inDir * 0.3f)));
                i++;
            }
        }

        void ReleaseHerd()
        {
            foreach (var l in heldStill) if (l) l.enabled = true;
            heldStill.Clear();
        }

        // In through the paddock's gate with the lamb in his arms; he crouches and sets it down on its feet, and it
        // runs to its mother, who turns to meet it.
        IEnumerator LambHome(HuntSetup setup)
        {
            Fade?.Invoke(1f, 0.35f);
            yield return Wait(0.4f);
            LambSpots(setup, out var home, out var start, out var inDir, out var eweAt);
            Vector3 inSide = Vector3.Cross(Vector3.up, inDir);   // his right as he walks in
            float k = HomeScale(setup);
            Vector3 stand = Ground(home - inDir * SetDownReach);   // his hands are this far ahead of him, crouched
            Place(farmer.transform, start, home);
            farmer.CrossFadeInFixedTime("CarryIdle", 0f);
            carrySmoothed = false;
            // the ewe grazes side-on to him, her wandering paused for the story
            var ewe = setup.mother;
            var herd = ewe.GetComponent<Livestock>();
            if (herd) herd.enabled = false;
            var eweAnim = ewe.GetComponentInChildren<Animator>();
            Place(ewe, eweAt, eweAt - inSide);
            if (eweAnim) Anim(eweAnim, 0f, "IdleGraze", "Idle1");
            HoldHerdAway(home, inDir, ewe);

            // from inside the paddock, ahead of him and to his right: he comes in through the gate with it
            Vector3 cam = home + (inDir * 2.8f + inSide * 2.0f) * k + Vector3.up * 1.4f;
            Shot(cam, cam - inSide * 0.35f, 5.5f, start + Vector3.up * 1.1f, stand + Vector3.up * 0.9f, fov: 44f);
            Fade?.Invoke(0f, 0.4f);
            yield return FarmerTo(0.95f, "CarryWalk", stand);
            yield return Turn(farmer.transform, home, 0.25f);
            // she looks up and calls to it
            if (eweAnim) Anim(eweAnim, 0.3f, "IdleBaaa", "Idle2");
            if (MotherCall) PlayAt(MotherCall, eweAt, 0.9f);
            else PlayAt(goatBleat, eweAt, 0.9f, 0.8f);

            // low, in front of him and a little to his right: he crouches and sets it down, side-on to us, its
            // mother beyond it
            bool hens = k < 1f;
            if (!hens)
            {
                Vector3 cam2 = home + (inDir * 2.3f + inSide * 0.8f) + Vector3.up * 0.85f;
                Shot(cam2, cam2 + inSide * 0.4f + Vector3.up * 0.15f, 7.5f, home + Vector3.up * 0.45f,
                     Vector3.Lerp(home, eweAt, 0.6f) + Vector3.up * 0.4f, fov: 42f);
            }
            else
            {
                // the hen run is small and its hens wait to his left: from his right, low, the hen and his hands
                Vector3 cam2 = home + inDir * 1.1f + inSide * 1.7f + Vector3.up * 0.75f;
                Shot(cam2, cam2 - inDir * 0.2f, 6f, home + Vector3.up * 0.5f, Vector3.Lerp(home, eweAt, 0.4f) + Vector3.up * 0.4f, fov: 44f);
            }
            // on its feet facing the way its head lay in his arms (to his left): no turn in his hands
            yield return SetDownKid(home, Quaternion.LookRotation(-Flat(farmer.transform.right)));
            if (hens)
            {
                // standing again, his words: wider, all of him, the hen and the others beyond
                Vector3 cam3 = home + inSide * 1.8f - inDir * 0.2f + Vector3.up * 1.3f;
                Vector3 look3 = Vector3.Lerp(home, eweAt, 0.5f) + Vector3.up * 0.65f;
                Shot(cam3, cam3 + inDir * 0.2f, 5f, look3, look3, fov: 50f);
            }
            var (homeLine, homeVoice) = HomeLine();
            Say(homeLine, 2.6f, homeVoice);
            if (YoungCall) StartCoroutine(After(homeVoice ? 1.5f : 0f, () => PlayAt(YoungCall, home, 0.8f)));   // after his words
            else PlayAt(goatBleat, home, 0.8f, 1.35f);

            // it runs to her; she turns to it
            Vector3 lambAt = Ground(eweAt + Flat(home - eweAt).normalized * LambAtEwe * HomeScale(setup));
            if (storyKidAnim) { storyKidAnim.speed = 0.85f; storyKidAnim.CrossFadeInFixedTime("Run", 0.15f); }
            StartCoroutine(Turn(ewe, lambAt, 0.9f));
            if (eweAnim) Anim(eweAnim, 0.4f, "IdleLookAround", "Idle2");
            yield return Move(storyKid, 1.2f, Ground(Vector3.Lerp(home, lambAt, 0.5f) + inDir * 0.15f), lambAt);
            LambWithEwe(setup, eweAt, storyKid.position);
            if (YoungCall) PlayAt(YoungCall, lambAt, 0.7f, 1.08f);
            else PlayAt(goatBleat, lambAt, 0.7f, 1.4f);
            if (MotherCall) StartCoroutine(After(0.9f, () => PlayAt(MotherCall, eweAt, 0.7f, 1.04f)));   // she answers
            yield return Wait(2.4f);
            ReleaseHerd();   // (behind the black: the hunt's result follows)
        }

        IEnumerator TreatStory()
        {
            var setup = HuntSession.Active.Setup;
            if (CanLie && !storyLying.IsLying) LayKidOnTable();   // as the carry left it (a skip, a reload)
            Vector3 kid = setup.homeSpot.position;
            Vector3 floor = Ground(kid);
            // "out" points from the table to the shelter's opening, where the farmer stands and the camera looks in
            Vector3 outward = setup.returnSpot ? Flat(setup.returnSpot.position - kid).normalized : -Flat(setup.homeSpot.right);
            Vector3 side = Vector3.Cross(Vector3.up, outward);
            // he stands at the table's edge (owner, 2026-12-07: his hands floated above the goat when he knelt by the
            // low bed): one hand steadies it at the shoulder, the other gives the injection at its hip, leaning over it
            Vector3 spot = Ground(kid + outward * 0.46f);   // against the table's edge (his arms are short)
            // turned a little to his left, toward its shoulder: his left hand reaches it
            Place(farmer.transform, spot, kid + side * 0.12f);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            if (!handsIK) handsIK = farmer.GetComponent<FarmerHandsIK>();
            KidCentre();
            treatBlend = 0f; injectPush = 0f; stroke = 0f;
            treating = true;
            // from inside, by the back wall, facing him across the goat (his face, his hands on it), slowly closer
            Vector3 cam = floor - outward * 0.95f + side * 0.75f + Vector3.up * 1.42f;
            Vector3 look = kid + outward * 0.18f - side * 0.08f + Vector3.up * 0.1f;
            Shot(cam, cam + outward * 0.2f - side * 0.15f - Vector3.up * 0.05f, 9f, look, look, fov: 46f);
            yield return Wait(0.3f);
            // he bends his knees a little and leans over it (standing straight, his hands fell short of it)
            farmer.SetFloat("LeanTime", LayTo);   // the Lean state's frame (FarmerMeshyBuilder.LeanTimeParameter)
            farmer.CrossFadeInFixedTime("Lean", 0.9f);
            for (float t = 0f; t < 0.9f; t += Time.deltaTime) { treatBlend = Mathf.SmoothStep(0f, 1f, t / 0.9f); yield return null; }
            treatBlend = 1f;
            if (syringe) syringe.gameObject.SetActive(true);
            Say(lineInject, 2.4f, farmerVoice.inject);
            yield return Wait(0.6f);
            // the needle in, the plunger down, out again
            for (float t = 0f; t < 0.35f; t += Time.deltaTime) { injectPush = Mathf.SmoothStep(0f, 1f, t / 0.35f); yield return null; }
            PlayAt(goatBleat, kid, 0.6f, 1.25f);
            yield return Wait(1.0f);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime) { injectPush = 1f - Mathf.SmoothStep(0f, 1f, t / 0.3f); yield return null; }
            injectPush = 0f;
            if (syringe) syringe.gameObject.SetActive(false);
            syringeSite = Vector3.zero;
            // a calming hand along its back
            for (float t = 0f; t < 1.6f; t += Time.deltaTime) { stroke = t / 1.6f; yield return null; }
            stroke = 0f;
            // hands off; he straightens up, steps back from the table and aside, out of its way
            farmer.CrossFadeInFixedTime("Idle", 0.7f);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime) { treatBlend = 1f - Mathf.SmoothStep(0f, 1f, t / 0.6f); yield return null; }
            treating = false;
            if (handsIK) handsIK.Clear();
            PlayAt(goatBleat, kid, 0.9f, 1.15f);

            // the goat gets up on the table, looks about, hops down and steps out toward the opening
            // he steps well aside to the other side (owner's review, 2026-12-14: walking off, he hid it getting up)
            Vector3 wide = floor + outward * 3.0f - side * 0.55f + Vector3.up * 1.6f;
            Vector3 landing = Ground(kid + outward * 0.8f - side * 0.85f);
            Shot(wide, wide - outward * 0.4f, 5f, kid + Vector3.up * 0.1f, landing + Vector3.up * 0.4f, fov: 48f);
            StartCoroutine(FarmerTo(0.8f, "Walk", Ground(kid + outward * 1.15f + side * 0.7f)));   // by the opening's post
            yield return Wait(1.0f);   // it gets up once he is out of the way
            if (CanLie) yield return KidGetsUpOnTable(1.8f);
            else for (float t = 0f; t < 1.2f; t += Time.deltaTime) { StandKid(Mathf.SmoothStep(0f, 1f, t / 1.2f)); yield return null; }
            StandKid(1f);
            if (storyKidAnim) storyKidAnim.CrossFadeInFixedTime("IdleLookAround", 0.2f);
            Say(lineRecovered, 2.6f, farmerVoice.recovered);
            yield return Turn(farmer.transform, landing, 0.4f);
            yield return Wait(0.6f);
            if (storyKidAnim) storyKidAnim.CrossFadeInFixedTime("Run", 0.15f);
            yield return Leap(storyKid, landing, 0.5f, 0.28f);
            if (storyKidAnim) storyKidAnim.CrossFadeInFixedTime("walk", 0.25f);
            yield return Move(storyKid, 0.45f, new[] { Ground(landing + outward * 0.8f) });
            if (storyKidAnim) storyKidAnim.CrossFadeInFixedTime("IdleBreathe", 0.25f);
            yield return Wait(1.2f);
        }

        // ---------- treating the goat on the table ----------

        bool treating;
        float treatBlend;    // 0: his hands as the animation has them, 1: on the goat
        float injectPush;    // 0: the needle just above its hip, 1: in
        float stroke;        // 0..1: one slow stroke of his free hand along its back, there and back

        // Its upper flank as it lies on its side: a hand flat on it near its shoulder (his left) and one near its hip
        // (his right), palms down, fingers over its back. The IK goal is the wrist, a palm's length behind where the
        // palm touches.
        // (rightSlide 0..1: the right hand slides along its back from its hip toward the left hand, on the skin)
        void RestHands(Vector3 centre, out Vector3 left, out Vector3 right, out Quaternion leftRot, out Quaternion rightRot,
                       float rightSlide = 0f)
        {
            var t = farmer.transform;
            Vector3 head = Flat(storyKid.forward).normalized;
            Vector3 toLeft = Vector3.Dot(head, -t.right) >= 0f ? head : -head;   // the end of the goat on his left
            Vector3 toward = Flat(t.position - centre).normalized;               // the near side of its back
            Vector3 fingersL = (-toward * 0.8f - Vector3.up * 0.45f - toLeft * 0.25f).normalized;
            Vector3 fingersR = (-toward * 0.8f - Vector3.up * 0.45f + toLeft * 0.25f).normalized;
            // the palms on the skin of its upper flank (near its shoulder on his left, near its hip on his right), a
            // little toward him: the wrists a palm's length back along the fingers and a palm's thickness above it
            bool headLeft = Vector3.Dot(head, toLeft) > 0f;
            float alongL = headLeft ? 0.64f : 0.36f;   // (further out, his left hand fell short of its shoulder)
            float reach = PalmReach();
            left = KidBodyPoint(alongL, 1f, toward * 1.0f) - fingersL * reach + Vector3.up * PalmThick;   // (the near part of its flank)
            right = KidBodyPoint(Mathf.Lerp(1f - alongL, alongL, rightSlide), 1f, toward * 0.3f) - fingersR * reach + Vector3.up * PalmThick;
            leftRot = handsIK.HandAim(true, fingersL, Vector3.down);
            rightRot = handsIK.HandAim(false, fingersR, Vector3.down);
        }

        // under it in his arms: palms up, fingers forward and in toward the middle of its body
        void CarryHandTurns(out Quaternion leftRot, out Quaternion rightRot)
        {
            var t = farmer.transform;
            leftRot = handsIK.HandAim(true, t.forward * 0.55f + t.right * 0.8f, Vector3.up);
            rightRot = handsIK.HandAim(false, t.forward * 0.55f - t.right * 0.8f, Vector3.up);
        }

        // where the elbows go, from the shoulders: in the carry, down at his sides (the forearms level under the goat);
        // at the table, further out and back, as when leaning on the hands
        void ElbowHints(float w, float outward, float back)
        {
            var t = farmer.transform;
            var ls = farmer.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var rs = farmer.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Vector3 l = ls ? ls.position : t.position + Vector3.up * 1.2f - t.right * 0.18f;
            Vector3 r = rs ? rs.position : t.position + Vector3.up * 1.2f + t.right * 0.18f;
            handsIK.hintWeight = w;
            handsIK.leftElbowHint = l - t.right * outward - Vector3.up * 0.25f - t.forward * back;
            handsIK.rightElbowHint = r + t.right * outward - Vector3.up * 0.25f - t.forward * back;
        }

        void UpdateTreat()
        {
            if (!handsIK || !storyKid) return;
            var t = farmer.transform;
            Vector3 centre = storyKid.TransformPoint(kidCentreLocal);
            RestHands(centre, out var left, out var right, out var leftRot, out var rightRot);
            Vector3 hip = right;
            if (syringe && syringe.gameObject.activeSelf)
            {
                // the syringe hand above its hip, the needle down: in a little for the injection
                Vector3 fingers = (t.forward * 0.35f - Vector3.up * 0.9f).normalized;
                // its hip, on the skin of its upper flank
                Vector3 head = Flat(storyKid.forward).normalized;
                bool headLeft = Vector3.Dot(head, -t.right) >= 0f;
                Vector3 site = KidBodyPoint(headLeft ? 0.25f : 0.75f, 1f, Flat(t.position - centre).normalized * 0.3f) + Vector3.up * 0.01f;
                right = site - fingers * SyringeHold(injectPush);
                rightRot = handsIK.HandAim(false, fingers, -t.right);
                syringeAim = fingers;
                syringeSite = site; syringePush = injectPush;
            }
            // after it, a slow stroke along its back, from the hip toward the shoulder and back, on its skin
            if (stroke > 0f) RestHands(centre, out _, out right, out _, out rightRot, 0.6f * Mathf.Sin(stroke * Mathf.PI));
            handsIK.weight = treatBlend;
            handsIK.rotationWeight = handsIK.CanAim ? 0.9f : 0f;
            handsIK.leftPosition = left;
            handsIK.rightPosition = right;
            handsIK.leftRotation = leftRot;
            handsIK.rightRotation = rightRot;
            ElbowHints(0.7f, 0.22f, 0.12f);
            // his back leans toward the middle of it, between his hands (turned toward the injection on his right, it
            // drew his left shoulder back and his left hand fell short); his eyes follow the needle
            handsIK.lookWeight = treatBlend;
            handsIK.lookBody = 0.35f;
            handsIK.lookHead = 0.9f;
            handsIK.lookPosition = Vector3.Lerp(Vector3.Lerp(left, right, 0.5f), hip, 0.2f) - Vector3.up * 0.05f;
        }

        Vector3 syringeAim;
        Vector3 syringeSite;   // the skin it goes into (zero: none, held in the palm as it is)
        float syringePush;     // 0 resting on the skin, 1 the needle in
        const float SyringeScale = 1.3f;                           // a cattle syringe (owner, 2026-12-15: bigger)
        const float SyringeGrip = 0.05f;                           // the syringe's origin ahead of his hand bone
        const float SyringeTip = SyringeGrip + 0.125f * SyringeScale;   // his hand bone to the needle's tip
        // his hand back from the site along the needle: the tip 3.5 cm off the skin, then 1.5 cm in at the push
        static float SyringeHold(float push) => SyringeTip + Mathf.Lerp(0.035f, -0.015f, push);

        // ---------- carrying the goat ----------
        // The goat leads: its place is set here, and both hands are bent onto it with IK (FarmerHandsIK) under its
        // chest and its belly, the elbows down and out, his head on it or on the way. The body clips give the stoop,
        // the steps and the breathing: Mixamo's "Lifting Object", then its carrying-someone idle and walk (both arms
        // cradled at the chest), and "Tender Placement" to lay it on the waist-high table (PutDownKid).

        // Mixamo's "Lifting Object" (a heavy load, both hands), 11.5 s, in normalized time: squatting by 0.12, the
        // hands under it from there, the load up to his knees from 0.2 to 0.44 (then, unused, it goes down again).
        // His hands stop short of the ground, so the goat (light) comes up to them from the bottom of the squat.
        const float PickSpeed = 2f;        // the goat is light
        const float PickReachFrom = 0.05f, PickReachTo = 0.13f, PickLiftFrom = 0.13f, PickLiftTo = 0.44f;
        const float PickKneeHold = 0.34f;  // holdBlend with it at his knees,
        const float PickKneeUp = 0.56f;    // and how far up from the ground to his chest it is there
        const float PickStandUp = 0.9f;    // the cross-fade from the squat to the carry, seconds

        // Setting it down on its feet (the lamb): the same clip from where the load is at his knees on to its end, where
        // he lowers it to the ground (n 0.56 to 0.68, his hands 0.4 m ahead of his feet) and stands up without it (0.8).
        const float SetEnter = 0.46f, SetLowerFrom = 0.56f, SetLowerTo = 0.68f, SetLetGo = 0.74f, SetStood = 0.82f;
        const float SetCrouch = 0.9f;      // the cross-fade from the carry down to the load at his knees, seconds
        const float SetSpeed = 1.4f;       // the lamb is light
        const float SetDownReach = 0.4f;   // his hands ahead of his feet at the bottom

        enum KidHold { None, Lifting, Carried, Lowering, Setting }
        KidHold hold;
        float holdBlend;                   // 0: where it lay (ground or bed), 1: in his arms
        Vector3 holdFromPos, carryPos;
        Quaternion holdFromRot, carryRot;
        bool carrySmoothed;
        Transform[] kidLegs, kidLegTips;

        // ---------- the goat's body ----------
        // Its skinned mesh's bounds are loose (0.47 to 1.13 m high for a kid 0.27 m tall): placed by them, it hung in
        // the air over the table and his hands missed it by a hand's width (owner, 2026-12-08). So the hands and the
        // table go by its body itself: the vertices of its spine, pelvis and shoulders, baked once, in its own space.
        // Lying on its side and standing are two shapes since it lies down with the pack's clip (owner, 2026-12-14):
        // each is measured once, by putting it in that pose for a moment, and the hands and the table go by the one it
        // is in (kidLie: 0 standing, 1 on its side, between while it changes). The hen has no lying clip: one shape.
        sealed class BodyShape
        {
            public Vector3[] points;       // in its own space
            public Vector3 centre;
            public float rearZ, frontZ;    // along its length
            public Vector3 back = Vector3.up;   // from its belly to its spine
        }
        BodyShape kidStand, kidOnSide;
        float kidLie;
        LyingAnimal storyLying;
        bool CanLie => storyLying && storyLying.CanLie;
        const float PalmThick = 0.02f;     // from the palm's skin to the middle of the hand

        static readonly string[] KidIdles = { "IdleBreathe", "IdleLookAround", "Idle1", "IdleGraze" };

        void LearnKidBody()
        {
            if (kidStand != null || !storyKid) return;
            if (!CanLie) { kidStand = MeasureBody(); return; }
            var a = storyLying.Animator;
            var info = a.GetCurrentAnimatorStateInfo(0);
            a.Play(LyingAnimal.DownState, 0, 1f);
            a.Update(0f);
            kidOnSide = MeasureBody();
            foreach (var s in KidIdles)
                if (a.HasState(0, Animator.StringToHash(s))) { a.Play(s, 0, 0f); break; }
            a.Update(0f);
            kidStand = MeasureBody();
            a.Play(info.fullPathHash, 0, info.normalizedTime);
            a.Update(0f);
        }

        BodyShape MeasureBody()
        {
            var shape = new BodyShape { points = new[] { Vector3.zero } };
            SkinnedMeshRenderer skin = null;
            foreach (var r in storyKid.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.sharedMesh && (!skin || r.name.Contains("LOD0"))) skin = r;
            if (!skin) return shape;
            var baked = new Mesh();
            skin.BakeMesh(baked, false);
            var verts = baked.vertices;
            var weights = skin.sharedMesh.boneWeights;
            var bones = skin.bones;
            var toKid = storyKid.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            var body = new System.Collections.Generic.List<Vector3>();
            Vector3 legs = Vector3.zero; int legCount = 0;
            for (int i = 0; i < verts.Length && i < weights.Length; i++)
            {
                var b = bones[weights[i].boneIndex0];
                if (!b) continue;
                if (b.name.Contains("Spine") || b.name.Contains("Pelvis") || b.name.Contains("Clavicle"))
                    body.Add(toKid.MultiplyPoint3x4(verts[i]));
                else if (b.name.Contains("Calf") || b.name.Contains("Forearm") || b.name.Contains("HorseLink"))
                { legs += toKid.MultiplyPoint3x4(verts[i]); legCount++; }
            }
            Destroy(baked);
            if (body.Count == 0) return shape;
            int step = Mathf.Max(1, body.Count / 400);   // a few hundred points are plenty
            var thin = new System.Collections.Generic.List<Vector3>();
            Vector3 sum = Vector3.zero;
            shape.rearZ = float.MaxValue; shape.frontZ = float.MinValue;
            for (int i = 0; i < body.Count; i += step)
            {
                thin.Add(body[i]); sum += body[i];
                shape.rearZ = Mathf.Min(shape.rearZ, body[i].z); shape.frontZ = Mathf.Max(shape.frontZ, body[i].z);
            }
            shape.points = thin.ToArray();
            shape.centre = sum / shape.points.Length;
            if (legCount > 0)
            {
                Vector3 back = shape.centre - legs / legCount;
                back.z = 0f;   // across its body, not along it
                if (back.sqrMagnitude > 1e-6f) shape.back = back.normalized;
            }
            return shape;
        }

        // the goat's middle, in the goat's own space (where the hands hold it)
        Vector3 kidCentreLocal
        {
            get
            {
                LearnKidBody();
                if (kidStand == null) return Vector3.zero;
                return kidOnSide == null ? kidStand.centre : Vector3.Lerp(kidStand.centre, kidOnSide.centre, kidLie);
            }
        }

        Vector3 KidCentre()
        {
            LearnKidBody();
            return storyKid.TransformPoint(kidCentreLocal);
        }

        // from its belly to its spine, in the world, flat (lying on its side: the way its back faces)
        Vector3 KidBack()
        {
            LearnKidBody();
            var shape = kidOnSide != null && kidLie >= 0.5f ? kidOnSide : kidStand;
            Vector3 b = Flat(storyKid.rotation * (shape != null ? shape.back : Vector3.up));
            return b.sqrMagnitude > 1e-6f ? b.normalized : Flat(storyKid.right).normalized;
        }

        // A point on its skin: `along` its length (0 its rump, 1 its chest), the highest (sign 1) or lowest (sign -1)
        // point of that cross-section, leaning toward `lean`.
        Vector3 KidBodyPoint(float along, float sign, Vector3 lean)
        {
            LearnKidBody();
            if (kidStand == null) return storyKid.position;
            Vector3 p = BodyPoint(kidStand, along, sign, lean);
            if (kidOnSide == null || kidLie <= 0f) return p;
            Vector3 q = BodyPoint(kidOnSide, along, sign, lean);
            return kidLie >= 1f ? q : Vector3.Lerp(p, q, kidLie);
        }

        Vector3 BodyPoint(BodyShape shape, float along, float sign, Vector3 lean)
        {
            float z = Mathf.Lerp(shape.rearZ, shape.frontZ, along);
            float band = 0.035f / Mathf.Max(0.01f, storyKid.lossyScale.z);   // a cross-section 7 cm thick
            Vector3 best = storyKid.TransformPoint(shape.centre);
            float bestScore = float.MinValue;
            foreach (var v in shape.points)
            {
                if (Mathf.Abs(v.z - z) > band) continue;
                Vector3 p = storyKid.TransformPoint(v);
                float score = sign * p.y + Vector3.Dot(p, lean);
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        // from the middle of the palm to the wrist (the IK goal), along the fingers
        float PalmReach()
        {
            var h = farmer.GetBoneTransform(HumanBodyBones.LeftHand);
            var k = farmer.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
            return h && k ? Vector3.Distance(h.position, k.position) * 0.55f : 0.05f;
        }

        float PutDownLength()
        {
            if (farmer.runtimeAnimatorController)
                foreach (var c in farmer.runtimeAnimatorController.animationClips)
                    if (c.name == "PutDown") return c.length;
            return 10f;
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
            // still on its side (a skip, an animal that cannot stand): into its standing shape as it comes up
            if (CanLie && storyLying.IsLying) StartCoroutine(KidOffItsSide(1.4f));
            holdBlend = 0f;
            hold = KidHold.Lifting;
            armsKid = true;
            carrySmoothed = false;
            FindKidLegs();
            farmer.CrossFadeInFixedTime("PickUp", 0.2f);
            farmer.speed = PickSpeed;
            yield return null;
            // squats, both hands under it, and lifts it to his knees (the clip's first half: it then sets the load
            // down again and stands up empty-handed)
            for (float guard = 0f; guard < 12f; guard += Time.deltaTime)
            {
                float n = StateTime("PickUp");
                handsWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PickReachFrom, PickReachTo, n));
                holdBlend = PickKneeHold * Mathf.InverseLerp(PickLiftFrom, PickLiftTo, n);
                if (n >= PickLiftTo) break;
                yield return null;
            }
            handsWeight = 1f;
            // then stands up with it, into the carry: the goat comes up to his chest as he rises
            farmer.speed = 1f;
            farmer.CrossFadeInFixedTime("CarryIdle", PickStandUp);
            for (float t = 0f; t < PickStandUp; t += Time.deltaTime)
            {
                holdBlend = Mathf.Lerp(PickKneeHold, 1f, t / PickStandUp);   // (the cross-fade is even too)
                yield return null;
            }
            holdBlend = 1f;
            hold = KidHold.Carried;
            if (storyKidAnim) storyKidAnim.speed = 0.6f;
        }

        IEnumerator SetDownKid(Vector3 feet, Quaternion facing)
        {
            holdFromPos = feet; holdFromRot = facing;
            hold = KidHold.Setting;
            farmer.speed = 1f;
            // down from the carry into the clip's squat with the load at his knees
            farmer.CrossFadeInFixedTime("PickUp", SetCrouch, 0, SetEnter * ClipLength("PickUp"));
            for (float t = 0f; t < SetCrouch; t += Time.deltaTime)
            {
                holdBlend = Mathf.Lerp(1f, PickKneeHold, Mathf.SmoothStep(0f, 1f, t / SetCrouch));
                yield return null;
            }
            holdBlend = PickKneeHold;
            // to the ground, on its feet; then his hands come away
            farmer.speed = SetSpeed;
            for (float guard = 0f; guard < 8f; guard += Time.deltaTime)
            {
                float n = StateTime("PickUp");
                holdBlend = PickKneeHold * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SetLowerFrom, SetLowerTo, n)));
                handsWeight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SetLowerTo, SetLetGo, n));
                if (n >= SetLetGo) break;
                yield return null;
            }
            holdBlend = 0f;
            handsWeight = 0f;
            hold = KidHold.None;
            armsKid = false;
            if (handsIK) handsIK.Clear();
            storyKid.SetPositionAndRotation(feet, facing);
            if (storyKidAnim) { storyKidAnim.speed = 1f; Anim(storyKidAnim, 0.3f, "IdleLookAround", "Idle2"); }
            // he straightens up and watches it go
            yield return WaitStateTime("PickUp", SetStood);
            farmer.speed = 1f;
            farmer.CrossFadeInFixedTime("Idle", 0.6f);
        }

        // Mixamo's "Tender Placement" (laying someone on a bed), in normalized time: the lean forward with the arms
        // out at waist height, then (after a kneel to a low bed we skip) the rise back to standing
        // (the kneel past n 0.3 is too low for the waist-high table; the rise at 0.75 has the hips where they were at 0.28)
        const float LayStart = 0.12f, LayFrom = 0.15f, LayTo = 0.28f, RiseFrom = 0.75f, RiseTo = 0.86f;

        IEnumerator PutDownKid()
        {
            var setup = HuntSession.Active.Setup;
            holdFromPos = LyingPose(setup.homeSpot, out holdFromRot);
            hold = KidHold.Lowering;
            if (CanLie) StartCoroutine(KidOntoItsSide(0.9f, 0.35f));
            // The table is at his waist (owner, 2026-12-07): he stands at its edge, leans over it (the clip) and lays
            // the goat down out of his arms onto its side, slowly, its back toward him; his hands slide from under it
            // onto its flank and stay a moment, then he lets go and straightens up (the clip's rise).
            farmer.CrossFadeInFixedTime("PutDown", 0.35f, 0, LayStart * PutDownLength());
            yield return null;
            for (float guard = 0f; guard < 8f; guard += Time.deltaTime)
            {
                float n = StateTime("PutDown");
                holdBlend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LayFrom, LayTo, n));
                if (n >= LayTo) break;
                yield return null;
            }
            holdBlend = 0f;
            if (storyKidAnim) storyKidAnim.speed = 0.35f;
            farmer.speed = 0.15f;      // a steadying hand on it, still leaning over it
            yield return Wait(0.9f);
            farmer.speed = 1f;
            farmer.CrossFadeInFixedTime("PutDownRise", 0.5f, 0, RiseFrom * PutDownLength());
            for (float t = 0f; t < 0.9f; t += Time.deltaTime) { handsWeight = 1f - Mathf.SmoothStep(0f, 1f, t / 0.9f); yield return null; }
            handsWeight = 0f;
            for (float guard = 0f; guard < 4f && StateTime("PutDownRise") < RiseTo; guard += Time.deltaTime) yield return null;
            farmer.CrossFadeInFixedTime("Idle", 0.6f);
            hold = KidHold.None;
            armsKid = false;
            if (handsIK) handsIK.Clear();
            LayKidOnTable();
        }

        // lifted: from its lying pose into its standing one over this many seconds
        IEnumerator KidOffItsSide(float seconds)
        {
            storyLying.Release();
            var a = storyLying.Animator;
            a.speed = 1f;
            foreach (var st in KidIdles)
                if (a.HasState(0, Animator.StringToHash(st))) { a.CrossFadeInFixedTime(st, seconds); break; }
            for (float t = 0f; t < seconds; t += Time.deltaTime) { kidLie = 1f - Mathf.SmoothStep(0f, 1f, t / seconds); yield return null; }
            kidLie = 0f;
        }

        // laid down: from its standing pose onto its side over this many seconds, after a short wait
        IEnumerator KidOntoItsSide(float seconds, float after)
        {
            yield return Wait(after);
            var a = storyLying.Animator;
            a.speed = 1f;
            a.CrossFadeInFixedTime(LyingAnimal.DownState, seconds, 0, 10f);   // (to its end: lying)
            for (float t = 0f; t < seconds; t += Time.deltaTime) { kidLie = Mathf.SmoothStep(0f, 1f, t / seconds); yield return null; }
            kidLie = 1f;
            storyLying.LieNow();
        }

        float handsWeight;
        FarmerHandsIK handsIK;

        // Every frame while it is held: in his arms it lies across his forearms in front of his chest, head to his left,
        // back up, rising and falling with his chest; its legs hang; his hands hold it from below.
        void UpdateArmsKid()
        {
            var t = farmer.transform;
            // on his forearms, level with his upper chest (the rig's "Chest" is low, at his belly: carried from there the
            // goat hung at his hips with his arms straight down)
            var chest = farmer.GetBoneTransform(HumanBodyBones.UpperChest) ?? farmer.GetBoneTransform(HumanBodyBones.Chest);
            Vector3 cradle = (chest ? chest.position : t.position + Vector3.up * 1.1f) + t.forward * 0.3f - Vector3.up * 0.06f;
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
            // lifted, not slid, off the ground: up first, then in to his chest (low and out in front, it was out of
            // his hands' reach)
            // picked up: quickly off the ground to his hands in the squat, at his knees by PickKneeHold, then evenly
            // with him as he stands (sooner, it rose out of his hands)
            float eUp = e;
            if (hold == KidHold.Lifting)
            {
                float a = Mathf.Clamp01(e / PickKneeHold);
                eUp = e <= PickKneeHold ? PickKneeUp * (1f - (1f - a) * (1f - a))
                                        : Mathf.Lerp(PickKneeUp, 1f, (e - PickKneeHold) / (1f - PickKneeHold));
            }
            pos.y = Mathf.Lerp(holdFromPos.y, carryPos.y, eUp) + Mathf.Sin(e * Mathf.PI) * 0.06f;
            storyKid.SetPositionAndRotation(pos, Quaternion.Slerp(holdFromRot, carryRot, e));

            // both hands under it: the left under its chest, the right under its belly, a little toward him
            if (!handsIK) handsIK = farmer.GetComponent<FarmerHandsIK>();
            if (handsIK)
            {
                Vector3 centre = storyKid.TransformPoint(kidCentreLocal);
                // the palms flat against its underside, under its chest (his left) and its belly (his right), a little
                // toward him: the wrists a palm's length back along the fingers and a palm's thickness lower
                Vector3 inL = (t.forward * 0.55f + t.right * 0.8f).normalized, inR = (t.forward * 0.55f - t.right * 0.8f).normalized;
                Vector3 nearHim = -t.forward * 0.15f;
                float reach = PalmReach();
                // (in his arms its head is on his left; on the ground it may lie either way round: no crossed arms)
                float alongL = Vector3.Dot(storyKid.forward, -t.right) >= 0f ? 0.75f : 0.25f;
                Vector3 left = KidBodyPoint(alongL, -1f, nearHim) - inL * reach - Vector3.up * PalmThick;
                Vector3 right = KidBodyPoint(1f - alongL, -1f, nearHim) - inR * reach - Vector3.up * PalmThick;
                // laid on the table: the hands come out from under it onto its flank
                CarryHandTurns(out var leftRot, out var rightRot);
                if (hold == KidHold.Lowering)
                {
                    RestHands(centre, out var restL, out var restR, out var restLRot, out var restRRot);
                    float r = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0f, holdBlend));
                    left = Vector3.Lerp(left, restL, r);
                    right = Vector3.Lerp(right, restR, r);
                    leftRot = Quaternion.Slerp(leftRot, restLRot, r);
                    rightRot = Quaternion.Slerp(rightRot, restRRot, r);
                }
                handsIK.weight = handsWeight;
                handsIK.rotationWeight = handsIK.CanAim ? 0.85f : 0f;
                handsIK.leftPosition = left;
                handsIK.rightPosition = right;
                handsIK.leftRotation = leftRot;
                handsIK.rightRotation = rightRot;
                ElbowHints(0.6f, 0.1f, 0.05f);
                CarryLook(centre);
            }
            HangKidLegs(e);
        }

        // where he looks while he has the goat: at it as he lifts it, mostly ahead on the way with now and then a
        // glance down at it, and at it again as he lays it on the table, leaning over it
        void CarryLook(Vector3 centre)
        {
            var t = farmer.transform;
            Vector3 ahead = t.position + t.forward * 3f + Vector3.up * 0.9f;
            float glance = Mathf.Clamp01((Mathf.Sin(Time.time * 0.9f) - 0.55f) * 3f);
            switch (hold)
            {
                case KidHold.Lifting:
                case KidHold.Setting:
                    handsIK.lookWeight = handsWeight; handsIK.lookBody = 0.15f; handsIK.lookHead = 0.85f;
                    handsIK.lookPosition = centre;
                    break;
                case KidHold.Carried:
                    handsIK.lookWeight = Mathf.MoveTowards(handsIK.lookWeight, 0.75f, Time.deltaTime);
                    handsIK.lookBody = 0f; handsIK.lookHead = 0.8f;
                    handsIK.lookPosition = Vector3.Lerp(ahead, centre, glance * 0.8f);
                    break;
                case KidHold.Lowering:
                    handsIK.lookWeight = 0.9f * handsWeight;
                    handsIK.lookBody = Mathf.Lerp(0.1f, 0.4f, 1f - holdBlend); handsIK.lookHead = 0.9f;
                    handsIK.lookPosition = centre;
                    break;
            }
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
            // the goat's and the sheep's rigs name them alike ("GOAT_ L Thigh", "SHEEP_ L Thigh")
            var bones = storyKid.GetComponentsInChildren<Transform>(true);
            var names = new[] { " L Thigh", " R Thigh", " L UpperArm", " R UpperArm" };
            kidLegs = new Transform[names.Length];
            kidLegTips = new Transform[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                kidLegs[i] = Array.Find(bones, b => b.name.EndsWith(names[i]));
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

        // 0: lying on its side where it was laid; 1: standing on its feet on the same spot (skipped: at once)
        void StandKid(float e)
        {
            var setup = HuntSession.Active ? HuntSession.Active.Setup : null;
            if (!setup || !setup.homeSpot) return;
            Vector3 lyingPos = LyingPose(setup.homeSpot, out var lying);
            if (CanLie)
            {
                // the pose gets it up (KidGetsUpOnTable); here only where it ends: its feet on the blanket
                if (e < 1f) return;
                storyKid.SetPositionAndRotation(TableFeet(lyingPos), lying);
                storyLying.Release();
                kidLie = 0f;
                Anim(storyKidAnim, 0.2f, KidIdles);
                return;
            }
            Quaternion standing = Quaternion.LookRotation(Flat(setup.homeSpot.forward), Vector3.up);
            Vector3 feet = setup.homeSpot.position - Vector3.up * LyingLift;   // on the table's blanket
            storyKid.SetPositionAndRotation(Vector3.Lerp(lyingPos, feet, e), Quaternion.Slerp(lying, standing, e));
            if (storyKidAnim) storyKidAnim.speed = 1f;
        }

        // standing where it lay: its feet on the blanket
        Vector3 TableFeet(Vector3 lyingPos)
        {
            var setup = Setup;
            float top = setup && setup.homeSpot ? setup.homeSpot.position.y - LyingLift : lyingPos.y;
            return new Vector3(lyingPos.x, top, lyingPos.z);
        }

        // from its side up onto its feet on the table (the pack's clip backward)
        IEnumerator KidGetsUpOnTable(float seconds)
        {
            var setup = Setup;
            Vector3 from = storyKid.position;
            Vector3 to = TableFeet(LyingPose(setup.homeSpot, out _));
            var up = StartCoroutine(storyLying.StandUp(seconds, KidIdles));
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / seconds);
                kidLie = 1f - u;
                storyKid.position = Vector3.Lerp(from, to, u);
                yield return null;
            }
            kidLie = 0f;
            storyKid.position = to;
            yield return up;
        }

        const float LyingLift = 0.18f;      // the builder's: the home spot is this far above the blanket

        // Lying on its side on the table, its body (not its feet, where its pivot is) over the middle of the blanket and
        // resting on it, the lowest point of its body on the blanket, its back toward him (he stands at the edge on
        // the side of the shelter's opening).
        Vector3 LyingPose(Transform spot, out Quaternion rotation)
        {
            LearnKidBody();
            var shape = kidOnSide ?? kidStand;
            Vector3 toHim = Setup && Setup.returnSpot ? Flat(Setup.returnSpot.position - spot.position).normalized : Vector3.zero;
            if (kidOnSide != null && toHim.sqrMagnitude > 0.5f)
            {
                Vector3 back = Flat(kidOnSide.back);
                rotation = Quaternion.Euler(0f, Vector3.SignedAngle(back.normalized, toHim, Vector3.up), 0f);
            }
            else rotation = spot.rotation;
            Vector3 surface = spot.position - Vector3.up * LyingLift;
            Vector3 scale = storyKid.lossyScale;
            Vector3 toCentre = rotation * Vector3.Scale(shape.centre, scale);
            float low = float.MaxValue;
            foreach (var v in shape.points) low = Mathf.Min(low, (rotation * Vector3.Scale(v, scale)).y);
            // a little toward him, so his hands reach it without stretching (its back still in from the edge)
            Vector3 near = kidOnSide != null ? toHim * 0.08f : Flat(rotation * Vector3.up).normalized * 0.17f;
            Vector3 pos = surface + near - new Vector3(toCentre.x, 0f, toCentre.z);
            pos.y = surface.y - low + 0.004f;   // sunk a few millimetres into the wool
            return pos;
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
            string after = opening != OpeningKind.None ? openingAfter : raidMode ? null : dawn;
            if (!night && !string.IsNullOrEmpty(after)) Caption?.Invoke(after, skipped ? 0.9f : 1.6f);   // a later time of day is named
            carrying = false;
            holding = trailing = false;
            if (handsIK) handsIK.Clear();   // (hunt 6's morning has his hands on the trap)
            ShowActors(false);
            ReleaseHerd();   // an opening's held animals (skipped or not)
            Unbend();
            ShowSigns(true);
            if (opening == OpeningKind.GoatRaid) HideGoats();
            if (EnvTimeOfDay.Active) EnvTimeOfDay.Active.SetMode(HuntSession.Active ? HuntSession.Active.TimeOfDay : EnvTimeOfDay.Mode.Day);
            shotCamera.gameObject.SetActive(false);
            if (playerCamera) playerCamera.enabled = true;
            if (playerListener) playerListener.enabled = true;
            ResumeBehaviours();
            yield return new WaitForSecondsRealtime(skipped ? 1.4f : 2.4f);

            foreach (var c in hiddenCanvases) if (c) c.enabled = true;
            if (opening != OpeningKind.None) SaveGame.Data.story.MarkOpeningSeen(HuntId);
            else if (raidMode) SaveGame.Data.story.raidSeen = true; else SaveGame.Data.story.introSeen = true;
            SaveGame.Save();
            if (!skipped) AnalyticsEvents.Log(opening != OpeningKind.None ? "opening_complete" : raidMode ? "raid_complete" : "intro_complete",
                                              ("seconds", Mathf.RoundToInt(Elapsed)), ("hunt", HuntId));
            playing = false;
            Pending = false;
            Fade?.Invoke(0f, 1.0f);
            Finished?.Invoke();
        }

        // ---------- actors ----------

        // the animals whose bodies bend into their turns, for this opening only
        readonly System.Collections.Generic.List<BodyBend> bends = new System.Collections.Generic.List<BodyBend>();
        BodyBend Bend(Animator animal)
        {
            var b = BodyBend.On(animal);
            if (b && !bends.Contains(b)) bends.Add(b);
            return b;
        }
        void Unbend()
        {
            foreach (var b in bends) if (b) Destroy(b);
            bends.Clear();
        }

        // The hunt's signs lie on the ground from the start. An opening that shows the theft itself keeps them out of
        // sight until it has happened; End() puts them back, skipped or not.
        bool signsHidden;
        void ShowSigns(bool on)
        {
            if (signsHidden != on) return;
            signsHidden = !on;
            if (clues != null) foreach (var c in clues) if (c) c.gameObject.SetActive(on);
            var prints = TrackingSystem.Active ? TrackingSystem.Active.Pool : null;
            if (prints) prints.gameObject.SetActive(on);
        }

        /// <summary>Changes the wolf's animation state (blended) and the speed its gait eases toward.</summary>
        void WolfGait(string state, float speed, float blend = 0.2f)
        {
            wolfSpeedTarget = speed;
            if (!wolf.HasState(0, Animator.StringToHash(state))) state = "Locomotion";   // the fox and jackal have no sneak (nor a howl): their walk, slow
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
            Anim(goat, 0.25f, "IdleBaaa", "IdleLookAround", "Idle2");   // the head and mouth move: it bleats (the hen: flaps)
            goat.speed = 1f;
            carryReach = MeasureReach();
        }

        Vector3 BitePoint() => wolfJaw.position + wolf.transform.rotation * biteOffset;

        // how far its body reaches from the bite (the farthest point of its skin from its neck)
        float carryReach;
        float MeasureReach()
        {
            if (!goatNeck) return 0f;
            float far = 0f;
            foreach (var r in goat.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.sharedMesh || !r.name.Contains("LOD0")) continue;
                var m = new Mesh();
                r.BakeMesh(m, false);
                var toWorld = r.transform.localToWorldMatrix;
                foreach (var v in m.vertices) far = Mathf.Max(far, Vector3.Distance(toWorld.MultiplyPoint3x4(v), goatNeck.position));
                Destroy(m);
            }
            return far * 0.9f;   // (its legs hang loose, folded a little)
        }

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
            // never into the ground: a body too long for the bite's height swings back along its trail instead
            float floor = Ground(bite).y + 0.04f;
            if (carryReach > 0.01f && bite.y + hang.y * carryReach < floor)
            {
                float hy = Mathf.Clamp((floor - bite.y) / carryReach, -1f, 0f);
                Vector3 across = Flat(hang);
                if (across.sqrMagnitude < 1e-4f) across = -fwd + right * 0.5f;
                hang = across.normalized * Mathf.Sqrt(1f - hy * hy) + Vector3.up * hy;
                hangVel = Vector3.ProjectOnPlane(hangVel, hang);
            }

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

        void HoldRifle(float fade = 0.2f)
        {
            holding = true; trailing = false;
            farmer.CrossFadeInFixedTime("RifleIdle", fade);   // Mixamo "Rifle Idle": both hands on the rifle
        }

        // In one hand at his side, whatever he does with the other. (Seen from his right the two-handed pose has the
        // stock inside his coat, and he seems to hold nothing: 2026-12-23.)
        void TrailRifle()
        {
            holding = false; trailing = true;
            if (rifle) rifle.gameObject.SetActive(true);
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
                // the way the curve runs there, over a short stretch either side: it turns evenly along it (by the
                // 25 cm pieces alone it turned in little jerks, one at each joint)
                Vector3 heading = Flat(PointAt(line, along, s + 0.15f) - PointAt(line, along, s - 0.15f));
                actor.rotation = Quaternion.RotateTowards(actor.rotation, Quaternion.LookRotation(heading), 240f * dt);
                onSpeed?.Invoke(v);
                yield return null;
            }
            speeds[actor] = stop ? 0f : v;
            onSpeed?.Invoke(stop ? 0f : v);
        }

        // the point a distance along a line (its ends beyond them)
        static Vector3 PointAt(System.Collections.Generic.List<Vector3> line, float[] along, float s)
        {
            int i = Array.BinarySearch(along, s);
            i = Mathf.Clamp(i < 0 ? ~i - 1 : i, 0, line.Count - 2);
            return Vector3.Lerp(line[i], line[i + 1], Mathf.InverseLerp(along[i], along[i + 1], s));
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

        // the subtitle, and his voice when there is a clip for it (heard flat, not placed: the shots cut around him)
        void Say(string line, float seconds, AudioClip voice = null)
        {
            if (voice && soundTemplate)
            {
                var s = Instantiate(soundTemplate, transform);
                s.spatialBlend = 0f;
                s.PlayOneShot(voice, 1f);
                Destroy(s.gameObject, voice.length + 0.2f);
                seconds = Mathf.Max(seconds, voice.length + 0.3f);
            }
            Subtitle?.Invoke(farmerName, farmerPortrait, line, seconds);
        }

        void PlayAt(AudioClip clip, Vector3 at, float volume, float pitch = 1f)
        {
            if (!clip || !soundTemplate) return;
            var s = Instantiate(soundTemplate, at, Quaternion.identity, transform);
            s.pitch = pitch;
            s.PlayOneShot(clip, volume);
            Destroy(s.gameObject, clip.length / pitch + 0.2f);
        }

        // a sound that travels with a moving actor (the running wolf, the carried lamb)
        void PlayOn(AudioClip clip, Transform on, float volume, float pitch = 1f)
        {
            if (!clip || !soundTemplate || !on) return;
            var s = Instantiate(soundTemplate, on.position, Quaternion.identity, on);
            s.pitch = pitch;
            s.PlayOneShot(clip, volume);
            Destroy(s.gameObject, clip.length / pitch + 0.2f);
        }

        static IEnumerator After(float seconds, System.Action act)
        {
            yield return new WaitForSeconds(seconds);
            act();
        }

        IEnumerator At(float seconds) { while (Elapsed < seconds) yield return null; }
        static IEnumerator Wait(float seconds) { yield return new WaitForSeconds(seconds); }
    }
}
