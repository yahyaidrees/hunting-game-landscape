using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor
{
    /// <summary>
    /// The workshop's cage trap (M4): a live-catch trap for foxes, built here from its parts because thin welded wire
    /// does not come out of Meshy (its try came out a solid box, SourceAssets/Downloads/Meshy/CageTrap, unused).
    /// A long box of welded wire mesh (alpha-cut, 2.5 cm squares) on a frame of galvanised bars, a sliding door at
    /// its +Z end in two guides, a carry handle and a trigger rod on top, and a treadle plate inside. The door is two
    /// children: "DoorOpen" (raised: the trap is set) and "DoorShut" (sprung); one is shown at a time.
    /// </summary>
    public static class CageTrapBuilder
    {
        public const string PrefabPath = "Assets/_Game/Prefabs/Props/CageTrap.prefab";
        const string ArtDir = "Assets/_Game/Art/Environment/Props/CageTrap";
        const float L = 0.95f, W = 0.30f, H = 0.33f, Bar = 0.008f;
        const float Cell = 0.025f;   // a welded square
        /// <summary>Its length (the door at +Z), its height, and the top of the carry handle over its middle.</summary>
        public const float Length = L, Height = H, HandleTop = H + 0.07f;

        [MenuItem("Game/Props/Build Cage Trap")]
        public static void BuildMenu() { Build(); Debug.Log("props: cage trap"); }

        public static GameObject Build()
        {
            Directory.CreateDirectory(ArtDir);
            var wireMat = WireMaterial();
            var metalMat = MetalMaterial();

            var root = new GameObject("CageTrap");
            try
            {
                // the body: wire on four long sides and the back end, bars on every edge
                var wire = new Parts();
                wire.Quad(new Vector3(-W / 2, 0, 0), new Vector3(-W / 2, 0, L), new Vector3(-W / 2, H, L), new Vector3(-W / 2, H, 0));
                wire.Quad(new Vector3(W / 2, 0, L), new Vector3(W / 2, 0, 0), new Vector3(W / 2, H, 0), new Vector3(W / 2, H, L));
                wire.Quad(new Vector3(-W / 2, H, 0), new Vector3(-W / 2, H, L), new Vector3(W / 2, H, L), new Vector3(W / 2, H, 0));
                wire.Quad(new Vector3(-W / 2, 0.004f, L), new Vector3(-W / 2, 0.004f, 0), new Vector3(W / 2, 0.004f, 0), new Vector3(W / 2, 0.004f, L));
                wire.Quad(new Vector3(W / 2, 0, 0), new Vector3(-W / 2, 0, 0), new Vector3(-W / 2, H, 0), new Vector3(W / 2, H, 0));

                var bars = new Parts();
                foreach (float x in new[] { -W / 2, W / 2 })
                foreach (float y in new[] { Bar / 2, H })
                    bars.Rod(new Vector3(x, y, 0), new Vector3(x, y, L), Bar);
                foreach (float z in new[] { 0f, L })
                {
                    foreach (float x in new[] { -W / 2, W / 2 }) bars.Rod(new Vector3(x, 0, z), new Vector3(x, H, z), Bar);
                    foreach (float y in new[] { Bar / 2, H }) bars.Rod(new Vector3(-W / 2, y, z), new Vector3(W / 2, y, z), Bar);
                }
                // stiffening hoops every third of the length
                foreach (float z in new[] { L / 3, 2 * L / 3 })
                {
                    bars.Rod(new Vector3(-W / 2, H, z), new Vector3(W / 2, H, z), Bar * 0.8f);
                    bars.Rod(new Vector3(-W / 2, 0, z), new Vector3(-W / 2, H, z), Bar * 0.8f);
                    bars.Rod(new Vector3(W / 2, 0, z), new Vector3(W / 2, H, z), Bar * 0.8f);
                }
                // the door's guides, up past the top so the raised door has somewhere to sit, and their cap
                const float GuideTop = H * 1.95f;
                foreach (float x in new[] { -W / 2 - 0.006f, W / 2 + 0.006f })
                    bars.Rod(new Vector3(x, 0, L + 0.012f), new Vector3(x, GuideTop, L + 0.012f), Bar * 1.2f);
                bars.Rod(new Vector3(-W / 2 - 0.012f, GuideTop, L + 0.012f), new Vector3(W / 2 + 0.012f, GuideTop, L + 0.012f), Bar * 1.2f);
                // carry handle, a flat bar arch over the middle
                float hz = L * 0.5f;
                bars.Rod(new Vector3(-0.05f, H, hz), new Vector3(-0.05f, H + 0.07f, hz), 0.007f);
                bars.Rod(new Vector3(0.05f, H, hz), new Vector3(0.05f, H + 0.07f, hz), 0.007f);
                bars.Rod(new Vector3(-0.055f, H + 0.07f, hz), new Vector3(0.055f, H + 0.07f, hz), 0.012f);
                // the trigger rod: from the treadle's hook near the back, along the top, to the door's catch
                bars.Rod(new Vector3(0.06f, H + 0.015f, 0.28f), new Vector3(0.06f, H + 0.015f, L - 0.02f), 0.005f);
                bars.Rod(new Vector3(0.06f, H + 0.015f, 0.28f), new Vector3(0.06f, 0.06f, 0.28f), 0.004f);
                // the treadle plate
                bars.Box(new Vector3(0f, 0.035f, 0.3f), new Vector3(W * 0.7f, 0.004f, 0.18f), Quaternion.Euler(-8f, 0f, 0f));

                Add(root.transform, "Wire", wire, wireMat);
                Add(root.transform, "Frame", bars, metalMat);

                // the door: a wire panel in a bar frame
                Transform Door(string name, float lift)
                {
                    var d = new GameObject(name).transform;
                    d.SetParent(root.transform, false);
                    d.localPosition = new Vector3(0f, lift, L + 0.012f);
                    var dw = new Parts();
                    dw.Quad(new Vector3(W / 2, 0, 0), new Vector3(-W / 2, 0, 0), new Vector3(-W / 2, H, 0), new Vector3(W / 2, H, 0));
                    var df = new Parts();
                    df.Rod(new Vector3(-W / 2, Bar, 0), new Vector3(W / 2, Bar, 0), Bar * 1.3f);
                    df.Rod(new Vector3(-W / 2, H, 0), new Vector3(W / 2, H, 0), Bar * 1.3f);
                    df.Rod(new Vector3(-W / 2, 0, 0), new Vector3(-W / 2, H, 0), Bar);
                    df.Rod(new Vector3(W / 2, 0, 0), new Vector3(W / 2, H, 0), Bar);
                    Add(d, "Wire", dw, wireMat);
                    Add(d, "Frame", df, metalMat);
                    return d;
                }
                Door("DoorOpen", H * 0.93f);
                Door("DoorShut", 0f).gameObject.SetActive(false);

                var col = root.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, H * 0.6f, L * 0.5f);
                col.size = new Vector3(W + 0.08f, H * 1.2f, L + 0.1f);
                col.isTrigger = true;   // tapped, never walked into
                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void Add(Transform parent, string name, Parts p, Material mat)
        {
            string meshPath = $"{ArtDir}/MD_CageTrap_{parent.name}_{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            bool fresh = !mesh;
            if (fresh) mesh = new Mesh();
            p.Fill(mesh, name);
            if (fresh) AssetDatabase.CreateAsset(mesh, meshPath); else EditorUtility.SetDirty(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
        }

        // ---------- materials ----------

        static Material WireMaterial()
        {
            string texPath = $"{ArtDir}/T_CageTrap_WeldedMesh.png";
            if (!File.Exists(texPath))
            {
                const int S = 64;                       // two 2.5 cm squares across
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int dx = Mathf.Min(x % 32, 31 - x % 32), dy = Mathf.Min(y % 32, 31 - y % 32);
                    float d = Mathf.Min(dx, dy);        // pixels from the nearest wire's middle line
                    byte a = (byte)(Mathf.Clamp01(2.2f - d) * 255f);
                    byte g = (byte)(200 + (x * 5 + y * 11) % 26);
                    px[y * S + x] = new Color32(g, g, (byte)(g + 2), a);
                }
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
                tex.SetPixels32(px); tex.Apply();
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
            }
            // keeps its coverage down the mips: from the farm camera the small trap still reads as a wire box
            var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
            if (ti && (!ti.mipMapsPreserveCoverage || !ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Repeat))
            {
                ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.5f;
                ti.wrapMode = TextureWrapMode.Repeat; ti.maxTextureSize = 64;
                ti.SaveAndReimport();
            }
            var mat = Lit($"{ArtDir}/M_CageTrap_Wire.mat", new Color(0.74f, 0.76f, 0.77f), 0.55f, 0.45f);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cutoff", 0.5f); mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f); mat.doubleSidedGI = true;
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material MetalMaterial() => Lit($"{ArtDir}/M_CageTrap_Metal.mat", new Color(0.62f, 0.64f, 0.65f), 0.7f, 0.42f);

        static Material Lit(string path, Color c, float metallic, float smooth)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smooth);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------- geometry ----------

        sealed class Parts
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> t = new List<int>();

            /// <summary>A wire quad a, b, c, d (counter-clockwise seen from its front), its texture in 2.5 cm squares.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Vector3 u = (b - a).normalized, w = (d - a).normalized;
                Vector2 U(Vector3 p) => new Vector2(Vector3.Dot(p - a, u), Vector3.Dot(p - a, w)) / (Cell * 2f);
                Vector3 normal = Vector3.up;   // fine wire catches the light from above from either side
                int i = v.Count;
                foreach (var p in new[] { a, b, c, d }) { v.Add(p); n.Add(normal); uv.Add(U(p)); }
                t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }

            /// <summary>A square bar from a to b.</summary>
            public void Rod(Vector3 a, Vector3 b, float thick)
            {
                Vector3 d = b - a;
                Box((a + b) * 0.5f, new Vector3(thick, thick, d.magnitude + thick), Quaternion.LookRotation(d.normalized,
                    Mathf.Abs(Vector3.Dot(d.normalized, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up));
            }

            public void Box(Vector3 c, Vector3 size, Quaternion r)
            {
                Vector3 h = size * 0.5f;
                Vector3[] faceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                foreach (var fn in faceN)
                {
                    Vector3 a1 = Mathf.Abs(fn.y) > 0.5f ? Vector3.right : Vector3.up;
                    Vector3 a2 = Vector3.Cross(fn, a1);
                    int i = v.Count;
                    Vector3 Corner(float s1, float s2) => c + r * Vector3.Scale(fn + a1 * s1 + a2 * s2, h);
                    foreach (var p in new[] { Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1) }) { v.Add(p); n.Add(r * fn); uv.Add(Vector2.zero); }
                    t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                }
            }

            public void Fill(Mesh m, string name)
            {
                m.Clear();
                m.name = name;
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                m.RecalculateBounds();
                m.RecalculateTangents();
            }
        }
    }
}
