using UnityEngine;
using UnityEngine.AI;

namespace Game.Animals
{
    /// <summary>
    /// The hunting dog's body (M4; decision 3), shared by the farm and the hunt: moves to a point at a speed and plays
    /// the gait that fits it (walk, trot, run, each played faster or slower to match the ground speed, so the feet do
    /// not slide), and the poses between (stand, sit, lie, sniff, point, wag, bark). With a NavMeshAgent on the
    /// navigation mesh it walks round obstacles (the hunt); without one it steers straight and follows the ground
    /// (the farm, where it keeps to open grass). Sequences like sit-then-stay are timed here, not in the controller.
    /// </summary>
    public sealed class DogMotor : MonoBehaviour
    {
        public enum Pose { Stand, Sit, Lie }

        [SerializeField] Animator animator;
        [Tooltip("Optional: on the navigation mesh it paths round obstacles.")]
        [SerializeField] NavMeshAgent agent;
        [Tooltip("The skeleton's root bone at the ground (Hips): held under the dog, so a clip's own travel never shows.")]
        [SerializeField] Transform rootBone;

        [Header("Gaits: the clip's ground speed (m/s at the prefab's scale)")]
        [SerializeField] float walkClipSpeed = 0.6f;
        [SerializeField] float trotClipSpeed = 3.1f;
        [SerializeField] float runClipSpeed = 5.1f;
        [Tooltip("Above this ground speed it trots; above the second, it runs.")]
        [SerializeField] Vector2 gaitChange = new Vector2(1.25f, 3.9f);
        [SerializeField] float turnDegreesPerSecond = 300f;
        [SerializeField] float stopDistance = 0.35f;

        [Header("Pose clips (seconds)")]
        [SerializeField] float sitDownSeconds = 0.8f;
        [SerializeField] float sitUpSeconds = 1.8f;
        [SerializeField] float getUpSeconds = 2.6f;

        Vector3 target;
        float speed;
        bool moving;
        string state;
        Pose pose = Pose.Stand;
        float poseBusyUntil;
        string afterPose;
        readonly RaycastHit[] hits = new RaycastHit[8];

        static readonly int MoveRate = Animator.StringToHash("MoveRate");

        public bool Moving => moving;
        public Pose CurrentPose => pose;
        /// <summary>A sit, stand-up or lie-down is still playing.</summary>
        public bool Busy => Time.time < poseBusyUntil;
        /// <summary>Seconds until the pose move playing now ends (0 when none is).</summary>
        public float BusyLeft => Mathf.Max(0f, poseBusyUntil - Time.time);
        public Vector3 Target => target;
        public float CurrentSpeed { get; private set; }
        public NavMeshAgent Agent => agent;
        bool OnMesh => agent && agent.enabled && agent.isOnNavMesh;

        void Awake()
        {
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (!agent) agent = GetComponent<NavMeshAgent>();
            if (!rootBone && animator) rootBone = FindBone(animator.transform, "Hips");
            if (agent) { agent.updateRotation = false; agent.autoBraking = true; }
        }

        void OnEnable()
        {
            state = null;
            if (pose == Pose.Stand) Play("Idle", 0f);
        }

        /// <summary>Puts it somewhere at once (arriving with the hunter, back at the kennel), standing.</summary>
        public void Warp(Vector3 position, float yaw)
        {
            moving = false;
            if (OnMesh || (agent && agent.enabled)) agent.Warp(position);
            else transform.position = Ground(position);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            SetPose(Pose.Stand, instant: true);
        }

        /// <summary>Goes to a point at a ground speed (m/s). Stands up first if it was sitting or lying.</summary>
        public void MoveTo(Vector3 point, float metresPerSecond)
        {
            target = point;
            speed = Mathf.Max(0.2f, metresPerSecond);
            moving = true;
            if (pose != Pose.Stand) SetPose(Pose.Stand);
            if (OnMesh) { agent.speed = speed; agent.acceleration = 12f; agent.stoppingDistance = stopDistance; agent.SetDestination(point); }
        }

        public void Stop()
        {
            moving = false;
            CurrentSpeed = 0f;
            if (OnMesh) agent.ResetPath();
            if (pose == Pose.Stand && !Busy) Play("Idle");
        }

        /// <summary>Turns toward a point while standing still.</summary>
        public void Face(Vector3 point) => faceTarget = point;
        Vector3? faceTarget;

        /// <summary>Plays a standing action (Sniff, Point, Wag, Bark, Growl, Scratch, Shake, LookLeft, LookRight, Idle):
        /// it stops if moving, and stands up first if sitting or lying; asked mid-move (sitting down, getting up), it
        /// plays once that ends.</summary>
        public void Act(string action)
        {
            if (moving) Stop();
            if (pose != Pose.Stand) { SetPose(Pose.Stand); afterPose = action; return; }
            if (Busy) { afterPose = action; return; }
            Play(action);
        }

