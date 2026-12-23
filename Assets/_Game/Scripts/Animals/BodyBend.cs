using System.Collections.Generic;
using UnityEngine;

namespace Game.Animals
{
    /// <summary>
    /// Bends a four-legged animal into its turns (2026-12-23, owner on hunt 9's opening: the fox's turning "is not good
    /// and not realistic"; it swung round like a toy on a pin, its back a plank). The clips are straight, so on a curve
    /// the chest, neck and head are turned ahead along it, the rump and tail follow where the body has been, and at a
    /// run it leans in. Its head can also be turned to something it watches, as far as its neck allows, whatever way the
    /// body goes. Added on top of the animation each frame and taken off again before the next one.
    /// Used on the puppets of hunts 9 and 10's openings (<see cref="Game.Hunt.IntroCutscene"/>), and taken off after them.
    /// </summary>
    [DefaultExecutionOrder(-50)]   // before the cutscene's own LateUpdate, which hangs the prey from its jaws
    public sealed class BodyBend : MonoBehaviour
    {
        const float MaxHead = 38f, MaxRump = 20f;      // how far a curve alone turns the head and the rump (degrees)
        const float MaxLook = 68f, LookBehind = 120f;  // how far it looks round; past LookBehind it gives up
        const float MaxLean = 16f, LeanShare = 0.55f;  // its lean at a run, against a full balance

        Transform pelvis, head;
        readonly List<Transform> spine = new List<Transform>();   // above the pelvis, the head last
        readonly List<Transform> tail = new List<Transform>();
        float[] spineAt, tailAt;    // the middle of each part, metres ahead of the root
        float pelvisAt;
        int neckFrom;               // the first of the spine's bones that turns to look (the neck's)

        // the animation's own pose under the bend, put back before the next one is written
        readonly List<Transform> touched = new List<Transform>();
        Quaternion[] rotations;
        Vector3 pelvisPosition;
        bool bent;

        Vector3 lastPosition;
        float lastYaw, curve, lean, look, lookYaw;
        bool started;

        Transform target;
        Vector3 targetPoint;
        float lookWanted;

        /// <summary>The bend on an animal (added when it has none). Null for a body it cannot read.</summary>
        public static BodyBend On(Animator animal)
        {
            if (!animal) return null;
            if (!animal.TryGetComponent<BodyBend>(out var b)) b = animal.gameObject.AddComponent<BodyBend>();
            return b;
        }

        /// <summary>Keeps its eyes on something while the body goes its own way.</summary>
        public void Look(Transform at) { target = at; lookWanted = at ? 1f : 0f; }
        public void Look(Vector3 at) { target = null; targetPoint = at; lookWanted = 1f; }
        /// <summary>Looks ahead again.</summary>
        public void LookAhead() => lookWanted = 0f;

        void Awake() => Find();

        void OnEnable() => started = false;

        void OnDisable() => Restore();

