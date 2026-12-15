using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// The calf's lead rope (owner, 2026-12-11): from its neck to the farmer's hand, sagging with its slack, or lying
    /// in the grass when nobody holds it. Drawn every frame after the animation and the cutscene have moved everyone.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    [DefaultExecutionOrder(200)]
    public sealed class LeadRope : MonoBehaviour
    {
        [Tooltip("Where it is tied: the calf's neck bone.")]
        public Transform neck;
        [Tooltip("Held: its end follows this (a point in the farmer's hand). None: it lies at looseEnd.")]
        public Transform hand;
        public Vector3 looseEnd;
        [Tooltip("The rope's length (m): the more slack between the ends, the more it sags.")]
        [SerializeField] float length = 3.2f;
        [Tooltip("However tight it is pulled, it still hangs at least this much of its span (a rope is never a rod).")]
        [SerializeField] float minSag = 0.07f;

        LineRenderer line;
        readonly Vector3[] points = new Vector3[28];
        readonly RaycastHit[] hits = new RaycastHit[4];
        float swayPhase, swing;
        Vector3 lastMid;

        void Awake()
        {
            line = GetComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = points.Length;
            swayPhase = Random.value * 6.28f;
        }

        void LateUpdate()
        {
            if (!neck || !neck.gameObject.activeInHierarchy) { line.enabled = false; return; }
            line.enabled = true;
            Vector3 a = neck.position, b = hand ? hand.position : looseEnd;
            float d = Vector3.Distance(a, b);
            float slack = Mathf.Max(0f, length - d);
            // Owner, 2026-12-14: the rope looked like a straight stick. It hangs in a curve as deep as its slack allows
            // (a rope of length L over a span d sags about sqrt(3/8 L (L - d))), never less than a little of its span;
            // what does not hang lies in the grass in a loose bend to one side, and a held rope swings a little as
            // they walk (behind the hand's movement).
            float sag = Mathf.Max(Mathf.Sqrt(0.375f * length * slack), minSag * d) + 0.02f;
            Vector3 span = b - a; span.y = 0f;
            Vector3 across = span.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, span.normalized) : Vector3.right;
            Vector3 mid = Vector3.Lerp(a, b, 0.5f);
            if (Time.deltaTime > 0f)
            {
                float moved = Vector3.Dot(mid - lastMid, across) / Time.deltaTime;
                swing = Mathf.Lerp(swing, Mathf.Clamp(-moved * 0.08f, -0.12f, 0.12f), 1f - Mathf.Exp(-3f * Time.deltaTime));
            }
            lastMid = mid;
            float bend = hand ? swing + 0.03f * Mathf.Sin(Time.time * 1.7f + swayPhase) : Mathf.Min(0.35f, 0.18f + slack * 0.12f);
            for (int i = 0; i < points.Length; i++)
            {
                float t = i / (points.Length - 1f);
                Vector3 p = Vector3.Lerp(a, b, t);
                float arch = 4f * t * (1f - t);
                p.y -= sag * arch;
                // a loose rope: an S on the ground, wider toward the free end; a held one: one gentle sideways bow
                float side = hand ? bend * arch : bend * Mathf.Sin(t * Mathf.PI * 1.6f + 0.3f) * Mathf.SmoothStep(0f, 1f, t * 2.5f);
                p += across * side;
                // never under the grass: it lies on the ground there
                int n = Physics.RaycastNonAlloc(new Vector3(p.x, p.y + 2f, p.z), Vector3.down, hits, 4f, ~0, QueryTriggerInteraction.Ignore);
                float ground = float.MinValue;
                for (int k = 0; k < n; k++) ground = Mathf.Max(ground, hits[k].point.y);
                if (ground > float.MinValue && p.y < ground + 0.015f) p.y = ground + 0.015f;
                points[i] = p;
            }
            line.SetPositions(points);
        }
    }
}
