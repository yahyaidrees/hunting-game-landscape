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
        [SerializeField] Vector3 goatInJawPosition;
        [SerializeField] Vector3 goatInJawEuler;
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
        [SerializeField] string lineVow = "At first light, I'll follow its tracks.";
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
                    pending = !playedThisRun && (!seen || (Application.isEditor && alwaysInEditor));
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
        const float FarmerWalkClipSpeed = 1.9f, FarmerRunClipSpeed = 3.8f;

        static bool playedThisRun;   // "hunt again" reloads the scene: no second intro
        bool playing, ending, holding;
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

        void Awake()
        {
            ShowActors(Pending);
            if (shotCamera) shotCamera.gameObject.SetActive(false);
        }

        void Start()
        {
            if (Pending) StartCoroutine(Play());
        }

        void LateUpdate()
        {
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
            foreach (var a in new Component[] { farmer, wolf, goat, rifle }) if (a) a.gameObject.SetActive(on);
            foreach (var g in nightOnly) if (g) g.SetActive(on);
        }

        /// <summary>The skip button.</summary>
        public void Skip()
        {
            if (!CanSkip) return;
            AnalyticsEvents.Log("intro_skip", ("seconds", Mathf.RoundToInt(Elapsed)));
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
            Place(goat.transform, W(6.7f, 5.4f), W(5f, 5.4f));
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
            WolfGait("Locomotion", 3.2f);
            Shot(C(3.5f, 0.7f, 11.5f), C(3.5f, 0.7f, 11.5f), 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.5f, 40f);
            PlayAt(owl, C(-6f, 8f, 25f), 0.8f);
            yield return Move(wolf.transform, 3.2f, W(-2f, 10.5f), W(2.6f, 8f));

            // D: it creeps to the pen
            Shot(C(1.2f, 0.7f, 2.8f), C(1.4f, 0.7f, 3.1f), 3.2f, Vector3.zero, Vector3.zero, wolf.transform, 0.4f, 40f);
            WolfGait("Sneak", 0f);
            wolf.speed = 1.9f;
            yield return Move(wolf.transform, 0.9f, W(3.9f, 5.6f));
            wolf.speed = 1f;

            // E: into the pen, the goats scatter, it seizes the young one
            Shot(C(9.6f, 1.6f, 2.6f), C(9.0f, 1.5f, 3.2f), 4.2f, C(5.6f, 1.2f, 5.6f), C(5.8f, 1.1f, 5.5f), fov: 45f);
            WolfGait("Attack", 0f);
            StartCoroutine(Leap(wolf.transform, W(5.9f, 5.4f), 1.0f, 0.9f));   // clear of the rails
            yield return Wait(0.3f);
            foreach (var g in penGoats) if (g) g.Startle(wolf.transform.position);
            PlayAt(goatBleat, goat.transform.position, 1f);
            yield return Wait(0.7f);
            WolfGait("Eat", 0f);
            yield return Wait(0.6f);
            GrabGoat();
            PlayAt(goatBleat, goat.transform.position, 1f, 1.15f);
            WolfGait("Alert", 0f);
            yield return Turn(wolf.transform, W(3.4f, 4.5f), 0.5f);

            // F: the farmer hears it
            Shot(C(13.2f, 1.6f, -3.0f), C(13.2f, 1.6f, -3.0f), 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.5f, 40f);
            Say(lineShout, 2.4f);
            yield return Turn(farmer.transform, W(6f, 5f), 0.4f);
            StartCoroutine(FarmerTo(FarmerRunClipSpeed, "Run", W(5.8f, 2.9f)));
            yield return Wait(1.2f);

            // G: the wolf is out and away with the goat, along the trail the player will follow
            Shot(C(0.5f, 1.2f, -1.5f), C(0.5f, 1.2f, -1.5f), 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.5f, 50f);
            WolfGait("Attack", 0f);
            yield return Leap(wolf.transform, W(3.4f, 4.5f), 1.0f, 0.85f);
            WolfGait("Locomotion", 6f);
            StartCoroutine(WolfAway());
            yield return Wait(3.2f);

            // H: too late
            Shot(C(3.0f, 1.5f, -1.0f), C(3.0f, 1.5f, -1.0f), 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.45f, 42f);
            yield return Turn(farmer.transform, W(-3f, -2f), 0.6f);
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
            yield return Move(wolf.transform, 6f, W(2f, 4f), W(-3f, -2f), W(-6f, -7f), W(-13f, -4f), W(-20f, 2f));
            wolf.gameObject.SetActive(false);
        }

        // ---------- start and end ----------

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
            if (nightAmbience) nightAmbience.Stop();

            // first light: the hunter's own view, the day, the tutorial
            Caption?.Invoke(dawn, skipped ? 0.9f : 1.6f);   // gone before the picture and the briefing come back
            ShowActors(false);
            if (EnvTimeOfDay.Active) EnvTimeOfDay.Active.SetMode(EnvTimeOfDay.Mode.Day);
            shotCamera.gameObject.SetActive(false);
            if (playerCamera) playerCamera.enabled = true;
            if (playerListener) playerListener.enabled = true;
            foreach (var b in pausedBehaviours) if (b) b.enabled = true;
            yield return new WaitForSecondsRealtime(skipped ? 1.4f : 2.4f);

            foreach (var c in hiddenCanvases) if (c) c.enabled = true;
            PlayerPrefs.SetInt(SeenKey, 1);
            PlayerPrefs.Save();
            if (!skipped) AnalyticsEvents.Log("intro_complete", ("seconds", Mathf.RoundToInt(Elapsed)));
            playing = false;
            Pending = false;
            Fade?.Invoke(0f, 1.0f);
            Finished?.Invoke();
        }

        // ---------- actors ----------

        void WolfGait(string state, float speed)
        {
            wolf.SetFloat(SpeedId, speed);
            wolf.SetFloat(MoveScaleId, Mathf.Max(1f, speed / WolfRunClipSpeed));
            wolf.CrossFadeInFixedTime(state, 0.15f);
        }

        IEnumerator FarmerTo(float speed, string state, params Vector3[] path)
        {
            farmer.CrossFadeInFixedTime(state, 0.2f);
            farmer.speed = speed / (state == "Run" ? FarmerRunClipSpeed : FarmerWalkClipSpeed);
            yield return Move(farmer.transform, speed, path);
            farmer.speed = 1f;
            farmer.CrossFadeInFixedTime("Idle", 0.25f);
        }

        void GrabGoat()
        {
            var t = goat.transform;
            Vector3 worldScale = t.lossyScale;
            t.SetParent(wolfJaw, false);
            t.localPosition = goatInJawPosition;
            t.localRotation = Quaternion.Euler(goatInJawEuler);
            Vector3 p = wolfJaw.lossyScale;
            t.localScale = new Vector3(worldScale.x / p.x, worldScale.y / p.y, worldScale.z / p.z);
            goat.CrossFadeInFixedTime("Run", 0.1f);   // legs kicking
            goat.speed = 1.6f;
        }

        void HoldRifle()
        {
            holding = true;
            foreach (var name in new[] { "Rifle", "Grip" })
            {
                int layer = farmer.GetLayerIndex(name);
                if (layer >= 0) farmer.SetLayerWeight(layer, 1f);
            }
        }

        void Place(Transform t, Vector3 at, Vector3 facing)
        {
            t.SetPositionAndRotation(at, Quaternion.LookRotation(Flat(facing - at)));
        }

        IEnumerator Move(Transform actor, float speed, params Vector3[] path)
        {
            foreach (var target in path)
            {
                while (true)
                {
                    Vector3 to = Flat(target - actor.position);
                    float dist = to.magnitude, step = speed * Time.deltaTime;
                    if (dist <= step) { actor.position = Ground(target); break; }
                    Vector3 dir = to / dist;
                    actor.rotation = Quaternion.RotateTowards(actor.rotation, Quaternion.LookRotation(dir), 360f * Time.deltaTime);
                    actor.position = Ground(actor.position + dir * step);
                    yield return null;
                }
            }
        }

        IEnumerator Leap(Transform actor, Vector3 to, float seconds, float height)
        {
            Vector3 from = actor.position;
            actor.rotation = Quaternion.LookRotation(Flat(to - from));
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float u = t / seconds;
                Vector3 p = Vector3.Lerp(from, to, u);
                p.y += Mathf.Sin(u * Mathf.PI) * height;
                actor.position = p;
                yield return null;
            }
            actor.position = to;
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
