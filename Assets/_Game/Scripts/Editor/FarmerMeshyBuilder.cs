using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor
{
    /// <summary>
    /// The farmer, made in Meshy and rigged in Mixamo (owner, 2026-12-04: the Sketchfab farmer's hand-mapped rig bent
    /// the hands and arms on the rifle and the goat). Meshy text-to-3D, Smart Topology (meshy-t2.5, about 15.8k
    /// triangles), T-pose, PBR textures; Mixamo auto-rig (standard skeleton); Mixamo animations downloaded without
    /// skin. Sources stay raw in SourceAssets/Downloads/Meshy/Farmer and SourceAssets/Downloads/Mixamo/Farmer. This copies
    /// them into the project, imports the model and every clip as Humanoid on the farmer's own avatar, packs the PBR
    /// maps for URP Lit, builds the intro's animator controller and saves Prefabs/Characters/Farmer.prefab (replacing
    /// the Sketchfab farmer's). Safe to run again.
    /// </summary>
    public static class FarmerMeshyBuilder
    {
        const string MeshySrc = "SourceAssets/Downloads/Meshy/Farmer";
        const string MixamoSrc = "SourceAssets/Downloads/Mixamo/Farmer";
        const string ArtDir = "Assets/_Game/Art/Characters/FarmerMeshy";
        const string FbxPath = ArtDir + "/Farmer_Meshy.fbx";
        const string AnimDir = "Assets/_Game/Animation/Human/Farmer";
        public const string ControllerPath = "Assets/_Game/Animation/Controllers/Farmer_Story.controller";
        // the Lean state's frame (normalized time of the put-down clip); IntroCutscene sets it
        public const string LeanTimeParameter = "LeanTime";
        const float Height = 1.75f;           // metres, a grown man (the file is about 1.02 m tall)
        const float FileHeight = 1.016f;

        /// <summary>The clips: file, state name in the controller, loops, (the walk and run were downloaded in place).</summary>
        static readonly (string file, string state, bool loop)[] Clips =
        {
            ("Farmer@BreathingIdle.fbx", "Idle", true),
            ("Farmer@Walking.fbx", "Walk", true),
            ("Farmer@SlowRun.fbx", "Run", true),
            ("Farmer@RifleIdle.fbx", "RifleIdle", true),
            ("Farmer@LiftingObject.fbx", "PickUp", false),         // Mixamo "Lifting Object": a squat, both hands under it, up
            ("Farmer@CarryingWalk.fbx", "CarryWalk", true),        // Mixamo "Walking" (carrying someone), in place
            ("Farmer@CarryingIdle.fbx", "CarryIdle", true),        // Mixamo "Carrying" (someone, idle): both arms cradle at the chest
            ("Farmer@TenderPlacement.fbx", "PutDown", false),      // Mixamo "Tender Placement": laying someone on a bed
            ("Farmer@KneelingDown.fbx", "KneelDown", false),
            ("Farmer@KneelingInspecting.fbx", "KneelWork", true),
            ("Farmer@YellingOut.fbx", "Yell", false),
        };

        [MenuItem("Game/Characters/Build Farmer (Meshy + Mixamo)")]
        public static void BuildMenu() => Debug.Log(Build());

        public static string Build()
        {
            var log = new StringBuilder();
            EnsureFolder(ArtDir); EnsureFolder(ArtDir + "/Textures"); EnsureFolder(AnimDir); EnsureFolder("Assets/_Game/Prefabs/Characters");

            // the model, a Humanoid with its own avatar
            CopyOnce(MeshySrc + "/Farmer_Rigged_Mixamo.fbx", FbxPath);
            AssetDatabase.ImportAsset(FbxPath);
            var mi = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            mi.globalScale = Height / FileHeight;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = false;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
            mi.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault();
            log.AppendLine($"farmer (Meshy + Mixamo): Humanoid avatar {(avatar && avatar.isValid && avatar.isHuman ? "valid" : "INVALID")}, scale {mi.globalScale:0.00}");

            // the clips, retargeted through the same avatar; the body stays where the cutscene puts it
            var clips = new System.Collections.Generic.Dictionary<string, AnimationClip>();
            foreach (var (file, state, loop) in Clips)
            {
                string dst = AnimDir + "/" + file;
                CopyOnce(MixamoSrc + "/" + file, dst);
                AssetDatabase.ImportAsset(dst);
                var ai = (ModelImporter)AssetImporter.GetAtPath(dst);
                ai.globalScale = Height / FileHeight;
                ai.animationType = ModelImporterAnimationType.Human;
                ai.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                ai.sourceAvatar = avatar;
                ai.materialImportMode = ModelImporterMaterialImportMode.None;
                ai.importAnimation = true;
                var defaults = ai.defaultClipAnimations;
                foreach (var c in defaults)
                {
                    c.name = state;
                    c.loopTime = loop;
                    c.loopPose = loop;
                    c.lockRootRotation = true; c.keepOriginalOrientation = true;          // turning is the cutscene's job
                    c.lockRootHeightY = true; c.keepOriginalPositionY = true;             // feet stay on the ground
                    c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;         // so is moving
                    // "Tender Placement" steps 0.4 m forward to the bed: left out of the pose (root motion, which the
                    // farmer does not apply), he stays at the table's edge and only leans over it
                    if (state == "PutDown") c.lockRootPositionXZ = false;
                }
                ai.clipAnimations = defaults;
                ai.SaveAndReimport();
                clips[state] = AssetDatabase.LoadAllAssetsAtPath(dst).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            }
            log.AppendLine($"farmer clips: {clips.Count} Mixamo animations, Humanoid on the farmer's avatar");

            var mat = BuildMaterial(log);
            var controller = BuildController(clips, log);

            // the prefab, at the path the intro builder reads
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                go.name = "Farmer";
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.sharedMaterial = mat;
                    smr.shadowCastingMode = ShadowCastingMode.On;
                    smr.updateWhenOffscreen = false;
                }
                var animator = go.GetComponent<Animator>();
                if (!animator) animator = go.AddComponent<Animator>();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (!go.GetComponent<Game.Hunt.FarmerHandsIK>()) go.AddComponent<Game.Hunt.FarmerHandsIK>();
                PrefabUtility.SaveAsPrefabAsset(go, CharacterBuilder.FarmerPrefabPath);
            }
            finally { Object.DestroyImmediate(go); }
            log.AppendLine("saved " + CharacterBuilder.FarmerPrefabPath + " (Meshy farmer)");
            return log.ToString();
        }

        static UnityEditor.Animations.AnimatorController BuildController(System.Collections.Generic.Dictionary<string, AnimationClip> clips, StringBuilder log)
        {
            // kept and emptied, not deleted and made again: a controller remade at the same path left the prefab
            // (and the intro's farmer) without one until the next reimport
            var ctrl = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ControllerPath)
                    ?? UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var layers = ctrl.layers;
            layers[0].iKPass = true;   // FarmerHandsIK: the hands on the goat he carries
            ctrl.layers = layers;
            var sm = ctrl.layers[0].stateMachine;
            foreach (var old in sm.states) sm.RemoveState(old.state);
            foreach (var p in ctrl.parameters) ctrl.RemoveParameter(p);
            ctrl.AddParameter(LeanTimeParameter, AnimatorControllerParameterType.Float);
            foreach (var (_, state, _) in Clips)
            {
                var s = sm.AddState(state);
                s.motion = clips[state];
                if (state == "Idle") sm.defaultState = s;
                // "Tender Placement" kneels to a low bed in its middle; the table is at his waist, so the cutscene plays
                // its lean (to n 0.28) and then cross-fades to its rise (from n 0.75) in this second state
                if (state == "PutDown")
                {
                    sm.AddState("PutDownRise").motion = clips[state];
                    // and one pose of it held, leaning over the goat to treat it: its frame comes from the LeanTime
                    // parameter (a state at speed 0 entered with a time offset stays on its first frame: Unity
                    // scales the offset by the speed), which the cutscene sets to the knee-dip lean
                    var lean = sm.AddState("Lean");
                    lean.motion = clips[state];
                    lean.timeParameterActive = true;
                    lean.timeParameter = LeanTimeParameter;
                }
            }
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            log.AppendLine("saved " + ControllerPath);
            return ctrl;
        }

        // Meshy's PBR maps: colour, normal, and metallic + roughness packed for URP Lit (metallic in R, smoothness in A)
        static Material BuildMaterial(StringBuilder log)
        {
            string colour = ArtDir + "/Textures/T_FarmerMeshy_Color.png", normal = ArtDir + "/Textures/T_FarmerMeshy_Normal.png";
            string mask = ArtDir + "/Textures/T_FarmerMeshy_MetalSmooth.png";
            CopyOnce(MeshySrc + "/texture_0.png", colour);
            CopyOnce(MeshySrc + "/texture_0_normal.png", normal);
            if (!File.Exists(mask)) PackMetalSmooth(MeshySrc + "/texture_0_metallic.png", MeshySrc + "/texture_0_roughness.png", mask);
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
            string matPath = ArtDir + "/M_FarmerMeshy.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", Import(colour, false, false));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", Import(normal, true, true));
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", Import(mask, false, true));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 1f);
            EditorUtility.SetDirty(mat);
            log.AppendLine("farmer material: Meshy colour, normal, metal/smoothness");
            return mat;
        }

        static void PackMetalSmooth(string metallicPath, string roughnessPath, string outPath)
        {
            var metal = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            var rough = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            metal.LoadImage(File.ReadAllBytes(metallicPath));
            rough.LoadImage(File.ReadAllBytes(roughnessPath));
            if (metal.width != rough.width) metal.Reinitialize(rough.width, rough.height);   // a flat metallic map can be small
            var m = metal.GetPixels32(); var r = rough.GetPixels32();
            var o = new Color32[r.Length];
            for (int i = 0; i < o.Length; i++) { byte mv = i < m.Length ? m[i].r : (byte)0; o[i] = new Color32(mv, mv, mv, (byte)(255 - r[i].r)); }
            var outTex = new Texture2D(rough.width, rough.height, TextureFormat.RGBA32, false, true);
            outTex.SetPixels32(o);
            File.WriteAllBytes(outPath, outTex.EncodeToPNG());
            Object.DestroyImmediate(metal); Object.DestroyImmediate(rough); Object.DestroyImmediate(outTex);
        }

        static void CopyOnce(string from, string to) { if (!File.Exists(to)) File.Copy(from, to); }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
