using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.Economy;
using Game.Weapons;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The veteran's rifle (decision 7), the thank-you for players of the old game: the starting rifle in another
    /// finish, and not a bit stronger. Figured walnut, a silver receiver with scroll engraving, brass fittings, and a
    /// brass medallion with a wolf's head let into the left of the stock, where the hunter sees it. The colours are
    /// painted by Tools/Textures/veteran_rifle.py; model, animations and handling stay the starting rifle's own.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string VeteranArt = "Assets/_Game/Art/Weapons/VeteranRifle";

        /// <summary>
        /// The medallion's middle on the wood, in the weapon bone's space (x toward the butt, y to the left, z up), and
        /// its radius: the stock's side below the receiver's rear end. Measured on the model, as is <see cref="StockSide"/>.
        /// </summary>
        static readonly Vector3 MedallionAt = new Vector3(-0.083f, 0.01652f, 0.0005f);
        const float MedallionRadius = 0.0155f;

        /// <summary>How far the stock's side lies left of the medallion's middle, at (x, z) from it: it bulges and slopes a little.</summary>
        static float StockSide(float x, float z) => 0.0376f * x + 0.0213f * z - 0.83f * x * x - 10.43f * z * z;

        /// <summary>Set by Build(): the player's loadout offers it to a save that owns it.</summary>
        static WeaponKit veteranRifleKit;

        static WeaponKit EnsureVeteranRifleKit(StringBuilder log)
        {
            if (rifleKit == null || !File.Exists(VeteranArt + "/Textures/T_VeteranRifle_Albedo.png")) { log.AppendLine("veteran's rifle: no textures or no hunting rifle, skipped"); return null; }
            foreach (var f in new[] { VeteranArt + "/Materials", VeteranArt + "/Generated" }) EnsureFolder(f);

            Texture2D Tex(string name, int max)
            {
                string p = $"{VeteranArt}/Textures/{name}.png";
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                if (!ti) { log.AppendLine("WARNING: veteran's rifle texture missing: " + name); return null; }
                var type = name.EndsWith("_Normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool sRGB = name.EndsWith("_Albedo");
                var android = ti.GetPlatformTextureSettings("Android");
                if (ti.textureType != type || ti.sRGBTexture != sRGB || ti.maxTextureSize != max || !android.overridden || android.format != TextureImporterFormat.ASTC_6x6)
                {
                    ti.textureType = type; ti.sRGBTexture = sRGB; ti.maxTextureSize = max; ti.mipmapEnabled = true;
                    ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                        { name = "Android", overridden = true, maxTextureSize = max, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 50 });
                    ti.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }

            // URP Lit; the masks hold metal in red, occlusion in green and smoothness in alpha
            Material Lit(string name, Texture2D albedo, Texture2D normal, Texture2D mask, float smoothness)
            {
                string p = $"{VeteranArt}/Materials/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, p); log.AppendLine("created " + p); }
                m.SetTexture("_BaseMap", albedo);
                m.SetColor("_BaseColor", Color.white);
                m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_MetallicGlossMap", mask); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetTexture("_OcclusionMap", mask); m.EnableKeyword("_OCCLUSIONMAP");
                m.SetFloat("_Smoothness", smoothness);
                m.SetFloat("_ReceiveShadows", 0f); m.EnableKeyword("_RECEIVE_SHADOWS_OFF");   // overlay camera: no shadow map of its own
                EditorUtility.SetDirty(m);
                return m;
            }
            var body = Lit("M_VeteranRifle", Tex("T_VeteranRifle_Albedo", 1024),
                           AssetDatabase.LoadAssetAtPath<Texture2D>(RifleArt + "/Textures/T_HuntingRifle_Normal.png"), Tex("T_VeteranRifle_Mask", 1024), 0.66f);
            var medallion = Lit("M_VeteranMedallion", Tex("T_VeteranMedallion_Albedo", 256), Tex("T_VeteranMedallion_Normal", 256), Tex("T_VeteranMedallion_Mask", 256), 1f);

            // the same gun: its handling is copied at every build, so tuning the starting rifle tunes this one
            var def = EnsureAsset<WeaponDefinition>(WeaponsDataDir + "/Weapon_VeteranRifle.asset", log);
            EditorUtility.CopySerialized(rifleKit.definition, def);
            def.name = "Weapon_VeteranRifle";
            def.displayName = "Veteran's rifle";
            def.itemId = EconomyValues.VeteranSkin;
            def.description = "";   // its own words and picture on the rack (EnsureGunCatalog)
            def.picture = null;
            EditorUtility.SetDirty(def);

            var kit = EnsureAsset<WeaponKit>(WeaponsDataDir + "/Kit_VeteranRifle.asset", log);
            EditorUtility.CopySerialized(rifleKit, kit);
            kit.name = "Kit_VeteranRifle";
            kit.definition = def;
            kit.viewModel = BuildVeteranRifleViewModel(body, medallion);
            EditorUtility.SetDirty(kit);
            log.AppendLine("veteran's rifle: the starting rifle in walnut, silver and brass, with the wolf medallion");
            return kit;
        }

        /// <summary>A variant of the starting rifle's prefab: other materials on the gun, and the medallion on its body bone.</summary>
        static GameObject BuildVeteranRifleViewModel(Material body, Material medallion)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(rifleKit.viewModel);
            try
            {
                go.name = "VM_VeteranRifle";
                foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mats = s.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) if (mats[i] && mats[i].name == "M_HuntingRifle") mats[i] = body;
                    s.sharedMaterials = mats;
                }
                var disc = new GameObject("Medallion");
                disc.transform.SetParent(go.GetComponentsInChildren<Transform>(true).First(t => t.name == "Weapon"), false);
                disc.transform.localPosition = MedallionAt;
                disc.AddComponent<MeshFilter>().sharedMesh = WeaponKitBuilder.SaveMesh(BuildMedallion(), VeteranArt + "/Generated/FP_VeteranMedallion.asset");
                var r = disc.AddComponent<MeshRenderer>();
                r.sharedMaterial = medallion;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                return PrefabUtility.SaveAsPrefabAsset(go, WeaponPrefabDir + "/VM_VeteranRifle.prefab");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>
        /// The picture on the welcome card, from the model itself (the whole gun, as the cutscenes' rifle). Afterwards:
        /// python Tools/ImageGen/finish_render_icon.py SourceAssets/Generated/Images/UI/VeteranRifle_render.png
        /// Assets/_Game/Art/UI/Icons/I_VeteranRifle.png 1024
        /// </summary>
        [MenuItem("Game/Graybox/Photograph the Veteran's Rifle")]
        public static void PhotographVeteranRifle()
        {
            var gun = new GameObject("VeteranRifle", typeof(MeshFilter), typeof(MeshRenderer));
            var mesh = WholeRifle(AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabDir + "/VM_VeteranRifle.prefab"), "VeteranRifle", out var mats, out _, int.MaxValue);
            gun.GetComponent<MeshFilter>().sharedMesh = mesh;
            gun.GetComponent<MeshRenderer>().sharedMaterials = mats;
            // from its left, a little above and behind, so that the medallion and the engraving show
            UiKit.ModelPicture.Take(gun, "SourceAssets/Generated/Images/UI/VeteranRifle_render.png", new Vector3(1f, -0.12f, 0.30f), -7f, 2400, 900);
            Object.DestroyImmediate(mesh);
        }

        /// <summary>
        /// The medallion: a thin disc that bends with the stock's side, with a milled edge that goes down into the wood.
        /// About 220 triangles. The picture's right is the butt, so the wolf looks at the muzzle.
        /// </summary>
        static Mesh BuildMedallion()
        {
            const int segs = 32;
            const float lift = 0.0014f, edge = 0.0008f, sink = 0.0020f, d = 0.0005f;
            float R = MedallionRadius;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            void Tri(int a, int b, int c, Vector3 facing)
            {
                bool front = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), facing) > 0f;
                tris.Add(a); tris.Add(front ? b : c); tris.Add(front ? c : b);
            }
            void Face(float x, float z)
            {
                v.Add(new Vector3(x, StockSide(x, z) + lift, z));
                n.Add(new Vector3(-(StockSide(x + d, z) - StockSide(x - d, z)) / (2f * d), 1f, -(StockSide(x, z + d) - StockSide(x, z - d)) / (2f * d)).normalized);
                uv.Add(new Vector2(0.5f + 0.5f * x / R, 0.5f + 0.5f * z / R));
            }

            Face(0f, 0f);
            var rings = new[] { 0.35f, 0.70f, 1f };
            foreach (float ring in rings)
                for (int i = 0; i < segs; i++)
                {
                    float a = i / (float)segs * Mathf.PI * 2f;
                    Face(Mathf.Cos(a) * ring * R, Mathf.Sin(a) * ring * R);
                }
            for (int i = 0; i < segs; i++) Tri(0, 1 + i, 1 + (i + 1) % segs, Vector3.up);
            for (int k = 0; k + 1 < rings.Length; k++)
                for (int i = 0; i < segs; i++)
                {
                    int a = 1 + k * segs + i, b = 1 + k * segs + (i + 1) % segs;
                    Tri(a, a + segs, b, Vector3.up); Tri(b, a + segs, b + segs, Vector3.up);
                }

            // the edge: out a little and down into the wood, in the rim's own brass
            int start = v.Count;
            for (int i = 0; i <= segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int k = 0; k < 2; k++)
                {
                    float r = R + k * edge;
                    float x = outward.x * r, z = outward.z * r;
                    v.Add(new Vector3(x, StockSide(x, z) + (k == 0 ? lift : -sink), z));
                    n.Add((outward + Vector3.up * 0.5f).normalized);
                    uv.Add(new Vector2(0.5f + 0.485f * outward.x, 0.5f + 0.485f * outward.z));
                }
            }
            for (int i = 0; i < segs; i++)
            {
                int a = start + i * 2;
                var facing = n[a];
                Tri(a, a + 1, a + 2, facing); Tri(a + 2, a + 1, a + 3, facing);
            }

            var m = new Mesh { name = "FP_VeteranMedallion" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }
    }
}
