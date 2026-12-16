using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.Animals;
using Game.Core.Audio;
using Game.Hunt;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    /// <summary>
    /// The hunting dog (Phase 2 plan, M4; decision 3): the Truebones dog from the old game's staging (owner's licence),
    /// in its tan coat with the black saddle and mask, so it reads as a farm dog beside the grey wolf and the golden
    /// jackal. The T-pose model and the clips it needs are copied (staging stays untouched); the sit and get-up clips
    /// are cut into their parts (sit down, sitting, stand up; lying, getting up), the runs lose their root motion (the
    /// dog's own code moves it), and a controller, URP material and prefab are made. Its four sounds come from
    /// ElevenLabs (DOG-01 to DOG-04). The Meadow gets the hunt dog with a navigation agent; the Farm scene builder puts
    /// the same prefab at the kennel.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string DogSrc = "Assets/_Incoming/OldGame/Animals/_Dog/";
        const string DogArt = "Assets/_Game/Art/Animals/Dog";
        const string DogAnimDir = "Assets/_Game/Animation/DogFamily/Dog";
        const string DogControllerPath = "Assets/_Game/Animation/Controllers/Dog.controller";
        public const string DogPrefabPath = "Assets/_Game/Prefabs/Animals/Dog.prefab";
        /// <summary>The Truebones dog stands 0.78 m to its ear tips; a farm shepherd dog, about 0.6 m at the shoulder, is a tenth taller.</summary>
        const float DogScale = 1.1f;

        public sealed class DogSounds { public SoundCue point, happy, alert, growl; }

        // file in staging, the take's clip in it, the project's name for it, looping, and a part of it (seconds; -1: to the end)
        static readonly (string file, string take, string name, bool loop, float from, float to, bool inPlace)[] DogClips =
        {
            ("Dog-2/DOG-IdleBreathe.fbx", "IdleBreathe", "Idle", true, 0f, -1f, false),
            ("Dog-2/DOG-WalkLoop.fbx", "WalkLoop", "Walk", true, 0f, -1f, true),
            ("Dog/Dog-Running.fbx", "Running", "Trot", true, 0f, -1f, true),
            ("Dog-2/DOG-RunFast.fbx", "RunFast", "Run", true, 0f, -1f, true),
            ("Dog-2/DOG-Sniffing.fbx", "Sniffing", "Sniff", true, 0f, -1f, true),
            ("Dog-2/DOG-Sense.fbx", "Sense", "Point", true, 0f, -1f, true),
            ("Dog-2/DOG-LookLeft.fbx", "LookLeft", "LookLeft", false, 0f, -1f, true),
            ("Dog-2/DOG-LookRight.fbx", "LookRight", "LookRight", false, 0f, -1f, true),
            ("Dog-2/DOG-Scratch.fbx", "Scratch", "Scratch", false, 0f, -1f, true),
            ("Dog-2/DOG-Shake.fbx", "Shake", "Shake", false, 0f, -1f, true),
            ("Dog-2/DOG-Wag.fbx", "Wag", "Wag", true, 0f, -1f, true),
            ("Dog-2/DOG-Bark.fbx", "Bark", "Bark", true, 0f, -1f, true),
            ("Dog-2/DOG-Growl.fbx", "Growl", "Growl", true, 0f, -1f, true),
            ("Dog-2/DOG-Sit.fbx", "Sit", "SitDown", false, 0f, 0.8f, true),
            ("Dog-2/DOG-Sit.fbx", "Sit", "Sit", true, 1.55f, 1.6f, true),
            ("Dog-2/DOG-Sit.fbx", "Sit", "SitUp", false, 2.4f, -1f, true),
            ("Dog-2/DOG-GetUp.fbx", "GetUp", "GetUp", false, 0f, -1f, true),
            ("Dog-2/DOG-GetUp.fbx", "GetUp", "Rest", true, 0f, 0.05f, true),
        };

        [MenuItem("Game/Animals/Build Hunting Dog")]
        static void DogMenu() { var log = new StringBuilder(); EnsureDog(log); EnsureDogSounds(log); Debug.Log(log.ToString()); }

        /// <summary>The dog's prefab (model, clips, controller, material, DogMotor); rebuilt every time, assets kept in place.</summary>
        internal static GameObject EnsureDog(StringBuilder log)
        {
            foreach (var f in new[] { DogArt + "/Model", DogArt + "/Textures", DogArt + "/Materials", DogAnimDir, "Assets/_Game/Animation/Controllers", "Assets/_Game/Prefabs/Animals" })
                EnsureFolder(f);

            // ---- the model ----
            string model = DogArt + "/Model/Dog.fbx";
            if (!File.Exists(model)) { AssetDatabase.CopyAsset(DogSrc + "Dog-2/DOG-Tpose.fbx", model); log.AppendLine("copied " + model); }
            var mi = (ModelImporter)AssetImporter.GetAtPath(model);
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.motionNodeName = "Hips";   // the skeleton's root, at the ground: the runs carry the dog forward on it
            mi.importAnimation = false;
            mi.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(model).OfType<Avatar>().FirstOrDefault();

            // ---- the clips ----
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var group in DogClips.GroupBy(c => c.file))
            {
                string dst = $"{DogAnimDir}/Dog@{group.First().take}.fbx";
                if (!File.Exists(dst)) AssetDatabase.CopyAsset(DogSrc + group.Key, dst);
                var ai = (ModelImporter)AssetImporter.GetAtPath(dst);
                ai.materialImportMode = ModelImporterMaterialImportMode.None;
                ai.animationType = ModelImporterAnimationType.Generic;
                ai.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                ai.sourceAvatar = avatar;
                // each clip file needs the root-motion node too: left empty, the runs kept their forward travel in the
                // pose and the body slid metres ahead of the dog and snapped back at every loop
                ai.motionNodeName = "Hips";
                ai.importAnimation = true;
                var takes = ai.importedTakeInfos;
                var list = new List<ModelImporterClipAnimation>();
                foreach (var c in group)
                {
                    var take = takes.FirstOrDefault(t => t.name == c.take || t.name.EndsWith("|" + c.take));
                    if (string.IsNullOrEmpty(take.name)) take = takes.FirstOrDefault();
                    if (string.IsNullOrEmpty(take.name)) { log.AppendLine("WARNING: dog: no take in " + dst); continue; }
                    float end = c.to < 0f ? take.stopTime : Mathf.Min(take.stopTime, take.startTime + c.to);
                    list.Add(new ModelImporterClipAnimation
                    {
                        name = c.name, takeName = take.name, loopTime = c.loop,
                        firstFrame = (take.startTime + c.from) * take.sampleRate, lastFrame = end * take.sampleRate,
                        // the runs and the trot leave their forward travel to root motion (not applied: the dog's code
                        // moves it); turning and the bounce stay in the pose. The travel still shows on the Hips bone at
                        // run time, so DogMotor holds that bone under the dog after the animator has posed it
                        lockRootRotation = true, lockRootHeightY = true, lockRootPositionXZ = c.inPlace && c.name != "Run" && c.name != "Trot",
                        keepOriginalOrientation = true, keepOriginalPositionY = true, keepOriginalPositionXZ = true,
                    });
                }
                ai.clipAnimations = list.ToArray();
                ai.SaveAndReimport();
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(dst).OfType<AnimationClip>())
                    if (!c.name.StartsWith("__preview")) clips[c.name] = c;
            }
            foreach (var want in DogClips.Where(c => !clips.ContainsKey(c.name))) log.AppendLine("WARNING: dog: missing clip " + want.name);

            var controller = BuildDogController(clips, log);
            var material = DogMaterial(log);

            // ---- the prefab: DogMotor on the root, the model turned to face +Z and scaled ----
            var root = new GameObject("Dog");
            try
            {
                var motor = root.AddComponent<DogMotor>();
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(model);
                var m = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                m.name = "Model";
                m.transform.SetParent(root.transform, false);
                m.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // the Truebones dog faces -Z
                m.transform.localScale = Vector3.one * DogScale;
                if (!m.TryGetComponent<Animator>(out var animator)) animator = m.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.avatar = avatar;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                foreach (var r in m.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    r.sharedMaterial = material;
                    r.updateWhenOffscreen = false;
                    r.skinnedMotionVectors = false;
                }
                foreach (var c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                SetRefs(motor, ("animator", animator));
                var so = new SerializedObject(motor);
                so.FindProperty("walkClipSpeed").floatValue = 0.55f * DogScale;   // measured: a planted foot's speed in each clip
                so.FindProperty("trotClipSpeed").floatValue = 2.84f * DogScale;
                so.FindProperty("runClipSpeed").floatValue = 4.65f * DogScale;
                so.FindProperty("sitDownSeconds").floatValue = 0.8f;
                so.FindProperty("sitUpSeconds").floatValue = clips.TryGetValue("SitUp", out var su) ? su.length : 1.8f;
                so.FindProperty("getUpSeconds").floatValue = clips.TryGetValue("GetUp", out var gu) ? gu.length : 2.6f;
                so.ApplyModifiedPropertiesWithoutUndo();
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, DogPrefabPath);
                log.AppendLine($"dog: prefab {DogPrefabPath}, {clips.Count} clips, scale {DogScale}");
                return prefab;
            }
            finally { Object.DestroyImmediate(root); }
        }

        static AnimatorController BuildDogController(Dictionary<string, AnimationClip> clips, StringBuilder log)
        {
            // rebuilt in place so loaded prefabs keep pointing at a live controller (as the predators' are)
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(DogControllerPath);
            if (ctrl)
            {
                var old = ctrl.layers[0].stateMachine;
                foreach (var st in old.states) old.RemoveState(st.state);
                foreach (var p in ctrl.parameters) ctrl.RemoveParameter(p);
            }
            else ctrl = AnimatorController.CreateAnimatorControllerAtPath(DogControllerPath);
            ctrl.AddParameter(new AnimatorControllerParameter { name = "MoveRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            var sm = ctrl.layers[0].stateMachine;
            AnimatorState State(string name, string clip, float speed = 1f)
            {
                if (!clips.TryGetValue(clip, out var c)) { log.AppendLine("WARNING: dog: no clip for state " + name); return null; }
                var st = sm.AddState(name); st.motion = c; st.speed = speed;
                return st;
            }
            sm.defaultState = State("Idle", "Idle");
            foreach (var gait in new[] { "Walk", "Trot", "Run" })
            {
                var st = State(gait, gait);
                if (st) { st.speedParameterActive = true; st.speedParameter = "MoveRate"; }
            }
            foreach (var n in new[] { "Sniff", "Point", "LookLeft", "LookRight", "Scratch", "Shake", "Wag", "Bark", "Growl", "SitDown", "Sit", "SitUp", "GetUp", "Rest" })
                State(n, n);
            State("LieDown", "GetUp", -1f);   // getting up, played backwards
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static Material DogMaterial(StringBuilder log)
        {
            string colour = DogArt + "/Textures/T_Dog_BaseColor.jpg", normal = DogArt + "/Textures/T_Dog_Normal.jpg";
            bool copied = false;
            if (!File.Exists(colour)) { File.Copy(DogSrc + "Dog-2/tex/dogdad.JPG", colour); copied = true; }
            if (!File.Exists(normal)) { File.Copy(DogSrc + "Dog-2/tex/dog_n.JPG", normal); copied = true; }   // one mesh, one normal map for every coat
            if (copied) AssetDatabase.Refresh();
            Texture2D Tex(string path, bool isNormal)
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !isNormal;
                ti.maxTextureSize = 1024;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                { name = "Android", overridden = true, maxTextureSize = 512, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 50 });
                ti.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            string matPath = DogArt + "/Materials/M_Dog.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); log.AppendLine("created " + matPath); }
            mat.SetTexture("_BaseMap", Tex(colour, false));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", Tex(normal, true));
            mat.SetFloat("_BumpScale", 0.8f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness", 0.18f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>The dog's sounds (ElevenLabs, M4): the point (sniffing, one bark), happy, the raid alarm, the growl.</summary>
        internal static DogSounds EnsureDogSounds(StringBuilder log)
        {
            EnsureFolder(CueDir);
            var groups = EnsureMixer(log, out _);
            var animalsGroup = groups.TryGetValue("Animals", out var g) ? g : null;
            AudioClip[] Clips(params string[] names)
            {
                var list = new List<AudioClip>();
                foreach (var n in names)
                {
                    string path = $"{AudioDir}/Animals/Dog/{n}.mp3";
                    if (AssetImporter.GetAtPath(path) is AudioImporter ai)
                    {
                        var st = ai.defaultSampleSettings;
                        if (!ai.forceToMono || st.loadType != AudioClipLoadType.DecompressOnLoad || st.compressionFormat != AudioCompressionFormat.Vorbis)
                        {
                            ai.forceToMono = true;
                            st.loadType = AudioClipLoadType.DecompressOnLoad; st.compressionFormat = AudioCompressionFormat.Vorbis; st.quality = 0.7f;
                            ai.defaultSampleSettings = st;
                            ai.SaveAndReimport();
                        }
                    }
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (clip) list.Add(clip); else log.AppendLine("WARNING: missing " + path);
                }
                return list.ToArray();
            }
            return new DogSounds
            {
                point = Cue("Cue_Dog_Point", c => { c.clips = Clips("DOG_Point_01", "DOG_Point_02"); c.output = animalsGroup; c.volume = 0.85f; c.minDistance = 4f; c.maxDistance = 70f; c.priority = 24; c.pitch = new Vector2(0.97f, 1.04f); c.placeholderFor = ""; }, log),
                happy = Cue("Cue_Dog_Happy", c => { c.clips = Clips("DOG_Happy_01", "DOG_Happy_02"); c.output = animalsGroup; c.volume = 0.8f; c.minDistance = 6f; c.maxDistance = 90f; c.priority = 40; c.pitch = new Vector2(0.97f, 1.04f); c.placeholderFor = ""; }, log),
                alert = Cue("Cue_Dog_Alert", c => { c.clips = Clips("DOG_Alert_01", "DOG_Alert_02"); c.output = animalsGroup; c.volume = 0.8f; c.minDistance = 8f; c.maxDistance = 140f; c.priority = 30; c.pitch = new Vector2(0.96f, 1.03f); c.placeholderFor = ""; }, log),
                growl = Cue("Cue_Dog_Growl", c => { c.clips = Clips("DOG_Growl_01", "DOG_Growl_02"); c.output = animalsGroup; c.volume = 0.75f; c.minDistance = 3f; c.maxDistance = 40f; c.priority = 30; c.pitch = new Vector2(0.97f, 1.02f); c.placeholderFor = ""; }, log),
            };
        }

        /// <summary>The dog on hunts: the prefab with a navigation agent and HuntDog, waiting beside the hunter's spawn.</summary>
        static void BuildHuntDog(Transform root, GameObject player, StringBuilder log)
        {
            var prefab = EnsureDog(log);
            var sounds = EnsureDogSounds(log);
            var holder = new GameObject("HuntDog");
            holder.transform.SetParent(root, false);
            var dog = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.gameObject.scene);
            dog.transform.SetParent(holder.transform, false);
            dog.transform.position = GroundPoint(player.transform.position - player.transform.forward * 2f);
            var agent = dog.AddComponent<NavMeshAgent>();
            agent.radius = 0.25f; agent.height = 0.8f; agent.baseOffset = 0f;
            agent.angularSpeed = 300f; agent.acceleration = 12f; agent.stoppingDistance = 0.35f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.avoidancePriority = 70;   // gives way to the predators
            SetRefs(dog.GetComponent<DogMotor>(), ("agent", agent));
            var hd = holder.AddComponent<HuntDog>();
            SetRefs(hd, ("motor", dog.GetComponent<DogMotor>()), ("pointCue", sounds.point), ("growlCue", sounds.growl));
            log.AppendLine("hunt dog: placed (joins once the dog has come to the farm)");
        }
    }
}
