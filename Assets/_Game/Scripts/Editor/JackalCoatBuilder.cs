using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The golden jackal's coat marked as a real one is (owner, 2026-12-14: "its fur colour matches the environment"):
    /// a dark, grizzled saddle of black and silver hairs over its back from the shoulders to the tail, warmer ginger
    /// flanks and legs, a pale cream throat and belly. Meshy's colour map is a scatter of small UV islands, so the
    /// regions come from the mesh: each vertex is weighted by where it is on the body (its height on the torso, which
    /// way it faces) and the weights are drawn into the UV layout, then the fur's own light and dark detail is kept
    /// and only its colour changed. From the contrast-raised map in SourceAssets (Tools/Textures/coat_contrast.py) into
    /// the project's T_Jackal_BaseColor.png; run again after either changes.
    /// </summary>
    public static class JackalCoatBuilder
    {
        const string ModelPath = "Assets/_Game/Art/Animals/Predators/Jackal/Model/Jackal.fbx";
        const string SourcePath = "SourceAssets/Generated/Images/Animals/Jackal_v3_base_color_coat.png";
        const string OutPath = "Assets/_Game/Art/Animals/Predators/Jackal/Textures/T_Jackal_BaseColor.png";
        const string MaskPath = "SourceAssets/Generated/Images/Animals/Jackal_v3_coat_regions.png";

        [MenuItem("Game/Animals/Mark Jackal Coat")]
        static void Menu() => Debug.Log(Build());

        public static string Build()
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (!modelAsset || !File.Exists(SourcePath)) return "jackal coat: missing " + (!modelAsset ? ModelPath : SourcePath);
            var go = Object.Instantiate(modelAsset);
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var skin = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderByDescending(r => r.sharedMesh ? r.sharedMesh.vertexCount : 0).First();
                var bones = go.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                Vector3 hips = bones["hips"].position, chest = bones["chest"].position, head = bones["head"].position;
                Vector3 fwd = head - hips; fwd.y = 0f; fwd.Normalize();
                float length = Vector3.Dot(head - hips, fwd);

                var baked = new Mesh();
                skin.BakeMesh(baked, true);
                var toWorld = skin.transform.localToWorldMatrix;
                var verts = baked.vertices.Select(v => toWorld.MultiplyPoint3x4(v)).ToArray();
                var norms = baked.normals.Select(n => toWorld.MultiplyVector(n).normalized).ToArray();
                var uvs = skin.sharedMesh.uv;
                var tris = skin.sharedMesh.triangles;
                Object.DestroyImmediate(baked);

                // per vertex: saddle (r) and pale underside (g)
                var w = new Color[verts.Length];
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 p = verts[i], n = norms[i];
                    float along = Vector3.Dot(p - hips, fwd) / length;   // 0 the hips, 1 the head
                    float spineY = Mathf.Lerp(hips.y, chest.y, Mathf.Clamp01(along / Mathf.Max(0.05f, Vector3.Dot(chest - hips, fwd) / length)));
                    // the saddle: the back from just behind the shoulders to the base of the tail, and the top of the tail
                    float torso = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.32f, -0.1f, along)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.8f, along)));
                    float tail = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.45f, -0.2f, along));
                    float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.55f, n.y));
                    float high = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(spineY - 0.09f, spineY - 0.01f, p.y));
                    float saddle = Mathf.Max(torso * up * high, tail * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.1f, 0.5f, n.y)) * 0.55f);
                    // pale: the belly and chest underneath, and the throat and lower jaw
                    float under = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.7f, -n.y));
                    float body = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.15f, 0.05f, along));
                    float throat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.8f, along)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.2f, 0.4f, -n.y + Vector3.Dot(n, fwd) * 0.5f));
                    float legsOut = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hips.y * 0.35f, hips.y * 0.6f, p.y));   // not down the legs
                    float pale = Mathf.Max(under * body, throat) * legsOut;
                    w[i] = new Color(saddle, pale, 0f, 1f);
                }

                // drawn into the UV layout
                var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                src.LoadImage(File.ReadAllBytes(SourcePath));
                int W = src.width, H = src.height;
                var map = new Color[W * H];
                var hit = new bool[W * H];
                for (int t = 0; t < tris.Length; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    Vector2 A = Vector2.Scale(uvs[a], new Vector2(W, H)), B = Vector2.Scale(uvs[b], new Vector2(W, H)), C = Vector2.Scale(uvs[c], new Vector2(W, H));
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, Mathf.Min(B.x, C.x)))), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(A.x, Mathf.Max(B.x, C.x))));
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, Mathf.Min(B.y, C.y)))), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(A.y, Mathf.Max(B.y, C.y))));
                    float den = (B.y - C.y) * (A.x - C.x) + (C.x - B.x) * (A.y - C.y);
                    if (Mathf.Abs(den) < 1e-8f) continue;
                    for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float l1 = ((B.y - C.y) * (px - C.x) + (C.x - B.x) * (py - C.y)) / den;
                        float l2 = ((C.y - A.y) * (px - C.x) + (A.x - C.x) * (py - C.y)) / den;
                        float l3 = 1f - l1 - l2;
                        if (l1 < -0.02f || l2 < -0.02f || l3 < -0.02f) continue;
                        map[y * W + x] = w[a] * l1 + w[b] * l2 + w[c] * l3;
                        hit[y * W + x] = true;
                    }
                }
                // past the islands' edges (mip levels and filtering read a few texels beyond them)
                for (int pass = 0; pass < 6; pass++)
                {
                    var grown = (bool[])hit.Clone();
                    for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int i = y * W + x;
                        if (hit[i]) continue;
                        Color sum = Color.clear; int k = 0;
                        if (x > 0 && hit[i - 1]) { sum += map[i - 1]; k++; }
                        if (x < W - 1 && hit[i + 1]) { sum += map[i + 1]; k++; }
                        if (y > 0 && hit[i - W]) { sum += map[i - W]; k++; }
                        if (y < H - 1 && hit[i + W]) { sum += map[i + W]; k++; }
                        if (k > 0) { map[i] = sum / k; grown[i] = true; }
                    }
                    hit = grown;
                }

                // the colours, the fur's detail kept (its brightness picks between the dark and the light hairs)
                var px0 = src.GetPixels();
                var outPx = new Color[px0.Length];
                var dark = new Color(0.08f, 0.07f, 0.065f);
                var silver = new Color(0.74f, 0.72f, 0.68f);
                var cream = new Color(0.9f, 0.84f, 0.72f);
                for (int i = 0; i < px0.Length; i++)
                {
                    Color o = px0[i];
                    float lum = o.r * 0.299f + o.g * 0.587f + o.b * 0.114f;
                    // the flanks and legs: warmer, more ginger than the dry grass around it
                    Color warm = new Color(o.r * 1.07f, o.g * 0.9f, o.b * 0.72f);
                    float sad = map[i].r, pale = map[i].g;
                    Color grizzle = Color.Lerp(dark, silver, Mathf.Pow(Mathf.Clamp01(lum * 1.35f), 1.6f));
                    Color c = Color.Lerp(warm, grizzle, Mathf.Clamp01(sad) * 0.9f);
                    c = Color.Lerp(c, cream * (0.72f + 0.4f * lum), Mathf.Clamp01(pale) * 0.8f);
                    c.a = o.a;
                    outPx[i] = c;
                }
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.SetPixels(outPx);
                File.WriteAllBytes(OutPath, tex.EncodeToPNG());
                var mask = new Texture2D(W, H, TextureFormat.RGB24, false);
                mask.SetPixels(map.Select(m => new Color(m.r, m.g, 0f)).ToArray());
                File.WriteAllBytes(MaskPath, mask.EncodeToPNG());
                Object.DestroyImmediate(src); Object.DestroyImmediate(tex); Object.DestroyImmediate(mask);
                AssetDatabase.ImportAsset(OutPath, ImportAssetOptions.ForceUpdate);
                return $"jackal coat: {verts.Length} vertices, {tris.Length / 3} triangles marked into {W}x{H}; written {OutPath}";
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
