using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.Animals;
using Game.Hunt;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor
{
    /// <summary>
    /// What the openings and rescues of hunts 3 to 5 need on the farm (owner, 2026-12-11): a hen house with a wire run
    /// for the fox's hen, a pond by the paddock for the jackal's lamb (the bucket on its bank), and, for the cutscenes,
    /// the three openings' predators and prey as puppets, the dirt the jackal digs up, the farmhouse door, the bucket
    /// the farmer carries and the calf's lead rope. Positions are spawn-relative, like the rest of the farm.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        // ---------- layout ----------

        static readonly Vector2 HenHouseAt = new Vector2(15.9f, 14.6f);
        const float HenHouseYaw = 90f;                                    // its door and ramp east, into the run
        static readonly Vector2 RunMin = new Vector2(15f, 12f), RunMax = new Vector2(19.8f, 16.4f);
        const float RunGateWest = 17.3f, RunGateEast = 18.3f;            // the gate in the south side
        const float RunHeight = 1.15f;
        static readonly Vector2 HenArea = new Vector2(18.0f, 13.9f), HenAreaHalf = new Vector2(1.4f, 1.5f);
        static readonly Vector2 HenGateOutside = new Vector2(17.8f, 10.6f);   // where he walks in from with the hen
        static readonly Vector2 HenSetDown = new Vector2(17.8f, 12.9f);       // inside the gate; the other hens beyond it

        static readonly Vector2 PondAt = new Vector2(6f, -7f), PondRadii = new Vector2(2.6f, 1.7f);   // on the shallow-water zone
        const float PondLift = 0.025f;                                    // the water above the (flat) ground
        static readonly Vector2 PondBucketAt = new Vector2(3.3f, -8.9f);  // on the south-west bank
        static readonly Vector2 PondReturnAt = new Vector2(2.8f, -9.5f);

        static readonly Vector2 CalfDownAt = new Vector2(-2f, -10f);      // where the calf goes down on the way home
        static readonly Vector2 CalfReturnAt = new Vector2(-0.6f, -8.6f);
        static readonly Vector2 CalfPaddockAt = new Vector2(17f, -7f);    // inside the open gate: by its mother

        // the farmhouse door, on its north-north-west side (measured on the cottage, 2026-12-11)
        static readonly Vector2 HouseDoorAt = new Vector2(23.62f, 18.62f);
        static readonly Vector2 HouseDoorOut = new Vector2(-0.34f, 0.94f);

        // ---------- the hen house and its run (with the farm) ----------

        static void BuildHenRun(Transform farm, Transform col, System.Func<Vector2, Vector3> W, Quaternion rot, FarmMats mats, StringBuilder log)
        {
            var run = new GameObject("HenRun").transform;
            run.SetParent(farm, false);

            var coop = AssetDatabase.LoadAssetAtPath<GameObject>(MeshyPropBuilder.HenHousePrefab);
            if (!coop) coop = MeshyPropBuilder.HenHouse();
            if (coop)
            {
                var hh = (GameObject)PrefabUtility.InstantiatePrefab(coop, farm.gameObject.scene);
                hh.transform.SetParent(run, true);
                hh.transform.SetPositionAndRotation(W(HenHouseAt), rot * Quaternion.Euler(0f, HenHouseYaw, 0f));
            }
            else log.AppendLine("WARNING: no hen house prefab (Game/Props/Build Bucket and Hen House)");

            // the fence line: from the gate's east post round to its west post (the gate is the gap between them)
            var corners = new[] { new Vector2(RunGateEast, RunMin.y), new Vector2(RunMax.x, RunMin.y), RunMax, new Vector2(RunMin.x, RunMax.y),
                                  RunMin, new Vector2(RunGateWest, RunMin.y) };
            var posts = new List<Vector2>();
            for (int i = 0; i < corners.Length - 1; i++)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(corners[i], corners[i + 1]) / 1.5f));
                for (int k = 0; k < n; k++) posts.Add(Vector2.Lerp(corners[i], corners[i + 1], k / (float)n));
            }
            posts.Add(corners[corners.Length - 1]);
            // the fox's way in: the wire pushed up at the north-east corner (the openings send it under there)
            float Lift(Vector2 p)
            {
                float east = Mathf.InverseLerp(RunMax.x - 1.5f, RunMax.x, p.x), north = Mathf.InverseLerp(RunMax.y - 1.5f, RunMax.y, p.y);
                return Mathf.Lerp(0.02f, 0.21f, Mathf.Min(east, north));
            }
            Vector3 L(Vector2 p) => farm.InverseTransformPoint(W(p));

            var m = new FarmMesh();
            var rng = new System.Random(401);
            var wire = new WireMesh();
            for (int i = 0; i < posts.Count; i++)
            {
                Vector3 p = L(posts[i]);
                m.Log(p - Vector3.up * 0.15f, p + Vector3.up * (RunHeight + 0.05f), 0.055f, 0.045f, 6, rng, 1.2f, false, true);
                if (i == posts.Count - 1) break;
                Vector3 q = L(posts[i + 1]);
                Vector3 dir = (q - p).normalized;
                m.Rail(p + Vector3.up * RunHeight - dir * 0.03f, q + Vector3.up * RunHeight + dir * 0.03f, 0.06f, rng);
                wire.Panel(p, q, Lift(posts[i]), Lift(posts[i + 1]), RunHeight - 0.03f);
            }
            // the gate, swung out, south
            {
                Vector3 hinge = L(new Vector2(RunGateWest, RunMin.y));
                Vector3 leaf = Quaternion.Inverse(farm.rotation) * rot * Quaternion.Euler(0f, 100f, 0f) * Vector3.right * (RunGateEast - RunGateWest - 0.08f);
                Vector3 a = hinge + leaf.normalized * 0.05f, b = hinge + leaf;
                m.Rail(a + Vector3.up * 0.1f, b + Vector3.up * 0.1f, 0.05f, rng);
                m.Rail(a + Vector3.up * (RunHeight - 0.1f), b + Vector3.up * (RunHeight - 0.1f), 0.05f, rng);
                m.Rail(b + Vector3.up * 0.08f, b + Vector3.up * (RunHeight - 0.08f), 0.05f, rng);
                m.Rail(a + Vector3.up * 0.12f, b + Vector3.up * (RunHeight - 0.12f), 0.045f, rng);   // the brace
                wire.Panel(a, b, 0.1f, 0.1f, RunHeight - 0.1f);
            }
            m.Build("Farm_HenRun", run, mats);
            wire.Build("Farm_HenRunWire", run, EnsureWireMaterial(log));

            // colliders: the four sides, the gate open
            void Side(Vector2 a, Vector2 b)
            {
                Vector3 pa = L(a), pb = L(b), d = pb - pa; d.y = 0f;
                SolidBox(col, "HenRunSide", (pa + pb) * 0.5f + Vector3.up * RunHeight * 0.5f, Quaternion.LookRotation(d), new Vector3(0.1f, RunHeight, d.magnitude));
            }
            Side(new Vector2(RunGateEast, RunMin.y), new Vector2(RunMax.x, RunMin.y));
            Side(new Vector2(RunMax.x, RunMin.y), RunMax);
            Side(RunMax, new Vector2(RunMin.x, RunMax.y));
            Side(new Vector2(RunMin.x, RunMax.y), RunMin);
            Side(RunMin, new Vector2(RunGateWest, RunMin.y));
            log.AppendLine($"farm: hen house and wire run ({posts.Count} posts, gate open to the south, the wire pushed up at the north-east corner)");
        }

        /// <summary>Chicken wire: upright panels between posts, double-sided, alpha-tested.</summary>
        sealed class WireMesh
        {
            const float TileW = 0.10f, TileH = 0.0867f;   // two 5 cm cells across the texture
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector3> n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> t = new List<int>();
            float along;

            public void Panel(Vector3 a, Vector3 b, float bottomA, float bottomB, float top)
            {
                Vector3 d = b - a; d.y = 0f;
                float len = d.magnitude;
                // lit as if facing up: fine wire catches the light from above from either side (with sideways normals,
                // the run's shaded sides drew as dark sheets from inside it)
                Vector3 normal = Vector3.up;
                int i = v.Count;
                v.Add(a + Vector3.up * bottomA); v.Add(b + Vector3.up * bottomB); v.Add(b + Vector3.up * top); v.Add(a + Vector3.up * top);
                for (int k = 0; k < 4; k++) n.Add(normal);
                uv.Add(new Vector2(along / TileW, bottomA / TileH)); uv.Add(new Vector2((along + len) / TileW, bottomB / TileH));
                uv.Add(new Vector2((along + len) / TileW, top / TileH)); uv.Add(new Vector2(along / TileW, top / TileH));
                t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                along += len;
            }

            public void Build(string assetName, Transform parent, Material mat)
            {
                var mesh = new Mesh { name = assetName };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
                mesh.RecalculateTangents(); mesh.RecalculateBounds();
                string path = $"{FarmMeshDir}/{assetName}.asset";
                var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (saved) { EditorUtility.CopySerialized(mesh, saved); saved.name = assetName; Object.DestroyImmediate(mesh); mesh = saved; EditorUtility.SetDirty(saved); }
                else AssetDatabase.CreateAsset(mesh, path);
                var go = new GameObject(assetName);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;   // fine wire: its shadow is noise at this size
            }
        }

        // Galvanised hexagonal wire: a tiling texture of hexagons with vertical sides, cut out by alpha (its mip
        // levels keep the wire's coverage, so it does not thin away with distance), lit from both sides.
        static Material EnsureWireMaterial(StringBuilder log)
        {
            string texPath = $"{FarmTexDir}/T_Farm_ChickenWire.png";
            if (!File.Exists(texPath))
            {
                const int Wd = 128, Ht = 111;
                const float r = 32f;                                 // a hexagon's inner radius, in pixels
                float R = r / 0.8660254f, row = 1.5f * R;
                var px = new Color32[Wd * Ht];
                for (int y = 0; y < Ht; y++)
                for (int x = 0; x < Wd; x++)
                {
                    float best = float.MaxValue;
                    int j0 = Mathf.FloorToInt(y / row);
                    for (int j = j0 - 1; j <= j0 + 2; j++)
                    {
                        float cy = j * row, off = ((j % 2) + 2) % 2 == 1 ? r : 0f;
                        int i0 = Mathf.FloorToInt((x - off) / (2f * r));
                        for (int i = i0 - 1; i <= i0 + 2; i++)
                        {
                            float dx = Mathf.Abs(x + 0.5f - (i * 2f * r + off)), dy = Mathf.Abs(y + 0.5f - cy);
                            best = Mathf.Min(best, Mathf.Max(dx, 0.5f * dx + 0.8660254f * dy));
                        }
                    }
                    float edge = r - best;                           // distance in from the hexagon's side
                    byte a = (byte)(Mathf.Clamp01(1.6f - edge / 1.4f) * 255f);
                    byte g = (byte)(185 + (x * 7 + y * 13) % 30);
                    px[y * Wd + x] = new Color32(g, g, (byte)(g - 6), a);
                }
                var tex = new Texture2D(Wd, Ht, TextureFormat.RGBA32, false);
                tex.SetPixels32(px); tex.Apply();
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
            }
            // Plain mips: far off, the averaged wire falls under the cut-off and fades out, as real chicken wire does;
            // keeping its coverage instead filled every panel in as a solid grey-blue sheet (play test, 2026-12-11).
            var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
            if (ti && (ti.mipMapsPreserveCoverage || !ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Repeat))
            {
                ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.mipMapsPreserveCoverage = false;
                ti.wrapMode = TextureWrapMode.Repeat; ti.maxTextureSize = 128;
                ti.SaveAndReimport();
            }
            string matPath = $"{FarmMatDir}/M_Farm_ChickenWire.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_Farm_ChickenWire" }; AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", new Color(0.72f, 0.73f, 0.72f));
            mat.SetFloat("_Metallic", 0.3f); mat.SetFloat("_Smoothness", 0.25f);
            mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cutoff", 0.5f); mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f); mat.doubleSidedGI = true;
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------- the pond (with the farm) ----------

        static void BuildPond(Transform farm, System.Func<Vector2, Vector3> W, Quaternion rot, StringBuilder log)
        {
            var pond = new GameObject("Pond").transform;
            pond.SetParent(farm, false);
            Vector3 centre = W(PondAt);
            float surface = centre.y + PondLift;
            float Shore(float a) => 1f + 0.06f * Mathf.Sin(3f * a + 1f) + 0.04f * Mathf.Sin(5f * a + 2f);
            Vector3 Rim(float a, float k) => new Vector3(centre.x, surface, centre.z) + rot * new Vector3(Mathf.Cos(a) * PondRadii.x, 0f, Mathf.Sin(a) * PondRadii.y) * (Shore(a) * k);

            // the water: a fan over the hollow, dark in the middle, shallow and muddy at the edge
            const int Seg = 48;
            var v = new List<Vector3> { pond.InverseTransformPoint(new Vector3(centre.x, surface, centre.z)) };
            var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var tris = new List<int>();
            for (int s = 0; s <= Seg; s++)
            {
                float a = s / (float)Seg * Mathf.PI * 2f;
                v.Add(pond.InverseTransformPoint(Rim(a, 1f)));
                uv.Add(new Vector2(0.5f + 0.5f * Mathf.Cos(a), 0.5f + 0.5f * Mathf.Sin(a)));
                if (s > 0) tris.AddRange(new[] { 0, s + 1, s });
            }
            var mesh = new Mesh { name = "Farm_Pond" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.SetNormals(Enumerable.Repeat(Vector3.up, v.Count).ToList());
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            string path = $"{FarmMeshDir}/Farm_Pond.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved) { EditorUtility.CopySerialized(mesh, saved); saved.name = mesh.name; Object.DestroyImmediate(mesh); mesh = saved; EditorUtility.SetDirty(saved); }
            else AssetDatabase.CreateAsset(mesh, path);
            var water = new GameObject("Water");
            water.transform.SetParent(pond, false);
            water.AddComponent<MeshFilter>().sharedMesh = mesh;
            var wr = water.AddComponent<MeshRenderer>();
            wr.sharedMaterial = EnsurePondMaterial();
            wr.shadowCastingMode = ShadowCastingMode.Off;

            // stones along the bank, sunk into the mud, and reeds on the north side; the bucket's side kept clear
            Vector3 toBucket = W(PondBucketAt) - centre; toBucket.y = 0f;
            float bucketAngle = Mathf.Atan2(Vector3.Dot(toBucket, rot * Vector3.forward) / PondRadii.y, Vector3.Dot(toBucket, rot * Vector3.right) / PondRadii.x);
            var rng = new System.Random(511);
            var rockMeshes = new[] { "B", "D" }.Select(k => (AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/_Game/Art/Environment/AlpineEnv/Generated/AL_Rock{k}_LOD1.asset"),
                                                              AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Art/Environment/AlpineEnv/Materials/AL_Rock{k}.mat"))).ToArray();
            int stones = 0;
            for (int s = 0; s < 14; s++)
            {
                float a = s / 14f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.25f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, bucketAngle * Mathf.Rad2Deg)) < 40f) continue;   // his way to the water
                var (rm, rmat) = rockMeshes[rng.Next(rockMeshes.Length)];
                if (!rm) continue;
                var st = new GameObject("Stone").transform;
                st.SetParent(pond, false);
                float scale = 0.05f + (float)rng.NextDouble() * 0.05f;
                st.localScale = Vector3.one * scale;
                Vector3 at = Rim(a, 1.04f + (float)rng.NextDouble() * 0.08f);
                st.SetPositionAndRotation(new Vector3(at.x, centre.y - rm.bounds.min.y * scale - rm.bounds.size.y * scale * 0.35f, at.z),
                                          Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                st.gameObject.AddComponent<MeshFilter>().sharedMesh = rm;
                st.gameObject.AddComponent<MeshRenderer>().sharedMaterial = rmat;
                stones++;
            }
            BuildReeds(pond, centre, Rim, log);

            // the bucket on the bank, where the farmer fills it (the jackal's hunt)
            var bucketPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MeshyPropBuilder.BucketPrefab);
            if (!bucketPrefab) bucketPrefab = MeshyPropBuilder.Bucket();
            if (bucketPrefab)
            {
                var b = (GameObject)PrefabUtility.InstantiatePrefab(bucketPrefab, farm.gameObject.scene);
                b.name = "PondBucket";
                b.transform.SetParent(pond, true);
                b.transform.SetPositionAndRotation(W(PondBucketAt), rot * Quaternion.Euler(0f, 35f, 0f));
            }
            // the bank where he dips it: just inside the water's edge on the bucket's side, facing the middle
            Vector3 dir = toBucket.normalized;
            float k = 1f / Mathf.Sqrt(Mathf.Pow(Vector3.Dot(dir, rot * Vector3.right) / PondRadii.x, 2f) + Mathf.Pow(Vector3.Dot(dir, rot * Vector3.forward) / PondRadii.y, 2f));
            var dip = new GameObject("PondDipSpot").transform;
            dip.SetParent(pond, false);
            Vector3 edge = centre + dir * k * 0.88f;
            dip.SetPositionAndRotation(new Vector3(edge.x, surface, edge.z), Quaternion.LookRotation(-dir));
            var ret = new GameObject("PondReturnSpot").transform;
            ret.SetParent(pond, false);
            Vector3 toLamb = W(JackalPath[JackalPath.Length - 1]) - W(PondReturnAt); toLamb.y = 0f;
            ret.SetPositionAndRotation(W(PondReturnAt), Quaternion.LookRotation(toLamb));
            log.AppendLine($"farm: pond {PondRadii.x * 2f:0.0} x {PondRadii.y * 2f:0.0} m by the paddock, {stones} stones, reeds, the bucket on its bank");
        }

        static Material EnsurePondMaterial()
        {
            string texPath = $"{FarmTexDir}/T_Farm_PondDepth.png";
            if (!File.Exists(texPath))
            {
                const int N = 128;
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, w = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + w * w);
                    float shallow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1.02f, d));
                    px[y * N + x] = Color.Lerp(new Color(0.05f, 0.08f, 0.07f), new Color(0.24f, 0.22f, 0.15f), shallow);
                }
                var t = new Texture2D(N, N, TextureFormat.RGB24, false);
                t.SetPixels(px); t.Apply();
                File.WriteAllBytes(texPath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(texPath);
                var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
                ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 128;
                ti.SaveAndReimport();
            }
            string matPath = $"{FarmMatDir}/M_Farm_Pond.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_Farm_Pond" }; AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.93f); mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_EnvironmentReflections", 1f); mat.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");   // the sky in it
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // three clumps of reeds on the pond's north bank: thin tapering stems, one mesh
        static void BuildReeds(Transform pond, Vector3 centre, System.Func<float, float, Vector3> rim, StringBuilder log)
        {
            var rng = new System.Random(523);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            foreach (float a0 in new[] { 1.25f, 1.75f, 2.35f })
            {
                Vector3 c = rim(a0, 1.02f);
                for (int s = 0; s < 11; s++)
                {
                    Vector3 foot = c + new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 0.45f;
                    foot.y = centre.y - 0.05f;
                    float h = 0.6f + (float)rng.NextDouble() * 0.55f;
                    Vector3 lean = new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 0.35f;
                    Vector3 tip = foot + Vector3.up * h + lean;
                    Vector3 axis = (tip - foot).normalized, x = Vector3.Cross(axis, Vector3.right).normalized, z = Vector3.Cross(axis, x);
                    float r = 0.007f + (float)rng.NextDouble() * 0.004f;
                    int i0 = v.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        float ang = k * Mathf.PI * 0.5f;
                        Vector3 d = x * Mathf.Cos(ang) + z * Mathf.Sin(ang);
                        v.Add(pond.InverseTransformPoint(foot + d * r)); n.Add(d);
                    }
                    v.Add(pond.InverseTransformPoint(tip)); n.Add(axis);
                    for (int k = 0; k < 4; k++) t.AddRange(new[] { i0 + k, i0 + 4, i0 + (k + 1) % 4 });
                }
            }
            var mesh = new Mesh { name = "Farm_PondReeds" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
            string path = $"{FarmMeshDir}/Farm_PondReeds.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved) { EditorUtility.CopySerialized(mesh, saved); saved.name = mesh.name; Object.DestroyImmediate(mesh); mesh = saved; EditorUtility.SetDirty(saved); }
            else AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject("Reeds");
            go.transform.SetParent(pond, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = LitMaterial("GB_Reed", new Color(0.46f, 0.47f, 0.25f), log);
        }

        // ---------- the openings' cast and the rescues' props (with the intro) ----------

        static void BuildStoryCast(Transform intro, IntroCutscene cutscene, Animator farmer, System.Func<Vector2, Vector3> W, Quaternion rot, StringBuilder log)
        {
            GameObject P(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Transform Bone(GameObject g, string n) => g.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);
            var so = new SerializedObject(cutscene);

            void Cast(string field, string predatorPath, string headBone, float runClip, string preyPath, float preyScale, string neck, string[] legs, string name)
            {
                var pred = Puppet(P(predatorPath), name + "_Predator", intro);
                var prey = Puppet(P(preyPath), name + "_Prey", intro);
                prey.transform.localScale = Vector3.one * preyScale;
                var bite = BitePoint(pred, headBone, log);
                so.FindProperty(field + ".predator").objectReferenceValue = pred.GetComponentInChildren<Animator>();
                so.FindProperty(field + ".bite").objectReferenceValue = bite;
                so.FindProperty(field + ".runClipSpeed").floatValue = runClip;
                so.FindProperty(field + ".prey").objectReferenceValue = prey.GetComponentInChildren<Animator>();
                so.FindProperty(field + ".preyNeck").objectReferenceValue = Bone(prey, neck);
                SetArray(so.FindProperty(field + ".preyLegs"), legs.Select(l => (Object)Bone(prey, l)).Where(l => l).ToArray());
                // hidden by the animator's object: the openings show and hide those (the fox's sits on a child)
                pred.GetComponentInChildren<Animator>().gameObject.SetActive(false);
                prey.GetComponentInChildren<Animator>().gameObject.SetActive(false);
            }
            Cast("foxCast", "Assets/_Game/Prefabs/Animals/Fox.prefab", "Fox_ Head", 2.615f * 1.05f, "Assets/_Game/Prefabs/Animals/Livestock/Chicken.prefab", 1f,
                 "CHICKEN_ Neck", new[] { "CHICKEN_ L Thigh", "CHICKEN_ R Thigh" }, "FoxOpening");
            Cast("jackalCast", "Assets/_Game/Prefabs/Animals/Jackal.prefab", "head", 5f * 1.1f, "Assets/_Game/Prefabs/Animals/Livestock/Sheep.prefab", LambScale,
                 "SHEEP_ Neck1", new[] { "SHEEP_ L Thigh", "SHEEP_ R Thigh", "SHEEP_ L UpperArm", "SHEEP_ R UpperArm" }, "JackalOpening");
            Cast("wolfCast", "Assets/_Game/Prefabs/Animals/Wolf.prefab", "Jaw", 5.625f, "Assets/_Game/Prefabs/Animals/Livestock/Cow.prefab", 0.5f,
                 "COW_ Neck1", new[] { "COW_ L Thigh", "COW_ R Thigh", "COW_ L UpperArm", "COW_ R UpperArm" }, "WolfOpening");

            // the jackal's digging: earth thrown up behind its paws
            var dirt = new GameObject("DigDirt");
            dirt.transform.SetParent(intro, false);
            dirt.transform.rotation = Quaternion.Euler(-70f, 0f, 0f);
            var ps = dirt.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true; main.playOnAwake = false; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);   // clods, readable at night
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.16f, 0.12f, 0.08f), new Color(0.24f, 0.18f, 0.12f));
            main.gravityModifier = 1.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            var em = ps.emission; em.rateOverTime = 110f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 30f; sh.radius = 0.08f;
            var pr = dirt.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = EnsureDirtMaterial();
            pr.shadowCastingMode = ShadowCastingMode.Off;
            dirt.SetActive(false);

            // the farmhouse door, its threshold, facing out
            var door = new GameObject("HouseDoor").transform;
            door.SetParent(intro, false);
            Vector3 doorOut = rot * new Vector3(HouseDoorOut.x, 0f, HouseDoorOut.y);
            door.SetPositionAndRotation(W(HouseDoorAt) + doorOut * 0.15f, Quaternion.LookRotation(doorOut));

            // the bucket he carries: a copy of the pond's, with water in it once it is filled
            Transform storyBucket = null; GameObject bucketWater = null;
            var bucketPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MeshyPropBuilder.BucketPrefab);
            if (bucketPrefab)
            {
                var b = (GameObject)PrefabUtility.InstantiatePrefab(bucketPrefab, intro.gameObject.scene);
                b.name = "StoryBucket";
                b.transform.SetParent(intro, false);
                Primitive(PrimitiveType.Cylinder, b.transform, "Water", new Vector3(0f, MeshyPropBuilder.BucketHeight * 0.74f, 0f), Quaternion.identity,
                          new Vector3(0.33f, 0.004f, 0.33f), EnsurePondMaterial());
                bucketWater = b.transform.Find("Water").gameObject;
                bucketWater.SetActive(false);
                storyBucket = b.transform;
                b.SetActive(false);
            }

            // a point in the farmer's right palm (the rope's end when he holds it)
            var hand = farmer.GetBoneTransform(HumanBodyBones.RightHand);
            var index = farmer.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var grip = new GameObject("Grip").transform;
            grip.SetParent(hand, false);
            grip.position = index ? Vector3.Lerp(hand.position, index.position, 0.55f) : hand.position;

            // the lamb's drink: how far ahead of its feet its mouth reaches with its head down to graze
            var lamb = Puppet(P("Assets/_Game/Prefabs/Animals/Livestock/Sheep.prefab"), "LambMeasure", intro);
            float graze = ReachInClip(lamb, "Graze") * LambScale;
            Object.DestroyImmediate(lamb);

            AudioClip Clip(string p) => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/" + p);
            foreach (var (field, p) in new[] {
                ("henPanic", "Livestock/HEN_Panic_01.mp3"), ("henSquawk", "Livestock/HEN_Squawk_01.mp3"), ("henCluck", "Livestock/HEN_Cluck_01.mp3"),
                ("doorBang", "Farm/SFX_DoorBang_01.mp3"), ("jackalCall", "Animals/Jackal/JACKAL_Yips_01.mp3"), ("dig", "Animals/Jackal/JACKAL_Dig_01.mp3"),
                ("calfBawl", "Livestock/CALF_Bawl_01.mp3"), ("herdPanic", "Livestock/HERD_Panic_01.mp3"), ("cowMoo", "Livestock/COW_Moo_01.mp3") })
                so.FindProperty("openingSounds." + field).objectReferenceValue = Clip(p);
            foreach (var (field, p) in new[] {
                ("bucketDip", "Farm/SFX_BucketDip_01.mp3"), ("bucketDown", "Farm/SFX_BucketDown_01.mp3"),
                ("lambDrink", "Livestock/SHEEP_Drink_01.mp3"), ("calfMoo", "Livestock/CALF_Moo_01.mp3") })
                so.FindProperty("rescueSounds." + field).objectReferenceValue = Clip(p);
            so.FindProperty("digDirt").objectReferenceValue = ps;
            so.FindProperty("houseDoor").objectReferenceValue = door;
            so.FindProperty("storyBucket").objectReferenceValue = storyBucket;
            so.FindProperty("bucketWater").objectReferenceValue = bucketWater;
            so.FindProperty("bucketGrip").floatValue = MeshyPropBuilder.BucketHeight - 0.03f;
            so.FindProperty("farmerGrip").objectReferenceValue = grip;
            so.FindProperty("lambDrinkReach").floatValue = graze + 0.04f;   // the bucket's near half under its muzzle
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"story cast: fox and hen, jackal and lamb, wolf and calf; dig dirt, house door, the bucket (lamb drinks {graze:0.00} m ahead)");
        }

        // where the predator's teeth close on its prey: just behind the front of its muzzle, on the head (or jaw) bone
        static Transform BitePoint(GameObject animal, string boneName, StringBuilder log)
        {
            var bone = animal.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == boneName);
            if (!bone) { log.AppendLine($"WARNING: {animal.name}: no bone {boneName}"); return null; }
            var anim = animal.GetComponentInChildren<Animator>();
            var clips = anim && anim.runtimeAnimatorController ? anim.runtimeAnimatorController.animationClips : new AnimationClip[0];
            var idle = clips.FirstOrDefault(c => c.name.Contains("Idle")) ?? clips.FirstOrDefault();
            if (idle) idle.SampleAnimation(anim.gameObject, 0f);
            // the muzzle's tip: the skin furthest forward near the head
            Vector3 fwd = animal.transform.forward, tip = bone.position;
            float best = float.MinValue;
            foreach (var smr in animal.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.name.Contains("LOD") && !smr.name.Contains("LOD0")) continue;
                var m = new Mesh();
                smr.BakeMesh(m, true);
                foreach (var v in m.vertices)
                {
                    Vector3 w = smr.transform.TransformPoint(v);
                    if ((w - bone.position).magnitude > 0.35f) continue;
                    float f = Vector3.Dot(w, fwd);
                    if (f > best) { best = f; tip = w; }
                }
                Object.DestroyImmediate(m);
            }
            var bite = new GameObject("BitePoint").transform;
            bite.SetParent(bone, false);
            // a little back from the tip toward the head, a little down: between the teeth
            bite.position = Vector3.Lerp(tip, bone.position, 0.22f) - Vector3.up * 0.02f;
            return bite;
        }

        // how far ahead of its feet an animal's mouth reaches at the lowest of a clip (the model's own units)
        static float ReachInClip(GameObject animal, string clipPart)
        {
            var anim = animal.GetComponentInChildren<Animator>();
            var clips = anim && anim.runtimeAnimatorController ? anim.runtimeAnimatorController.animationClips : new AnimationClip[0];
            var clip = clips.FirstOrDefault(c => c.name.Contains(clipPart));
            if (!clip) return 0.6f;
            float best = 0.2f;
            foreach (float at in new[] { 0.3f, 0.5f })
            {
                clip.SampleAnimation(anim.gameObject, clip.length * at);
                foreach (var smr in animal.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (smr.name.Contains("LOD") && !smr.name.Contains("LOD0")) continue;
                    var m = new Mesh();
                    smr.BakeMesh(m, true);
                    foreach (var v in m.vertices)
                    {
                        var l = animal.transform.InverseTransformPoint(smr.transform.TransformPoint(v));
                        if (l.y < 0.3f && l.z > best) best = l.z;
                    }
                    Object.DestroyImmediate(m);
                }
            }
            return best;
        }

        static Material EnsureDirtMaterial()
        {
            EnsureFireMaterial();   // makes the soft dot
            string matPath = $"{VfxDir}/M_VFX_Dirt.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "M_VFX_Dirt" }; AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{VfxDir}/T_VFX_SoftDot.png"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);   // alpha: earth darkens what is behind it
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------- the rescues of hunts 3 to 5 (with the hunt set-ups) ----------

        static void ConfigureLaterRescues(Transform root, Vector3 origin, Quaternion rot, HuntSetup fox, HuntSetup jackal, HuntSetup wolf, Transform medicineBox, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(origin + rot * new Vector3(rel.x, 0f, rel.y));
            Transform Spot(string name, Vector3 at, Vector3 facing)
            {
                var old = root.Find(name);
                if (old) Object.DestroyImmediate(old.gameObject);
                var t = new GameObject(name).transform;
                t.SetParent(root, false);
                facing.y = 0f;
                t.SetPositionAndRotation(at, Quaternion.LookRotation(facing.sqrMagnitude > 1e-4f ? facing : Vector3.forward));
                return t;
            }
            Transform Find(string path) => root.Find(path);
            Livestock Herd(string prefix) => root.GetComponentsInChildren<Livestock>(true).FirstOrDefault(l => l.name.StartsWith(prefix));

            // the fox's hen: carried home to the run, set down inside the gate by the other hens
            if (fox)
            {
                fox.rescueKind = RescueKind.Carry;
                fox.opening = OpeningKind.Fox;
                fox.rescueAnimal = Find("Trail_Fox/Hen_H03");
                fox.homeSpot = Spot("HenHomeSpot", W(HenSetDown), Vector3.forward);
                fox.returnSpot = Spot("HenReturnSpot", W(HenGateOutside), W(HenSetDown) - W(HenGateOutside));
                fox.mother = Herd("Chicken")?.transform;
                fox.medicine = null;
                fox.parts = fox.parts.Concat(new[] { fox.rescueAnimal ? fox.rescueAnimal.gameObject : null }).Where(p => p).Distinct().ToArray();
            }
            // the jackal's lamb: water from the pond, in the bucket
            if (jackal)
            {
                jackal.rescueKind = RescueKind.Water;
                jackal.opening = OpeningKind.Jackal;
                jackal.rescueAnimal = Find("Trail_Jackal/Lamb_H04");
                jackal.medicine = Find("Farm/Pond/PondBucket");
                jackal.storySpot = Find("Farm/Pond/PondDipSpot");
                jackal.returnSpot = Find("Farm/Pond/PondReturnSpot");
                jackal.homeSpot = null; jackal.mother = null;
                jackal.parts = jackal.parts.Concat(new[] { jackal.rescueAnimal ? jackal.rescueAnimal.gameObject : null }).Where(p => p).Distinct().ToArray();
            }
            // the wolf's calf: led home on its rope, down on the way; the vaccine from the medicine box; then to its mother
            if (wolf)
            {
                wolf.rescueKind = RescueKind.Lead;
                wolf.opening = OpeningKind.Wolf;
                var calf = Find("Trail_Wolf5/Calf_H05");
                wolf.rescueAnimal = calf;
                Vector3 down = W(CalfDownAt), inside = W(CalfPaddockAt);
                float lift = calf ? calf.position.y - GroundPoint(calf.position).y : 0.1f;
                var home = Spot("CalfDownSpot", down + Vector3.up * lift, inside - down);
                home.rotation = Lying(home.eulerAngles.y);
                wolf.homeSpot = home;
                wolf.returnSpot = Spot("CalfReturnSpot", W(CalfReturnAt), W(new Vector2(20.9f, 13.5f)) - W(CalfReturnAt));   // toward the medicine box
                wolf.storySpot = Spot("CalfPaddockSpot", inside, W(CalfPaddockAt + new Vector2(1f, 0f)) - inside);
                wolf.mother = Herd("Cow")?.transform;
                wolf.medicine = medicineBox;
                // the rope: tied at its neck, its end in the grass ahead of its head
                GameObject rope = null;
                if (calf)
                {
                    var old = root.Find("CalfRope");
                    if (old) Object.DestroyImmediate(old.gameObject);
                    rope = new GameObject("CalfRope");
                    rope.transform.SetParent(root, false);
                    var line = rope.AddComponent<LineRenderer>();
                    line.widthMultiplier = 0.022f;
                    line.numCapVertices = 2;
                    line.shadowCastingMode = ShadowCastingMode.Off;
                    line.textureMode = LineTextureMode.Tile;
                    line.sharedMaterial = LitMaterial("GB_Rope", new Color(0.55f, 0.42f, 0.26f), log);
                    var lr = rope.AddComponent<LeadRope>();
                    lr.neck = calf.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "COW_ Neck1");
                    Vector3 head = calf.rotation * Vector3.forward; head.y = 0f;
                    lr.looseEnd = GroundPoint(calf.position + head.normalized * 1.3f + Vector3.Cross(Vector3.up, head).normalized * 0.3f);
                }
                wolf.parts = wolf.parts.Concat(new[] { calf ? calf.gameObject : null, rope, medicineBox ? medicineBox.gameObject : null }).Where(p => p).Distinct().ToArray();
            }
            foreach (var s in new[] { fox, jackal, wolf }) if (s) EditorUtility.SetDirty(s);
            log.AppendLine($"later rescues: hen {(fox && fox.rescueAnimal && fox.mother ? "ok" : "MISSING")}, lamb {(jackal && jackal.rescueAnimal && jackal.medicine && jackal.storySpot ? "ok" : "MISSING")}, " +
                           $"calf {(wolf && wolf.rescueAnimal && wolf.medicine && wolf.mother ? "ok" : "MISSING")}");
        }
    }
}
