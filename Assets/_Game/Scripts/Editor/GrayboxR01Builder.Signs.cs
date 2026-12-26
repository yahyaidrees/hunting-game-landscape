using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    /// <summary>
    /// The small signs on the trails (Gate C; plain balls and sticks until then): a tuft of hair on a broken twig, hen
    /// feathers, a wing, droppings. Hair and feathers are bent cards with a picture cut out by
    /// Tools/Textures/sign_pictures.py; the hair's picture is grey and its material gives the animal's colour. They lie
    /// along the ground's slope.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string SignMeshDir = TrackTexDir + "/Meshes";
        const string FurPicture = TrackTexDir + "/Sign_Fur.png", FeatherPicture = TrackTexDir + "/Sign_Feathers.png";

        /// <summary>Hair caught on a broken twig. The hair's colour is that of the material given.</summary>
        static void FurAndTwig(Transform parent, Material hair, Material twig)
        {
            var lie = LieOf(parent);
            SignPart(parent, "Fur", EnsureSignMesh("SM_Sign_Tuft", TuftMesh), SignMaterial(hair), lie, new Vector3(0f, 0.012f, 0f));
            SignPart(parent, "Twig", EnsureSignMesh("SM_Sign_Twig", TwigMesh), twig, lie, Vector3.zero);
        }

        /// <summary>A few hen feathers lying about.</summary>
        static void Feathers(Transform parent)
            => SignPart(parent, "Feathers", EnsureSignMesh("SM_Sign_Feathers", FeathersMesh), SignMaterial(null), LieOf(parent), Vector3.zero);

        /// <summary>A hen's wing, spread a little: its root at the point given.</summary>
        static void Wing(Transform parent, Vector3 localPos, Quaternion localRot)
        {
            var t = SignPart(parent, "Wing", EnsureSignMesh("SM_Sign_Wing", WingMesh), SignMaterial(null), Quaternion.identity, Vector3.zero);
            t.localPosition = localPos; t.localRotation = localRot;
        }

        /// <summary>One feather, standing out of the ground or lying on it.</summary>
        static void Feather(Transform parent, Vector3 localPos, Quaternion localRot)
        {
            var t = SignPart(parent, "Feather", EnsureSignMesh("SM_Sign_Feather", FeatherMesh), SignMaterial(null), Quaternion.identity, Vector3.zero);
            t.localPosition = localPos; t.localRotation = localRot;
        }

        /// <summary>Droppings: a few twisted pieces.</summary>
        static void Scatter(Transform parent, Material mat)
            => SignPart(parent, "Scat", EnsureSignMesh("SM_Sign_Scat", ScatMesh), mat, LieOf(parent), Vector3.zero).localScale = Vector3.one * 1.25f;   // to be seen from standing height

        // along the slope, turned a different way at each place; the daily hunt's signs to copy are turned when they are placed
        static Quaternion LieOf(Transform parent)
        {
            Vector3 at = parent.position;
            float yaw = Mathf.Repeat(at.x * 137.5f + at.z * 61.3f, 360f);
            return parent.name.StartsWith("Sign_", StringComparison.Ordinal) ? Quaternion.identity : SlopeRotation(at, yaw, 0.2f);
        }

        static Transform SignPart(Transform parent, string name, Mesh mesh, Material mat, Quaternion worldRot, Vector3 offset)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = worldRot;
            go.transform.position = parent.position + worldRot * offset;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        /// <summary>See-through hair in the colour of <paramref name="tint"/>, or the feathers without one.</summary>
        static Material SignMaterial(Material tint)
        {
            string name = "M_Sign_" + (tint ? tint.name.Replace("GB_", "") : "Feather");
            string path = $"{TrackingMatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(mat, path); }
            string picture = tint ? FurPicture : FeatherPicture;
            var ti = (TextureImporter)AssetImporter.GetAtPath(picture);
            if (ti.wrapMode != TextureWrapMode.Clamp || !ti.alphaIsTransparency || ti.maxTextureSize != 512)
            {
                ti.wrapMode = TextureWrapMode.Clamp; ti.alphaIsTransparency = true; ti.maxTextureSize = 512;
                ti.SaveAndReimport();
            }
            // the hairs in the picture are nearly white: toned down, and a little less colourful, so they sit in the grass
            Color c = Color.white * 0.92f;
            if (tint)
            {
                c = tint.GetColor("_BaseColor") * 1.2f;
                c = Color.Lerp(c, Color.white * c.grayscale, 0.18f);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(picture));
            mat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 1f));
            SeeThrough(mat);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.SetFloat("_Smoothness", 0.05f); mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_SpecularHighlights", 0f); mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.SetFloat("_EnvironmentReflections", 0f); mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Makes a lit material see-through, the way URP itself sets one: the shader multiplies by the alpha. With only
        /// the blend mode set, URP adds its keyword at some later time, and until it also changes the blend mode the edges
        /// fade twice.</summary>
        static void SeeThrough(Material mat)
        {
            mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_BlendModePreserveSpecular", 1f); mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetFloat("_SrcBlend", (float)BlendMode.One);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        static readonly Dictionary<string, Mesh> signMeshes = new Dictionary<string, Mesh>();   // made once per build

        static Mesh EnsureSignMesh(string name, Func<Mesh> make)
        {
            if (signMeshes.TryGetValue(name, out var done) && done) return done;
            EnsureFolder(SignMeshDir);
            var m = make();
            m.name = name;
            return signMeshes[name] = WeaponKitBuilder.SaveMesh(m, $"{SignMeshDir}/{name}.asset");
        }

        // ---------- shapes (metres) ----------

        sealed class SignShape
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> tri = new List<int>();

            /// <summary>A bent sheet: (across, along) from 0 to 1 to a place. Lit mostly from above, like the ground it lies on.</summary>
            public void Card(Func<float, float, Vector3> at, Rect picture, int across, int along)
                => Card(at, (x, y) => new Vector2(picture.x + picture.width * x, picture.y + picture.height * y), across, along);

            public void Card(Func<float, float, Vector3> at, Func<float, float, Vector2> picture, int across, int along)
            {
                int first = v.Count;
                for (int j = 0; j <= along; j++)
                    for (int i = 0; i <= across; i++)
                    {
                        float x = i / (float)across, y = j / (float)along;
                        const float e = 0.01f;
                        var normal = Vector3.Cross(at(x, y + e) - at(x, y - e), at(x + e, y) - at(x - e, y)).normalized;
                        if (normal.y < 0f) normal = -normal;
                        v.Add(at(x, y));
                        n.Add((normal + Vector3.up * 0.8f).normalized);
                        uv.Add(picture(x, y));
                    }
                for (int j = 0; j < along; j++)
                    for (int i = 0; i < across; i++)
                    {
                        int a = first + j * (across + 1) + i, b = a + across + 1;
                        tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                    }
            }

            /// <summary>A round stem along a path, as thick as told at each share of its length.</summary>
            public void Tube(Vector3[] path, Func<float, float> radius, int sides)
            {
                int first = v.Count;
                Vector3 side = Vector3.Cross((path[1] - path[0]).normalized, new Vector3(0.31f, 0.9f, 0.27f)).normalized;
                for (int k = 0; k < path.Length; k++)
                {
                    Vector3 way = (path[Mathf.Min(k + 1, path.Length - 1)] - path[Mathf.Max(k - 1, 0)]).normalized;
                    side = Vector3.ProjectOnPlane(side, way).normalized;
                    Vector3 up = Vector3.Cross(way, side);
                    float share = k / (float)(path.Length - 1), r = radius(share);
                    for (int s = 0; s <= sides; s++)
                    {
                        float a = s * Mathf.PI * 2f / sides;
                        Vector3 outward = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                        v.Add(path[k] + outward * r);
                        n.Add(outward);
                        uv.Add(new Vector2(s / (float)sides, share));
                    }
                }
                for (int k = 0; k < path.Length - 1; k++)
                    for (int s = 0; s < sides; s++)
                    {
                        int a = first + k * (sides + 1) + s, b = a + sides + 1;
                        tri.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                    }
            }

            public Mesh Make()
            {
                var m = new Mesh();
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
                m.RecalculateBounds(); m.RecalculateTangents();
                return m;
            }
        }

        static readonly Rect Whole = new Rect(0f, 0f, 1f, 1f);

        // a low cushion of hair on the ground, and locks that stand up from its middle and droop outward: each shows the
        // picture from its middle to its rim, where the hairs fan out, so the tuft is hair from the side too
        static Mesh TuftMesh()
        {
            var s = new SignShape();
            Func<float, float, Vector3> Cushion(Vector2 size, float height, Vector3 at, Quaternion turn) => (x, y) =>
            {
                float a = x * 2f - 1f, b = y * 2f - 1f;
                float r = Mathf.Min(1f, a * a + b * b);
                return at + turn * new Vector3(a * size.x * 0.5f, height * (1f - r) * (1f - r), b * size.y * 0.5f);
            };
            s.Card(Cushion(new Vector2(0.23f, 0.23f), 0.035f, Vector3.zero, Quaternion.identity), Whole, 6, 6);
            var rng = new System.Random(7);
            float R(float from, float to) => from + (to - from) * (float)rng.NextDouble();
            const int Locks = 15;
            for (int i = 0; i < Locks; i++)
            {
                float turn = i * 137.5f + R(-12f, 12f), length = R(0.075f, 0.115f), width = R(0.05f, 0.08f);
                float lift = Mathf.Lerp(18f, 82f, i / (Locks - 1f)) * Mathf.Deg2Rad, droop = R(50f, 95f) * Mathf.Deg2Rad;   // the steep ones last, on top
                float cos = Mathf.Cos(turn * Mathf.Deg2Rad), sin = Mathf.Sin(turn * Mathf.Deg2Rad);
                Vector3 root = new Vector3(sin * 0.012f, 0.01f, cos * 0.012f);
                Vector3 Along(float y)
                {
                    Vector3 p = Vector3.zero;
                    for (int k = 0; k < 8; k++) { float a = lift - droop * y * (k + 0.5f) / 8f; p += new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)) * (length * y / 8f); }
                    return p;
                }
                s.Card((x, y) =>
                {
                    float side = (x - 0.5f) * width * (0.55f + 0.6f * y);
                    var p = Along(y);
                    var at = root + new Vector3(sin * p.z + cos * side, p.y - 1.4f * side * side / width, cos * p.z - sin * side);
                    at.y = Mathf.Max(at.y, 0.004f);
                    return at;
                }, (x, y) =>
                {
                    float r = 0.06f + 0.43f * y, t = (x - 0.5f) * 0.36f;
                    return new Vector2(0.5f + sin * r + cos * t, 0.5f + cos * r - sin * t);
                }, 3, 6);
            }
            return s.Make();
        }

        // a dry twig snapped off, one end raised, two side shoots
        static Mesh TwigMesh()
        {
            var s = new SignShape();
            Vector3[] Bend(Vector3 a, Vector3 b, Vector3 c, int n) => Enumerable.Range(0, n + 1).Select(i =>
            {
                float t = i / (float)n;
                return Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);
            }).ToArray();
            s.Tube(Bend(new Vector3(-0.23f, 0.008f, -0.07f), new Vector3(0f, 0.012f, 0.03f), new Vector3(0.2f, 0.085f, 0.05f), 7), t => Mathf.Lerp(0.0075f, 0.0035f, t), 6);
            s.Tube(Bend(new Vector3(0.03f, 0.026f, 0.017f), new Vector3(0.07f, 0.05f, -0.04f), new Vector3(0.12f, 0.06f, -0.09f), 4), t => Mathf.Lerp(0.0045f, 0.0015f, t), 5);
            s.Tube(Bend(new Vector3(-0.08f, 0.014f, -0.013f), new Vector3(-0.07f, 0.03f, 0.05f), new Vector3(-0.1f, 0.022f, 0.11f), 4), t => Mathf.Lerp(0.004f, 0.0015f, t), 5);
            return s.Make();
        }

        // one of the picture's three feathers, quill end at the point given, its tip curling up a little
        static void AddFeather(SignShape s, int which, float length, Vector3 at, Quaternion turn, float curl)
        {
            float width = length / 3f;
            s.Card((x, y) =>
            {
                float c = x * 2f - 1f;
                return at + turn * new Vector3(c * width * 0.5f, length * (curl * y * y + 0.03f * (1f - c * c)), y * length);
            }, new Rect(which / 3f, 0f, 1f / 3f, 1f), 2, 6);
        }

        static Mesh FeatherMesh()
        {
            var s = new SignShape();
            AddFeather(s, 0, 0.16f, Vector3.zero, Quaternion.identity, 0.12f);
            return s.Make();
        }

        static Mesh FeathersMesh()
        {
            var s = new SignShape();
            var lying = new (int which, float length, float x, float z, float yaw)[]
            {
                (0, 0.19f, -0.05f, -0.10f, 24f), (1, 0.17f, 0.17f, 0.02f, 112f), (2, 0.15f, -0.13f, 0.10f, -72f),
                (1, 0.14f, 0.02f, 0.13f, 38f), (0, 0.15f, 0.10f, -0.16f, 160f), (2, 0.11f, -0.20f, -0.12f, 200f), (2, 0.10f, 0.25f, 0.16f, 10f),
            };
            for (int i = 0; i < lying.Length; i++)
            {
                var f = lying[i];
                AddFeather(s, f.which, f.length, new Vector3(f.x, 0.006f + 0.0015f * i, f.z), Quaternion.Euler(-2f, f.yaw, 0f), 0.1f + 0.03f * (i % 3));
            }
            return s.Make();
        }

        // long feathers fanned from the shoulder, short ones over their roots
        static Mesh WingMesh()
        {
            var s = new SignShape();
            for (int i = 0; i < 7; i++)
                AddFeather(s, i % 3 == 1 ? 1 : 0, 0.22f - 0.012f * Mathf.Abs(i - 1), new Vector3(0f, 0.002f + 0.002f * i, 0f), Quaternion.Euler(0f, -26f + 13f * i, 0f), 0.05f);
            for (int i = 0; i < 5; i++)
                AddFeather(s, i % 2 == 0 ? 1 : 0, 0.12f, new Vector3(0f, 0.018f + 0.002f * i, -0.01f), Quaternion.Euler(0f, -20f + 16f * i, 0f), 0.04f);
            return s.Make();
        }

        // four pieces, thick and lumpy, drawn out at the ends
        static Mesh ScatMesh()
        {
            var s = new SignShape();
            var pieces = new (Vector3 from, Vector3 bend, Vector3 to, float thick)[]
            {
                (new Vector3(-0.07f, 0.014f, -0.02f), new Vector3(0f, 0.018f, 0.03f), new Vector3(0.075f, 0.013f, 0.005f), 0.0175f),
                (new Vector3(-0.03f, 0.014f, -0.065f), new Vector3(0.02f, 0.02f, -0.045f), new Vector3(0.07f, 0.014f, -0.06f), 0.016f),
                (new Vector3(-0.045f, 0.035f, -0.045f), new Vector3(0f, 0.052f, -0.015f), new Vector3(0.04f, 0.036f, -0.02f), 0.015f),
                (new Vector3(-0.06f, 0.012f, 0.055f), new Vector3(-0.03f, 0.016f, 0.07f), new Vector3(0.005f, 0.012f, 0.06f), 0.013f),
            };
            for (int p = 0; p < pieces.Length; p++)
            {
                var (from, bend, to, thick) = pieces[p];
                int seed = p;
                var path = Enumerable.Range(0, 13).Select(i => { float t = i / 12f; return Vector3.Lerp(Vector3.Lerp(from, bend, t), Vector3.Lerp(bend, to, t), t); }).ToArray();
                s.Tube(path, t =>
                {
                    float end = Mathf.Min(Mathf.SmoothStep(0f, 1f, t / 0.12f), Mathf.SmoothStep(0f, 1f, (1f - t) / 0.3f));   // blunt in front, drawn out behind
                    return thick * (0.06f + 0.94f * end) * (1f + 0.13f * Mathf.Sin(t * 21f + seed * 2.1f) * (0.4f + 0.6f * Mathf.PerlinNoise(t * 5f, seed + 0.5f)));
                }, 8);
            }
            return s.Make();
        }
    }
}
