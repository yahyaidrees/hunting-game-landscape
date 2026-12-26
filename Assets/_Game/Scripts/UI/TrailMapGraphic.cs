using Game.Tracking;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The ink on the hunter's map: each trail as a dashed line up to the furthest sign found, and a mark at every sign
    /// that was read. North (+Z) is up. MapPanelView says which piece of ground it shows.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TrailMapGraphic : MaskableGraphic
    {
        [SerializeField] Color trailColor = new Color32(0xB4, 0x32, 0x1E, 0xFF);
        [SerializeField] Color paperColor = new Color32(0xF6, 0xEC, 0xD6, 0xC8);
        [SerializeField] Color clueColor = new Color32(0x2B, 0x21, 0x18, 0xFF);
        [SerializeField] Color clueFill = new Color32(0xE9, 0xA2, 0x3B, 0xFF);
        [SerializeField] float trailWidth = 6f;
        [SerializeField] float clueSize = 26f;
        [Tooltip("Metres drawn and left out in turn.")]
        [SerializeField] Vector2 dash = new Vector2(2.2f, 1.4f);

        Vector3 centre;
        float half = 45f;

        /// <summary>Shows the ground round <paramref name="centre"/>, <paramref name="half"/> metres to each side.</summary>
        public void Look(Vector3 centre, float half)
        {
            this.centre = centre;
            this.half = Mathf.Max(1f, half);
            SetVerticesDirty();
        }

        /// <summary>A place in the world on this graphic's rect.</summary>
        public Vector2 At(Vector3 world)
        {
            Rect r = rectTransform.rect;
            return new Vector2(r.center.x + (world.x - centre.x) / half * r.width * 0.5f, r.center.y + (world.z - centre.z) / half * r.height * 0.5f);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var sys = TrackingSystem.Active;
            if (!sys) return;
            foreach (var trail in sys.Trails)
            {
                float revealed = trail.RevealedDistance;
                if (revealed <= 0f) continue;
                Dashes(vh, trail, revealed, trailWidth + 5f, paperColor);   // light paper round the line, so it reads on dark ground
                Dashes(vh, trail, revealed, trailWidth, trailColor);
            }
            foreach (var c in sys.Clues)
            {
                if (!c.Discovered) continue;
                Vector2 at = At(c.Position);
                Disc(vh, at, clueSize * 0.5f, clueColor);
                Disc(vh, at, clueSize * 0.5f - 4.5f, clueFill);
            }
        }

        void Dashes(VertexHelper vh, Trail trail, float to, float width, Color c)
        {
            const float step = 0.6f;
            float period = Mathf.Max(0.1f, dash.x + dash.y);
            trail.Sample(0f, out Vector3 prev, out _);
            for (float d = step; d <= to + 0.001f; d += step)
            {
                trail.Sample(Mathf.Min(d, to), out Vector3 p, out _);
                if (Mathf.Repeat(d - step * 0.5f, period) < dash.x) Line(vh, At(prev), At(p), width, c);
                prev = p;
            }
        }

        static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color c)
        {
            Vector2 d = b - a;
            if (d.sqrMagnitude < 1e-4f) return;
            d.Normalize();
            a -= d * 0.7f; b += d * 0.7f;   // the pieces of one dash overlap a little, also in a bend
            Vector2 n = new Vector2(-d.y, d.x) * (width * 0.5f);
            int i = vh.currentVertCount;
            vh.AddVert(a - n, c, Vector4.zero);
            vh.AddVert(a + n, c, Vector4.zero);
            vh.AddVert(b + n, c, Vector4.zero);
            vh.AddVert(b - n, c, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        static void Disc(VertexHelper vh, Vector2 at, float radius, Color c)
        {
            const int sides = 16;
            int first = vh.currentVertCount;
            vh.AddVert(at, c, Vector4.zero);
            for (int k = 0; k < sides; k++)
            {
                float a = k * 2f * Mathf.PI / sides;
                vh.AddVert(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, c, Vector4.zero);
            }
            for (int k = 0; k < sides; k++) vh.AddTriangle(first, first + 1 + (k + 1) % sides, first + 1 + k);
        }
    }
}
