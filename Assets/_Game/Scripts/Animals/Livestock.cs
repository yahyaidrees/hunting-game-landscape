using System.Collections.Generic;
using Game.Core.Noise;
using UnityEngine;

namespace Game.Animals
{
    /// <summary>
    /// Farm animals going about their day (plan section 8: the farm is alive): plays one of its idles (graze, chew,
    /// breathe, look around) for a while, now and then walks slowly to another spot inside its area, following the
    /// ground. A gunshot within earshot startles it into a short run away from the sound, still inside its area.
    /// It keeps clear of the others and of fences and walls (2026-12-23: the pen's three goats stood in one another half
    /// the time, and in the rails): it picks a spot where there is room for its whole body, by a way with room, and
    /// where they stand close only one moves at a time. Hemmed in, its nose to a rail, it takes a few steps back (without
    /// that, five or six goats in the pen soon stood where none could turn or walk any more).
    /// One can also be led (hunt 10's goats): see Livestock.Led.cs.
    /// Not part of the hunt: no senses, no health. Animation stops while it is out of view (Animator culling).
    /// </summary>
    public sealed partial class Livestock : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [Tooltip("Animator states played while standing, chosen at random (graze, chew, breathe, look around).")]
        [SerializeField] string[] idleStates = { "IdleGraze" };
        [SerializeField] string walkState = "Walk";
        [SerializeField] string runState = "Run";
        [Tooltip("Its body (the builder measures it): the nose and the tail ahead of its middle, and half its width (metres).")]
        [SerializeField] Vector3 body = new Vector3(0.6f, -0.6f, 0.2f);

        [Header("Area (world space; the animal's middle stays inside it)")]
        [SerializeField] Vector3 areaCentre;
        [SerializeField] Vector2 areaHalf = new Vector2(3f, 3f);
        [SerializeField] float areaYaw;

        [Header("Movement")]
        [SerializeField] float walkSpeed = 0.6f;
        [SerializeField] float runSpeed = 3f;
        [Tooltip("Led (hunt 10): above this pace it trots (its run clip) rather than walks; and its fastest, catching up (m/s).")]
        [SerializeField] float followTrotFrom = 1.6f, followRunSpeed = 4.6f;
        [Tooltip("Going into its pen by itself (hunt 10): its trot to the opening, and its walk through it (m/s).")]
        [SerializeField] float homeSpeed = 2.4f, openingSpeed = 1.1f;
        [Tooltip("The pace its walk and run clips were made for (m/s): the clips play faster or slower to match.")]
        [SerializeField] float walkClipSpeed = 0.9f, runClipSpeed = 3f;
        [SerializeField] float turnDegreesPerSecond = 90f;
        [Tooltip("Seconds standing before it may wander.")]
        [SerializeField] Vector2 idleSeconds = new Vector2(6f, 18f);
        [Tooltip("Seconds per idle clip before it may pick another.")]
        [SerializeField] Vector2 idleClipSeconds = new Vector2(4f, 9f);
        [Tooltip("A gunshot closer than this (metres) startles it.")]
        [SerializeField] float startleRadius = 70f;

        /// <summary>The animator state that is its walk played backward (the builder makes it).</summary>
        public const string BackState = "WalkBack";
        static readonly int BackId = Animator.StringToHash(BackState);
        const float BackPace = 0.4f;   // m/s

        enum Mode { Idle, Walk, Run, Back }
        Mode mode;
        Vector3 target;
        float modeUntil, nextIdleClip;
        string currentState;
        readonly RaycastHit[] hits = new RaycastHit[8];
        Collider[] own;
        Collider under;   // what Ground() last found underfoot
        static readonly Collider[] touched = new Collider[16];
        int since;        // the frame it came to life in
        int stuck;        // how many times in a row it has found no way to anywhere, nor back

        // every farm animal about just now
        static readonly List<Livestock> all = new List<Livestock>();
        const float Enough = 0.3f;   // the gap to the others it likes to have (m)
        const float Least = 0.5f;    // a walk shorter than this is none (m)
        const float Rim = 0.58f;     // how far beyond its area its nose and tail may reach (m): in the pen, to the rails (not solid where its side is torn)

        void Awake()
        {
            if (!animator) animator = GetComponentInChildren<Animator>();
            own = GetComponentsInChildren<Collider>();
        }

