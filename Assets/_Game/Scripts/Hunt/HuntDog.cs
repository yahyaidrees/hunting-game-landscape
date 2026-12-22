using System;
using Game.Animals;
using Game.Core.Analytics;
using Game.Core.Audio;
using Game.Economy;
using Game.Tracking;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Hunt
{
    /// <summary>
    /// The hunting dog on a hunt (Phase 2 plan, M4; decision 3: it comes on hunts with one simple skill, it stops and
    /// points toward the nearest sign; scent tracking comes in Phase 3). It joins the hunter when the hunt starts and
    /// keeps at heel behind them. Asked (the HUD's dog button), it runs to the nearest sign not yet read, stops a step
    /// short and points at it with a bark, and the sign glows; it holds the point until the hunter comes or reads it.
    /// It will not go when the predator is close (a low growl instead), and keeps quiet and close in the stalk. It
    /// leaves the hunt before the rescue scenes and the result.
    /// </summary>
    public sealed class HuntDog : MonoBehaviour
    {
        public enum Outcome { Pointing, Found, NothingNear, PredatorNear, Quiet }

        [SerializeField] DogMotor motor;

        [Header("The skill")]
        [Tooltip("It looks for signs this far from the hunter (m).")]
        [SerializeField] float range = 45f;
        [SerializeField] float cooldownSeconds = 20f;
        [Tooltip("How long it holds a point if the hunter does not come (s); the sign glows as long.")]
        [SerializeField] float holdSeconds = 25f;
        [Tooltip("It stops this far short of the sign (m).")]
        [SerializeField] float pointShort = 1.4f;
        [Tooltip("It will not go when the predator is this close to the hunter (m).")]
        [SerializeField] float predatorNear = 30f;

        [Header("Heel")]
        [SerializeField] float heelBehind = 2.2f;
        [SerializeField] float heelSide = 1.1f;
        [Tooltip("It moves when the hunter is farther than this (m); in the stalk, the second.")]
        [SerializeField] Vector2 slack = new Vector2(4f, 2.6f);

        [Header("Sounds")]
        [SerializeField] SoundCue pointCue;
        [SerializeField] SoundCue growlCue;

        enum Mode { Off, Heel, Seek, Point }
        Mode mode = Mode.Off;
        Clue pointed;
        // or what a hunt mode asked it to find (hunt 10: a lost goat)
        Transform pointedAt;
        // the sign it last showed: read within a minute of the point ending (the hunter walked up to it), it still counts
        Clue shown;
        float shownUntil;
        float holdUntil, readyAt, standingSince, nextLook, nextThink;
        bool joined;
        HuntSession session;
        Transform hunter;

        public static HuntDog Active { get; private set; }
        /// <summary>What the dog did when asked, with its name (the HUD shows a line).</summary>
        public static event Action<Outcome, string> Answered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active = null; Answered = null; }

        /// <summary>It is with the hunter on this hunt.</summary>
        public bool Present => mode != Mode.Off;
        /// <summary>It can be sent now: present, not already out, not in the stalk, not cooling down.</summary>
        public bool Ready => Present && !Quiet && mode == Mode.Heel && CooldownRemaining <= 0f;
        /// <summary>The predator is near (the stalk, a wounded animal): it stays close and silent.</summary>
        public bool Quiet => session && (session.Stage == HuntStage.Stalk || session.Stage == HuntStage.FollowBlood);
        public float CooldownRemaining => Mathf.Max(0f, readyAt - Time.time);
        public float CooldownFraction => cooldownSeconds > 0f ? CooldownRemaining / cooldownSeconds : 0f;
        public bool Busy => mode == Mode.Seek || mode == Mode.Point;
        public string Name => Dog.Name;

        void Awake()
        {
            if (!motor) motor = GetComponentInChildren<DogMotor>(true);
            motor.gameObject.SetActive(false);
        }

        void OnEnable() => Active = this;
        void OnDisable() { if (Active == this) Active = null; }

        void Start()
        {
            session = HuntSession.Active;
            if (session) session.StageChanged += OnStage;
        }

        void OnDestroy()
        {
            if (session) session.StageChanged -= OnStage;
        }

        void OnStage(HuntStage stage)
        {
            switch (stage)
            {
                case HuntStage.Investigate:
                case HuntStage.Track:
                case HuntStage.Herd:
                    if (!joined) Join();
                    break;
                case HuntStage.Rescue:
                case HuntStage.Medicine:
                case HuntStage.Treat:
                case HuntStage.Result:
                    Leave();
                    break;
                case HuntStage.Stalk:
                case HuntStage.FollowBlood:
                    if (Busy) Recall();
                    break;
            }
        }

        // the hunt starts: the dog is at the hunter's side (only once it has come to the farm)
        void Join()
        {
            joined = true;
            if (!Dog.Arrived) return;
            var tracking = TrackingSystem.Active;
            hunter = tracking ? tracking.Player : null;
            if (!hunter) return;
            motor.gameObject.SetActive(true);
            Vector3 at = HeelPoint();
            if (NavMesh.SamplePosition(at, out var hit, 4f, NavMesh.AllAreas)) at = hit.position;
            motor.Warp(at, hunter.eulerAngles.y);
            mode = Mode.Heel;
            standingSince = Time.time;
            AnalyticsEvents.Log("dog_joined", ("hunt", session ? session.Hunt.huntId : ""));
        }

        void Leave()
        {
            if (mode == Mode.Off) return;
            if (pointed && !pointed.Discovered) pointed.Highlight(0f);
            pointed = null;
            pointedAt = null;
            shown = null;
            mode = Mode.Off;
            motor.gameObject.SetActive(false);
        }

        /// <summary>The dog button: sends it to the nearest sign not yet read. Says why when it cannot go.</summary>
        public bool Seek()
        {
            if (!Present || Busy || CooldownRemaining > 0f) return false;
            if (Quiet) { Answer(Outcome.Quiet); return false; }

            var target = session ? session.Target : null;
            if (target && target.gameObject.activeInHierarchy && target.Health && !target.Health.IsDead
                && (target.transform.position - hunter.position).sqrMagnitude < predatorNear * predatorNear)
            {
                motor.Act("Growl");
                if (growlCue) AudioService.Play(growlCue, motor.transform.position + Vector3.up * 0.45f);
                readyAt = Time.time + 4f;
                Answer(Outcome.PredatorNear);
                return false;
            }

            // a hunt mode's own errand (hunt 10: the nearest lost goat)
            var huntMode = session ? session.Mode : null;
            Vector3 errandSpot = default;
            var errand = huntMode && huntMode.Owns(session.Stage) ? huntMode.DogFind(hunter.position, out errandSpot) : null;
            if (errand)
            {
                pointedAt = errand;
                float run = Vector3.Distance(motor.transform.position, errandSpot);
                motor.MoveTo(errandSpot, run > 20f ? 5f : 3.2f);
                mode = Mode.Seek;
                holdUntil = Time.time + holdSeconds + run / 3f;
                readyAt = Time.time + cooldownSeconds;
                AnalyticsEvents.Log("dog_seek", ("hunt", session.Hunt.huntId), ("kind", "errand"),
                                    ("metres", Mathf.RoundToInt(Vector3.Distance(hunter.position, errand.position))));
                Answer(Outcome.Pointing);
                return true;
            }

            var clue = NearestSign(out Vector3 spot);
            if (!clue)
            {
                motor.Act("Sniff");
                readyAt = Time.time + 6f;
                Answer(Outcome.NothingNear);
                return false;
            }
            pointed = clue;
            float far = Vector3.Distance(motor.transform.position, spot);
            motor.MoveTo(spot, far > 20f ? 5f : 3.2f);
            mode = Mode.Seek;
            holdUntil = Time.time + holdSeconds + far / 3f;
            readyAt = Time.time + cooldownSeconds;
            AnalyticsEvents.Log("dog_seek", ("hunt", session ? session.Hunt.huntId : ""), ("kind", clue.kind),
                                ("metres", Mathf.RoundToInt(Vector3.Distance(hunter.position, clue.Position))));
            Answer(Outcome.Pointing);
            return true;
        }

        // the nearest unread sign within range that it can reach; never the kill site or a bed, where the predator may be
        Clue NearestSign(out Vector3 spot)
        {
            spot = default;
            var tracking = TrackingSystem.Active;
            if (!tracking) return null;
            Vector3 p = hunter.position;
            Clue best = null;
            float bestD = range * range;
            var path = new NavMeshPath();
            foreach (var c in tracking.Clues)
            {
                if (!c || c.Discovered || !c.gameObject.activeInHierarchy || c.kind == ClueKind.KillSite || c.kind == ClueKind.Bed) continue;
                float d = (c.Position - p).sqrMagnitude;
                if (d >= bestD) continue;
                Vector3 toHunter = p - c.Position; toHunter.y = 0f;
                Vector3 s = c.Position + (toHunter.sqrMagnitude > 0.01f ? toHunter.normalized : Vector3.forward) * pointShort;
                if (!NavMesh.SamplePosition(s, out var hit, 2.5f, NavMesh.AllAreas)) continue;
                if (motor.Agent && motor.Agent.isOnNavMesh
                    && (!motor.Agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete)) continue;
                best = c; bestD = d; spot = hit.position;
            }
            return best;
        }

        void Recall()
        {
            if (pointed && mode == Mode.Point) { shown = pointed; shownUntil = Time.time + 60f; }
            pointed = null;
            pointedAt = null;
            mode = Mode.Heel;
            standingSince = Time.time;
        }

        void Answer(Outcome o) => Answered?.Invoke(o, Dog.Name);

        void Update()
        {
            if (mode == Mode.Off || !hunter) return;
            if (shown && shown.Discovered && Time.time < shownUntil) { Credit(shown); shown = null; if (mode == Mode.Heel) Wag(); }
            if (pointedAt && (mode == Mode.Seek || mode == Mode.Point)) { Errand(); return; }
            switch (mode)
            {
                case Mode.Heel: Heel(); break;
                case Mode.Seek:
                    if (pointed && pointed.Discovered) { Found(); break; }
                    if (Time.time > holdUntil) { Recall(); break; }
                    if (motor.Moving) break;
                    motor.Face(pointed.Position);
                    motor.Act("Point");
                    if (pointCue) AudioService.Play(pointCue, motor.transform.position + Vector3.up * 0.45f);
                    pointed.Highlight(holdSeconds);
                    holdUntil = Time.time + holdSeconds;
                    mode = Mode.Point;
                    break;
                case Mode.Point:
                    if (!pointed || pointed.Discovered) { Found(); break; }
                    Vector3 d = pointed.Position - hunter.position;
                    if (Time.time > holdUntil || (d.x * d.x + d.z * d.z) < 2.5f * 2.5f) Recall();
                    break;
            }
        }

        // a hunt mode's errand: it runs there, stands pointing at it with a bark, and comes back once it is dealt with
        void Errand()
        {
            var huntMode = session ? session.Mode : null;
            if (!huntMode || huntMode.DogFound(pointedAt)) { pointedAt = null; Recall(); Wag(); return; }
            if (Time.time > holdUntil) { Recall(); return; }
            if (mode != Mode.Seek || motor.Moving) return;
            motor.Face(pointedAt.position);
            motor.Act("Point");
            if (pointCue) AudioService.Play(pointCue, motor.transform.position + Vector3.up * 0.45f);
            holdUntil = Time.time + holdSeconds;
            mode = Mode.Point;
        }

        // the hunter read the sign it found: a wag, and back to heel
        void Found()
        {
            if (pointed) Credit(pointed);
            pointed = null;
            Recall();
            Wag();
        }

        // a short wag where it stands before it goes back to heel
        void Wag()
        {
            motor.Act("Wag");
            nextThink = Time.time + 1.4f;
        }

        void Credit(Clue clue)
        {
            Dog.CountSign();
            AnalyticsEvents.Log("dog_sign_found", ("hunt", session ? session.Hunt.huntId : ""), ("kind", clue.kind), ("total", Dog.SignsFound));
            Answer(Outcome.Found);
        }

        Vector3 HeelPoint()
        {
            Vector3 f = hunter.forward; f.y = 0f;
            if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
            f.Normalize();
            Vector3 r = new Vector3(f.z, 0f, -f.x);
            float behind = Quiet ? heelBehind * 0.7f : heelBehind;
            return hunter.position - f * behind - r * heelSide;
        }

        void Heel()
        {
            if (Time.time < nextThink) return;
            nextThink = Time.time + 0.25f;
            Vector3 toHunter = hunter.position - motor.transform.position; toHunter.y = 0f;
            float dist = toHunter.magnitude;

            // lost (a long way behind, or off the navigation mesh): it catches up out of sight
            if (dist > 60f) { Join(); return; }

            float limit = Quiet ? slack.y : slack.x;
            if (dist > limit)
            {
                float speed = Quiet ? 1.1f : dist > 16f ? 5f : dist > 7f ? 3f : 1.3f;
                motor.MoveTo(HeelPoint(), speed);
                standingSince = Time.time;
                return;
            }
            if (motor.Moving && dist < limit * 0.6f) motor.Stop();
            if (motor.Moving) return;

            // waiting: looks about, sniffs, then sits (never in the stalk: it stays ready, silent)
            float waited = Time.time - standingSince;
            if (!Quiet && waited > 20f && motor.CurrentPose == DogMotor.Pose.Stand) { motor.SetPose(DogMotor.Pose.Sit); return; }
            if (motor.CurrentPose != DogMotor.Pose.Stand || Time.time < nextLook) return;
            nextLook = Time.time + UnityEngine.Random.Range(5f, 10f);
            if (waited < 3f) { motor.Face(hunter.position + hunter.forward * 6f); return; }
            if (Quiet) { motor.Act("Idle"); return; }
            float roll = UnityEngine.Random.value;
            motor.Act(roll < 0.35f ? "Sniff" : roll < 0.6f ? "LookLeft" : roll < 0.85f ? "LookRight" : "Idle");
        }
    }
}
