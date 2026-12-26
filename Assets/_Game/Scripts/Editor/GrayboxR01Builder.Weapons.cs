using System.IO;
using System.Linq;
using System.Text;
using Game.Animals;
using Game.Core.Combat;
using Game.Player;
using Game.Weapons;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Editor
{
    /// <summary>Weapons part of the graybox builder: rifle data, first-person rifle on an overlay camera, wolf hitboxes.</summary>
    public static partial class GrayboxR01Builder
    {
        const string WeaponsDataDir = Data + "/Weapons";
        const string BloodDir = "Assets/_Game/Art/Decals/Blood";
        const string WeaponLayerName = "FirstPersonWeapon";

        /// <summary>Blood-off version of the trail drops (set by EnsureWeaponAssets).</summary>
        static Material trailMarks;

        public sealed class WeaponAssets
        {
            public WeaponDefinition rifle;
            public Material blood, wood, metal, bullet, bulletTrail;
            public int layer;
            public KillCameraSettings killCamera;
        }

        // Air trail behind the kill-camera bullet: unlit, vertex colour and alpha (Sprites/Default draws in URP).
        static Material EnsureTrailMaterial(StringBuilder log)
        {
            const string dir = "Assets/_Game/Art/VFX";
            EnsureFolder(dir);
            string path = dir + "/M_BulletTrail.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat) return mat;
            mat = new Material(Shader.Find("Sprites/Default")) { name = "M_BulletTrail" };
            AssetDatabase.CreateAsset(mat, path);
            log.AppendLine("created " + path);
            return mat;
        }

        static WeaponAssets EnsureWeaponAssets(StringBuilder log)
        {
            foreach (var f in new[] { WeaponsDataDir, BloodDir }) EnsureFolder(f);
            var w = new WeaponAssets
            {
                rifle = EnsureAsset<WeaponDefinition>(WeaponsDataDir + "/Weapon_HuntingRifle.asset", log),
                wood = LitMaterial("GB_RifleWood", new Color(0.36f, 0.22f, 0.12f), log),
                metal = LitMaterial("GB_RifleMetal", new Color(0.16f, 0.16f, 0.17f), log),
                layer = EnsureLayer(WeaponLayerName, log),
                bullet = LitMaterial("GB_BulletCopper", new Color(0.72f, 0.42f, 0.22f), log),
                bulletTrail = EnsureTrailMaterial(log),
                killCamera = EnsureAsset<KillCameraSettings>(WeaponsDataDir + "/KillCameraSettings.asset", log),
            };
            // the workshop's 6x scope is made for the starting rifle (M4; owner, 2026-12-16)
            if (w.rifle.scopeUpgradeItem != Game.Economy.WorkshopConfig.Scope6x)
            {
                w.rifle.scopeUpgradeItem = Game.Economy.WorkshopConfig.Scope6x;
                w.rifle.upgradedScopeFieldOfView = 10f;
                w.rifle.upgradedScopeSwayDegrees = 0.5f;
                EditorUtility.SetDirty(w.rifle);
            }
            var source = AssetDatabase.LoadAssetAtPath<Material>(UrpDecalMat);
            string bloodTex = BloodDir + "/Blood_Drops.png";
            // generated textures are rewritten when their generator changes (same file, so the GUID and references stay)
            if (WriteIfChanged(bloodTex, MakeBloodDrops())) ImportDecalTexture(bloodTex);
            w.blood = DecalMaterialFromTexture("M_BloodDrops", bloodTex, source, 4, log);
            string marksTex = BloodDir + "/Trail_Marks.png";
            if (WriteIfChanged(marksTex, MakeTrailMarks())) ImportDecalTexture(marksTex);
            trailMarks = DecalMaterialFromTexture("M_TrailMarks", marksTex, source, 4, log);
            return w;
        }

        static int EnsureLayer(string name, StringBuilder log)
        {
            int existing = LayerMask.NameToLayer(name);
            if (existing >= 0) return existing;
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (int i = 8; i < 32; i++)
            {
                var p = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(p.stringValue)) continue;
                p.stringValue = name;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                log.AppendLine($"added layer {i} '{name}'");
                return i;
            }
            throw new System.Exception("no free layer for " + name);
        }

        static void ImportDecalTexture(string path)
        {
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }

        static Material DecalMaterialFromTexture(string name, string texPath, Material source, int drawOrder, StringBuilder log)
        {
            string matPath = $"{TrackingMatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(source) { name = name }; AssetDatabase.CreateAsset(mat, matPath); log.AppendLine("created " + matPath); }
            mat.SetTexture("Base_Map", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetFloat("_DrawOrder", drawOrder);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // Shader-style smoothstep: 0 at edge0, 1 at edge1 (either order). Mathf.SmoothStep(a, b, t) instead blends
        // from a to b, which left the drops' background at 60% alpha (a visible square) and greyed the scope view.
        static bool WriteIfChanged(string path, byte[] bytes)
        {
            if (File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(bytes)) return false;
            File.WriteAllBytes(path, bytes);
            return true;
        }

        static float SmoothEdge(float edge0, float edge1, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x));

        // A few dark drops and a smear, kept small and muted (plan: light blood, never gore).
        static byte[] MakeBloodDrops() => MakeDrops(new Color(0.26f, 0.05f, 0.04f), 0.85f);

        // The same marks in a neutral dark earth tone: the trail to follow when blood is switched off.
        static byte[] MakeTrailMarks() => MakeDrops(new Color(0.17f, 0.14f, 0.1f), 0.7f);

        static byte[] MakeDrops(Color colour, float opacity)
        {
            const int n = 128;
            var rng = new System.Random(11);
            var drops = Enumerable.Range(0, 7).Select(_ => (x: 0.25f + (float)rng.NextDouble() * 0.5f, y: 0.25f + (float)rng.NextDouble() * 0.5f, r: 0.04f + (float)rng.NextDouble() * 0.07f)).ToArray();
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n, a = 0f;
                foreach (var d in drops)
                {
                    float dist = Mathf.Sqrt((u - d.x) * (u - d.x) + (v - d.y) * (v - d.y)) / d.r;
                    a = Mathf.Max(a, SmoothEdge(1f, 0.7f, dist));
                }
                px[y * n + x] = new Color(colour.r, colour.g, colour.b, a * opacity);
            }
            return Png(px, n);
        }

        // ---------- player: rifle on its own overlay camera ----------

        static void AddWeaponToPlayer(GameObject root, GameObject pivot, Camera cam, WeaponAssets w)
        {
            int layerMask = 1 << w.layer;
            cam.cullingMask &= ~layerMask;

            var overlayGo = new GameObject("WeaponCamera");
            overlayGo.transform.SetParent(pivot.transform, false);
            var overlay = overlayGo.AddComponent<Camera>();
            overlay.cullingMask = layerMask;
            overlay.nearClipPlane = 0.01f;
            overlay.farClipPlane = 5f;
            overlay.fieldOfView = 55f;
            overlay.clearFlags = CameraClearFlags.Depth;
            var overlayData = overlayGo.AddComponent<UniversalAdditionalCameraData>();
            overlayData.renderType = CameraRenderType.Overlay;
            overlayData.renderShadows = false;
            cam.GetUniversalAdditionalCameraData().cameraStack.Add(overlay);

            if (rifleKit != null)
            {
                // the kit's model is mounted here ahead of time; WeaponViewModel.Equip swaps kits in play
                var (holder, mount, animator) = BuildKitViewModel(pivot.transform, rifleKit, w.layer);
                var fpc = root.GetComponent<FirstPersonController>();
                var realWeapon = root.AddComponent<WeaponController>();
                SetRefs(realWeapon, ("weapon", rifleKit.definition), ("controller", fpc),
                    ("input", root.GetComponent<PlayerInputReader>()), ("viewCamera", cam), ("weaponModel", holder),
                    ("killCamera", AddKillCamera(root, cam, realWeapon, w)));
                var wso = new SerializedObject(realWeapon);
                wso.FindProperty("hipPosition").vector3Value = rifleKit.hipPosition;
                wso.FindProperty("aimPosition").vector3Value = rifleKit.aimPosition;
                wso.ApplyModifiedPropertiesWithoutUndo();
                var motion = mount.gameObject.AddComponent<WeaponMotion>();
                SetRefs(motion, ("controller", fpc), ("weapon", realWeapon));
                motion.Settings = rifleKit.motion;
                EditorUtility.SetDirty(motion);
                var flash = AddWeaponFeedback(root, holder, cam, realWeapon, w, rifleKit.muzzle);
                var viewModel = root.AddComponent<WeaponViewModel>();
                SetRefs(viewModel, ("weapon", realWeapon), ("kit", rifleKit), ("mount", mount),
                    ("motion", motion), ("muzzleFlash", flash), ("animator", animator));
                // the guns the hunter can take: all of the rack's (the saved choice is equipped when the hunt starts)
                var loadout = root.AddComponent<Game.Hunt.WeaponLoadout>();
                SetRefs(loadout, ("viewModel", viewModel));
                var lso = new SerializedObject(loadout);
                SetArray(lso.FindProperty("kits"), GunKits());
                lso.ApplyModifiedPropertiesWithoutUndo();
                return;
            }

            // placeholder rifle: stock, receiver, barrel, scope (graybox until the real model)
            var rifle = new GameObject("Rifle").transform;
            rifle.SetParent(pivot.transform, false);
            rifle.localPosition = new Vector3(0.22f, -0.2f, 0.45f);
            Primitive(PrimitiveType.Cube, rifle, "Stock", new Vector3(0f, -0.03f, -0.28f), Quaternion.Euler(8f, 0f, 0f), new Vector3(0.05f, 0.09f, 0.32f), w.wood);
            Primitive(PrimitiveType.Cube, rifle, "Receiver", new Vector3(0f, 0f, 0f), Quaternion.identity, new Vector3(0.045f, 0.06f, 0.26f), w.metal);
            Primitive(PrimitiveType.Cube, rifle, "Forestock", new Vector3(0f, -0.025f, 0.2f), Quaternion.identity, new Vector3(0.05f, 0.05f, 0.24f), w.wood);
            Primitive(PrimitiveType.Cylinder, rifle, "Barrel", new Vector3(0f, 0.005f, 0.42f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.022f, 0.24f, 0.022f), w.metal);
            Primitive(PrimitiveType.Cylinder, rifle, "Scope", new Vector3(0f, 0.065f, 0.02f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.04f, 0.14f, 0.04f), w.metal);
            foreach (var t in rifle.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = w.layer;
                if (t.TryGetComponent(out MeshRenderer mr))
                {
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    // the overlay camera renders no shadows of its own; sampling the main camera's shadow map speckled the rifle
                    mr.receiveShadows = false;
                }
            }

            var weapon = root.AddComponent<WeaponController>();
            SetRefs(weapon, ("weapon", w.rifle), ("controller", root.GetComponent<FirstPersonController>()),
                ("input", root.GetComponent<PlayerInputReader>()), ("viewCamera", cam), ("weaponModel", rifle),
                ("killCamera", AddKillCamera(root, cam, weapon, w)));
            AddWeaponFeedback(root, rifle, cam, weapon, w, new Vector3(0f, 0.005f, 0.72f));
        }

        // Shot, bolt, impacts and the mixer moves (sound), muzzle flash, dust, puffs and barrel smoke (sight).
        static Transform AddWeaponFeedback(GameObject root, Transform rifle, Camera cam, WeaponController weapon, WeaponAssets w, Vector3 muzzle)
        {
            var a = audioAssets;
            if (a == null) return null;
            // muzzle flash: a camera-facing star just past the barrel, on the first-person layer
            var flash = GameObject.CreatePrimitive(PrimitiveType.Quad);
            flash.name = "MuzzleFlash";
            Object.DestroyImmediate(flash.GetComponent<Collider>());
            flash.transform.SetParent(rifle, false);
            flash.transform.localPosition = muzzle;
            flash.transform.localScale = Vector3.one * 0.14f;
            flash.layer = w.layer;
            var fr = flash.GetComponent<MeshRenderer>();
            fr.sharedMaterial = a.muzzleFlash;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fr.receiveShadows = false;
            flash.SetActive(false);

            var smoke = (GameObject)PrefabUtility.InstantiatePrefab(a.barrelSmoke.gameObject);
            smoke.transform.SetParent(root.transform, false);

            SetRefs(root.AddComponent<WeaponFeedback>(),
                ("weapon", weapon), ("viewCamera", cam),
                ("shot", a.shot), ("bolt", a.bolt), ("dryFire", a.dryFire), ("reload", a.reload), ("scope", a.scope),
                ("hitAnimal", a.hitAnimal), ("defaultImpact", a.defaultImpact), ("killCameraWhoosh", a.killCameraWhoosh),
                ("muzzleFlash", flash), ("impactDust", a.impactDust), ("hitPuff", a.hitPuff),
                ("barrelSmoke", smoke.GetComponent<ParticleSystem>()));
            return flash.transform;
        }

        // Slow-motion kill camera rig: its own camera (sees the world, not the first-person rifle), a bullet and its air trail.
        static KillCamera AddKillCamera(GameObject root, Camera playerCam, WeaponController weapon, WeaponAssets w)
        {
            var rig = new GameObject("KillCamera");
            rig.transform.SetParent(root.transform, false);

            var camGo = new GameObject("ShotCamera");
            camGo.transform.SetParent(rig.transform, false);
            var shotCam = camGo.AddComponent<Camera>();
            shotCam.enabled = false;
            shotCam.cullingMask = playerCam.cullingMask;
            shotCam.nearClipPlane = 0.03f;
            shotCam.farClipPlane = playerCam.farClipPlane;
            shotCam.fieldOfView = 42f;
            var shotData = camGo.AddComponent<UniversalAdditionalCameraData>();
            var playerData = playerCam.GetUniversalAdditionalCameraData();
            shotData.renderPostProcessing = playerData.renderPostProcessing;
            shotData.antialiasing = playerData.antialiasing;
            shotData.stopNaN = playerData.stopNaN;
            shotData.renderShadows = true;

            // a rifle bullet drawn about 2.5 times life size so it reads on a phone screen
            var bullet = new GameObject("Bullet").transform;
            bullet.SetParent(rig.transform, false);
            Primitive(PrimitiveType.Capsule, bullet, "Body", Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.02f, 0.035f, 0.02f), w.bullet);
            foreach (var r in bullet.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var trailGo = new GameObject("BulletTrail");
            trailGo.transform.SetParent(rig.transform, false);
            var trail = trailGo.AddComponent<LineRenderer>();
            trail.sharedMaterial = w.bulletTrail;
            trail.useWorldSpace = true;
            trail.positionCount = 8;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 0.009f));
            trail.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(0.85f, 0.85f, 0.8f), 0f), new GradientColorKey(Color.white, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.3f, 1f) },
            };
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.numCapVertices = 2;

            // the ears ride with the shot camera while it plays
            var shotListener = camGo.AddComponent<AudioListener>();
            shotListener.enabled = false;

            var kill = rig.AddComponent<KillCamera>();
            SetRefs(kill, ("settings", w.killCamera), ("shotCamera", shotCam), ("playerCamera", playerCam),
                ("input", root.GetComponent<PlayerInputReader>()), ("bullet", bullet), ("trail", trail),
                ("playerListener", playerCam.GetComponent<AudioListener>()), ("shotListener", shotListener));
            var so = new SerializedObject(kill);
            var pause = so.FindProperty("pauseWhilePlaying");
            var paused = new Behaviour[] { root.GetComponent<FirstPersonController>(), weapon };
            pause.arraySize = paused.Length;
            for (int i = 0; i < paused.Length; i++) pause.GetArrayElementAtIndex(i).objectReferenceValue = paused[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return kill;
        }

        // ---------- wolf: hit zones, health, blood ----------

        static void AddWolfCombat(GameObject root, AnimalBehaviourSettings behaviour, Transform visual, Material blood)
        {
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;   // moved by the NavMeshAgent; lets its trigger hitboxes move cheaply
            var zones = new GameObject("Hitboxes").transform;
            zones.SetParent(root.transform, false);
            void Box(string name, HitZone zone, System.Action<GameObject> shape)
            {
                var go = new GameObject(name);
                go.transform.SetParent(zones, false);
                shape(go);
                var col = go.GetComponent<Collider>();
                col.isTrigger = true;
                go.AddComponent<Hitbox>().zone = zone;
            }
            Box("Body", HitZone.Body, g => { var c = g.AddComponent<CapsuleCollider>(); c.direction = 2; c.radius = 0.2f; c.height = 1.05f; c.center = new Vector3(0f, 0.58f, 0f); });
            Box("HeartLungs", HitZone.Vital, g => { var c = g.AddComponent<SphereCollider>(); c.radius = 0.14f; c.center = new Vector3(0f, 0.56f, 0.28f); });
            Box("Head", HitZone.Head, g => { var c = g.AddComponent<SphereCollider>(); c.radius = 0.15f; c.center = new Vector3(0f, 0.78f, 0.64f); });
            foreach (var (x, z) in new[] { (-0.12f, 0.35f), (0.12f, 0.35f), (-0.12f, -0.35f), (0.12f, -0.35f) })
                Box("Leg", HitZone.Leg, g => { var c = g.AddComponent<CapsuleCollider>(); c.direction = 1; c.radius = 0.06f; c.height = 0.42f; c.center = new Vector3(x, 0.2f, z); });

            var health = root.AddComponent<AnimalHealth>();
            SetRefs(health, ("settings", behaviour));
            var trail = root.AddComponent<BloodTrailEmitter>();
            SetRefs(trail, ("health", health), ("dropMaterial", blood));
            SetRefs(root.GetComponent<AnimalBrain>(), ("health", health), ("visual", visual));
        }
    }
}