        void OnEnable()
        {
            all.Add(this);
            if (since == 0) since = Time.frameCount;
            NoiseEvents.Emitted += OnNoise;
            // back from an opening that moved it (hunt 10's goats): whatever it plays now is not its own state
            currentState = null;
            nextIdleClip = 0f;
        }

        void OnDisable()
        {
            all.Remove(this);
            NoiseEvents.Emitted -= OnNoise;
        }

        void Start()
        {
            // (not one an opening has held since the scene began: that one stands where the opening left it)
            if (!leader && !homing && Time.frameCount - since < 3) Settle();
            // a different moment for every animal, so a herd does not move in step
            Idle(Random.Range(0f, idleSeconds.y));
            if (animator) animator.Update(Random.Range(0f, 3f));
        }

        /// <summary>Sets the area it stays in (the builder places the animals).</summary>
        public void SetArea(Vector3 centre, Vector2 half, float yaw)
        {
            areaCentre = centre; areaHalf = half; areaYaw = yaw;
        }

        void OnNoise(Vector3 position, float radius, NoiseKind kind)
        {
            if (kind != NoiseKind.Gunshot || (position - transform.position).sqrMagnitude > startleRadius * startleRadius) return;
            Startle(position);
        }

        /// <summary>Puts it somewhere at once, standing, to wander only a little there (hunt 10: a goat lost in the woods).</summary>
        public void PlaceAt(Vector3 point, float yaw, Vector2 half)
        {
            leader = null; homing = false;
            transform.SetPositionAndRotation(Ground(point), Quaternion.Euler(0f, yaw, 0f));
            SetArea(point, half, yaw);
            Idle(Random.Range(idleSeconds.x, idleSeconds.y));
        }

        /// <summary>Puts it at once on a clear spot in a new area, where it stays (a flock that has crowded into a
        /// corner).</summary>
        public void MoveInto(Vector3 centre, Vector2 half, float yaw)
        {
            leader = null; homing = false;
            SetArea(centre, half, yaw);
            Idle(Random.Range(0f, idleSeconds.y));
            Settle();
        }

        /// <summary>Bolts away from a threat for a few seconds, staying inside its area (a gunshot, the wolf in the
        /// intro). One being led runs out over the open ground, then comes on; one on its way into its pen runs in.</summary>
        public void Startle(Vector3 position)
        {
            if (homing) { hurryUntil = Time.time + Random.Range(2.5f, 4f); return; }
            Vector3 me = transform.position, away = Flat(me - position).normalized;
            float far = Random.Range(4f, 8f);
            target = me;
            // straight away from it, or to one side: where the others are in its way, or where a fence cuts it short. Close
            // by a wall it may have to brush it as it turns (the second pass)
            for (int pass = 0; pass < 2 && target == me; pass++)
            {
                float most = -0.5f;
                for (int i = 0; i < 9 && most < Enough; i++)
                {
                    Vector3 way = Quaternion.AngleAxis((i + 1) / 2 * (i % 2 == 0 ? 22f : -22f), Vector3.up) * away;
                    Vector3 to = leader ? OverMesh(me, way * far) : InArea(me, way * far);
                    float room = Flat(to - me).magnitude * 0.1f;
                    if (room > most + 0.02f) room = Mathf.Min(room, leader ? Gap(Line(to, to, way), Enough) : WayRoom(to, most, pass == 0));
                    if (room > most + 0.02f) { most = room; target = to; }
                }
            }
            mode = Mode.Run;
            modeUntil = Time.time + Random.Range(2f, 3.5f);
            SetClipSpeed(1f);
            Play(runState);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (leader && mode != Mode.Run) { FollowStep(dt); return; }
            if (homing) { HomeStep(dt); return; }
            switch (mode)
            {
                case Mode.Idle:
                    IdleClips();
                    if (Time.time >= modeUntil) Wander();
                    break;
                case Mode.Walk:
                case Mode.Run:
                    float speed = mode == Mode.Run ? runSpeed : walkSpeed;
                    Vector3 to = Flat(target - transform.position);
                    if (to.magnitude < 0.3f || Time.time >= modeUntil)
                    {
                        // (run into another's place: it does not stay there long)
                        bool clear = Gap(Line(transform.position, transform.position, transform.forward), Enough) >= 0f;
                        Idle(clear ? Random.Range(idleSeconds.x, idleSeconds.y) : Random.Range(0.6f, 1.6f));
                        break;
                    }
                    Vector3 way = leader ? OffEdges(to.normalized) : to.normalized;
                    var want = Quaternion.LookRotation(way, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnDegreesPerSecond * (mode == Mode.Run ? 2.5f : 1f) * dt);
                    // walk forward only once roughly facing the target: no sliding sideways
                    float facing = Mathf.Clamp01(Vector3.Dot(transform.forward, way));
                    Vector3 next = transform.position + transform.forward * speed * facing * facing * dt;
                    transform.position = Ground(leader ? KeepToMesh(next) : Clamp(next));
                    break;
                case Mode.Back:
                    Vector3 left = Flat(target - transform.position);
                    if (left.magnitude < 0.03f || Time.time >= modeUntil) Idle(Random.Range(1f, 3f));
                    else transform.position = Ground(transform.position + Vector3.ClampMagnitude(left, BackPace * dt));
                    break;
            }
        }

