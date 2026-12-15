using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.Weapons;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The bolt-action rifle, day 7 of the login ladder (M4): a longer, heavier rifle with a real scope, on the hunting
    /// rifle's own rig so it uses the same arms and clips. The gun's model ("Remington Model 700 BDL" by haoliu95 on
    /// Sketchfab, CC BY; maker marks painted out) was fitted to the old rifle in Blender (Tools/Blender/build_bolt_rifle.py),
    /// which writes FP_BoltRifle.fbx with the skeleton and meshes only: Blender's round trip spoils the clips. Here
    /// its meshes go onto the original rig bone by bone, so the original clips drive them.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string BoltArt = "Assets/_Game/Art/Weapons/BoltRifle";
        const string BoltGenerated = BoltArt + "/Generated";

        static readonly Vector3 BoltHipPosition = Vector3.zero;
        static readonly Vector3 BoltAimPosition = new Vector3(0f, 0f, 0.05f);
        /// <summary>Just past the longer barrel's tip in the idle pose.</summary>
        static readonly Vector3 BoltMuzzle = new Vector3(0.04f, -0.033f, 0.845f);

        /// <summary>Set by Build(): the player's loadout offers it when the save owns it.</summary>
        static WeaponKit boltRifleKit;

        static WeaponKit EnsureBoltRifleKit(StringBuilder log)
        {
            string model = BoltArt + "/Model/FP_BoltRifle.fbx", rig = RifleArt + "/Model/FP_HuntingRifle.fbx";
            if (rifleKit == null || !File.Exists(model)) { log.AppendLine("bolt rifle: no model or no hunting rifle, skipped"); return null; }
            foreach (var f in new[] { BoltArt + "/Materials", BoltGenerated }) EnsureFolder(f);

            var mi = (ModelImporter)AssetImporter.GetAtPath(model);
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None || mi.importAnimation || mi.animationType != ModelImporterAnimationType.Generic)
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = false;
                mi.SaveAndReimport();
            }

            Texture2D Tex(string name, bool normal, int max)
            {
                string p = $"{BoltArt}/Textures/{name}";
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                if (!ti) { log.AppendLine("WARNING: bolt rifle texture missing: " + name); return null; }
                bool sRGB = name.EndsWith("_Albedo.png");
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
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

            // URP Lit; the mask maps (prep_bolt_rifle.py) hold metal in red, occlusion in green and smoothness in alpha
            Material Lit(string name, string tex, int max, float smoothness)
            {
                string p = $"{BoltArt}/Materials/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, p); log.AppendLine("created " + p); }
                m.SetTexture("_BaseMap", Tex(tex + "_Albedo.png", false, max));
                m.SetColor("_BaseColor", Color.white);
                m.SetTexture("_BumpMap", Tex(tex + "_Normal.png", true, max)); m.EnableKeyword("_NORMALMAP");
                var mask = Tex(tex + "_Mask.png", false, max);
                m.SetTexture("_MetallicGlossMap", mask); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetTexture("_OcclusionMap", mask); m.EnableKeyword("_OCCLUSIONMAP");
                m.SetFloat("_Smoothness", smoothness);
                m.SetFloat("_ReceiveShadows", 0f); m.EnableKeyword("_RECEIVE_SHADOWS_OFF");   // overlay camera: no shadow map of its own
                EditorUtility.SetDirty(m);
                return m;
            }
            var mats = new[] { Lit("M_BoltRifle", "T_BoltRifle", 1024, 0.62f), Lit("M_BoltRifleScope", "T_BoltRifleScope", 512, 0.5f), Lit("M_BoltRifleMag", "T_BoltRifleMag", 512, 0.6f) };

            // handling: steadier, a stronger scope, a quicker bolt; longer reach and a harder hit; a slower reload
            // (plan section 9: long range, high damage, slow reload). Set once; tune in the asset after that.
            var def = EnsureAsset<WeaponDefinition>(WeaponsDataDir + "/Weapon_BoltRifle.asset", log);
            if (def.itemId != Game.Economy.LoginRules.RifleId)
            {
                def.displayName = "Bolt-action rifle";
                def.itemId = Game.Economy.LoginRules.RifleId;
                def.magazineSize = 5;
                def.cycleSeconds = 0.9f;
                def.reloadSeconds = 3.0f;
                def.muzzleVelocity = 900f;
                def.maxRange = 600f;
                def.damageMultiplier = 1.35f;
                def.scopeFieldOfView = 9f;
                def.scopeSwayDegrees = 0.4f;
                def.recoilDegrees = 6f;
                def.shotHeardRadius = 300f;
                EditorUtility.SetDirty(def);
            }

            if (audioAssets != null && audioAssets.boltShot && def.shotSound != audioAssets.boltShot) { def.shotSound = audioAssets.boltShot; EditorUtility.SetDirty(def); }

            var prefab = BuildBoltRifleViewModel(rig, model, mats, log);
            var kit = EnsureAsset<WeaponKit>(WeaponsDataDir + "/Kit_BoltRifle.asset", log);
            kit.definition = def;
            kit.viewModel = prefab;
            kit.animations = rifleKit.animations;   // the same rig and clips as the hunting rifle
            kit.modelOffset = RifleModelOffset;
            kit.hipPosition = BoltHipPosition;
            kit.aimPosition = BoltAimPosition;
            kit.muzzle = BoltMuzzle;
            kit.motion ??= new WeaponMotionSettings();
            EditorUtility.SetDirty(kit);
            return kit;
        }

        /// <summary>
        /// The hunting rifle's rig and arms with the bolt rifle in place of its gun. The new file's bones stand in the
        /// rig's default pose while the gun was fitted to the old gun's bind pose, so each bone's bind pose is worked
        /// out again from the old gun's: bind' = oldBind⁻¹ · newBone · newBindpose.
        /// </summary>
        static GameObject BuildBoltRifleViewModel(string rigPath, string modelPath, Material[] gunMats, StringBuilder log)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(rigPath));
            var src = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
            try
            {
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = "VM_BoltRifle";
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                src.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var bones = go.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                var oldGun = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "HuntingRifle");
                var oldBind = new Dictionary<string, Matrix4x4>();
                for (int k = 0; k < oldGun.bones.Length; k++)
                    oldBind[oldGun.bones[k].name] = oldGun.transform.localToWorldMatrix * oldGun.sharedMesh.bindposes[k].inverse;

                var parts = new List<SkinnedMeshRenderer>();
                foreach (var from in src.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.name == "BoltRifle" || s.name == "RifleClip"))
                {
                    var mesh = Object.Instantiate(from.sharedMesh);
                    mesh.name = from.sharedMesh.name;
                    var binds = mesh.bindposes;
                    var to = new Transform[from.bones.Length];
                    for (int j = 0; j < from.bones.Length; j++)
                    {
                        string n = from.bones[j].name;
                        to[j] = bones[n];
                        var bindWorld = oldBind.TryGetValue(n, out var b) ? b : to[j].localToWorldMatrix;
                        binds[j] = bindWorld.inverse * from.bones[j].localToWorldMatrix * binds[j];
                    }
                    mesh.bindposes = binds;
                    var holder = new GameObject(from.name);
                    holder.transform.SetParent(oldGun.transform.parent, false);
                    var r = holder.AddComponent<SkinnedMeshRenderer>();
                    r.bones = to;
                    r.rootBone = from.rootBone ? bones[from.rootBone.name] : oldGun.rootBone;
                    r.sharedMesh = mesh;
                    r.localBounds = oldGun.localBounds;
                    parts.Add(r);
                }
                Object.DestroyImmediate(oldGun.gameObject);
                foreach (var t in go.GetComponentsInChildren<MeshRenderer>(true).Where(m => m.name == "HuntingRifle_Clip").ToArray())
                    Object.DestroyImmediate(t.gameObject);

                // only what the camera sees, over the same clips as the hunting rifle
                var clips = new[] { WeaponViewModel.Ready, WeaponViewModel.Idle, WeaponViewModel.Fire, WeaponViewModel.Reload, WeaponViewModel.ReloadEmpty }
                    .Select(role => rifleKit.animations[WeaponViewModel.RoleClip(role)]).Where(c => c).ToArray();
                var visible = WeaponKitBuilder.SampleVisibility(go, clips, new[] { BoltHipPosition, BoltAimPosition }, RifleModelOffset, 55f, 2.4f, 14f);
                int before = 0, after = 0;
                foreach (var r in parts)
                {
                    var full = r.sharedMesh;
                    before += full.triangles.Length / 3;
                    string meshName = "FP_" + r.name;
                    var trimmed = WeaponKitBuilder.TrimHidden(full, visible[r], meshName) ?? full;
                    after += trimmed.triangles.Length / 3;
                    r.sharedMesh = WeaponKitBuilder.SaveMesh(trimmed, $"{BoltGenerated}/{meshName}.asset");
                    if (trimmed != full) Object.DestroyImmediate(full);
                }
                log.AppendLine($"bolt rifle: {before} triangles, {after} after removing what the camera never sees");

                // the arms as the hunting rifle has them: trimmed, with jacket sleeves
                var arms = AssetDatabase.LoadAssetAtPath<Material>(RifleArt + "/Materials/M_FPArms.mat");
                var oldMats = new[] { AssetDatabase.LoadAssetAtPath<Material>(RifleArt + "/Materials/M_HuntingRifle.mat"),
                                      AssetDatabase.LoadAssetAtPath<Material>(RifleArt + "/Materials/M_HuntingRifle_Magazine.mat") };
                foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (s.name.StartsWith("Arm"))
                    {
                        var trimmedArm = AssetDatabase.LoadAssetAtPath<Mesh>($"{RifleGenerated}/FP_{s.name.Replace(',', '_').Replace('.', '_')}.asset");
                        if (trimmedArm) s.sharedMesh = trimmedArm;
                        s.sharedMaterials = new[] { arms };
                    }
                    else s.sharedMaterials = s.name == "RifleClip" ? oldMats : gunMats;   // the clip's rounds keep the old file's brass
                    s.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    s.receiveShadows = false;
                    s.updateWhenOffscreen = true;
                    s.skinnedMotionVectors = false;
                }

                var animator = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
                animator.runtimeAnimatorController = rifleKit.animations;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var idle = rifleKit.animations[WeaponViewModel.RoleClip(WeaponViewModel.Idle)];
                if (idle) idle.SampleAnimation(go, 0f);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                return PrefabUtility.SaveAsPrefabAsset(go, $"{WeaponPrefabDir}/VM_BoltRifle.prefab");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(src); }
        }
    }
}