        /// <summary>Sits, lies down or stands, playing the move between (sit down, stand up, lie down, get up).</summary>
        public void SetPose(Pose next, bool instant = false)
        {
            if (next == pose && !instant) return;
            afterPose = null;
            if (instant)
            {
                pose = next;
                poseBusyUntil = 0f;
                Play(next == Pose.Sit ? "Sit" : next == Pose.Lie ? "Rest" : "Idle", 0f);
                return;
            }
            if (next != Pose.Stand) { moving = false; if (OnMesh) agent.ResetPath(); }
            switch (pose, next)
            {
                case (Pose.Stand, Pose.Sit): Play("SitDown", 0.2f); Hold(sitDownSeconds, "Sit"); break;
                case (Pose.Stand, Pose.Lie): PlayBackward("GetUp"); Hold(getUpSeconds * 0.8f, "Rest"); break;
                case (Pose.Sit, Pose.Stand): Play("SitUp", 0.15f); Hold(sitUpSeconds, "Idle"); break;
                case (Pose.Lie, Pose.Stand): Play("GetUp", 0.15f); Hold(getUpSeconds * 0.85f, "Idle"); break;
                case (Pose.Sit, Pose.Lie): PlayBackward("GetUp"); Hold(getUpSeconds * 0.8f, "Rest"); break;
                case (Pose.Lie, Pose.Sit): Play("GetUp", 0.15f); Hold(getUpSeconds * 0.85f, "Idle"); next = Pose.Stand; break;
            }
            pose = next;
        }

        string holdState;
        void Hold(float seconds, string then)
        {
            poseBusyUntil = Time.time + seconds;
            holdState = then;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (holdState != null && !Busy)
            {
                Play(holdState, 0.25f);
                holdState = null;
                if (afterPose != null) { var a = afterPose; afterPose = null; Act(a); }
            }

            if (!moving || Busy)
            {
                CurrentSpeed = 0f;
                // stopped: never left trotting on the spot
                if (!Busy && pose == Pose.Stand && (state == "Walk" || state == "Trot" || state == "Run")) Play("Idle");
                if (faceTarget.HasValue && pose == Pose.Stand && !Busy) TurnToward(faceTarget.Value - transform.position, dt, 0.5f);
                return;
            }
            faceTarget = null;

            Vector3 to = target - transform.position; to.y = 0f;
            float dist = to.magnitude;
            if (OnMesh)
            {
                if (!agent.pathPending && agent.remainingDistance <= Mathf.Max(stopDistance, agent.stoppingDistance) + 0.05f) { Arrive(); return; }
                Vector3 v = agent.desiredVelocity; v.y = 0f;
                if (v.sqrMagnitude > 0.01f) TurnToward(v, dt, 1f);
                CurrentSpeed = agent.velocity.magnitude;
            }
            else
            {
                if (dist <= stopDistance) { Arrive(); return; }
                TurnToward(to, dt, 1f);
                // forward only once roughly facing the way: no sliding sideways
                float facing = Mathf.Clamp01(Vector3.Dot(transform.forward, to / dist));
                float step = Mathf.Min(dist, speed * facing * facing * dt);
                transform.position = Ground(transform.position + transform.forward * step);
                CurrentSpeed = step / dt;
            }
            Gait(Mathf.Max(CurrentSpeed, speed * 0.6f));
        }

        // The run and trot clips carry the dog forward on the root bone (7 m and 4.5 m a loop), and the importer leaves
        // that travel in the pose: the body ran ahead of the dog and snapped back each loop. This code moves the dog,
        // so after the animator has posed it the root bone is put back under it (its height, the bounce, is kept).
        void LateUpdate()
        {
            if (!rootBone) return;
            var p = rootBone.localPosition;
            if (p.x != 0f || p.z != 0f) rootBone.localPosition = new Vector3(0f, p.y, 0f);
        }

        static Transform FindBone(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var f = FindBone(c, name);
                if (f) return f;
            }
            return null;
        }

        void Arrive()
        {
            moving = false;
            CurrentSpeed = 0f;
            if (OnMesh) agent.ResetPath();
            Play("Idle");
        }

        void Gait(float v)
        {
            string g; float clip;
            if (v > gaitChange.y) { g = "Run"; clip = runClipSpeed; }
            else if (v > gaitChange.x) { g = "Trot"; clip = trotClipSpeed; }
            else { g = "Walk"; clip = walkClipSpeed; }
            if (animator) animator.SetFloat(MoveRate, Mathf.Clamp(v / Mathf.Max(0.1f, clip), 0.6f, 2.2f));
            Play(g, 0.2f);
        }

        void TurnToward(Vector3 dir, float dt, float rate)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            var want = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnDegreesPerSecond * rate * dt);
        }

        void Play(string s, float fade = 0.25f)
        {
            if (!animator || s == state) return;
            if (fade <= 0f) animator.Play(s, 0, 0f); else animator.CrossFadeInFixedTime(s, fade);
            state = s;
        }

        // the controller's "LieDown" state plays the get-up clip backwards; it starts from the clip's end
        void PlayBackward(string clipState)
        {
            if (!animator) return;
            animator.CrossFade("LieDown", 0.2f, 0, 0.999f);
            state = "LieDown";
        }

        // the ground under a point (the farm: no navigation mesh), ignoring the dog itself and anything not solid
        Vector3 Ground(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 2f, Vector3.down, hits, 6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; Vector3 point = p;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider.transform.IsChildOf(transform) || hits[i].collider.GetComponentInParent<Livestock>()) continue;
                if (hits[i].distance < best) { best = hits[i].distance; point = hits[i].point; }
            }
            return point;
        }
    }
}