        // off to another spot, where there is room for it, by a way with room; else it stays a while longer
        void Wander()
        {
            // one at a time where they stand close: another on the move beside it goes first
            foreach (var o in all)
                if (o != this && o.mode != Mode.Idle && Flat(o.transform.position - transform.position).magnitude < Long + o.Long)
                {
                    modeUntil = Time.time + Random.Range(0.5f, 1.5f);
                    return;
                }
            Vector3 me = transform.position, spot = me;
            float most = Mathf.Min(WayRoom(me), 0.05f);
            // (many tries: once six goats fill the pen, few spots will do)
            for (int i = 0; i < 40 && most < Enough; i++)
            {
                // anywhere in its area; where that is full, a step or two
                Vector3 p = InArea(me, i % 2 == 0 ? Flat(RandomPointInArea() - me)
                                     : Quaternion.AngleAxis(Random.Range(-100f, 100f), Vector3.up) * transform.forward * Random.Range(Least, Mathf.Max(1f, Long)));
                if (Flat(p - me).magnitude < Least) continue;
                // (wedged along a wall, where its tail would brush it as it turned, a hen stood for good: after a while it does)
                float room = WayRoom(p, most, stuck < 5);
                if (room > most) { most = room; spot = p; }
            }
            if (spot != me) { stuck = 0; WalkTo(spot); return; }
            if (StepBack()) return;
            stuck++;
            Idle(Random.Range(idleSeconds.x, idleSeconds.y) * 0.5f);
        }

        // no way to anywhere: a few steps back, as far as there is room behind it; from there it looks again
        bool StepBack()
        {
            if (!animator || !animator.HasState(0, BackId)) return false;
            Vector3 me = transform.position, ahead = Flat(transform.forward).normalized;
            for (int i = 0; i < 8; i++)
            {
                Vector3 to = me - ahead * Random.Range(0.2f, 0.75f) * Mathf.Min(Long, 1.6f);
                if (Beyond(new Vector2(to.x, to.z)) > 0f || Gap(Line(to, me, ahead), Enough) < 0.05f || InSolid(to, ahead)) continue;
                target = to;
                mode = Mode.Back;
                modeUntil = Time.time + 2f + 1.5f * Flat(to - me).magnitude / BackPace;
                SetClipSpeed(Mathf.Clamp(BackPace / walkClipSpeed, 0.5f, 1f));
                Play(BackState);
                return true;
            }
            return false;
        }

        void WalkTo(Vector3 point)
        {
            target = point;
            mode = Mode.Walk;
            modeUntil = Time.time + 4f + 1.5f * Flat(point - transform.position).magnitude / Mathf.Max(0.1f, walkSpeed);
            SetClipSpeed(1f);
            Play(walkState);
        }

        void Idle(float seconds)
        {
            SetClipSpeed(1f);
            pace = 0f;
            mode = Mode.Idle;
            modeUntil = Time.time + seconds;
            nextIdleClip = 0f;
            if (idleStates.Length > 0) Play(idleStates[Random.Range(0, idleStates.Length)]);
        }

        // another of its idles now and then
        void IdleClips()
        {
            if (Time.time < nextIdleClip || idleStates.Length < 2) return;
            Play(idleStates[Random.Range(0, idleStates.Length)]);
            nextIdleClip = Time.time + Random.Range(idleClipSeconds.x, idleClipSeconds.y);
        }

        void SetClipSpeed(float s)
        {
            if (animator) animator.speed = s;
        }

        void Play(string state)
        {
            if (!animator || string.IsNullOrEmpty(state) || state == currentState) return;
            animator.CrossFadeInFixedTime(state, 0.35f);
            currentState = state;
        }

