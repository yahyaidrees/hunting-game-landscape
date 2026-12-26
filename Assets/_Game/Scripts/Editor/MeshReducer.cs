using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor
{
    /// <summary>
    /// Takes triangles out of a mesh where they show least, down to a wanted number: an edge at a time, the cheapest first
    /// (quadric error, Garland and Heckbert; the texture and the shading count as in Hoppe's metric). Made for the hands and
    /// the guns, which are the only things the hunter always has before the eyes:
    /// - the error is measured in the views it is given (the gun in moments of its animations, as the camera sees it) and as it
    ///   shows in the picture there: a slip close to the eye covers more of it. What no view shows goes first;
    /// - a point always moves onto a neighbour, so every vertex that is left is one of the original's with its own place on
    ///   the texture, its normal and its bones, and animations need nothing new;
    /// - texture seams, open edges and the borders between materials hold their line, and so does the outline in each view: the
    ///   border between what is seen and what is turned away or covered.
    /// </summary>
    public static class MeshReducer
    {
        /// <summary>One moment the mesh is seen in.</summary>
        public sealed class View
        {
            /// <summary>Each vertex in the camera's space, in metres (the camera at the origin, looking along z).</summary>
            public Vector3[] at;
            /// <summary>How much this moment counts beside the others.</summary>
            public float worth = 1f;
            /// <summary>Of each triangle (the materials' one after the other) how far this moment's picture shows it: 1 when it
            /// does, less right beside one it does, 0 when it is covered. Null: every triangle on the near side in full.</summary>
            public float[] seen;
            /// <summary>Not a camera's view but the thing itself: every side of it counts the same (a prop seen from anywhere).</summary>
            public bool allRound;
        }

        public sealed class Options
        {
            public int triangles;
            /// <summary>How much a slip of the texture counts beside a move of the surface.</summary>
            public float texture = 0.35f;
            /// <summary>A normal that is off by its whole length counts like the surface being off by this (m).</summary>
            public float shading = 0.004f;
            /// <summary>The same in a camera's view, for each metre of distance.</summary>
            public float shadingInView = 0.012f;
            /// <summary>What the pictures never show, beside what they do: enough to keep a rough shape, so that nothing opens behind it.</summary>
            public float hidden = 0.0005f;
            /// <summary>Half the view's height and width as slopes: outside of it nothing is seen.</summary>
            public float halfHeight = 0.62f, halfWidth = 1.5f;
        }

        public static int Triangles(Mesh mesh)
        {
            long n = 0;
            for (int s = 0; s < mesh.subMeshCount; s++) n += mesh.GetIndexCount(s) / 3;
            return (int)n;
        }

        /// <summary>A copy of the mesh with at most the wanted number of triangles (more only where nothing can be taken out
        /// without turning a face over). The mesh itself when it has no more than that.</summary>
        public static Mesh Reduce(Mesh source, IReadOnlyList<View> views, Options options, string name)
        {
            if (Triangles(source) <= options.triangles) return source;
            if (views == null || views.Count == 0) views = new[] { new View { at = source.vertices, allRound = true } };
            var work = new Work(source, views, options);
            work.Run();
            return work.ToMesh(name);
        }

        const float Nearest = 0.08f;   // m: closer than this counts no more

        sealed class Work
        {
            readonly Mesh source;
            readonly Options options;
            readonly IReadOnlyList<View> views;
            readonly int vertices, points, moments;
            readonly int[] point;            // vertex -> the place it stands at (one place has several vertices on a seam)
            readonly int[] first;            // place -> one of its vertices
            readonly int[] corner;           // three vertices for each triangle
            readonly int[] part;             // triangle -> submesh
            readonly int[] number;           // triangle -> its place in the source's list
            readonly bool[] gone;            // triangle
            readonly bool[] merged;          // place
            readonly int[] stamp;            // place: counts its changes, so that old entries of the heap are known
            readonly List<int>[] around;     // place -> its triangles
            int alive;

            const int Q = 10;
            readonly double[] shape;         // moment, place: the planes of the triangles round it
            const int Attributes = 5, A = 10 + 4 * Attributes + 1;
            readonly double[] look;          // vertex: texture place and normal over the surface round it
            readonly double[] worn;          // vertex: its own texture place and normal, in metres

            float[,] worth;                  // moment, triangle: what its being off costs
            // reused by Pair(), Allowed() and Move()
            readonly List<int> from = new List<int>(), to = new List<int>(), opened = new List<int>();
            readonly HashSet<int> near = new HashSet<int>();

            public Work(Mesh mesh, IReadOnlyList<View> seen, Options o)
            {
                source = mesh; views = seen; options = o;
                vertices = mesh.vertexCount;
                moments = seen.Count;
                foreach (var v in seen) if (v.at.Length != vertices) throw new ArgumentException("a view with another number of vertices");

                // one place: the same position on the same bones
                point = new int[vertices];
                var firsts = new List<int>();
                var known = new Dictionary<(Vector3Int, long), int>();
                var positions = mesh.vertices;
                var weights = mesh.boneWeights;
                float fine = Mathf.Max(1e-9f, mesh.bounds.size.magnitude * 1e-5f);
                for (int i = 0; i < vertices; i++)
                {
                    var p = positions[i] / fine;
                    long bones = 0;
                    if (weights.Length == vertices)
                    {
                        var w = weights[i];
                        bones = w.boneIndex0 + (long)Mathf.RoundToInt(w.weight0 * 50f) * 1000 + w.boneIndex1 * 100000L * (w.weight1 > 0.02f ? 1 : 0);
                    }
                    var key = (new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z)), bones);
                    if (!known.TryGetValue(key, out int at)) { at = firsts.Count; known[key] = at; firsts.Add(i); }
                    point[i] = at;
                }
                first = firsts.ToArray();
                points = first.Length;

                var corners = new List<int>(); var parts = new List<int>(); var numbers = new List<int>();
                int all = 0;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var t = mesh.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3, all++)
                    {
                        if (point[t[i]] == point[t[i + 1]] || point[t[i + 1]] == point[t[i + 2]] || point[t[i]] == point[t[i + 2]]) continue;   // no area
                        corners.Add(t[i]); corners.Add(t[i + 1]); corners.Add(t[i + 2]);
                        parts.Add(s);
                        numbers.Add(all);
                    }
                }
                foreach (var v in seen) if (v.seen != null && v.seen.Length != all) throw new ArgumentException("a view of another number of triangles");
                corner = corners.ToArray(); part = parts.ToArray(); number = numbers.ToArray();
                gone = new bool[part.Length];
                alive = part.Length;
                merged = new bool[points];
                stamp = new int[points];
                around = new List<int>[points];
                for (int i = 0; i < points; i++) around[i] = new List<int>(8);
                for (int t = 0; t < part.Length; t++) for (int k = 0; k < 3; k++) around[point[corner[t * 3 + k]]].Add(t);

                shape = new double[moments * points * Q];
                look = new double[vertices * A];
                worn = new double[vertices * Attributes];
                Measure(mesh);
            }

            // ---------- what an error costs ----------

            Vector3 At(int moment, int place) => views[moment].at[first[place]];

            void Measure(Mesh mesh)
            {
                var uv = mesh.uv; var normals = mesh.normals;
                bool textured = uv.Length == vertices, shaded = normals.Length == vertices;

                // how many metres of surface one unit of the texture covers
                double surface = 0, sheet = 0;
                for (int t = 0; t < part.Length; t++)
                {
                    int a = corner[t * 3], b = corner[t * 3 + 1], c = corner[t * 3 + 2];
                    surface += Vector3.Cross(views[0].at[b] - views[0].at[a], views[0].at[c] - views[0].at[a]).magnitude;
                    if (textured) sheet += Math.Abs((uv[b].x - uv[a].x) * (uv[c].y - uv[a].y) - (uv[c].x - uv[a].x) * (uv[b].y - uv[a].y));
                }
                float metres = sheet > 1e-9 ? (float)Math.Sqrt(surface / sheet) * options.texture : 0f;
                for (int i = 0; i < vertices; i++)
                {
                    float shade = views[0].allRound ? options.shading : options.shadingInView * Distance(views[0].at[i]);
                    if (textured) { worn[i * Attributes] = uv[i].x * metres; worn[i * Attributes + 1] = uv[i].y * metres; }
                    if (shaded) for (int k = 0; k < 3; k++) worn[i * Attributes + 2 + k] = normals[i][k] * shade;
                }

                worth = new float[moments, part.Length]; var seenIn = new float[moments, part.Length];
                for (int t = 0; t < part.Length; t++)
                {
                    int a = corner[t * 3], b = corner[t * 3 + 1], c = corner[t * 3 + 2];
                    double all = 0;
                    for (int m = 0; m < moments; m++)
                    {
                        var at = views[m].at;
                        Vector3 pa = at[a], pb = at[b], pc = at[c], n = Vector3.Cross(pb - pa, pc - pa);
                        float area = n.magnitude * 0.5f;
                        if (area < 1e-14f) continue;
                        n /= area * 2f;
                        float w = views[m].worth;
                        if (!views[m].allRound)
                        {
                            seenIn[m, t] = Seen(m, t, pa, pb, pc, n);
                            w *= InPicture(pa, pb, pc) * Mathf.Max(options.hidden, seenIn[m, t]);
                        }
                        worth[m, t] = w;
                        all += w * area;
                        double d = -Vector3.Dot(n, pa);
                        for (int k = 0; k < 3; k++) AddPlane(m, point[corner[t * 3 + k]], n, d, w * area);
                    }
                    if (all > 0) AddLook(t, all);
                }

                // the line of open edges, of texture seams and of borders between materials
                var edges = new Dictionary<long, List<int>>();
                for (int t = 0; t < part.Length; t++)
                    for (int k = 0; k < 3; k++)
                    {
                        long key = Edge(point[corner[t * 3 + k]], point[corner[t * 3 + (k + 1) % 3]]);
                        if (!edges.TryGetValue(key, out var list)) edges[key] = list = new List<int>(2);
                        list.Add(t * 3 + k);
                    }
                foreach (var list in edges.Values)
                {
                    bool plain = list.Count == 2 && part[list[0] / 3] == part[list[1] / 3];
                    if (plain)
                    {
                        int a0 = corner[list[0]], b0 = corner[Next(list[0])], b1 = corner[list[1]], a1 = corner[Next(list[1])];
                        plain = a0 == a1 && b0 == b1;
                    }
                    if (!plain) { foreach (int e in list) for (int m = 0; m < moments; m++) HoldEdge(e, m); continue; }
                    int one = list[0] / 3, other = list[1] / 3;
                    for (int m = 0; m < moments; m++)
                    {
                        if (views[m].allRound || seenIn[m, one] >= 1f == seenIn[m, other] >= 1f) continue;
                        HoldEdge(seenIn[m, one] >= 1f ? list[0] : list[1], m);
                    }
                }
            }

            static int Next(int c) => c % 3 == 2 ? c - 2 : c + 1;
            static long Edge(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

            // a plane through the edge, upright on its triangle: leaving the edge's line costs
            void HoldEdge(int c, int m)
            {
                int t = c / 3, a = corner[c], b = corner[Next(c)], o = corner[Next(Next(c))];
                if (worth[m, t] <= 0f) return;
                var at = views[m].at;
                Vector3 along = at[b] - at[a], n = Vector3.Cross(along, at[o] - at[a]), side = Vector3.Cross(n, along).normalized;
                double d = -Vector3.Dot(side, at[a]), w = worth[m, t] * along.sqrMagnitude * 0.5f;
                AddPlane(m, point[a], side, d, w);
                AddPlane(m, point[b], side, d, w);
            }

            static float Distance(Vector3 p) => Mathf.Max(Nearest, p.magnitude);

            /// <summary>What a square metre of this triangle being off by a metre costs in the picture: at twice the distance it covers a
            /// quarter as much of it and slips half as far, squared.</summary>
            static float InPicture(Vector3 a, Vector3 b, Vector3 c)
            {
                float near = Distance((a + b + c) / 3f);
                return 1f / (near * near * near * near);
            }

            float Seen(int moment, int t, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
            {
                if (views[moment].seen != null) return views[moment].seen[number[t]];
                bool In(Vector3 p) => p.z > 0.02f && Mathf.Abs(p.x) < p.z * options.halfWidth && Mathf.Abs(p.y) < p.z * options.halfHeight;
                return (In(a) || In(b) || In(c)) && Vector3.Dot(normal, a) < 0f ? 1f : 0f;
            }

            void AddPlane(int moment, int place, Vector3 n, double d, double w)
            {
                int i = (moment * points + place) * Q;
                shape[i] += w * n.x * n.x; shape[i + 1] += w * n.x * n.y; shape[i + 2] += w * n.x * n.z;
                shape[i + 3] += w * n.y * n.y; shape[i + 4] += w * n.y * n.z; shape[i + 5] += w * n.z * n.z;
                shape[i + 6] += w * n.x * d; shape[i + 7] += w * n.y * d; shape[i + 8] += w * n.z * d; shape[i + 9] += w * d * d;
            }

            static double OffPlanes(double[] q, int i, Vector3 p) =>
                q[i] * p.x * p.x + 2 * q[i + 1] * p.x * p.y + 2 * q[i + 2] * p.x * p.z + q[i + 3] * p.y * p.y + 2 * q[i + 4] * p.y * p.z + q[i + 5] * p.z * p.z
                + 2 * (q[i + 6] * p.x + q[i + 7] * p.y + q[i + 8] * p.z) + q[i + 9];

            // each attribute is a straight slope over the triangle: remembers it for the triangle's three vertices
            void AddLook(int t, double w)
            {
                int a = corner[t * 3], b = corner[t * 3 + 1], c = corner[t * 3 + 2];
                Vector3 pa = views[0].at[a], e1 = views[0].at[b] - pa, e2 = views[0].at[c] - pa;
                double d11 = Vector3.Dot(e1, e1), d12 = Vector3.Dot(e1, e2), d22 = Vector3.Dot(e2, e2), det = d11 * d22 - d12 * d12;
                if (det < 1e-22) return;
                for (int k = 0; k < Attributes; k++)
                {
                    double s0 = worn[a * Attributes + k], s1 = worn[b * Attributes + k] - s0, s2 = worn[c * Attributes + k] - s0;
                    double u = (d22 * s1 - d12 * s2) / det, v = (d11 * s2 - d12 * s1) / det;
                    double gx = u * e1.x + v * e2.x, gy = u * e1.y + v * e2.y, gz = u * e1.z + v * e2.z;
                    double d = s0 - (gx * pa.x + gy * pa.y + gz * pa.z);
                    for (int j = 0; j < 3; j++)
                    {
                        int i = corner[t * 3 + j] * A;
                        look[i] += w * gx * gx; look[i + 1] += w * gx * gy; look[i + 2] += w * gx * gz;
                        look[i + 3] += w * gy * gy; look[i + 4] += w * gy * gz; look[i + 5] += w * gz * gz;
                        look[i + 6] += w * gx * d; look[i + 7] += w * gy * d; look[i + 8] += w * gz * d; look[i + 9] += w * d * d;
                        int g = i + 10 + k * 4;
                        look[g] += w * gx; look[g + 1] += w * gy; look[g + 2] += w * gz; look[g + 3] += w * d;
                        if (k == 0) look[i + A - 1] += w;
                    }
                }
            }

            /// <summary>How far off the look round this vertex is when another vertex stands in for it.</summary>
            double OffLook(int vertex, int standIn, Vector3 p)
            {
                int i = vertex * A;
                double e = OffPlanes(look, i, p), w = look[i + A - 1];
                for (int k = 0; k < Attributes; k++)
                {
                    int g = i + 10 + k * 4;
                    double s = worn[standIn * Attributes + k];
                    e += w * s * s - 2 * s * (look[g] * p.x + look[g + 1] * p.y + look[g + 2] * p.z + look[g + 3]);
                }
                return Math.Max(0, e);
            }

            // ---------- one point onto its neighbour ----------

            int CornerAt(int t, int place)
            {
                for (int k = 0; k < 3; k++) if (point[corner[t * 3 + k]] == place) return t * 3 + k;
                return -1;
            }

            /// <summary>Which vertex of q takes over from each vertex of p: the one across their common triangles, or, off a
            /// seam, the one that looks most like it (which costs what the difference is).</summary>
            void Pair(int p, int q)
            {
                from.Clear(); to.Clear();
                foreach (int t in around[p])
                {
                    int cq = CornerAt(t, q);
                    if (cq < 0) continue;
                    int v = corner[CornerAt(t, p)];
                    if (!from.Contains(v)) { from.Add(v); to.Add(corner[cq]); }
                }
                foreach (int t in around[p])
                {
                    int v = corner[CornerAt(t, p)];
                    if (from.Contains(v)) continue;
                    int best = -1; double least = double.MaxValue;
                    foreach (int s in around[q])
                    {
                        if (part[s] != part[t]) continue;
                        int o = corner[CornerAt(s, q)];
                        double d = 0;
                        for (int k = 0; k < Attributes; k++) { double x = worn[v * Attributes + k] - worn[o * Attributes + k]; d += x * x; }
                        if (d < least) { least = d; best = o; }
                    }
                    from.Add(v); to.Add(best);
                }
            }

            double Cost(int p, int q)
            {
                double e = 0;
                for (int m = 0; m < moments; m++)
                {
                    var at = At(m, q);
                    e += Math.Max(0, OffPlanes(shape, (m * points + p) * Q, at) + OffPlanes(shape, (m * points + q) * Q, at));
                }
                Pair(p, q);
                var here = At(0, q);
                for (int i = 0; i < from.Count; i++)
                {
                    if (to[i] < 0) return double.MaxValue;
                    e += OffLook(from[i], to[i], here);
                }
                // between equals (flat ground) the short edges first: no long splinters
                float length = (At(0, p) - here).magnitude;
                return e + 1e-10 * length * length;
            }

            /// <summary>Whether p can go onto q without tearing the surface or turning a triangle over in any of the views.</summary>
            bool Allowed(int p, int q)
            {
                int shared = 0;
                near.Clear();
                foreach (int t in around[p])
                {
                    bool has = CornerAt(t, q) >= 0;
                    if (has) shared++;
                    for (int k = 0; k < 3; k++) { int o = point[corner[t * 3 + k]]; if (o != p && o != q) near.Add(o); }
                }
                if (shared == 0) return false;
                // a point on an open edge stays on it: inward it would take its triangles off like an ear
                if (shared > 1) foreach (int o in near) if (Together(p, o) == 1) return false;
                int common = 0;
                foreach (int o in near)
                    foreach (int t in around[o]) if (CornerAt(t, q) >= 0) { common++; break; }
                if (common != shared) return false;
                if (around[p].Count == shared && around[q].Count == shared) return false;   // the last of a loose piece

                int step = Math.Max(1, moments / 5);
                for (int m = 0; m < moments; m += step)
                {
                    var target = At(m, q);
                    foreach (int t in around[p])
                    {
                        if (CornerAt(t, q) >= 0) continue;
                        int c = CornerAt(t, p);
                        Vector3 a = views[m].at[corner[c]], b = views[m].at[corner[Next(c)]], d = views[m].at[corner[Next(Next(c))]];
                        Vector3 before = Vector3.Cross(b - a, d - a), after = Vector3.Cross(b - target, d - target);
                        float size = after.magnitude, was = before.magnitude;
                        if (size < 1e-12f) return false;
                        if (was > 1e-12f && Vector3.Dot(before, after) < 0.3f * was * size) return false;
                        float longest = Mathf.Max((b - target).sqrMagnitude, Mathf.Max((d - target).sqrMagnitude, (d - b).sqrMagnitude));
                        if (size < 0.03f * longest && size < 0.5f * was) return false;   // a splinter
                    }
                }
                return true;
            }

            int Together(int p, int q)
            {
                int n = 0;
                foreach (int t in around[p]) if (CornerAt(t, q) >= 0) n++;
                return n;
            }

            void Move(int p, int q)
            {
                Pair(p, q);
                opened.Clear();
                foreach (int t in around[p])
                {
                    if (CornerAt(t, q) < 0) continue;
                    for (int k = 0; k < 3; k++) { int o = point[corner[t * 3 + k]]; if (o != p && o != q && Together(p, o) == 1) opened.Add(o); }
                }
                for (int m = 0; m < moments; m++)
                {
                    int a = (m * points + q) * Q, b = (m * points + p) * Q;
                    for (int k = 0; k < Q; k++) shape[a + k] += shape[b + k];
                }
                for (int i = 0; i < from.Count; i++)
                {
                    int a = to[i] * A, b = from[i] * A;
                    for (int k = 0; k < A; k++) look[a + k] += look[b + k];
                }
                foreach (int t in around[p])
                {
                    int c = CornerAt(t, p);
                    if (CornerAt(t, q) >= 0)
                    {
                        gone[t] = true; alive--;
                        for (int k = 0; k < 3; k++) { int o = point[corner[t * 3 + k]]; if (o != p) around[o].Remove(t); }
                        continue;
                    }
                    corner[c] = to[from.IndexOf(corner[c])];
                    around[q].Add(t);
                }
                around[p].Clear();
                merged[p] = true;
                stamp[q]++;
                // the last corner of a rim is gone: what was inside is the rim now, and holds its line from here on
                for (int i = opened.Count - 1; i >= 0; i--)
                {
                    int o = opened[i], t = around[q].Find(x => CornerAt(x, o) >= 0);
                    if (Together(q, o) != 1) { opened.RemoveAt(i); continue; }
                    int c = CornerAt(t, q);
                    if (point[corner[Next(c)]] != o) c = CornerAt(t, o);
                    for (int m = 0; m < moments; m++) HoldEdge(c, m);
                    stamp[o]++;
                }
            }

            // ---------- the cheapest first ----------

            struct Entry { public double cost; public int p, q, sp, sq; }
            readonly List<Entry> heap = new List<Entry>();

            void Push(int p, int q)
            {
                double cost = Cost(p, q);
                if (cost >= double.MaxValue) return;
                heap.Add(new Entry { cost = cost, p = p, q = q, sp = stamp[p], sq = stamp[q] });
                int i = heap.Count - 1;
                while (i > 0)
                {
                    int up = (i - 1) / 2;
                    if (heap[up].cost <= heap[i].cost) break;
                    (heap[up], heap[i]) = (heap[i], heap[up]);
                    i = up;
                }
            }

            Entry Pop()
            {
                var top = heap[0];
                int last = heap.Count - 1;
                heap[0] = heap[last];
                heap.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, least = i;
                    if (l < last && heap[l].cost < heap[least].cost) least = l;
                    if (r < last && heap[r].cost < heap[least].cost) least = r;
                    if (least == i) break;
                    (heap[least], heap[i]) = (heap[i], heap[least]);
                    i = least;
                }
                return top;
            }

            public void Run()
            {
                // a second round, and more while it helps: a move that was not allowed may be once its surroundings changed
                for (int was = alive + 1; alive > options.triangles && alive < was;)
                {
                    was = alive;
                    Round();
                }
            }

            void Round()
            {
                heap.Clear();
                var pushed = new HashSet<long>();
                for (int t = 0; t < part.Length; t++)
                {
                    if (gone[t]) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int a = point[corner[t * 3 + k]], b = point[corner[t * 3 + (k + 1) % 3]];
                        if (!pushed.Add(Edge(a, b))) continue;
                        Push(a, b); Push(b, a);
                    }
                }
                var neighbours = new HashSet<int>();
                while (alive > options.triangles && heap.Count > 0)
                {
                    var e = Pop();
                    if (merged[e.p] || merged[e.q] || stamp[e.p] != e.sp || stamp[e.q] != e.sq) continue;   // from before a change
                    if (!Allowed(e.p, e.q)) continue;
                    Move(e.p, e.q);
                    neighbours.Clear();
                    foreach (int t in around[e.q]) for (int k = 0; k < 3; k++) { int o = point[corner[t * 3 + k]]; if (o != e.q) neighbours.Add(o); }
                    foreach (int o in neighbours) { Push(e.q, o); Push(o, e.q); }
                    foreach (int x in opened)
                    {
                        neighbours.Clear();
                        foreach (int t in around[x]) for (int k = 0; k < 3; k++) { int o = point[corner[t * 3 + k]]; if (o != x && o != e.q) neighbours.Add(o); }
                        foreach (int o in neighbours) { Push(x, o); Push(o, x); }
                    }
                }
            }

            public Mesh ToMesh(string name)
            {
                var used = new int[vertices];
                for (int i = 0; i < vertices; i++) used[i] = -1;
                var order = new List<int>();
                var sets = new List<int>[source.subMeshCount];
                for (int s = 0; s < sets.Length; s++) sets[s] = new List<int>();
                for (int t = 0; t < part.Length; t++)
                {
                    if (gone[t]) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int v = corner[t * 3 + k];
                        if (used[v] < 0) { used[v] = order.Count; order.Add(v); }
                        sets[part[t]].Add(used[v]);
                    }
                }
                T[] Pick<T>(T[] all)
                {
                    if (all == null || all.Length != vertices) return null;
                    var kept = new T[order.Count];
                    for (int i = 0; i < kept.Length; i++) kept[i] = all[order[i]];
                    return kept;
                }
                var mesh = new Mesh { name = name, indexFormat = order.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.vertices = Pick(source.vertices);
                var normals = Pick(source.normals); if (normals != null) mesh.normals = normals;
                var tangents = Pick(source.tangents); if (tangents != null) mesh.tangents = tangents;
                var colours = Pick(source.colors32); if (colours != null) mesh.colors32 = colours;
                for (int channel = 0; channel < 4; channel++)
                {
                    var uv = new List<Vector2>();
                    source.GetUVs(channel, uv);
                    if (uv.Count == vertices) mesh.SetUVs(channel, Pick(uv.ToArray()));
                }
                var weights = Pick(source.boneWeights);
                if (weights != null) { mesh.boneWeights = weights; mesh.bindposes = source.bindposes; }
                mesh.subMeshCount = sets.Length;
                for (int s = 0; s < sets.Length; s++) mesh.SetTriangles(sets[s], s);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
