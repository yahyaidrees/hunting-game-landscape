using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor
{
    /// <summary>
    /// Characters for the story scenes (plan section 4; owner decision 2026-12-02: the intro cutscene shows the
    /// farmer). The farmer is "Farmer" by LxNazarov on Sketchfab (CC Attribution, 8.6k triangles), kept raw in
    /// SourceAssets/Downloads/Sketchfab/Farmer_LxNazarov. This copies it into Art/Characters/Farmer, imports it as a
    /// Humanoid (its Blender bone names mapped by hand, so the owner's Kevin Iglesias rifle animations play on it),
    /// packs its PBR maps for URP Lit, caps the textures for phones and saves Prefabs/Characters/Farmer.prefab. Safe
    /// to run again: assets are rebuilt in place.
    /// </summary>
    public static class CharacterBuilder
    {
        const string SourceDir = "SourceAssets/Downloads/Sketchfab/Farmer_LxNazarov";
        const string ArtDir = "Assets/_Game/Art/Characters/Farmer";
        const string FbxPath = ArtDir + "/Farmer.fbx";
        const string PrefabDir = "Assets/_Game/Prefabs/Characters";
        public const string FarmerPrefabPath = PrefabDir + "/Farmer.prefab";

        // Replaced on 2026-12-04 by the Meshy + Mixamo farmer (FarmerMeshyBuilder): this one's hand-mapped rig bent the
        // hands and arms on the rifle and the goat. Kept so the old farmer can still be rebuilt for comparison.
        [MenuItem("Game/Characters/Build Farmer (old Sketchfab model)")]
        public static void BuildMenu() => Debug.Log(BuildFarmer());

        public static string BuildFarmer()
        {
            var log = new StringBuilder();
            if (!File.Exists(SourceDir + "/source/GG5.fbx")) return "farmer source missing: unzip " + SourceDir + "/source.zip there";
            EnsureFolder(ArtDir); EnsureFolder(ArtDir + "/Textures"); EnsureFolder(PrefabDir);

            // the model
            if (!File.Exists(FbxPath)) File.Copy(SourceDir + "/source/GG5.fbx", FbxPath);
            AssetDatabase.ImportAsset(FbxPath);
            ConfigureModel(log);

            // textures: colour and normal as they are; metallic + (1 - roughness) packed for URP Lit; occlusion
            var mats = new Dictionary<string, Material>();
            foreach (var part in new[] { ("Ded", "Body"), ("Hat", "Hat") })
                mats[part.Item1] = BuildMaterial(part.Item1, part.Item2, log);

            // the prefab: the model with its materials, a Humanoid animator, the shovel hidden (he carries a rifle)
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                go.name = "Farmer";
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    bool hat = smr.name == "Jacket.LOW.003";
                    smr.sharedMaterial = hat ? mats["Hat"] : mats["Ded"];
                    smr.updateWhenOffscreen = false;
                    smr.shadowCastingMode = ShadowCastingMode.On;
                    if (smr.name.StartsWith("Shovel")) smr.gameObject.SetActive(false);
                }
                var animator = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
                animator.avatar = LoadAvatar();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                PrefabUtility.SaveAsPrefabAsset(go, FarmerPrefabPath);
            }
            finally { Object.DestroyImmediate(go); }
            log.AppendLine("saved " + FarmerPrefabPath);
            return log.ToString();
        }

        public static Avatar LoadAvatar()
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(FbxPath)) if (o is Avatar a) return a;
            return null;
        }

        // Humanoid from the artist's Blender rig: the spine is Bone.001-.004, the neck .028, the head .029 (its children
        // are the brows and hat bones), the fingers five chains of three from Bone.009. Hand.R.001 holds the shovel.
        static void ConfigureModel(StringBuilder log)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importBlendShapes = false;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
            mi.SaveAndReimport();

            var map = new Dictionary<string, string>
            {
                { "Hips", "Bone.001" }, { "Spine", "Bone.002" }, { "Chest", "Bone.003" }, { "UpperChest", "Bone.004" },
                { "Neck", "Bone.028" }, { "Head", "Bone.029" },
                { "LeftShoulder", "Shoulder.L" }, { "LeftUpperArm", "Arm1.L" }, { "LeftLowerArm", "Arm2.L" }, { "LeftHand", "Hand.L" },
                { "RightShoulder", "Shoulder.R" }, { "RightUpperArm", "Arm1.R" }, { "RightLowerArm", "Arm2.R" }, { "RightHand", "Hand.R" },
                { "LeftUpperLeg", "Leg.L" }, { "LeftLowerLeg", "Leg2.L" }, { "LeftFoot", "Foot1.L" }, { "LeftToes", "Foot2.L" },
                { "RightUpperLeg", "Leg.R" }, { "RightLowerLeg", "Leg2.R" }, { "RightFoot", "Foot1.R" }, { "RightToes", "Foot2.R" },
            };
            string[] fingers = { "Thumb", "Index", "Middle", "Ring", "Little" }, seg = { "Proximal", "Intermediate", "Distal" };
            for (int f = 0; f < 5; f++)
            for (int s = 0; s < 3; s++)
                foreach (var side in new[] { "Left", "Right" })
                    map[$"{side} {fingers[f]} {seg[s]}"] = $"Bone.{9 + f * 3 + s:000}.{(side == "Left" ? "L" : "R")}";

            var hd = mi.humanDescription;
            var human = new List<HumanBone>();
            foreach (var kv in map)
            {
                var hb = new HumanBone { humanName = kv.Key, boneName = kv.Value };
                hb.limit.useDefaultValues = true;
                human.Add(hb);
            }
            hd.human = human.ToArray();
            mi.humanDescription = hd;
            mi.SaveAndReimport();
            EnforceTPose(mi, log);
            var avatar = LoadAvatar();
            log.AppendLine($"farmer model: Humanoid avatar {(avatar && avatar.isValid && avatar.isHuman ? "valid" : "INVALID")}, {human.Count} bones mapped");
        }

        // The artist saved the rig mid-stride (left thigh 27 degrees forward, right thigh back, legs splayed, arms
        // down). A Humanoid avatar measures every animation against its rest pose, so that stance was added to every
        // clip: the owner saw him walk with his legs wide apart (2026-12-03). This writes a clean T-pose into the
        // avatar's skeleton, as the Avatar window's "Enforce T-Pose" does: legs straight down, feet forward, arms out.
        static void EnforceTPose(ModelImporter mi, StringBuilder log)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            var go = Object.Instantiate(model);
            try
            {
                var bones = go.GetComponentsInChildren<Transform>(true);
                Transform B(string n) => bones.First(t => t.name == n);
                void Aim(Transform bone, Transform child, Vector3 dir)
                {
                    Vector3 cur = child.position - bone.position;
                    if (cur.sqrMagnitude > 1e-8f) bone.rotation = Quaternion.FromToRotation(cur, dir) * bone.rotation;
                }
                foreach (var s in new[] { "L", "R" })
                {
                    Aim(B("Leg." + s), B("Leg2." + s), Vector3.down);
                    Aim(B("Leg2." + s), B("Foot1." + s), Vector3.down);
                    var foot = B("Foot1." + s); var toe = B("Foot2." + s);
                    Vector3 f = toe.position - foot.position; f.x = 0f;   // the foot points straight ahead, keeping its pitch
                    Aim(foot, toe, f);
                    Vector3 side = s == "L" ? Vector3.left : Vector3.right;   // the left side of this rig is -x
                    Aim(B("Arm1." + s), B("Arm2." + s), side);
                    Aim(B("Arm2." + s), B("Hand." + s), side);
                }
                var hd = mi.humanDescription;
                var skeleton = hd.skeleton;
                var byName = bones.GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                for (int i = 0; i < skeleton.Length; i++)
                    if (byName.TryGetValue(skeleton[i].name, out var t))
                    {
                        skeleton[i].rotation = t.localRotation;
                        skeleton[i].position = t.localPosition;
                    }
                hd.skeleton = skeleton;
                mi.humanDescription = hd;
                mi.SaveAndReimport();
                log.AppendLine("farmer model: T-pose enforced (legs straight, feet forward, arms out)");
            }
            finally { Object.DestroyImmediate(go); }
        }

        static Material BuildMaterial(string set, string label, StringBuilder log)
        {
            string tex = SourceDir + "/textures/GGPainter_" + set + "_";
            string colour = ArtDir + "/Textures/T_Farmer_" + label + "_Color.png";
            string normal = ArtDir + "/Textures/T_Farmer_" + label + "_Normal.png";
            string mask = ArtDir + "/Textures/T_Farmer_" + label + "_MetalSmooth.png";
            string ao = ArtDir + "/Textures/T_Farmer_" + label + "_AO.png";
            CopyOnce(tex + "BaseColor.tga.png", colour);
            CopyOnce(tex + "Normal.tga.png", normal);
            CopyOnce(tex + "AOl.tga.png", ao);
            if (!File.Exists(mask)) PackMetalSmooth(tex + "Metallic.tga.png", tex + "Roughness.tga.png", mask);
            AssetDatabase.Refresh();
            Texture2D Import(string path, bool isNormal, bool linear)
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !linear;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = 2048;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 50 });
                ti.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }

            string matPath = ArtDir + "/M_Farmer_" + label + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", Import(colour, false, false));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", Import(normal, true, true));
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", Import(mask, false, true));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 1f);   // the map's alpha is the smoothness
            mat.SetTexture("_OcclusionMap", Import(ao, false, true));
            mat.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(mat);
            log.AppendLine($"farmer material {label}: colour, normal, metal/smoothness, occlusion");
            return mat;
        }

        static void CopyOnce(string from, string to) { if (!File.Exists(to)) File.Copy(from, to); }

        // URP Lit reads metallic from R and smoothness from A
        static void PackMetalSmooth(string metallicPath, string roughnessPath, string outPath)
        {
            var metal = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            var rough = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            metal.LoadImage(File.ReadAllBytes(metallicPath));
            rough.LoadImage(File.ReadAllBytes(roughnessPath));
            var m = metal.GetPixels32(); var r = rough.GetPixels32();
            var o = new Color32[m.Length];
            for (int i = 0; i < m.Length; i++) o[i] = new Color32(m[i].r, m[i].r, m[i].r, (byte)(255 - r[i].r));
            var outTex = new Texture2D(metal.width, metal.height, TextureFormat.RGBA32, false, true);
            outTex.SetPixels32(o);
            File.WriteAllBytes(outPath, outTex.EncodeToPNG());
            Object.DestroyImmediate(metal); Object.DestroyImmediate(rough); Object.DestroyImmediate(outTex);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