        // the skeletons differ only in their names (the fox's and the goats': "… Pelvis", "… Head", "… Tail"; the wild
        // dogs': "hips", "head", "tail_01")
        void Find()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n.StartsWith("hit_")) continue;
                if (!pelvis && (n.EndsWith("pelvis") || n == "hips")) pelvis = t;
                if (!head && (n == "head" || n.EndsWith(" head"))) head = t;
            }
            if (!pelvis || !head || !head.IsChildOf(pelvis)) { enabled = false; return; }
            for (var t = head; t && t != pelvis; t = t.parent) spine.Insert(0, t);
            // the bones that carry the hind legs turn with the rump (the goats' first back bone does)
            while (spine.Count > 2 && HasHindLeg(spine[0])) spine.RemoveAt(0);
            foreach (Transform c in pelvis)
                if (c.name.ToLowerInvariant().Contains("tail"))
                {
                    for (var t = c; t; t = NextTail(t)) tail.Add(t);
                    break;
                }

            float At(Vector3 p) => Vector3.Dot(p - transform.position, transform.forward);
            pelvisAt = Mathf.Min(-0.02f, At(pelvis.position));
            spineAt = new float[spine.Count];
            for (int i = 0; i < spine.Count; i++)
            {
                float a = At(spine[i].position), b = i + 1 < spine.Count ? At(spine[i + 1].position) : a + 0.08f;
                spineAt[i] = Mathf.Max(0f, (a + b) * 0.5f);
            }
            tailAt = new float[tail.Count];
            for (int i = 0; i < tail.Count; i++) tailAt[i] = pelvisAt - 0.06f * (i + 1) * (Length() / 0.5f);
            neckFrom = spine.FindIndex(t => t.name.ToLowerInvariant().Contains("neck"));
            if (neckFrom < 0) neckFrom = spine.Count - 1;

            touched.Add(pelvis); touched.AddRange(spine); touched.AddRange(tail);
            rotations = new Quaternion[touched.Count];
        }

        float Length() => Mathf.Max(0.3f, spineAt[spineAt.Length - 1] - pelvisAt);

        static bool HasHindLeg(Transform bone)
        {
            foreach (Transform c in bone)
            {
                string n = c.name.ToLowerInvariant();
                if (n.Contains("thigh") || n.StartsWith("rearupr")) return true;
            }
            return false;
        }

        static Transform NextTail(Transform t)
        {
            foreach (Transform c in t) if (c.name.ToLowerInvariant().Contains("tail")) return c;
            return null;
        }

        void Update() => Restore();   // (the animation is written between this and LateUpdate, unless it is off screen)

        void Restore()
        {
            if (!bent) return;
            bent = false;
            for (int i = 0; i < touched.Count; i++) if (touched[i]) touched[i].localRotation = rotations[i];
            if (pelvis) pelvis.localPosition = pelvisPosition;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt > 0f) Follow(dt);
            for (int i = 0; i < touched.Count; i++) rotations[i] = touched[i].localRotation;
            pelvisPosition = pelvis.localPosition;
            bent = true;

            Vector3 up = Vector3.up;
            // into the curve: each part turned as far as the curve has turned there (ahead of the root, or behind it)
            float rump = Mathf.Clamp(curve * pelvisAt * Mathf.Rad2Deg, -MaxRump, MaxRump);
            pelvis.rotation = Quaternion.AngleAxis(rump, up) * pelvis.rotation;
            if (Mathf.Abs(lean) > 0.05f)
            {
                var roll = Quaternion.AngleAxis(-lean, transform.forward);
                pelvis.position = transform.position + roll * (pelvis.position - transform.position);
                pelvis.rotation = roll * pelvis.rotation;
            }
            float before = rump;
            for (int i = 0; i < spine.Count; i++)
            {
                float yaw = Mathf.Clamp(curve * spineAt[i] * Mathf.Rad2Deg, -MaxHead, MaxHead);
                if (i >= neckFrom)
                {
                    // the neck and head: round toward what it watches, a share for each bone
                    float share = (i - neckFrom + 1f) / (spine.Count - neckFrom);
                    yaw = Mathf.Lerp(yaw, lookYaw, look * share);
                }
                float turn = yaw - before;
                var q = Quaternion.AngleAxis(turn, up);
                if (i == neckFrom) q *= Quaternion.AngleAxis(lean * 0.7f, transform.forward);   // the head stays level
                spine[i].rotation = q * spine[i].rotation;
                before = yaw;
            }
            before = rump;
            for (int i = 0; i < tail.Count; i++)
            {
                float yaw = Mathf.Clamp(curve * tailAt[i] * Mathf.Rad2Deg, -MaxRump * 2.2f, MaxRump * 2.2f);
                tail[i].rotation = Quaternion.AngleAxis(yaw - before, up) * tail[i].rotation;
                before = yaw;
            }
        }

        // how it goes: its curve (radians a metre, to the right positive), its lean, and where its eyes are
        void Follow(float dt)
        {
            Vector3 p = transform.position;
            float yaw = transform.eulerAngles.y;
            Vector3 moved = p - lastPosition; moved.y = 0f;
            float turned = Mathf.DeltaAngle(lastYaw, yaw);
            lastPosition = p; lastYaw = yaw;
            if (!started || moved.magnitude > 1.2f || Mathf.Abs(turned) > 50f)   // put somewhere, not walked there
            {
                started = true;
                curve = lean = 0f;
                lookYaw = LookYaw(out bool sees);
                look = lookWanted > 0f && sees ? 1f : 0f;
                return;
            }
            float speed = moved.magnitude / dt, rate = turned * Mathf.Deg2Rad / dt;
            float most = MaxHead * Mathf.Deg2Rad / Mathf.Max(0.1f, spineAt[spineAt.Length - 1]);
            float want = Mathf.Clamp(rate / Mathf.Max(speed, 0.45f), -most, most);
            curve = Mathf.Lerp(curve, want, 1f - Mathf.Exp(-dt / 0.13f));
            float wantLean = Mathf.Clamp(Mathf.Atan(speed * speed * curve / 9.81f) * Mathf.Rad2Deg * LeanShare, -MaxLean, MaxLean);
            lean = Mathf.Lerp(lean, wantLean, 1f - Mathf.Exp(-dt / 0.15f));
            float to = LookYaw(out bool visible);
            lookYaw = Mathf.Lerp(lookYaw, to, 1f - Mathf.Exp(-dt / 0.12f));
            look = Mathf.MoveTowards(look, visible ? lookWanted : 0f, dt / 0.35f);
        }

        float LookYaw(out bool visible)
        {
            visible = false;
            if (lookWanted <= 0f && look <= 0f) return 0f;
            Vector3 to = (target ? target.position : targetPoint) - transform.position; to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return 0f;
            float a = Vector3.SignedAngle(transform.forward, to, Vector3.up);
            visible = Mathf.Abs(a) < LookBehind;
            return Mathf.Clamp(a, -MaxLook, MaxLook);
        }
    }
}
