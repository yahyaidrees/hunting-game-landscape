using System.IO;
using System.Linq;
using System.Text;
using Game.Animals;
using Game.Core.Audio;
using Game.Core.Rendering;
using Game.Hunt;
using Game.Player;
using Game.Tracking;
using Game.UI;
using Game.Weapons;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// The night intro before the tutorial (owner's idea, 2026-12-02): the cast (the farmer with the owner's rifle
    /// animations, a wolf and a young goat stripped down to puppets, the rifle as a prop), the camp fire, the night
    /// sounds, the shot camera and the intro's screen. IntroCutscene plays it; the positions it uses are the farm's.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string FarmerIntroController = "Assets/_Game/Animation/Controllers/Farmer_Intro.controller";
        const string KevinDir = "Assets/ThirdParty/KevinIglesias_HumanSoldierAnimations/Human Animations";
        const string RiflePropMesh = "Assets/_Game/Art/Weapons/HuntingRifle/Generated/Prop_HuntingRifle.asset";
        static readonly Vector2 FirePit = new Vector2(0.5f, 7.1f);   // the camp's stone ring (spawn-relative)

        static void BuildIntro(Transform root, GameObject player, Vector3 spawn, float yaw, StringBuilder log)
        {
            var farmerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterBuilder.FarmerPrefabPath);
            if (!farmerPrefab) { log.AppendLine("WARNING: no farmer prefab (Game/Characters/Build Farmer): no intro"); return; }
            var rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));

            var go = new GameObject("Intro");
            go.transform.SetParent(root, false);
            var intro = go.AddComponent<IntroCutscene>();

            // the farmer, with a small controller of the owner's Kevin Iglesias clips
            var farmer = (GameObject)PrefabUtility.InstantiatePrefab(farmerPrefab);
            farmer.transform.SetParent(go.transform, false);
            var farmerAnim = farmer.GetComponent<Animator>();
            // the Meshy + Mixamo farmer brings his own controller of Mixamo clips (FarmerMeshyBuilder)
            farmerAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // the shot camera is not the main camera at first
            var hand = farmerAnim.GetBoneTransform(HumanBodyBones.RightHand);
            var leftHand = farmerAnim.GetBoneTransform(HumanBodyBones.LeftHand);

            // the wolf and the young goat: their models and animators only (no brain, no colliders, no prints)
            var wolf = Puppet(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/Wolf.prefab"), "IntroWolf", go.transform);
            var goat = Puppet(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/Livestock/Goat.prefab"), "IntroKid", go.transform);
            goat.transform.localScale = Vector3.one * 0.48f;   // a kid, small enough to carry
            var jaw = wolf.GetComponentsInChildren<Transform>(true).First(t => t.name == "Jaw");
            // the sheep the wolf takes in the day raid before the second hunt
            var raidSheep = Puppet(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/Livestock/Sheep.prefab"), "RaidSheep", go.transform);
            raidSheep.transform.localScale = Vector3.one * 0.55f;   // a lamb: what a wolf carries off in its jaws (a ewe at 0.8
            // hung from the jaws stood taller than the wolf, its rump in the ground; owner, 2026-12-08)
            raidSheep.SetActive(false);
            Transform SheepBone(string n) => raidSheep.GetComponentsInChildren<Transform>(true).First(t => t.name == n);

            // the rifle, leaning on the log by the fire until he takes it up
            var rifle = BuildRifleProp(player, go.transform, out float butt, log);
            rifle.transform.rotation = rot * Quaternion.Euler(-58f, 50f, 0f);   // muzzle up, leaning toward the log
            rifle.transform.position = W(new Vector2(2.2f, 6.5f)) + rifle.transform.forward * butt + Vector3.up * 0.03f;

            var fire = BuildCampfire(go.transform, W(FirePit), log);

            // the syringe for the treatment cutscene: a clear barrel, a plunger, a thin needle (z points to the needle)
            var syringe = new GameObject("Syringe").transform;
            syringe.SetParent(go.transform, false);
            var glass = LitMaterial("GB_SyringeBarrel", new Color(0.86f, 0.9f, 0.92f), log);
            var steel = LitMaterial("GB_SyringeNeedle", new Color(0.7f, 0.72f, 0.75f), log);
            Primitive(PrimitiveType.Cylinder, syringe, "Barrel", new Vector3(0f, 0f, 0.02f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.022f, 0.055f, 0.022f), glass);
            Primitive(PrimitiveType.Cylinder, syringe, "Plunger", new Vector3(0f, 0f, -0.05f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.03f, 0.008f, 0.03f), glass);
            Primitive(PrimitiveType.Cylinder, syringe, "Needle", new Vector3(0f, 0f, 0.1f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.004f, 0.025f, 0.004f), steel);
            syringe.gameObject.SetActive(false);

            // the shot camera: the player camera's settings, the main camera while the player's is off
            var playerCam = player.GetComponentInChildren<Camera>();
            var camGo = new GameObject("ShotCamera");
            camGo.transform.SetParent(go.transform, false);
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.CopyFrom(playerCam);
            cam.nearClipPlane = 0.1f;
            var src = playerCam.GetComponent<UniversalAdditionalCameraData>();
            var dst = camGo.AddComponent<UniversalAdditionalCameraData>();
            dst.renderShadows = src.renderShadows;
            dst.renderPostProcessing = src.renderPostProcessing;
            dst.antialiasing = src.antialiasing;
            dst.stopNaN = src.stopNaN;
            camGo.AddComponent<AudioListener>();
            camGo.SetActive(false);

            // sounds: crickets for the night bed; the old game's goat and owl; the wolf's own howl
            EnsureFolder(AudioDir + "/Livestock");
            string cricketsPath = AudioDir + "/Ambience/AMB_Night_Crickets.wav";
            if (WriteIfChanged(cricketsPath, Synth.Wav(Synth.Crickets(1)))) AssetDatabase.ImportAsset(cricketsPath);
            var crickets = AssetDatabase.LoadAssetAtPath<AudioClip>(cricketsPath);
            var bleat = CopyOldClip($"{OldGameDir}/Audio/Livestock/goatsound.mp3", AudioDir + "/Livestock/SFX_GoatBleat.mp3", true, log);
            var owl = CopyOldClip($"{OldGameDir}/Audio/Animals/owlhowling.wav", AudioDir + "/Ambience/SFX_Owl.wav", true, log);
            var howl = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/Animals/Wolf/WOLF_Howl_02.wav");
            AudioMixerGroup Group(string n) => audioAssets != null && audioAssets.mixer ? audioAssets.mixer.FindMatchingGroups(n).FirstOrDefault(g => g.name == n) : null;
            var amb = go.AddComponent<AudioSource>();
            amb.clip = crickets; amb.loop = true; amb.playOnAwake = false; amb.spatialBlend = 0f; amb.volume = 0.35f;
            amb.outputAudioMixerGroup = Group("Ambience");
            var soundGo = new GameObject("Sound");
            soundGo.transform.SetParent(go.transform, false);
            var sound = soundGo.AddComponent<AudioSource>();
            sound.playOnAwake = false; sound.spatialBlend = 1f; sound.rolloffMode = AudioRolloffMode.Linear;
            sound.minDistance = 6f; sound.maxDistance = 80f; sound.dopplerLevel = 0f;
            sound.outputAudioMixerGroup = Group("Cinematic");

            // what the intro pauses: the hunter, the day ambience, the hunt HUD
            var scene = root.gameObject.scene;
            var hud = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "HUD_Hunt");
            var paused = new Behaviour[] { player.GetComponent<FirstPersonController>(), player.GetComponent<WeaponController>(),
                                           player.GetComponent<ClueInteractor>(), root.GetComponentInChildren<AmbienceLoop>(true) }
                .Where(b => b).ToArray();
            var penGoats = root.GetComponentsInChildren<Livestock>(true).Where(l => l.name.StartsWith("Goat")).ToArray();
            var mentor = AssetDatabase.LoadAssetAtPath<MentorScript>(HuntsDataDir + "/Mentor_FirstHunts.asset");

            var so = new SerializedObject(intro);
            so.FindProperty("origin").vector3Value = spawn;
            so.FindProperty("yaw").floatValue = yaw;
            so.FindProperty("rifleForward").floatValue = 0.06f;
            so.FindProperty("rifleRoll").floatValue = 0f;
            so.FindProperty("biteOffset").vector3Value = new Vector3(0f, -0.04f, 0.07f);
            Transform GoatBone(string n) => goat.GetComponentsInChildren<Transform>(true).First(t => t.name == n);
            SetArray(so.FindProperty("goatLegs"), new Object[]
                { GoatBone("GOAT_ L Thigh"), GoatBone("GOAT_ R Thigh"), GoatBone("GOAT_ L UpperArm"), GoatBone("GOAT_ R UpperArm") });
            SetArray(so.FindProperty("raidSheepLegs"), new Object[]
                { SheepBone("SHEEP_ L Thigh"), SheepBone("SHEEP_ R Thigh"), SheepBone("SHEEP_ L UpperArm"), SheepBone("SHEEP_ R UpperArm") });
            so.FindProperty("raidSheep").objectReferenceValue = raidSheep.GetComponentInChildren<Animator>();
            so.FindProperty("raidSheepNeck").objectReferenceValue = SheepBone("SHEEP_ Neck1");
            SetArray(so.FindProperty("penGoats"), penGoats.Cast<Object>().ToArray());
            SetArray(so.FindProperty("nightOnly"), new Object[] { fire });
            SetArray(so.FindProperty("hiddenCanvases"), hud ? new Object[] { hud.GetComponent<Canvas>() } : new Object[0]);
            SetArray(so.FindProperty("pausedBehaviours"), paused.Cast<Object>().ToArray());
            // the day raid and the lamb (ElevenLabs sound effects, 2026-12-10; missing ones fall back to the goat bleat)
            AudioClip Clip(string p) => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/" + p);
            foreach (var (field, path) in new[] {
                ("wolfRun", "Animals/Wolf/WOLF_RunGrass_01.mp3"), ("wolfGrowl", "Animals/Wolf/WOLF_Growl_01.mp3"),
                ("wolfSnarl", "Animals/Wolf/WOLF_Snarl_01.mp3"), ("wolfPant", "Animals/Wolf/WOLF_Pant_01.mp3"),
                ("fenceLeap", "Farm/SFX_FenceLeap_01.mp3"), ("flockPanic", "Livestock/SHEEP_FlockPanic_01.mp3"),
                ("lambCry", "Livestock/LAMB_Cry_01.mp3"), ("lambCryCarried", "Livestock/LAMB_Cry_02.mp3"),
                ("eweBleat", "Livestock/SHEEP_Bleat_01.mp3"), ("lambCall", "Livestock/LAMB_Call_01.mp3"),
                ("farmerRun", "Player/FS_Farmer_Run_01.mp3") })
                so.FindProperty("raidSounds." + field).objectReferenceValue = Clip(path);
            // the farmer's voice (ElevenLabs "Bill", 2026-12-10): Voice/Farmer/VO_Farmer_<Line>.mp3 per subtitle
            foreach (var line in new[] { "quiet", "shout", "taken", "vow", "raidShout", "raidVow", "lift", "home", "inject", "recovered", "lambHome",
                                         "foxShout", "foxVow", "jackalShout", "jackalVow", "wolfShout", "wolfVow",
                                         "henLift", "henHome", "bucketFill", "lambDrink", "calfRope", "calfDown", "calfInject", "calfHome",
                                         "vixenBack", "vixenTrap", "packShout", "packVow", "cacheFind", "cacheVow", "grassShout", "grassVow", "goatShout", "goatVow" })
                so.FindProperty("farmerVoice." + line).objectReferenceValue = Clip($"Voice/Farmer/VO_Farmer_{char.ToUpperInvariant(line[0])}{line.Substring(1)}.mp3");
            so.ApplyModifiedPropertiesWithoutUndo();
            SetRefs(intro, ("shotCamera", cam), ("playerCamera", playerCam), ("farmer", farmerAnim), ("farmerHand", hand), ("farmerLeftHand", leftHand),
                ("rifle", rifle.transform), ("wolf", wolf.GetComponentInChildren<Animator>()), ("wolfJaw", jaw),
                ("goat", goat.GetComponentInChildren<Animator>()), ("goatNeck", goat.GetComponentsInChildren<Transform>(true).First(t => t.name == "GOAT_ Neck1")),
                ("nightAmbience", amb), ("soundTemplate", sound), ("syringe", syringe),
                ("goatBleat", bleat), ("owl", owl), ("wolfHowl", howl), ("farmerPortrait", mentor ? mentor.farmerPortrait : null));

            BuildStoryCast(go.transform, intro, farmerAnim, W, rot, log);   // hunts 3 to 5: the openings' cast, the rescues' props
            BuildIntroScreen(scene, intro, log);
            log.AppendLine("intro: farmer, wolf and young goat, rifle prop, camp fire, night sounds, shot camera, screen");
        }

        // A scene copy of a prefab with only what draws it: transforms, animators, renderers and LOD groups.
        static GameObject Puppet(GameObject prefab, string name, Transform parent)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            go.transform.SetParent(parent, false);
            // scripts first (they require the agents, bodies and colliders removed after them)
            foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Component>(true))
                if (c is not Transform && c is not Animator && c is not Renderer && c is not LODGroup && c is not MeshFilter)
                    Object.DestroyImmediate(c);
            foreach (var a in go.GetComponentsInChildren<Animator>(true))
            {
                a.applyRootMotion = false;
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            return go;
        }

        static AnimatorController EnsureFarmerIntroController(StringBuilder log)
        {
            AnimationClip Clip(string file)
            {
                string path = Directory.GetFiles(KevinDir, file, SearchOption.AllDirectories).FirstOrDefault()?.Replace('\\', '/');
                return path == null ? null : AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
            }
            AvatarMask Mask(string file) =>
                AssetDatabase.LoadAssetAtPath<AvatarMask>(Directory.GetFiles(KevinDir, file, SearchOption.AllDirectories).First().Replace('\\', '/'));

            AssetDatabase.DeleteAsset(FarmerIntroController);   // rebuilt every time: it is generated
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(FarmerIntroController);
            var sm = ctrl.layers[0].stateMachine;
            void State(AnimatorStateMachine m, string name, AnimationClip clip, bool isDefault = false)
            {
                var s = m.AddState(name);
                s.motion = clip;
                if (isDefault) m.defaultState = s;
            }
            State(sm, "Idle", Clip("HumanM@Idle01.fbx"), true);
            State(sm, "Walk", Clip("HumanM@Walk01_Forward.fbx"));
            State(sm, "Run", Clip("HumanM@Run01_Forward.fbx"));

            // rifle held: the arms take the hold pose, the hands grip; weight 0 until he takes it up
            void Layer(string name, AvatarMask mask, AnimationClip clip)
            {
                ctrl.AddLayer(name);
                var layers = ctrl.layers;
                var l = layers[layers.Length - 1];
                l.avatarMask = mask;
                l.defaultWeight = 0f;
                State(l.stateMachine, "Hold", clip, true);
                ctrl.layers = layers;
            }
            Layer("Rifle", Mask("Human Arms Mask.mask"), Clip("HumanM@WeaponHold_Rifle01.fbx"));
            Layer("Grip", Mask("Human Hands Mask.mask"), Clip("Human@ObjectGripHands01.fbx"));
            EditorUtility.SetDirty(ctrl);
            log.AppendLine("saved " + FarmerIntroController);
            return ctrl;
        }

        // The hunter's own rifle, scope and all, baked into one mesh, barrel along +z, pivot at the grip, so it can lean
        // on a log and sit in the farmer's hand.
        static GameObject BuildRifleProp(GameObject player, Transform parent, out float buttDistance, StringBuilder log)
        {
            var mesh = WholeRifle(player, "Prop_HuntingRifle", out var mats, out buttDistance);

            // a fresh asset each build (copying over the old one left its old vertices on the GPU)
            AssetDatabase.DeleteAsset(RiflePropMesh);
            AssetDatabase.CreateAsset(mesh, RiflePropMesh);

            var go = new GameObject("IntroRifle");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            log.AppendLine($"rifle prop: {mesh.bounds.size.z:0.00} m long, {mats.Length} materials");
            return go;
        }

        /// <summary>
        /// The rifle of a view model as one plain mesh in the pose it was modelled in, with what is fitted to it (scope,
        /// medallion): z toward the muzzle, y up toward the scope, origin at the trigger. The gun itself comes whole from
        /// its source file: the view model's copy is cut down to what the hunter sees, which is a rifle without a butt.
        /// Left out are the spare cartridges and the clip of the reload, which hang in the air under it.
        /// </summary>
        static Mesh WholeRifle(GameObject viewModel, string name, out Material[] materials, out float buttDistance)
        {
            var smr = viewModel.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "HuntingRifle");
            var bones = smr.bones;
            int Bone(string n) => System.Array.FindIndex(bones, b => b && b.name == n);
            var fitted = bones[Bone("Weapon")].GetComponentsInChildren<MeshRenderer>(true).Where(r => r.transform.parent.name == "Weapon").ToArray();
            var scope = fitted.FirstOrDefault(r => r.name == "Scope");
            var full = AssetDatabase.LoadAllAssetsAtPath(RifleArt + "/Model/FP_HuntingRifle.fbx").OfType<Mesh>().First(m => m.name == smr.name);
            string[] loose = { "Bullet1", "Bullet2", "Magazine" };
            var src = WeaponKitBuilder.TrimHidden(full, full.boneWeights.Select(w => !loose.Contains(bones[w.boneIndex0].name)).ToArray(), smr.name);
            var bind = src.bindposes;
            Vector3 BonePoint(string n) { int i = Bone(n); return i < 0 ? src.bounds.center : bind[i].inverse.MultiplyPoint3x4(Vector3.zero); }

            // the frame: z along the barrel toward the muzzle (the far end from the trigger), y up toward the scope,
            // origin at the trigger (where the right hand holds it)
            var bb = src.bounds;
            Vector3 axis = bb.size.x >= bb.size.y && bb.size.x >= bb.size.z ? Vector3.right : bb.size.y >= bb.size.z ? Vector3.up : Vector3.forward;
            Vector3 grip = BonePoint("Trigger");
            float lo = Vector3.Dot(bb.min, axis), hi = Vector3.Dot(bb.max, axis), g = Vector3.Dot(grip, axis);
            bool muzzleHigh = hi - g > g - lo;
            Vector3 fwd = muzzleHigh ? axis : -axis;
            buttDistance = muzzleHigh ? g - lo : hi - g;
            var weapon = bind[Bone("Weapon")].inverse;
            Matrix4x4 OnTheGun(Transform t) => weapon * Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale);
            Vector3 up = Vector3.Cross(fwd, Vector3.right).sqrMagnitude > 0.1f ? Vector3.ProjectOnPlane(Vector3.forward, fwd) : Vector3.up;
            if (scope)
            {
                Vector3 toScope = Vector3.ProjectOnPlane(OnTheGun(scope.transform).MultiplyPoint3x4(scope.GetComponent<MeshFilter>().sharedMesh.bounds.center) - grip, fwd);
                if (toScope.sqrMagnitude > 1e-4f) up = toScope.normalized;
            }
            var frame = Matrix4x4.TRS(grip, Quaternion.LookRotation(fwd, up), Vector3.one).inverse;

            var parts = new System.Collections.Generic.List<CombineInstance>();
            var mats = new System.Collections.Generic.List<Material>();
            void Add(Mesh m, Matrix4x4 world, Material[] of)
            {
                for (int i = 0; i < m.subMeshCount; i++)
                {
                    if (m.GetIndexCount(i) == 0) continue;   // (the clip's part, left out)
                    parts.Add(new CombineInstance { mesh = m, subMeshIndex = i, transform = frame * world });
                    mats.Add(of[Mathf.Min(i, of.Length - 1)]);
                }
            }
            // without its skin: a plain mesh draws it as modelled
            src.boneWeights = null;
            src.bindposes = new Matrix4x4[0];
            Add(src, Matrix4x4.identity, smr.sharedMaterials);
            foreach (var part in fitted) Add(part.GetComponent<MeshFilter>().sharedMesh, OnTheGun(part.transform), part.sharedMaterials);
            var mesh = new Mesh { name = name };
            mesh.CombineMeshes(parts.ToArray(), false, true);
            mesh.RecalculateBounds();
            Object.DestroyImmediate(src);
            materials = mats.ToArray();
            return mesh;
        }

        // The camp fire for the night: flames and sparks, and a warm light that wavers.
        static GameObject BuildCampfire(Transform parent, Vector3 at, StringBuilder log)
        {
            var go = new GameObject("CampFire");
            go.transform.SetParent(parent, false);
            go.transform.position = at;

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.66f, 0.38f);
            light.range = 8f;
            light.intensity = 1.5f;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            lightGo.AddComponent<LightFlicker>();

            var mat = EnsureFireMaterial();
            ParticleSystem Emitter(string name, float rate, float life, float speed, float size, Color a, Color b, float angle)
            {
                var pgo = new GameObject(name);
                pgo.transform.SetParent(go.transform, false);
                pgo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                var ps = pgo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.loop = true; main.playOnAwake = true; main.duration = 2f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
                main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
                main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
                main.startColor = new ParticleSystem.MinMaxGradient(a, b);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 60;
                var em = ps.emission; em.rateOverTime = rate;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = angle; sh.radius = 0.25f;
                var sz = ps.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.1f)));
                var col = ps.colorOverLifetime; col.enabled = true;
                col.color = new Gradient
                {
                    colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 1f) },
                    alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) },
                };
                var r = pgo.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                return ps;
            }
            Emitter("Flames", 28f, 0.75f, 0.9f, 0.55f, new Color(1f, 0.75f, 0.3f), new Color(1f, 0.45f, 0.12f), 8f);
            var sparks = Emitter("Sparks", 6f, 1.6f, 1.8f, 0.05f, new Color(1f, 0.8f, 0.4f), new Color(1f, 0.5f, 0.2f), 18f);
            var noise = sparks.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.8f;
            // embers glowing in the ring
            var glow = Emitter("Embers", 5f, 1.2f, 0.05f, 0.9f, new Color(1f, 0.35f, 0.08f, 0.8f), new Color(0.9f, 0.25f, 0.05f, 0.8f), 0f);
            var gsh = glow.shape; gsh.radius = 0.35f;
            log.AppendLine("camp fire: flames, sparks, embers, flickering light");
            return go;
        }

        static Material EnsureFireMaterial()
        {
            string texPath = $"{VfxDir}/T_VFX_SoftDot.png";
            if (WriteIfChanged(texPath, MakeSoftDot()))
            {
                AssetDatabase.ImportAsset(texPath);
                var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
                ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 128;
                ti.SaveAndReimport();
            }
            string matPath = $"{VfxDir}/M_VFX_Fire.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "M_VFX_Fire" }; AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", Color.white);
            // additive: the flames add light, never darken
            mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------- the tutorial's rescue (owner, 2026-12-04) ----------

        /// <summary>The wounded kid at the kill site, its bed in the goat shelter, where the hunter stands after carrying
        /// it home, and the medicine box on the farmhouse porch.</summary>
        sealed class RescueProps { public Transform kid, home, ret, medicine; }

        // a kid lying on its side, legs out (the goat model has no lying animation)
        static Quaternion Lying(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, 82f);
        const float LyingLift = 0.18f;          // the kid's body is about this far above what it lies on
        const float TableTop = VetTableBuilder.TopHeight;   // a waist-high table: he stands at it to treat the goat
        const float BlanketThickness = 0.035f;

        static RescueProps BuildRescueProps(Transform root, Vector3 spawn, Quaternion rot, Vector3 killSite, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            var props = new RescueProps();

            // the young goat the wolf carried off: alive, hurt, lying where the wolf meant to eat it
            var kid = Puppet(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/Livestock/Goat.prefab"), "WoundedKid", root);
            kid.transform.localScale = Vector3.one * 0.48f;
            if (!LieOnGround(kid.transform, killSite, rot.eulerAngles.y + 30f))
            {
                kid.transform.SetPositionAndRotation(killSite + Vector3.up * LyingLift, Lying(rot.eulerAngles.y + 30f));
                var anim = kid.GetComponentInChildren<Animator>();
                if (anim) anim.speed = 0.35f;   // slow, shallow breathing
            }
            props.kid = kid.transform;

            // its treatment table in the goat shelter, the open side facing the pen; the hunter outside, looking in
            float shelterYaw = ShelterYaw;
            Vector3 shelter = W(ShelterAt);
            Vector3 openDir = Quaternion.Euler(0f, shelterYaw, 0f) * Vector3.forward;
            // the table stands behind the gap between the middle and the north post of the open side (the middle post
            // stood right in front of the old bed, and the farmer walked through it): he walks straight in through the gap
            Vector3 lateral = Vector3.Cross(Vector3.up, openDir);
            var bedAt = GroundPoint(shelter + lateral * 1.05f);
            // a proper table, not a cube of straw (owner, 2026-12-07): the Meshy farm work table, waist high, its long
            // side facing the opening, with a folded wool blanket where the goat lies
            var tablePrefab = VetTableBuilder.Build();
            var bed = tablePrefab ? ((GameObject)PrefabUtility.InstantiatePrefab(tablePrefab, root)).transform : new GameObject("TreatmentTable").transform;
            bed.name = "TreatmentTable";
            bed.SetParent(root, false);
            bed.SetPositionAndRotation(bedAt, Quaternion.LookRotation(openDir));   // its long side (local X) along the opening
            var wool = LitMaterial("GB_Blanket", new Color(0.46f, 0.2f, 0.15f), log);
            Primitive(PrimitiveType.Cube, bed, "Blanket", new Vector3(0.05f, TableTop + BlanketThickness * 0.5f, -0.04f),
                      Quaternion.Euler(0f, 4f, 0f), new Vector3(0.82f, BlanketThickness, 0.5f), wool);
            var home = new GameObject("KidHomeSpot").transform;
            home.SetParent(root, false);
            home.SetPositionAndRotation(bedAt + Vector3.up * (TableTop + BlanketThickness + LyingLift), Lying(shelterYaw + 90f));   // head toward the north post
            props.home = home;
            var ret = new GameObject("HunterReturnSpot").transform;
            ret.SetParent(root, false);
            ret.SetPositionAndRotation(GroundPoint(shelter + lateral * 1.05f + openDir * 4.6f), Quaternion.LookRotation(-openDir));
            props.ret = ret;

            // the medicine box on the farmhouse porch: a wooden box with a white lid and a red cross
            Vector3 house = W(HouseAt);
            Vector3 door = Quaternion.Euler(0f, HouseYaw + 180f, 0f) * Vector3.forward;   // the gabled side faces the camp
            var box = new GameObject("MedicineBox").transform;
            box.SetParent(root, false);
            box.SetPositionAndRotation(GroundPoint(house + door * 4.4f), Quaternion.LookRotation(door));
            var wood = LitMaterial("GB_MedicineWood", new Color(0.42f, 0.28f, 0.16f), log);
            var white = LitMaterial("GB_MedicineWhite", new Color(0.9f, 0.88f, 0.82f), log);
            var red = LitMaterial("GB_MedicineRed", new Color(0.75f, 0.1f, 0.08f), log);
            Primitive(PrimitiveType.Cube, box, "Box", new Vector3(0f, 0.18f, 0f), Quaternion.identity, new Vector3(0.55f, 0.36f, 0.38f), wood);
            Primitive(PrimitiveType.Cube, box, "Lid", new Vector3(0f, 0.37f, 0f), Quaternion.identity, new Vector3(0.57f, 0.03f, 0.4f), white);
            Primitive(PrimitiveType.Cube, box, "CrossA", new Vector3(0f, 0.39f, 0f), Quaternion.identity, new Vector3(0.24f, 0.012f, 0.07f), red);
            Primitive(PrimitiveType.Cube, box, "CrossB", new Vector3(0f, 0.39f, 0f), Quaternion.identity, new Vector3(0.07f, 0.012f, 0.24f), red);
            props.medicine = box;
            log.AppendLine("rescue: wounded kid at the kill site, its bed in the shelter, medicine box on the porch");
            return props;
        }

        // ---------- the sheep thief's lamb (owner, 2026-12-08) ----------

        /// <summary>The lamb the wolf carried off in the day raid, alive at the kill site; where the farmer sets it down
        /// in the paddock (facing its mother), where he walks in from (outside the gate) and its mother.</summary>
        sealed class LambProps { public Transform lamb, home, ret, mother; }

        static readonly Vector2 LambGateOutside = new Vector2(10.6f, -6.6f);   // on the camp side of the paddock's gate
        static readonly Vector2 LambSetDown = new Vector2(17f, -6.6f);         // inside, north of the open gate's leaf
        const float LambScale = 0.55f;                                         // the raid's lamb

        static LambProps BuildLambProps(Transform root, Vector3 spawn, Quaternion rot, Vector3 killSite, StringBuilder log)
        {
            Vector3 W(Vector2 rel) => GroundPoint(spawn + rot * new Vector3(rel.x, 0f, rel.y));
            var props = new LambProps();
            foreach (var n in new[] { "WoundedLamb", "LambHomeSpot", "LambReturnSpot" })
            {
                var old = root.Find(n);
                if (old) Object.DestroyImmediate(old.gameObject);
            }

            // lying on its side in the grass where the wolf dropped it, breathing, the wolf feeding beside it
            var lamb = Puppet(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/Livestock/Sheep.prefab"), "WoundedLamb", root);
            lamb.transform.localScale = Vector3.one * LambScale;
            Vector3 at = GroundPoint(killSite + rot * new Vector3(0.3f, 0f, -0.3f));
            if (!LieOnGround(lamb.transform, at, rot.eulerAngles.y + 120f))
            {
                lamb.transform.SetPositionAndRotation(at, Lying(rot.eulerAngles.y + 120f));
                RestOnGround(lamb.transform, at.y);
                var anim = lamb.GetComponentInChildren<Animator>();
                if (anim) anim.speed = 0.35f;   // slow, shallow breathing
            }
            props.lamb = lamb.transform;

            // home: the farmer walks in through the paddock's gate and sets it down by its mother, who grazes ahead and
            // to his left (its head lies to his left in his arms)
            Vector3 gate = W(LambGateOutside), down = W(LambSetDown);
            Vector3 inDir = Vector3.ProjectOnPlane(down - gate, Vector3.up).normalized;
            Vector3 inSide = Vector3.Cross(Vector3.up, inDir);
            var home = new GameObject("LambHomeSpot").transform;
            home.SetParent(root, false);
            home.SetPositionAndRotation(down, Quaternion.LookRotation(inDir * 1.0f - inSide * 2.2f));
            props.home = home;
            var ret = new GameObject("LambReturnSpot").transform;
            ret.SetParent(root, false);
            ret.SetPositionAndRotation(gate, Quaternion.LookRotation(inDir));
            props.ret = ret;
            props.mother = root.GetComponentsInChildren<Livestock>(true).FirstOrDefault(l => l.name.StartsWith("Sheep"))?.transform;
            log.AppendLine($"lamb: wounded at the kill site, set down in the paddock by {(props.mother ? props.mother.name : "NO EWE")}");
            return props;
        }

        // A hurt goat, sheep or cow lying on its side (owner, 2026-12-14: they rolled over and back like statues): its
        // body stands on its feet on the ground, tilted to the slope (the calf sank into the hillside), and its
        // LyingAnimal plays the pack's fall to its end in play, so the pose lies it down and the same clip gets it up.
        // False for an animal without that clip (the hen): the caller rolls it the old way.
        static bool LieOnGround(Transform t, Vector3 at, float yaw)
        {
            var animator = t.GetComponentInChildren<Animator>(true);
            var controller = animator ? animator.runtimeAnimatorController as AnimatorController : null;
            if (!controller || !controller.layers[0].stateMachine.states.Any(s => s.state.name == LyingAnimal.DownState)) return false;
            Vector3 feet = GroundPoint(at);
            t.SetPositionAndRotation(feet, SlopeRotation(feet, yaw));
            if (!t.GetComponent<LyingAnimal>()) t.gameObject.AddComponent<LyingAnimal>();
            animator.speed = 1f;
            return true;
        }

        // upright on the slope under it: yaw about the ground's normal (four samples around it)
        static Quaternion SlopeRotation(Vector3 at, float yaw, float r = 0.35f)
        {
            Vector3 n = Vector3.Cross(GroundPoint(at + Vector3.forward * r) - GroundPoint(at - Vector3.forward * r),
                                      GroundPoint(at + Vector3.right * r) - GroundPoint(at - Vector3.right * r));
            if (n.y < 0f) n = -n;
            if (n.sqrMagnitude < 1e-6f || n.normalized.y < 0.6f) n = Vector3.up;
            n.Normalize();
            Vector3 fwd = Vector3.ProjectOnPlane(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, n).normalized;
            return Quaternion.LookRotation(fwd, n);
        }

        // lowers or raises a model so the lowest point of its skin is on the ground (its pivot is at its feet: lying on
        // its side, they stick out sideways)
        static void RestOnGround(Transform t, float groundY)
        {
            float low = float.MaxValue;
            foreach (var r in t.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.sharedMesh || !r.name.Contains("LOD0")) continue;
                var m = new Mesh();
                r.BakeMesh(m, false);   // (as IntroCutscene measures it)
                var toWorld = r.transform.localToWorldMatrix;
                foreach (var v in m.vertices) low = Mathf.Min(low, toWorld.MultiplyPoint3x4(v).y);
                Object.DestroyImmediate(m);
            }
            if (low < float.MaxValue) t.position += Vector3.up * (groundY + 0.01f - low);
        }

        // ---------- first light ----------

        const string DawnPresetPath = "Assets/_Game/Art/Environment/AlpineEnv/Lighting/AL_Dawn.asset";

        // The tutorial hunt goes on at first light after the night intro (owner, 2026-12-04). The Meadow's art has its
        // light baked in, so dawn is a grade, as night is: a warm tint over part of the night blend, a pink-and-amber
        // horizon, and the night sky's "moon" used as the rising sun, low in the east-north-east with a wide warm
        // glow. The few things lit in real time (the wolf, the livestock, the farmer, the rifle) get a low warm sun
        // from the same side.
        static EnvLightingPreset EnsureDawnPreset(StringBuilder log)
        {
            var p = EnsureAsset<EnvLightingPreset>(DawnPresetPath, log);
            // tuned on screen 2026-12-04: weaker values read as a plain day (the day sky and art dominate the blend)
            p.night = 0.8f;
            p.gradeTint = new Color(1.45f, 0.86f, 0.6f);
            p.desaturate = 0.2f; p.deepenShadows = 0.3f; p.backdropHaze = 0.85f; p.fogFromSky = 0.85f;
            p.nearShade = 0.9f; p.nearShadeDistance = 40f;
            p.skyZenith = new Color(0.30f, 0.42f, 0.66f);
            p.skyHorizon = new Color(1.1f, 0.62f, 0.38f);
            p.skyGradientHeight = 24f;
            p.moonAzimuth = 72f; p.moonElevation = 9f; p.moonRadius = 2.2f;
            p.moonColor = new Color(1f, 0.9f, 0.68f);
            p.haloColor = new Color(1f, 0.66f, 0.36f); p.haloWidth = 5f;
            p.glowColor = new Color(0.8f, 0.46f, 0.26f); p.glowWidth = 40f; p.glowSquash = 2.2f;
            p.fogColor = new Color(0.9f, 0.7f, 0.58f); p.fogStart = 60f; p.fogEnd = 900f;
            p.ambientSky = new Color(0.56f, 0.6f, 0.74f);
            p.ambientEquator = new Color(0.6f, 0.52f, 0.46f);
            p.ambientGround = new Color(0.28f, 0.26f, 0.2f);
            p.lightColor = new Color(1f, 0.76f, 0.52f);
            p.lightIntensity = 1.15f;
            p.lightRotation = new Vector3(14f, 252f, 0f);   // from the east-north-east, low
            p.cameraBackground = new Color(0.8f, 0.66f, 0.58f);
            EditorUtility.SetDirty(p);
            var tod = Object.FindFirstObjectByType<EnvTimeOfDay>();
            if (tod) { tod.dawn = p; EditorUtility.SetDirty(tod); }
            log.AppendLine("dawn preset: warm grade, amber horizon, low sun in the east-north-east");
            return p;
        }

        // ---------- the intro's screen ----------

        static void BuildIntroScreen(UnityEngine.SceneManagement.Scene scene, IntroCutscene intro, StringBuilder log)
        {
            foreach (var g in scene.GetRootGameObjects()) if (g.name == "HUD_Intro") Object.DestroyImmediate(g);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Color parchment = new Color32(0xEF, 0xE4, 0xCC, 0xFF);
            Color amber = new Color32(0xE9, 0xA2, 0x3B, 0xFF);

            var root = new GameObject("HUD_Intro", typeof(RectTransform));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            root.AddComponent<GraphicRaycaster>();
            var rootRect = (RectTransform)root.transform;

            RectTransform Bar(string name, float anchorY)
            {
                var r = NewRect(name, rootRect);
                r.anchorMin = new Vector2(0f, anchorY); r.anchorMax = new Vector2(1f, anchorY);
                r.pivot = new Vector2(0.5f, anchorY);
                r.anchoredPosition = Vector2.zero; r.sizeDelta = Vector2.zero;
                var img = r.gameObject.AddComponent<Image>(); img.color = Color.black; img.raycastTarget = false;
                return r;
            }
            var top = Bar("TopBar", 1f);
            var bottom = Bar("BottomBar", 0f);

            var safe = NewRect("SafeArea", rootRect);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            // the subtitle, low in the frame over the bottom bar
            var sub = NewRect("Subtitle", safe);
            Anchor(sub, new Vector2(0.5f, 0f), new Vector2(0f, 112f), new Vector2(1240f, 124f));
            var subGroup = sub.gameObject.AddComponent<CanvasGroup>();
            subGroup.blocksRaycasts = false; subGroup.interactable = false;
            var frame = NewRect("Portrait", sub);
            frame.anchorMin = frame.anchorMax = new Vector2(0f, 0.5f); frame.pivot = new Vector2(0f, 0.5f);
            frame.anchoredPosition = Vector2.zero; frame.sizeDelta = new Vector2(112f, 112f);
            var frameImg = frame.gameObject.AddComponent<Image>(); frameImg.color = amber; frameImg.raycastTarget = false;
            var pic = NewRect("Picture", frame);
            Fill(pic, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            var picImg = pic.gameObject.AddComponent<Image>(); picImg.preserveAspect = true; picImg.raycastTarget = false;
            var who = NewText("Speaker", sub, font, "Farmer", 28, amber, TextAnchor.UpperLeft);
            who.fontStyle = FontStyle.Bold;
            Fill(who.rectTransform, new Vector2(136f, 78f), new Vector2(0f, -6f));
            who.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            var said = NewText("Line", sub, font, "", 40, parchment, TextAnchor.UpperLeft);
            said.horizontalOverflow = HorizontalWrapMode.Wrap;
            Fill(said.rectTransform, new Vector2(136f, 0f), new Vector2(0f, -42f));
            said.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.9f);

            // the caption, upper middle
            var cap = NewRect("Caption", safe);
            Anchor(cap, new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(1400f, 90f));
            var capGroup = cap.gameObject.AddComponent<CanvasGroup>();
            capGroup.blocksRaycasts = false; capGroup.interactable = false;
            var capText = NewText("Text", cap, font, "", 54, parchment, TextAnchor.MiddleCenter);
            capText.fontStyle = FontStyle.Italic;
            Stretch(capText.rectTransform);
            capText.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.9f);

            // the black screen (over the picture, under the skip button)
            var black = NewRect("Black", rootRect);
            Stretch(black);
            var blackImg = black.gameObject.AddComponent<Image>(); blackImg.color = Color.black;
            // the trail camera's photo (hunt 6): over the picture and the bars, under the black; the flash over both
            var photo = NewRect("Photo", rootRect);
            Stretch(photo);
            photo.SetSiblingIndex(black.GetSiblingIndex());
            var photoBack = photo.gameObject.AddComponent<Image>(); photoBack.color = Color.black; photoBack.raycastTarget = false;
            var photoGroup = photo.gameObject.AddComponent<CanvasGroup>();
            photoGroup.alpha = 0f; photoGroup.blocksRaycasts = false; photoGroup.interactable = false;
            var picture = NewRect("Picture", photo);
            Stretch(picture);
            var pictureImg = picture.gameObject.AddComponent<RawImage>(); pictureImg.raycastTarget = false;
            var pictureFit = picture.gameObject.AddComponent<AspectRatioFitter>();
            pictureFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            pictureFit.aspectRatio = 16f / 9f;
            var flash = NewRect("Flash", rootRect);
            Stretch(flash);
            var flashImg = flash.gameObject.AddComponent<Image>(); flashImg.color = new Color(1f, 1f, 1f, 0f); flashImg.raycastTarget = false;
            flashImg.enabled = false;
            cap.SetParent(rootRect, true); cap.SetAsLastSibling();   // captions show over the black

            // skip, top right
            var skipRect = NewRect("Skip", safe);
            Anchor(skipRect, new Vector2(1f, 1f), new Vector2(-150f, -70f), new Vector2(220f, 84f));
            safe.SetAsLastSibling();
            var skipImg = skipRect.gameObject.AddComponent<Image>();
            skipImg.color = new Color(0f, 0f, 0f, 0.45f);
            var skipBtn = skipRect.gameObject.AddComponent<Button>();
            skipBtn.targetGraphic = skipImg;
            var skipGroup = skipRect.gameObject.AddComponent<CanvasGroup>();
            var skipLabel = NewText("Label", skipRect, font, "Skip  ▶", 36, parchment, TextAnchor.MiddleCenter);
            Stretch(skipLabel.rectTransform);

            var view = root.AddComponent<IntroCutsceneView>();
            SetRefs(view, ("intro", intro), ("canvas", canvas), ("topBar", top), ("bottomBar", bottom),
                ("subtitle", subGroup), ("speaker", who), ("line", said), ("portrait", picImg),
                ("caption", capGroup), ("captionText", capText), ("black", blackImg), ("skip", skipBtn), ("skipGroup", skipGroup),
                ("photo", photoGroup), ("photoImage", pictureImg), ("photoFit", pictureFit), ("flash", flashImg));
            log.AppendLine("intro screen: bars, subtitle with portrait, caption, fade, skip, photo and flash");
        }
    }
}
