using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Which triangles of a model a picture shows: its parts drawn into one small depth picture, as the camera at the origin
    /// sees them along +z. For <see cref="MeshReducer"/>, which may spend nothing on the far side of a gun, on the bolt inside its
    /// receiver or on what the hand covers. Pure numbers, so that moments can be worked out side by side.
    /// </summary>
    public static class DepthPicture
    {
        // the gun camera's picture on the widest phone, a little over its edge (slopes); as fine as a phone's own, for the wall
        // behind a gap of one point must count as seen
        public const int Width = 2400, Height = 1036;
        const float HalfWidth = 1.32f, HalfHeight = 0.57f;
        const float Near = 0.012f;        // m: the camera's near plane
        const float Behind = 0.0006f;     // m: this far behind another surface still counts as lying on it
        /// <summary>What touches a triangle that is seen: a little motion brings it out, and it holds the seen one's edge.</summary>
        public const float Beside = 0.35f;

        /// <summary>For each part and each of its triangles: 1 when the picture shows it, <see cref="Beside"/> when it touches one that is
        /// shown, 0 when it is covered, turned away or out of the picture.</summary>
        public static float[][] Seen(IReadOnlyList<Vector3[]> parts, IReadOnlyList<int[]> triangles)
        {
            var drawn = Drawn(parts, triangles, out var depth);
            var shown = new bool[triangles.Sum(t => t.Length / 3)];
            foreach (int t in drawn) if (t >= 0) shown[t] = true;

            var seen = new float[parts.Count][];
            int start = 0;
            for (int p = 0; p < parts.Count; p++)
            {
                var at = parts[p]; var corners = triangles[p];
                var here = seen[p] = new float[corners.Length / 3];
                var places = new HashSet<Vector3Int>();
                for (int t = 0; t < here.Length; t++)
                {
                    if (!shown[start + t] && !Glimpsed(at[corners[t * 3]], at[corners[t * 3 + 1]], at[corners[t * 3 + 2]], depth)) continue;
                    here[t] = 1f;
                    for (int k = 0; k < 3; k++) places.Add(Place(at[corners[t * 3 + k]]));
                }
                for (int t = 0; t < here.Length; t++)
                    if (here[t] == 0f && (places.Contains(Place(at[corners[t * 3]])) || places.Contains(Place(at[corners[t * 3 + 1]])) || places.Contains(Place(at[corners[t * 3 + 2]]))))
                        here[t] = Beside;
                start += here.Length;
            }
            return seen;
        }

        /// <summary>For each point of the picture the triangle it shows, counted through the parts; -1 where the background does.</summary>
        public static int[] Drawn(IReadOnlyList<Vector3[]> parts, IReadOnlyList<int[]> triangles) => Drawn(parts, triangles, out _);

        static int[] Drawn(IReadOnlyList<Vector3[]> parts, IReadOnlyList<int[]> triangles, out float[] depth)
        {
            depth = new float[Width * Height];
            var drawn = new int[Width * Height];
            for (int i = 0; i < depth.Length; i++) { depth[i] = float.MaxValue; drawn[i] = -1; }
            int count = 0;
            for (int p = 0; p < parts.Count; p++)
            {
                Draw(parts[p], triangles[p], depth, drawn, count);
                count += triangles[p].Length / 3;
            }
            return drawn;
        }

        static Vector3Int Place(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 20000f), Mathf.RoundToInt(p.y * 20000f), Mathf.RoundToInt(p.z * 20000f));

        static bool TurnedAway(Vector3 a, Vector3 b, Vector3 c) => Vector3.Dot(Vector3.Cross(b - a, c - a), a) >= 0f;

        static void Draw(Vector3[] at, int[] corners, float[] depth, int[] drawn, int start)
        {
            const float sx = Width / (2f * HalfWidth), sy = Height / (2f * HalfHeight);
            for (int i = 0; i < corners.Length; i += 3)
            {
                Vector3 a = at[corners[i]], b = at[corners[i + 1]], c = at[corners[i + 2]];
                if (a.z < Near || b.z < Near || c.z < Near || TurnedAway(a, b, c)) continue;
                float ax = (a.x / a.z + HalfWidth) * sx, ay = (a.y / a.z + HalfHeight) * sy;
                float bx = (b.x / b.z + HalfWidth) * sx, by = (b.y / b.z + HalfHeight) * sy;
                float cx = (c.x / c.z + HalfWidth) * sx, cy = (c.y / c.z + HalfHeight) * sy;
                float area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
                if (area < 1e-9f && area > -1e-9f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, Mathf.Min(bx, cx)))), x1 = Mathf.Min(Width - 1, Mathf.CeilToInt(Mathf.Max(ax, Mathf.Max(bx, cx))));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, Mathf.Min(by, cy)))), y1 = Mathf.Min(Height - 1, Mathf.CeilToInt(Mathf.Max(ay, Mathf.Max(by, cy))));
                float ia = 1f / a.z, ib = 1f / b.z, ic = 1f / c.z, per = 1f / area;
                // the corners' shares at a point change by the same amount from point to point along the row
                float ua = (by - cy) * per, ub = (cy - ay) * per;
                for (int y = y0; y <= y1; y++)
                {
                    float px = x0 + 0.5f, py = y + 0.5f;
                    float u = ((bx - px) * (cy - py) - (by - py) * (cx - px)) * per, v = ((cx - px) * (ay - py) - (cy - py) * (ax - px)) * per;
                    for (int x = x0; x <= x1; x++, u += ua, v += ub)
                    {
                        float w = 1f - u - v;
                        if (u < 0f || v < 0f || w < 0f) continue;
                        float z = 1f / (u * ia + v * ib + w * ic);
                        int k = y * Width + x;
                        if (z > 0f && z < depth[k]) { depth[k] = z; drawn[k] = start + i / 3; }
                    }
                }
            }
        }

        // a triangle too small for the picture's points: whether a corner of it, or its middle, has nothing before it
        static bool Glimpsed(Vector3 a, Vector3 b, Vector3 c, float[] depth)
        {
            if (TurnedAway(a, b, c)) return false;
            return Free(a, depth) || Free(b, depth) || Free(c, depth) || Free((a + b + c) / 3f, depth);
        }

        static bool Free(Vector3 p, float[] depth)
        {
            if (p.z < Near) return false;
            int x = Mathf.FloorToInt((p.x / p.z + HalfWidth) * (Width / (2f * HalfWidth))), y = Mathf.FloorToInt((p.y / p.z + HalfHeight) * (Height / (2f * HalfHeight)));
            return x >= 0 && y >= 0 && x < Width && y < Height && p.z <= depth[y * Width + x] + Behind;
        }
    }
}
