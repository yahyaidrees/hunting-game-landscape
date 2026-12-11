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
        [SerializeField] float length = 2.2f;

        LineRenderer line;
        readonly Vector3[] points = new Vector3[18];
        readonly RaycastHit[] hits = new RaycastHit[4];

        void Awake()
        {
            line = GetComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = points.Length;
        }

        void LateUpdate()
        {
            if (!neck || !neck.gameObject.activeInHierarchy) { line.enabled = false; return; }
            line.enabled = true;
            Vector3 a = neck.position, b = hand ? hand.position : looseEnd;
            float d = Vector3.Distance(a, b);
            // a parabola as deep as the slack allows (a rope of length L over a span d sags about sqrt(3/8 L (L - d)))
            float sag = Mathf.Sqrt(Mathf.Max(0f, 0.375f * length * (length - d))) + 0.02f;
            for (int i = 0; i < points.Length; i++)
            {
                float t = i / (points.Length - 1f);
                Vector3 p = Vector3.Lerp(a, b, t);
                p.y -= sag * 4f * t * (1f - t);
                // never under the grass: it lies on the ground there
                int n = Physics.RaycastNonAlloc(new Vector3(p.x, p.y + 2f, p.z), Vector3.down, hits, 4f, ~0, QueryTriggerInteraction.Ignore);
                float ground = float.MinValue;
                for (int k = 0; k < n; k++) ground = Mathf.Max(ground, hits[k].point.y);
                if (n > 0 && p.y < ground + 0.015f) p.y = ground + 0.015f;
                points[i] = p;
            }
            line.SetPositions(points);
        }
    }
}