        // ---------- room among the others ----------

        float Long => (body.x - body.y) * transform.lossyScale.z;
        float Wide => body.z * transform.lossyScale.x;

        // its body as a line on the ground, turned along `way`: from its tail with its middle at one place to its nose
        // with it at another (the same place: standing; two: all the ground it goes over between them)
        (Vector2 tail, Vector2 nose) Line(Vector3 from, Vector3 to, Vector3 way)
        {
            float k = transform.lossyScale.z;
            Vector3 a = from + way * ((body.y + body.z) * k), b = to + way * ((body.x - body.z) * k);
            return (new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }

        // where it stands; one on its way somewhere, the ground it has yet to go over (two of them walked through one another
        // where their ways crossed)
        (Vector2 tail, Vector2 nose) Stand()
        {
            Vector3 at = transform.position, ahead = transform.forward;
            if (leader) return Line(at, at, ahead);
            if (homing)   // (it comes to its spot from the last point of the way in)
            {
                Vector3 last = Flat(target - (wayAt < wayIn.Length ? wayIn[wayIn.Length - 1] : at));
                return Line(target, target, last.sqrMagnitude > 0.01f ? last.normalized : ahead);
            }
            Vector3 to = Flat(target - at);
            if (mode == Mode.Idle || to.sqrMagnitude < 0.01f) return Line(at, at, ahead);
            return mode == Mode.Back ? Line(target, at, ahead) : Line(at, target, to.normalized);
        }

        // the gap between a line of its body and the others where they stand (below 0: into one), `most` at most
        float Gap((Vector2 tail, Vector2 nose) line, float most)
        {
            foreach (var o in all)
            {
                if (o == this) continue;
                var (tail, nose) = o.Stand();
                most = Mathf.Min(most, Between(line.tail, line.nose, tail, nose) - Wide - o.Wide);
            }
            return most;
        }

        // the least gap to the others as it turns toward a spot, walks there and stands there; below 0 too where it would
        // be in a fence or a wall standing there, or (`swing`) turning to it (looked at only where there is more room than
        // `least`)
        float WayRoom(Vector3 spot, float least = float.MinValue, bool swing = true)
        {
            Vector3 me = transform.position, way = Flat(spot - me);
            bool inOne = InSolid(me, transform.forward);
            if (way.sqrMagnitude < 0.01f) return inOne ? -1f : Gap(Line(me, me, transform.forward), Enough);
            way.Normalize();
            float turn = Vector3.SignedAngle(transform.forward, way, Vector3.up);
            Vector3 Turned(int i) => Quaternion.AngleAxis(turn * i / 3f, Vector3.up) * transform.forward;
            // (run into another: out of it by any way that ends clear)
            bool amid = Gap(Line(me, me, transform.forward), 0f) < 0f;
            float room = Gap(Line(amid ? spot : me, spot, way), Enough);
            for (int i = 1; i <= 2 && !amid; i++) room = Gap(Line(me, me, Turned(i)), room);
            if (room <= least) return room;
            bool solid = InSolid(spot, way);
            for (int i = 1; i <= 3 && !solid && !inOne && swing; i++) solid = InSolid(me, Turned(i));
            return solid ? -1f : room;
        }

        // its body, standing there turned that way, is in something solid (not the ground, another animal or a person), or
        // reaches out of its area
        bool InSolid(Vector3 at, Vector3 way)
        {
            var (tail, nose) = Line(at, at, way);
            if (Mathf.Max(Beyond(tail), Beyond(nose)) + Wide > Rim + 0.01f) return true;
            Vector3 g = Ground(at);
            var floor = under;
            if (Mathf.Abs(g.y - transform.position.y) > 0.5f + 0.3f * Flat(at - transform.position).magnitude) return true;   // up on something
            float up = g.y + Mathf.Max(Wide + 0.05f, 0.35f * body.x * transform.lossyScale.z + Wide);
            int n = Physics.OverlapCapsuleNonAlloc(new Vector3(tail.x, up, tail.y), new Vector3(nose.x, up, nose.y), Wide, touched, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = touched[i];
                if (c != floor && !(c is TerrainCollider) && !(c is CharacterController) && !c.GetComponentInParent<Livestock>() && !c.GetComponentInParent<AnimalBrain>()) return true;
            }
            return false;
        }

        // the builders strew them about: one put down in another is moved out of it before anyone sees (many tries: with
        // six goats in the pen, on the farm, a clear spot is rare)
        void Settle()
        {
            float most = InSolid(transform.position, transform.forward) ? -1f : Gap(Line(transform.position, transform.position, transform.forward), Enough);
            if (most >= 0f) return;
            Vector3 at = transform.position; Quaternion turned = transform.rotation;
            for (int i = 0; i < 300 && most < Enough; i++)
            {
                Vector3 p = RandomPointInArea(); Quaternion q = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                float room = Gap(Line(p, p, q * Vector3.forward), Enough);
                if (room > most && !InSolid(p, q * Vector3.forward)) { most = room; at = p; turned = q; }
            }
            transform.SetPositionAndRotation(Ground(at), turned);
        }

        // the shortest way between two lines on the ground (a to b, c to d); 0 where they cross
        static float Between(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float To(Vector2 p, Vector2 from, Vector2 to)
            {
                Vector2 line = to - from;
                return (p - from - line * Mathf.Clamp01(Vector2.Dot(p - from, line) / Mathf.Max(1e-6f, line.sqrMagnitude))).magnitude;
            }
            float Side(Vector2 from, Vector2 to, Vector2 p) => (to.x - from.x) * (p.y - from.y) - (to.y - from.y) * (p.x - from.x);
            if (Side(a, b, c) * Side(a, b, d) < 0f && Side(c, d, a) * Side(c, d, b) < 0f) return 0f;
            return Mathf.Min(Mathf.Min(To(a, c, d), To(b, c, d)), Mathf.Min(To(c, a, b), To(d, a, b)));
        }

        // ---------- its area and the ground ----------

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        Vector3 RandomPointInArea()
        {
            var local = new Vector3(Random.Range(-areaHalf.x, areaHalf.x), 0f, Random.Range(-areaHalf.y, areaHalf.y));
            return areaCentre + Quaternion.Euler(0f, areaYaw, 0f) * local;
        }

        // how far outside its area a point is (below 0: inside)
        float Beyond(Vector2 p)
        {
            Vector3 l = Quaternion.Euler(0f, -areaYaw, 0f) * new Vector3(p.x - areaCentre.x, 0f, p.y - areaCentre.z);
            return Mathf.Max(Mathf.Abs(l.x) - areaHalf.x, Mathf.Abs(l.z) - areaHalf.y);
        }

        // as far that way as its area goes, its nose no more than Rim beyond it
        Vector3 InArea(Vector3 from, Vector3 run)
        {
            float far = run.magnitude;
            if (far < 0.01f) return from;
            Vector3 way = run / far;
            var inv = Quaternion.Euler(0f, -areaYaw, 0f);
            Vector3 at = inv * (from - areaCentre), along = inv * way;
            float head = body.x * transform.lossyScale.z - Wide;
            void Edge(float p, float w, float half)
            {
                if (Mathf.Abs(w) < 0.01f) return;
                float room = w > 0f ? half - p : half + p;
                w = Mathf.Abs(w);
                far = Mathf.Min(far, room / w, (room + Rim - Wide) / w - head);
            }
            Edge(at.x, along.x, areaHalf.x);
            Edge(at.z, along.z, areaHalf.y);
            return from + way * Mathf.Max(0f, far);
        }

        Vector3 Clamp(Vector3 p)
        {
            var inv = Quaternion.Euler(0f, -areaYaw, 0f);
            Vector3 l = inv * (p - areaCentre);
            l.x = Mathf.Clamp(l.x, -areaHalf.x, areaHalf.x);
            l.z = Mathf.Clamp(l.z, -areaHalf.y, areaHalf.y);
            Vector3 r = areaCentre + Quaternion.Euler(0f, areaYaw, 0f) * new Vector3(l.x, 0f, l.z);
            r.y = p.y;
            return r;
        }

        // the ground under a point: not the animals', the dogs' or the hunter's own bodies, nor anything that is not solid
        Vector3 Ground(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 2f, Vector3.down, hits, 6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; Vector3 point = p;
            under = null;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (hits[i].distance >= best || c is CharacterController) continue;
                bool mine = false;
                foreach (var o in own) if (c == o) { mine = true; break; }
                if (mine || c.GetComponentInParent<Livestock>() || c.GetComponentInParent<AnimalBrain>()) continue;
                best = hits[i].distance; point = hits[i].point; under = c;
            }
            return point;
        }
    }
}
