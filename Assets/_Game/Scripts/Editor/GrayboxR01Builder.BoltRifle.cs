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

            var mats = new[] { GunMaterial(BoltArt, "M_BoltRifle", "T_BoltRifle", 1024, 0.62f, log), GunMaterial(BoltArt, "M_BoltRifleScope", "T_BoltRifleScope", 512, 0.5f, log),
                               GunMaterial(BoltArt, "M_BoltRifleMag", "T_BoltRifleMag", 512, 0.6f, log) };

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
            kit.animations = closedRifleClips;   // the hunting rifle's rig and clips, loaded from the right
            kit.modelOffset = RifleModelOffset;
            kit.hipPosition = BoltHipPosition;
            kit.aimPosition = BoltAimPosition;
            kit.muzzle = BoltMuzzle;
            kit.motion ??= new WeaponMotionSettings();
            MeasureKick(kit, log);
            EditorUtility.SetDirty(kit);
            return kit;
        }

        /// <summary>A gun's material (URP Lit) from its three maps: colour, normals, and a mask with metal in red, occlusion in
        /// green and smoothness in alpha.</summary>
        static Material GunMaterial(string art, string name, string maps, int max, float smoothness, StringBuilder log)
        {
            Texture2D Map(string what, TextureImporterType type, bool colour)
            {
                string file = $"{art}/Textures/{maps}_{what}.png";
                var ti = AssetImporter.GetAtPath(file) as TextureImporter;
                if (!ti) { log.AppendLine("WARNING: gun texture missing: " + file); return null; }
                var android = ti.GetPlatformTextureSettings("Android");
                if (ti.textureType != type || ti.sRGBTexture != colour || ti.maxTextureSize != max || !android.overridden || android.format != TextureImporterFormat.ASTC_6x6)
                {
                    ti.textureType = type; ti.sRGBTexture = colour; ti.maxTextureSize = max; ti.mipmapEnabled = true;
                    ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                        { name = "Android", overridden = true, maxTextureSize = max, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 50 });
                    ti.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            }
            string p = $"{art}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, p); log.AppendLine("created " + p); }
            m.SetTexture("_BaseMap", Map("Albedo", TextureImporterType.Default, true));
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BumpMap", Map("Normal", TextureImporterType.NormalMap, false)); m.EnableKeyword("_NORMALMAP");
            var mask = Map("Mask", TextureImporterType.Default, false);
            m.SetTexture("_MetallicGlossMap", mask); m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetTexture("_OcclusionMap", mask); m.EnableKeyword("_OCCLUSIONMAP");
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_ReceiveShadows", 0f); m.EnableKeyword("_RECEIVE_SHADOWS_OFF");   // overlay camera: no shadow map of its own
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The parts of its mesh are the rifle, its scope (along y) and the magazine.</summary>
        const int BoltScope = 1;

        /// <summary>The bolt rifle whole, from its source file (the view model's has no butt), as a plain mesh: a metre long, z toward
        /// the muzzle, y toward the scope.</summary>
        static Mesh WholeBoltRifle(GameObject viewModel, out Material[] materials)
        {
            materials = viewModel.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "BoltRifle").sharedMaterials;
            var file = AssetDatabase.LoadAssetAtPath<GameObject>(BoltArt + "/Model/FP_BoltRifle.fbx").GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "BoltRifle");
            var plain = WeaponKitBuilder.RoundTurned(file.sharedMesh, BoltScope, 1);
            Vector3 bolt = plain.bindposes[System.Array.FindIndex(file.bones, b => b.name == "Bolt1")].inverse.MultiplyPoint3x4(Vector3.zero);
            var size = plain.bounds.size;
            var frame = Matrix4x4.Scale(Vector3.one / Mathf.Max(size.x, size.y, size.z)) * GunFrame(plain.bounds, bolt, plain.GetSubMesh(BoltScope).bounds.center, out _);
            plain.boneWeights = null;
            plain.bindposes = new Matrix4x4[0];
            var mesh = new Mesh { name = "BoltRifle" };
            mesh.CombineMeshes(Enumerable.Range(0, plain.subMeshCount).Select(i => new CombineInstance { mesh = plain, subMeshIndex = i, transform = frame }).ToArray(), false, true);
            mesh.RecalculateBounds();
            Object.DestroyImmediate(plain);
            return mesh;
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

                var oldMats = new[] { AssetDatabase.LoadAssetAtPath<Material>(RifleArt + "/Materials/M_HuntingRifle.mat"),
                                      AssetDatabase.LoadAssetAtPath<Material>(RifleArt + "/Materials/M_HuntingRifle_Magazine.mat") };
                var parts = new List<SkinnedMeshRenderer>();
                foreach (var from in src.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.name == "BoltRifle" || s.name == ClipName))
                {
                    var mesh = from.name == ClipName ? Object.Instantiate(from.sharedMesh) : WeaponKitBuilder.RoundTurned(from.sharedMesh, BoltScope, 1);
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
                    r.sharedMaterials = from.name == ClipName ? oldMats : gunMats;   // the clip's rounds keep the old file's brass
                    r.localBounds = oldGun.localBounds;
                    parts.Add(r);
                }
                Object.DestroyImmediate(oldGun.gameObject);
                DropLooseClip(go);
                return SaveOnRifleRig(go, parts, BoltGenerated, log);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(src); }
        }

        /// <summary>The stripper clip and the cartridges that the reloads move, from the hunting rifle's own file.</summary>
        internal const string ClipName = "RifleClip";

        /// <summary>
        /// The last steps for a gun with a closed receiver on the hunting rifle's rig: of its parts only what the camera sees over
        /// its clips, in fewer triangles where it shows least; the arms every gun shares; the rig's animator. Saved under its name.
        /// </summary>
        static GameObject SaveOnRifleRig(GameObject go, IReadOnlyList<SkinnedMeshRenderer> parts, string generated, StringBuilder log)
        {
            AnimationClip Clip(string role) => closedRifleClips[WeaponViewModel.RoleClip(role)];
            var clips = WeaponKitBuilder.Roles.Select(Clip).Where(c => c).ToArray();
            var visible = WeaponKitBuilder.SampleVisibility(go, clips, new[] { BoltHipPosition, BoltAimPosition }, RifleModelOffset, 55f, 2.4f, 14f);
            int before = 0, trimmedTo = 0, after = 0;
            foreach (var r in parts)
            {
                var full = r.sharedMesh;
                before += MeshReducer.Triangles(full);
                r.sharedMesh = WeaponKitBuilder.TrimHidden(full, visible[r], "FP_" + r.name) ?? full;
                trimmedTo += MeshReducer.Triangles(r.sharedMesh);
                if (r.sharedMesh != full) Object.DestroyImmediate(full);
            }
            var views = WeaponKitBuilder.SampleViews(go, WeaponKitBuilder.Moments(Clip), BoltHipPosition, RifleModelOffset);
            foreach (var r in parts)
            {
                var trimmed = r.sharedMesh;
                var light = WeaponKitBuilder.Lighten(r, views, r.name == ClipName ? WeaponKitBuilder.SpareTriangles : WeaponKitBuilder.GunTriangles);
                if (light != trimmed) Object.DestroyImmediate(trimmed);
                after += MeshReducer.Triangles(light);
                r.sharedMesh = WeaponKitBuilder.SaveMesh(light, $"{generated}/FP_{r.name}.asset");
            }
            log.AppendLine($"{go.name}: {before} triangles, {trimmedTo} after removing what the camera never sees, {after} after reducing");

            TakeArms(go);
            foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                s.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                s.receiveShadows = false;
                s.updateWhenOffscreen = true;
                s.skinnedMotionVectors = false;
            }

            var animator = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            animator.runtimeAnimatorController = closedRifleClips;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var idle = Clip(WeaponViewModel.Idle);
            if (idle) idle.SampleAnimation(go, 0f);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            return PrefabUtility.SaveAsPrefabAsset(go, $"{WeaponPrefabDir}/{go.name}.prefab");
        }
    }
}
