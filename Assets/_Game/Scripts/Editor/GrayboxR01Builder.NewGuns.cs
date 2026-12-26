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
    /// The rifles for sale on the gun rack (owner, 2026-12-25), on the hunting rifle's rig: the same arms, the same clips.
    /// The models come from the owner's set "Best Sniper Rifles Ready". There each is one solid piece with a painted
    /// bolt; Tools/Blender/repair_rifles.py cuts that off, cleans the paint and writes FP_(kit).fbx, already in its place in the frame
    /// of the rig's gun (metres from the weapon bone: x right, y up, z to the muzzle), with a channel for a bolt and a notch
    /// for its handle. Here each gets the bolt-action rifle's own bolt, which the clips move.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        struct NewGun
        {
            /// <summary>Its kit (Kit_...), and its folder in Art.</summary>
            public string kit;
            public string displayName, itemId;
            /// <summary>For a model without a scope: where the eyepiece of ours begins (m before the weapon bone).</summary>
            public float ourScopeAt;
            /// <summary>What it does differently from the hunting rifle. Written once; tuned in the asset after that.</summary>
            public System.Action<WeaponDefinition> handling;
            /// <summary>Its shot, when it does not sound like the hunting rifle's.</summary>
            public System.Func<AudioAssets, Game.Core.Audio.SoundCue> shot;
        }

        static readonly NewGun[] newGuns =
        {
            new NewGun { kit = "OakClassic", displayName = "Oak Classic", itemId = "weapon_oak_classic", handling = d =>
                { d.muzzleVelocity = 860f; d.maxRange = 450f; d.scopeFieldOfView = 12f; d.scopeSwayDegrees = 0.45f; } },
            new NewGun { kit = "AmmoStock", displayName = "Ammo Stock", itemId = "weapon_ammo_stock", handling = d =>
                { d.reloadSeconds = 1.8f; d.cycleSeconds = 0.95f; d.scopeFieldOfView = 13f; } },
            new NewGun { kit = "CamoSilencer", displayName = "Camo Silencer", itemId = "weapon_camo_silencer", ourScopeAt = 0.09f, shot = a => a.silencedShot, handling = d =>
                { d.shotHeardRadius = 90f; d.flashSize = 0.3f; d.muzzleVelocity = 720f; d.maxRange = 300f; d.damageMultiplier = 0.9f; d.scopeFieldOfView = 12f; } },
            new NewGun { kit = "StagHunter", displayName = "Stag Hunter", itemId = "weapon_stag_hunter", shot = a => a.boltShot, handling = d =>
                { d.muzzleVelocity = 950f; d.maxRange = 700f; d.scopeFieldOfView = 7.5f; d.scopeSwayDegrees = 0.38f; d.cycleSeconds = 1.4f; d.reloadSeconds = 3.4f; d.recoilDegrees = 7f; } },
        };

        static string NewGunArt(string kit) => "Assets/_Game/Art/Weapons/" + kit;
        static string NewGunModel(string kit) => $"{NewGunArt(kit)}/Model/FP_{kit}.fbx";

        /// <summary>The kits of the new guns that are there. One without a model is left out.</summary>
        static void EnsureNewGunKits(StringBuilder log)
        {
            if (rifleKit == null || boltRifleKit == null) return;   // (their rig, their bolt)
            foreach (var gun in newGuns)
            {
                if (!File.Exists(NewGunModel(gun.kit))) { log.AppendLine($"{gun.displayName}: no model, left out"); continue; }
                foreach (var f in new[] { "/Materials", "/Generated" }) EnsureFolder(NewGunArt(gun.kit) + f);
                ImportNewGun(gun.kit);
                GunMaterial(NewGunArt(gun.kit), "M_" + gun.kit, "T_" + gun.kit, 1024, 0.62f, log);

                var def = EnsureAsset<WeaponDefinition>($"{WeaponsDataDir}/Weapon_{gun.kit}.asset", log);
                if (def.itemId != gun.itemId)
                {
                    EditorUtility.CopySerialized(rifleKit.definition, def);
                    def.name = "Weapon_" + gun.kit;
                    def.displayName = gun.displayName;
                    def.itemId = gun.itemId;
                    def.scopeUpgradeItem = "";   // the workshop's scope is the hunting rifle's
                    def.description = "";
                    def.picture = null;
                    gun.handling(def);
                    EditorUtility.SetDirty(def);
                }
                var shot = audioAssets != null && gun.shot != null ? gun.shot(audioAssets) : null;
                if (shot && def.shotSound != shot) { def.shotSound = shot; EditorUtility.SetDirty(def); }
                var kit = EnsureAsset<WeaponKit>($"{WeaponsDataDir}/Kit_{gun.kit}.asset", log);
                kit.definition = def;
                kit.viewModel = BuildNewGunViewModel(gun, log, out kit.muzzle);
                kit.animations = closedRifleClips;
                kit.modelOffset = RifleModelOffset;
                kit.hipPosition = BoltHipPosition;
                kit.aimPosition = BoltAimPosition;
                kit.motion ??= new WeaponMotionSettings();
                MeasureKick(kit, log);
                EditorUtility.SetDirty(kit);
            }
        }

        /// <summary>The model as it is written: its own normals, no rounding ("mesh compression" crumpled the hunting rifle for a month).</summary>
        static void ImportNewGun(string kit)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(NewGunModel(kit));
            if (mi.materialImportMode == ModelImporterMaterialImportMode.None && mi.animationType == ModelImporterAnimationType.None && !mi.importAnimation
                && mi.meshCompression == ModelImporterMeshCompression.Off && mi.importNormals == ModelImporterNormals.Import) return;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.importNormals = ModelImporterNormals.Import;
            mi.SaveAndReimport();
        }

        /// <summary>
        /// The gun with the bolt-action rifle's bolt in it, every triangle, in the frame of the rig's gun and bound to two
        /// bones, "Weapon" and "Bolt1". Two materials: the gun's own and the bolt-action rifle's.
        /// </summary>
        static Mesh WithBolt(string kit, out Material[] materials)
        {
            materials = new[] { AssetDatabase.LoadAssetAtPath<Material>($"{NewGunArt(kit)}/Materials/M_{kit}.mat"), AssetDatabase.LoadAssetAtPath<Material>(BoltArt + "/Materials/M_BoltRifle.mat") };
            static SkinnedMeshRenderer Skin(string model, string name) =>
                AssetDatabase.LoadAssetAtPath<GameObject>(model).GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == name);
            var rig = Skin(RifleArt + "/Model/FP_HuntingRifle.fbx", "HuntingRifle");
            var other = Skin(BoltArt + "/Model/FP_BoltRifle.fbx", "BoltRifle");   // (its bones stand where the old gun was bound to them)
            var gun = AssetDatabase.LoadAssetAtPath<GameObject>(NewGunModel(kit)).GetComponentInChildren<MeshFilter>();

            // from a bone, and from the file's space, to the gun's frame
            Matrix4x4 Bound(string bone) => rig.transform.localToWorldMatrix * rig.sharedMesh.bindposes[BoneOf(rig, bone)].inverse;
            var toGun = Matrix4x4.TRS(Vector3.zero, Quaternion.Inverse(OnWeaponBone), Vector3.one * rig.bones[BoneOf(rig, "Weapon")].lossyScale.x) * Bound("Weapon").inverse;

            var at = new List<Vector3>(); var normals = new List<Vector3>(); var tangents = new List<Vector4>(); var uv = new List<Vector2>(); var weights = new List<BoneWeight>();
            // some triangles of a mesh, with only the points they need
            int[] Take(Mesh from, IEnumerable<int> triangles, Matrix4x4 place, int bone)
            {
                var v = from.vertices; var n = from.normals; var t = from.tangents; var u = from.uv;
                var moved = new Dictionary<int, int>();
                return triangles.Select(i =>
                {
                    if (moved.TryGetValue(i, out int k)) return k;
                    at.Add(place.MultiplyPoint3x4(v[i]));
                    normals.Add(place.MultiplyVector(n[i]).normalized);
                    Vector3 d = place.MultiplyVector(t[i]).normalized;
                    tangents.Add(new Vector4(d.x, d.y, d.z, t[i].w));
                    uv.Add(u[i]);
                    weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
                    return moved[i] = at.Count - 1;
                }).ToArray();
            }
            var gunTriangles = Take(gun.sharedMesh, gun.sharedMesh.triangles, gun.transform.localToWorldMatrix, 0);
            int bolt = BoneOf(other, "Bolt1");
            var skin = other.sharedMesh.boneWeights;
            var all = other.sharedMesh.GetTriangles(0);
            var ofBolt = Enumerable.Range(0, all.Length / 3).Where(f => Enumerable.Range(3 * f, 3).All(i => skin[all[i]].boneIndex0 == bolt)).SelectMany(f => Enumerable.Range(3 * f, 3)).Select(i => all[i]);
            var boltTriangles = Take(other.sharedMesh, ofBolt, toGun * other.bones[bolt].localToWorldMatrix * other.sharedMesh.bindposes[bolt], 1);

            var mesh = new Mesh { name = kit, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(at); mesh.SetNormals(normals); mesh.SetTangents(tangents); mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(gunTriangles, 0); mesh.SetTriangles(boltTriangles, 1);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = new[] { Bound("Weapon").inverse * toGun.inverse, Bound("Bolt1").inverse * toGun.inverse };
            mesh.RecalculateBounds();
            return mesh;
        }

        static int BoneOf(SkinnedMeshRenderer r, string name) => System.Array.FindIndex(r.bones, b => b.name == name);

        /// <summary>The hunting rifle's rig and arms with this gun in place of its gun, and the clip of its reloads.</summary>
        static GameObject BuildNewGunViewModel(NewGun gun, StringBuilder log, out Vector3 muzzle)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RifleArt + "/Model/FP_HuntingRifle.fbx"));
            try
            {
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.name = "VM_" + gun.kit;
                DropLooseClip(go);
                var r = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "HuntingRifle");
                var mesh = WithBolt(gun.kit, out var materials);
                r.name = gun.kit;
                r.bones = new[] { r.bones[BoneOf(r, "Weapon")], r.bones[BoneOf(r, "Bolt1")] };
                r.sharedMesh = mesh;
                r.sharedMaterials = materials;

                var clip = new GameObject(ClipName).AddComponent<SkinnedMeshRenderer>();
                clip.transform.SetParent(r.transform.parent, false);
                TakePart(go, boltRifleKit.viewModel, ClipName, clip);
                if (gun.ourScopeAt > 0f)
                {
                    // as low as its two bells clear the gun, and each foot down to what lies under it
                    float eye = gun.ourScopeAt, foot = 0.009f;
                    float rear = TopOf(mesh, eye + ScoutRings.x - foot, eye + ScoutRings.x + foot), front = TopOf(mesh, eye + ScoutRings.y - foot, eye + ScoutRings.y + foot);
                    float height = Mathf.Max(Mathf.Max(rear, front) + 0.021f, TopOf(mesh, eye, eye + 0.06f) + 0.018f, TopOf(mesh, eye + 0.2f, eye + 0.265f) + 0.021f);
                    FitScoutScope(go, WeaponKitBuilder.SaveMesh(BuildScoutScope(height - rear, height - front), NewGunArt(gun.kit) + "/Generated/FP_Scope.asset"), height,
                        new[] { AssetDatabase.LoadAssetAtPath<Material>(RifleArt + "/Materials/M_RifleScope.mat"), AssetDatabase.LoadAssetAtPath<Material>(RifleArt + "/Materials/M_RifleScopeLens.mat") }, eye);
                    log.AppendLine($"{gun.displayName}: our scope {height * 100f:0.0} cm over the bore, on {rear * 100f:0.0} and {front * 100f:0.0}");
                }

                // just past the barrel's tip, with the gun held still
                rifleKit.animations[WeaponViewModel.RoleClip(WeaponViewModel.Idle)].SampleAnimation(go, 0f);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                muzzle = RifleModelOffset + (r.bones[0].localToWorldMatrix * mesh.bindposes[0]).MultiplyPoint3x4(new Vector3(0f, BoreOverBone, mesh.bounds.max.z + 0.02f));
                log.AppendLine($"{gun.displayName}: {mesh.GetIndexCount(0) / 3} triangles and {mesh.GetIndexCount(1) / 3} of the bolt, box {mesh.bounds.min * 100f} to {mesh.bounds.max * 100f} cm, muzzle {muzzle}");
                return SaveOnRifleRig(go, new[] { r }, NewGunArt(gun.kit) + "/Generated", log);
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>A new gun whole, for its picture: with our scope when it wears it.</summary>
        static Mesh WholeNewGun(GameObject viewModel, string kit, out Material[] materials)
        {
            var gun = WithBolt(kit, out materials);
            gun.boneWeights = null;
            gun.bindposes = new Matrix4x4[0];
            var scope = viewModel.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == "Scope");
            if (!scope) return gun;
            var parts = Enumerable.Range(0, gun.subMeshCount).Select(i => new CombineInstance { mesh = gun, subMeshIndex = i, transform = Matrix4x4.identity }).ToList();
            var place = Matrix4x4.Translate(Quaternion.Inverse(OnWeaponBone) * scope.transform.localPosition * scope.transform.parent.lossyScale.x);
            for (int i = 0; i < scope.sharedMesh.subMeshCount; i++) parts.Add(new CombineInstance { mesh = scope.sharedMesh, subMeshIndex = i, transform = place });
            materials = materials.Concat(scope.GetComponent<MeshRenderer>().sharedMaterials).ToArray();
            var mesh = new Mesh { name = kit, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), false, true);
            mesh.RecalculateBounds();
            Object.DestroyImmediate(gun);
            return mesh;
        }

        /// <summary>How high a gun (whole, in the frame of the rig's gun) reaches over its bore between two places along it, near its middle.</summary>
        static float TopOf(Mesh gun, float from, float to)
        {
            const float half = 0.0095f;
            var at = gun.vertices; var triangles = gun.triangles;
            float top = -0.02f;
            var cut = new Vector3[3];
            for (int step = 0; step <= 6; step++)
            {
                float z = Mathf.Lerp(from, to, step / 6f);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int n = 0;
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 a = at[triangles[i + k]], b = at[triangles[i + (k + 1) % 3]];
                        if (a.z > z != b.z > z) cut[n++] = Vector3.Lerp(a, b, (z - a.z) / (b.z - a.z));
                    }
                    if (n < 2) continue;
                    // of the line across the triangle, the part near the middle
                    Vector3 l = cut[0].x < cut[1].x ? cut[0] : cut[1], r = cut[0].x < cut[1].x ? cut[1] : cut[0];
                    if (l.x > half || r.x < -half) continue;
                    float wide = Mathf.Max(1e-7f, r.x - l.x);
                    top = Mathf.Max(top, Mathf.Lerp(l.y, r.y, (Mathf.Max(l.x, -half) - l.x) / wide) - BoreOverBone, Mathf.Lerp(l.y, r.y, (Mathf.Min(r.x, half) - l.x) / wide) - BoreOverBone);
                }
            }
            return top;
        }
    }
}
