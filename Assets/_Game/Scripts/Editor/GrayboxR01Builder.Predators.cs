using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.Animals;
using Game.Core.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    /// <summary>
    /// The pipeline for predators after the wolf (M3: fox, jackal). Each species is a <see cref="PredatorSpec"/>: its
    /// model and clips are copied from staging (staging stays untouched), textures capped, URP materials built,
    /// an animator controller made with the states <see cref="AnimalAnimator"/> plays, and a prefab with the same AI
    /// parts as the wolf. Clips must already be in place (the fox pack ships in-place and root-motion copies of each
    /// clip; Meshy's are in place); ground speeds are given per clip so the blend matches the agent's speed.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        sealed class PredatorClip
        {
            public string file;        // source FBX path
            public string name;        // clip name in the project
            public bool loop;
            public string take;        // the take inside the file (null: the first)
        }

        sealed class PredatorSpec
        {
            public string id;                    // "Fox": folder, file and material names
            public string srcModel;
            public string modelFile;             // file name in Art/.../Model
            public bool modelHasClips;           // one file with every clip (Meshy), else a file per clip
            public List<PredatorClip> clips = new List<PredatorClip>();
            public float scale = 1f;             // on the Model child: brings the animal to real size
            public float walkSpeed, runSpeed;    // clip ground speeds at scale 1 (m/s)
            public float maxPlaybackScale = 1.7f;
            public string idle, walk, run, eat, alert, rest, death, attack, hit, sniff, dig;
            public string sneak, trot;           // the openings' gaits (the hunts' animals have a walk and a run)
            public float eatSpeed = 1f;          // playback rate of the eating state
            public float agentRadius, agentHeight;
            public float halfLength, halfWidth;  // feet layout for AnimalGrounding (m, real size)
            public Vector2 blobShadow;
            public string tracks;                // Tracks_<id>.asset
            public float trackRunSpeed = 3f;
            public Action<GameObject, StringBuilder> dress;   // materials, levels of detail and hit zones on the model
            /// <summary>Makes clips the source lacks from the imported ones (the fox's head-down eating), before the controller.</summary>
            public Action<Dictionary<string, AnimationClip>, StringBuilder> makeClips;
            /// <summary>Its calls (AnimalVoice): the calm call heard from afar, the alarm when it turns to listen, the hurt cry.</summary>
            public Game.Core.Audio.SoundCue call, alarm, hurt;
            public float mouthHeight = 0.4f;     // where the calls come from (m, real size)
            public Vector2 firstCall = new Vector2(6f, 14f), callInterval = new Vector2(45f, 100f);
        }

        static string PredatorArt(PredatorSpec s) => $"Assets/_Game/Art/Animals/Predators/{s.id}";
        static string PredatorAnimDir(PredatorSpec s) => $"Assets/_Game/Animation/DogFamily/{s.id}";
        static string PredatorPrefabPath(PredatorSpec s) => $"Assets/_Game/Prefabs/Animals/{s.id}.prefab";

        /// <summary>Builds a predator prefab from its spec, or returns null when its source is not in staging.</summary>
        static GameObject EnsurePredator(PredatorSpec s, AnimalBehaviourSettings behaviour, Material blood, StringBuilder log)
        {
            if (!File.Exists(s.srcModel)) { log.AppendLine($"{s.id}: source model not in staging ({s.srcModel})"); return null; }
            string art = PredatorArt(s), animDir = PredatorAnimDir(s);
            foreach (var f in new[] { art + "/Model", art + "/Textures", art + "/Materials", animDir, "Assets/_Game/Animation/Controllers" }) EnsureFolder(f);

            string model = $"{art}/Model/{s.modelFile}";
            if (!File.Exists(model)) { AssetDatabase.CopyAsset(s.srcModel, model); log.AppendLine("copied " + model); }
            var mi = (ModelImporter)AssetImporter.GetAtPath(model);
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.motionNodeName = "";
            mi.importAnimation = s.modelHasClips;
            if (s.modelHasClips) SetClipTakes(mi, s.clips);
            mi.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(model).OfType<Avatar>().FirstOrDefault();

            var clips = new Dictionary<string, AnimationClip>();
            if (s.modelHasClips)
            {
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(model).OfType<AnimationClip>())
                    if (!c.name.StartsWith("__preview")) clips[c.name] = c;
            }
            else
            {
                foreach (var group in s.clips.GroupBy(c => c.file))
                {
                    string dst = $"{animDir}/{Path.GetFileNameWithoutExtension(group.Key)}.fbx";
                    if (!File.Exists(dst)) AssetDatabase.CopyAsset(group.Key, dst);
                    var ai = (ModelImporter)AssetImporter.GetAtPath(dst);
                    ai.materialImportMode = ModelImporterMaterialImportMode.None;
                    ai.animationType = ModelImporterAnimationType.Generic;
                    ai.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    ai.sourceAvatar = avatar;
                    ai.motionNodeName = "";
                    ai.importAnimation = true;
                    SetClipTakes(ai, group.ToList());
                    ai.SaveAndReimport();
                    foreach (var c in AssetDatabase.LoadAllAssetsAtPath(dst).OfType<AnimationClip>())
                        if (!c.name.StartsWith("__preview")) clips[c.name] = c;
                }
            }
            foreach (var want in s.clips.Where(c => !clips.ContainsKey(c.name))) log.AppendLine($"WARNING: {s.id}: missing clip {want.name}");
            s.makeClips?.Invoke(clips, log);
            log.AppendLine($"{s.id}: {clips.Count} animation clips");

            var controller = BuildPredatorController(s, clips, log);
            return BuildPredatorPrefab(s, model, controller, behaviour, blood, log);
        }

        // One clip per wanted take, named and looped as the spec says (a take can be imported twice, e.g. looping and not).
        static void SetClipTakes(ModelImporter importer, List<PredatorClip> wanted)
        {
            var takes = importer.importedTakeInfos;
            if (takes == null || takes.Length == 0) { importer.clipAnimations = importer.defaultClipAnimations; return; }
            var list = new List<ModelImporterClipAnimation>();
            foreach (var w in wanted)
            {
                int i = w.take == null ? 0 : Array.FindIndex(takes, t => t.name == w.take || t.name.EndsWith("|" + w.take));
                if (i < 0) { if (takes.Length > 1) continue; i = 0; }
                var take = takes[i];
                list.Add(new ModelImporterClipAnimation
                {
                    name = w.name, takeName = take.name,
                    firstFrame = take.startTime * take.sampleRate, lastFrame = take.stopTime * take.sampleRate,
                    loopTime = w.loop, lockRootRotation = false, lockRootHeightY = false, lockRootPositionXZ = false,
                });
            }
            importer.clipAnimations = list.ToArray();
        }

        static AnimatorController BuildPredatorController(PredatorSpec s, Dictionary<string, AnimationClip> clips, StringBuilder log)
        {
            string path = $"Assets/_Game/Animation/Controllers/{s.id}.controller";
            // rebuilt in place so loaded prefabs keep pointing at a live controller (see BuildWolfController)
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (ctrl)
            {
                var old = ctrl.layers[0].stateMachine;
                foreach (var st in old.states) old.RemoveState(st.state);
                foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(path).OfType<BlendTree>()) Object.DestroyImmediate(sub, true);
                foreach (var p in ctrl.parameters) ctrl.RemoveParameter(p);
            }
            else ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter(new AnimatorControllerParameter { name = AnimalAnimator.MoveScaleParam, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            var sm = ctrl.layers[0].stateMachine;
            AnimationClip C(string n) => n != null && clips.TryGetValue(n, out var c) ? c : null;
            float walk = s.walkSpeed * s.scale, run = s.runSpeed * s.scale;

            AnimatorState Loco(string name)
            {
                var st = ctrl.CreateBlendTreeInController(name, out var tree, 0);
                tree.blendParameter = "Speed";
                tree.useAutomaticThresholds = false;
                tree.AddChild(C(s.idle), 0f);
                tree.AddChild(C(s.walk), walk);
                tree.AddChild(C(s.run), run);
                st.speedParameterActive = true; st.speedParameter = AnimalAnimator.MoveScaleParam;
                return st;
            }
            sm.defaultState = Loco(AnimalAnimator.Locomotion);
            Loco(AnimalAnimator.InjuredLocomotion);   // no limping clips: the same set, slowed by the leg wound

            void State(string name, string clip, float speed = 1f)
            {
                var m = C(clip);
                if (!m) { log.AppendLine($"WARNING: {s.id}: no clip for state {name}"); return; }
                var st = sm.AddState(name); st.motion = m; st.speed = speed;
            }
            State(AnimalAnimator.Eat, s.eat, s.eatSpeed);
            State(AnimalAnimator.Alert, s.alert);
            State(AnimalAnimator.Rest, s.rest);
            State(AnimalAnimator.Death, s.death);
            State(AnimalAnimator.Attack, s.attack);
            State(AnimalAnimator.Hit, s.hit);
            if (s.sniff != null) State("Sniff", s.sniff);
            if (s.dig != null) State("Dig", s.dig);
            // (played as fast as it goes, down to still: a stalk that stops, stops in mid-step)
            foreach (var (name, clip) in new[] { ("Sneak", s.sneak), ("Trot", s.trot) })
            {
                if (clip == null) continue;
                State(name, clip);
                var st = sm.states.FirstOrDefault(x => x.state.name == name).state;
                if (st) { st.speedParameterActive = true; st.speedParameter = AnimalAnimator.MoveScaleParam; }
            }
            log.AppendLine($"{s.id} controller: walk {walk:0.0} m/s, run {run:0.0} m/s (legs up to {run * s.maxPlaybackScale:0.0} m/s)");
            return ctrl;
        }

        static GameObject BuildPredatorPrefab(PredatorSpec s, string modelPath, AnimatorController controller, AnimalBehaviourSettings behaviour,
            Material blood, StringBuilder log)
        {
            var root = new GameObject(s.id);
            try
            {
                var agent = root.AddComponent<NavMeshAgent>();
                agent.speed = behaviour.walkSpeed; agent.radius = s.agentRadius; agent.height = s.agentHeight;
                agent.angularSpeed = 300f; agent.acceleration = 10f; agent.stoppingDistance = 0.15f;
                var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true;
                var senses = root.AddComponent<AnimalSenses>(); SetRefs(senses, ("settings", behaviour));
                var brain = root.AddComponent<AnimalBrain>(); SetRefs(brain, ("settings", behaviour), ("senses", senses));
                var health = root.AddComponent<AnimalHealth>(); SetRefs(health, ("settings", behaviour));
                SetRefs(brain, ("health", health));
                var bloodTrail = root.AddComponent<BloodTrailEmitter>();
                SetRefs(bloodTrail, ("health", health), ("dropMaterial", blood), ("markMaterial", trailMarks));
                var bso = new SerializedObject(bloodTrail);
                bso.FindProperty("dropSize").vector2Value = new Vector2(0.2f, 0.2f);   // a smaller animal bleeds less
                bso.ApplyModifiedPropertiesWithoutUndo();
                if (s.call || s.alarm || s.hurt)
                {
                    // never charges: its alarm call stands in for the charge cry
                    var voice = root.AddComponent<AnimalVoice>();
                    SetRefs(voice, ("brain", brain), ("howl", s.call), ("alarm", s.alarm), ("charge", s.alarm), ("hurt", s.hurt));
                    var vso = new SerializedObject(voice);
                    vso.FindProperty("firstHowl").vector2Value = s.firstCall;
                    vso.FindProperty("howlInterval").vector2Value = s.callInterval;
                    vso.FindProperty("mouthHeight").floatValue = s.mouthHeight;
                    vso.ApplyModifiedPropertiesWithoutUndo();
                }
                else log.AppendLine($"WARNING: {s.id} has no calls");

                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
                model.name = "Model";
                model.transform.SetParent(root.transform, false);
                model.transform.localScale = Vector3.one * s.scale;
                if (!model.TryGetComponent<Animator>(out var animator)) animator = model.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                var grounding = root.AddComponent<AnimalGrounding>();
                SetRefs(grounding, ("model", model.transform), ("brain", brain));
                var gso = new SerializedObject(grounding);
                gso.FindProperty("halfLength").floatValue = s.halfLength;
                gso.FindProperty("halfWidth").floatValue = s.halfWidth;
                gso.ApplyModifiedPropertiesWithoutUndo();
                var anim = root.AddComponent<AnimalAnimator>();
                SetRefs(anim, ("animator", animator), ("brain", brain));
                var aso = new SerializedObject(anim);
                aso.FindProperty("runClipSpeed").floatValue = s.runSpeed * s.scale;
                aso.FindProperty("walkClipSpeed").floatValue = s.walkSpeed * s.scale;   // a walk and a run, no trot: one or the other
                aso.FindProperty("maxPlaybackScale").floatValue = s.maxPlaybackScale;
                aso.FindProperty("turnStepSpeed").floatValue = s.walkSpeed * s.scale;
                aso.ApplyModifiedPropertiesWithoutUndo();

                s.dress(model, log);

                AddBlobShadow(root.transform, s.blobShadow, log);
                var tracks = AssetDatabase.LoadAssetAtPath<Game.Tracking.SpeciesTrackDefinition>($"{TrackingDataDir}/{s.tracks}");
                if (tracks)
                {
                    var tm = root.AddComponent<Game.Tracking.TrackMaker>();
                    SetRefs(tm, ("species", tracks));
                    var tso = new SerializedObject(tm);
                    tso.FindProperty("runSpeed").floatValue = s.trackRunSpeed;
                    tso.ApplyModifiedPropertiesWithoutUndo();
                }
                else log.AppendLine($"WARNING: {s.tracks} not found; the {s.id} leaves no live prints");

                string path = PredatorPrefabPath(s);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                var lod0 = model.TryGetComponent<LODGroup>(out var lg) ? lg.GetLODs()[0].renderers : model.GetComponentsInChildren<Renderer>();
                int tris = lod0.OfType<SkinnedMeshRenderer>().Where(r => r.sharedMesh).Sum(r => r.sharedMesh.triangles.Length / 3)
                         + lod0.OfType<MeshRenderer>().Select(r => r.GetComponent<MeshFilter>()).Where(f => f && f.sharedMesh).Sum(f => f.sharedMesh.triangles.Length / 3);
                log.AppendLine($"saved {path} (LOD0 {tris} triangles, scale {s.scale})");
                return prefab;
            }
            finally { Object.DestroyImmediate(root); }
        }

        // ---------- shared helpers ----------

        /// <summary>
        /// A looping copy of a clip with some bones turned about one local axis: a fixed bend plus a nod (sine, whole
        /// cycles per loop so it joins up). Rotation curves are resampled at 30 per second; every other curve is copied.
        /// Saved as an .anim and updated in place on rebuilds (its GUID stays).
        /// </summary>
        static AnimationClip BendClip(AnimationClip source, GameObject model, string path, Vector3 axis,
            (string bone, float bend, float nod)[] bends, int nods, StringBuilder log)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool created = !clip;
            if (created) clip = new AnimationClip { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            clip.ClearCurves();
            clip.frameRate = 30f;
            float length = Mathf.Max(0.1f, source.length);
            var bindings = AnimationUtility.GetCurveBindings(source);
            var bent = new HashSet<string>();
            foreach (var (bone, bend, nod) in bends)
            {
                string bonePath = bindings.Select(b => b.path).FirstOrDefault(p => p == bone || p.EndsWith("/" + bone));
                if (bonePath == null)
                {
                    var t = model ? model.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == bone) : null;
                    if (!t) { log.AppendLine($"WARNING: {clip.name}: no bone {bone}"); continue; }
                    bonePath = AnimationUtility.CalculateTransformPath(t, model.transform);
                }
                AnimationCurve Src(string prop) => AnimationUtility.GetEditorCurve(source, EditorCurveBinding.FloatCurve(bonePath, typeof(Transform), prop));
                var (cx, cy, cz, cw) = (Src("m_LocalRotation.x"), Src("m_LocalRotation.y"), Src("m_LocalRotation.z"), Src("m_LocalRotation.w"));
                Quaternion rest = Quaternion.identity;
                if (cx == null)
                {
                    var t = model ? model.transform.Find(bonePath) : null;
                    if (t) rest = t.localRotation;
                }
                int n = Mathf.Max(2, Mathf.RoundToInt(length * 30f));
                var keys = new[] { new Keyframe[n + 1], new Keyframe[n + 1], new Keyframe[n + 1], new Keyframe[n + 1] };
                Quaternion prev = Quaternion.identity;
                for (int i = 0; i <= n; i++)
                {
                    float time = length * i / n;
                    var q = cx != null ? new Quaternion(cx.Evaluate(time), cy.Evaluate(time), cz.Evaluate(time), cw.Evaluate(time)) : rest;
                    float angle = bend + nod * Mathf.Sin(2f * Mathf.PI * nods * i / n);
                    q = (q * Quaternion.AngleAxis(angle, axis)).normalized;
                    if (i > 0 && Quaternion.Dot(prev, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    prev = q;
                    keys[0][i] = new Keyframe(time, q.x); keys[1][i] = new Keyframe(time, q.y); keys[2][i] = new Keyframe(time, q.z); keys[3][i] = new Keyframe(time, q.w);
                }
                string[] props = { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };
                for (int k = 0; k < 4; k++)
                {
                    var curve = new AnimationCurve(keys[k]);
                    for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(bonePath, typeof(Transform), props[k]), curve);
                }
                bent.Add(bonePath);
            }
            foreach (var b in bindings)
            {
                if (b.path.Length == 0) continue;
                if (bent.Contains(b.path) && b.propertyName.StartsWith("m_LocalRotation")) continue;
                AnimationUtility.SetEditorCurve(clip, b, AnimationUtility.GetEditorCurve(source, b));
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (created) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
            log.AppendLine($"made {path} from {source.name} ({bent.Count} bones bent)");
            return clip;
        }

        static Texture2D PredatorTexture(string src, string dst, bool normal, int androidMax, StringBuilder log)
        {
            if (!File.Exists(src)) { log.AppendLine("WARNING: missing texture " + src); return null; }
            if (!File.Exists(dst)) { AssetDatabase.CopyAsset(src, dst); log.AppendLine("copied " + dst); }
            var ti = (TextureImporter)AssetImporter.GetAtPath(dst);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.maxTextureSize = 2048;
            ti.mipmapEnabled = true;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = androidMax, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 50
            });
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }

        // URP Lit like the livestock: matte fur (no highlights or reflections); fur cards cut out at the albedo's alpha.
        static Material PredatorLit(PredatorSpec s, string name, Texture2D albedo, Texture2D normal, Texture2D occlusion, float cutoff, StringBuilder log)
        {
            string p = $"{PredatorArt(s)}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, p); log.AppendLine("created " + p); }
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", Color.white);
            if (normal) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            if (occlusion) { m.SetTexture("_OcclusionMap", occlusion); m.EnableKeyword("_OCCLUSIONMAP"); }
            m.SetFloat("_Smoothness", 0.12f);
            m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (cutoff > 0f)
            {
                m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", cutoff); m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", 0f);
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                m.SetOverrideTag("RenderType", "TransparentCutout");
            }
            else
            {
                m.SetFloat("_AlphaClip", 0f); m.DisableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", 2f);
                m.renderQueue = -1;
                m.SetOverrideTag("RenderType", "Opaque");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Hit zones on the bones, sized for the animal: body from haunches to chest, heart and lungs low behind the
        /// front legs, neck, head, and each leg bone. Positions are read after the model is scaled.
        /// </summary>
        static void PredatorHitboxes(Transform model, Func<string, Transform> bone, string pelvisN, string chestN, string neckN, string headN,
            string[][] legs, float bodyRadius, float legRadius)
        {
            Transform pelvis = bone(pelvisN), chest = bone(chestN), neck = bone(neckN), head = bone(headN);
            Vector3 fwd = model.forward, up = model.up;
            void Capsule(HitZone zone, Transform parent, Vector3 a, Vector3 b, float radius)
            {
                if (!parent) return;
                var go = new GameObject($"Hit_{zone}_{parent.name}");
                go.transform.SetParent(parent, false);
                go.transform.position = (a + b) * 0.5f;
                go.transform.rotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
                float sc = Mathf.Max(0.0001f, go.transform.lossyScale.x);
                var c = go.AddComponent<CapsuleCollider>();
                c.direction = 1; c.radius = radius / sc; c.height = ((b - a).magnitude + 2f * radius) / sc; c.isTrigger = true;
                go.AddComponent<Hitbox>().zone = zone;
            }
            void Sphere(HitZone zone, Transform parent, Vector3 centre, float radius)
            {
                if (!parent) return;
                var go = new GameObject($"Hit_{zone}_{parent.name}");
                go.transform.SetParent(parent, false);
                go.transform.position = centre;
                var c = go.AddComponent<SphereCollider>();
                c.radius = radius / Mathf.Max(0.0001f, go.transform.lossyScale.x); c.isTrigger = true;
                go.AddComponent<Hitbox>().zone = zone;
            }
            // the chest point: between the shoulders (first bone of each front leg), a little below the spine
            var shoulders = legs.Take(2).Select(l => bone(l[0])).Where(t => t).ToArray();
            Vector3 chestPt = shoulders.Length > 0 ? shoulders.Aggregate(Vector3.zero, (v, t) => v + t.position) / shoulders.Length : (chest ? chest.position : model.position);
            if (pelvis)
                Capsule(HitZone.Body, chest ? chest : pelvis, pelvis.position - fwd * bodyRadius * 0.8f - up * bodyRadius * 0.3f, chestPt - up * bodyRadius * 0.3f, bodyRadius);
            if (head) Capsule(HitZone.Body, neck ? neck : head, chestPt, head.position, bodyRadius * 0.6f);
            Sphere(HitZone.Vital, chest ? chest : pelvis, chestPt - fwd * bodyRadius * 0.45f - up * bodyRadius * 0.9f, bodyRadius * 0.72f);
            if (head) Sphere(HitZone.Head, head, head.position + fwd * bodyRadius * 0.6f, bodyRadius * 0.7f);
            foreach (var chain in legs)
                for (int i = 0; i + 1 < chain.Length; i++)
                {
                    Transform a = bone(chain[i]), b = bone(chain[i + 1]);
                    if (a && b) Capsule(HitZone.Leg, a, a.position, b.position, legRadius);
                }
        }

        // ---------- the fox (owner's licensed "FOX 2" Asset Store pack, staged from the old game) ----------

        const string FoxSrc = "Assets/_Incoming/OldGame/Animals/_Predators/FOX 2";

        static PredatorSpec FoxSpec()
        {
            string f = FoxSrc + "/FBX FILES/";
            PredatorClip Clip(string take, bool loop, string name = null) => new PredatorClip { file = $"{f}Fox@{take}.FBX", name = name ?? "Fox_" + take, loop = loop };
            var s = new PredatorSpec
            {
                id = "Fox", srcModel = f + "Fox.FBX", modelFile = "Fox.fbx",
                clips =
                {
                    Clip("IdleBreathe", true), Clip("IdleLookAround", false), Clip("IdleAggressive", true),
                    Clip("Walk", true), Clip("Run", true),
                    Clip("JumpBite", false), Clip("GetHitFront", false), Clip("Death", false),
                },
                // a red fox stands about 0.36 m at the shoulder, smaller than a jackal; the pack's is 0.33 m
                scale = 1.05f,
                // its own walk (the pack's was a stiff back on moving legs; GrayboxR01Builder.Gaits), and the pack's run,
                // measured from its root-motion copy: Run_RM 1.394 m in 0.533 s
                walkSpeed = FoxAmble(null).Speed, runSpeed = 2.615f, maxPlaybackScale = 2.1f,
                idle = "Fox_IdleBreathe", walk = "Fox_Amble", run = "Fox_Run", eat = "Fox_Eat",
                alert = "Fox_IdleAggressive", rest = "Fox_IdleBreathe", death = "Fox_Death", attack = "Fox_JumpBite",
                hit = "Fox_GetHitFront", sniff = "Fox_IdleLookAround", sneak = "Fox_Stalk", trot = "Fox_Trot",
                agentRadius = 0.18f, agentHeight = 0.45f, halfLength = 0.16f, halfWidth = 0.05f,
                blobShadow = new Vector2(0.4f, 0.9f), tracks = "Tracks_Fox.asset", trackRunSpeed = 2.4f,
                // ElevenLabs calls: a hoarse bark series or a vixen's scream, now and then while it feeds; a fox is
                // quieter than a jackal, so the first call comes later and they are further apart
                call = audioAssets?.foxCall, alarm = audioAssets?.foxAlarm, hurt = audioAssets?.foxHurt,
                mouthHeight = 0.3f, firstCall = new Vector2(10f, 20f), callInterval = new Vector2(60f, 120f),
            };
            // The pack has no eating clip and its bite is level and turned aside (it read as the fox holding the hen up,
            // 2026-12-11): the breathing idle with the back and neck bent down (mouth about 6 cm off the ground, 0.35 m
            // ahead of the feet's centre) and a slow chewing nod, three nods per 2 s loop.
            s.makeClips = (clips, log) =>
            {
                if (!clips.TryGetValue("Fox_IdleBreathe", out var idle)) return;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{PredatorArt(s)}/Model/{s.modelFile}");
                clips["Fox_Eat"] = BendClip(idle, model, $"{PredatorAnimDir(s)}/Fox_Eat.anim", Vector3.forward,
                    new (string, float, float)[]
                    {
                        ("Fox_ Spine1", -10f, 0f), ("Fox_ Neck", -40f, 0f), ("Fox_ Neck1", -25f, 2f), ("Fox_ Neck2", -20f, 4f), ("Fox_ Head", 20f, -7f),
                    }, nods: 3, log);
                // its walk, and for the openings a stalk and a trot (it comes along the wall and creeps up on the hen)
                if (clips.TryGetValue("Fox_Walk", out var walk) && clips.TryGetValue("Fox_IdleAggressive", out var crouch))
                    foreach (var g in new[] { FoxAmble(walk), FoxStalk(crouch), FoxTrot(walk) })
                        clips[g.name] = GaitClip(g, walk, model, "Fox_ ", $"{PredatorAnimDir(s)}/{g.name}.anim", log);
            };
            s.dress = (model, log) =>
            {
                string tex = FoxSrc + "/TEXTURES/", dst = PredatorArt(s) + "/Textures/";
                var albedo = PredatorTexture(tex + "T_Fox_BaseColor.tga", dst + "T_Fox_BaseColor.tga", false, 2048, log);
                var normal = PredatorTexture(tex + "T_Fox_Normal.jpg", dst + "T_Fox_Normal.jpg", true, 1024, log);
                var occl = PredatorTexture(tex + "T_Fox_Occlusion.jpg", dst + "T_Fox_Occlusion.jpg", false, 512, log);
                var body = PredatorLit(s, "M_Fox_Body", albedo, normal, occl, 0f, log);
                var fur = PredatorLit(s, "M_Fox_Fur", albedo, normal, occl, 0.2f, log);
                var parts = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(r => r.name);
                foreach (var r in parts.Values)
                {
                    int n = r.sharedMesh ? r.sharedMesh.subMeshCount : 1;
                    r.sharedMaterials = n >= 2 ? new[] { body, fur } : new[] { body };   // the pack's order: skin, then fur cards
                    r.shadowCastingMode = r.name.EndsWith("LOD0") || r.name.EndsWith("LOD1") ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                Renderer[] P(string n) => parts.TryGetValue(n, out var r) ? new Renderer[] { r } : new Renderer[0];
                if (!model.TryGetComponent<LODGroup>(out var lod)) lod = model.AddComponent<LODGroup>();
                lod.SetLODs(new[]
                {
                    new LOD(0.18f, P("SK_Fox_LOD0")), new LOD(0.09f, P("SK_Fox_LOD1")),
                    new LOD(0.04f, P("SK_Fox_LOD2")), new LOD(0.008f, P("SK_Fox_LOD3")),
                });
                lod.RecalculateBounds();
                var bones = model.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                Transform B(string n) => bones.TryGetValue("Fox_ " + n, out var t) ? t : null;
                string[] Leg(string side, params string[] chain) => chain.Select(c => $"{side} {c}").ToArray();
                PredatorHitboxes(model.transform, B, "Pelvis", "Spine1", "Neck", "Head",
                    new[]
                    {
                        Leg("L", "UpperArm", "Forearm", "Hand"), Leg("R", "UpperArm", "Forearm", "Hand"),
                        Leg("L", "Thigh", "Calf", "HorseLink", "Foot"), Leg("R", "Thigh", "Calf", "HorseLink", "Foot"),
                    },
                    bodyRadius: 0.085f, legRadius: 0.028f);
            };
            return s;
        }

        // ---------- the golden jackal (made new in Meshy, owner's account, 2026-12-11) ----------

        // the second jackal (2026-12-11), made in a straight neutral pose: the first one's rest pose was bent, which skewed every clip
        const string JackalSrc = "Assets/_Incoming/Meshy/Jackal_v3";

        static PredatorSpec JackalSpec()
        {
            PredatorClip Clip(string take, string name, bool loop) => new PredatorClip { name = "Jackal_" + name, take = take, loop = loop };
            var s = new PredatorSpec
            {
                id = "Jackal", srcModel = JackalSrc + "/Jackal_v3_animations.fbx", modelFile = "Jackal.fbx", modelHasClips = true,
                clips =
                {
                    Clip("wolf_idle", "Idle", true), Clip("wolf_alert", "Alert", true), Clip("wolf_idle_fight", "Flinch", false),
                    Clip("wolf_walk_forward", "Walk", true), Clip("wolf_run_fight_forward", "Run", true),
                    Clip("dog_eat", "Eat", true), Clip("fox_sniff_with_head_down", "Sniff", false),
                    Clip("wolf_jump_start", "Attack", false), Clip("leopard_lying", "Rest", false), Clip("wolf_dead", "Death", false),
                },
                // rigged at 0.65 m tall to the ear tips (0.40 m at the back); 1.1x gives a golden jackal's 0.44 m shoulder
                // and 1.15 m nose to tail, a head taller than the fox
                scale = 1.1f,
                // measured from the planted feet of the in-place clips (second jackal): walk 0.68 m/s, run about 5 m/s
                walkSpeed = 0.68f, runSpeed = 5f, maxPlaybackScale = 1.5f,
                idle = "Jackal_Idle", walk = "Jackal_Walk", run = "Jackal_Run", eat = "Jackal_Eat",
                alert = "Jackal_Alert", rest = "Jackal_Rest", death = "Jackal_Death", attack = "Jackal_Attack",
                hit = "Jackal_Flinch", sniff = "Jackal_Sniff", dig = "Jackal_Dig",
                agentRadius = 0.22f, agentHeight = 0.65f, halfLength = 0.26f, halfWidth = 0.07f,
                blobShadow = new Vector2(0.45f, 1.0f), tracks = "Tracks_Jackal.asset", trackRunSpeed = 2.8f,
                // ElevenLabs calls: a wailing howl breaking into yips, the jackal's evening call over farmland
                call = audioAssets?.jackalCall, alarm = audioAssets?.jackalAlarm, hurt = audioAssets?.jackalHurt,
                mouthHeight = 0.4f, firstCall = new Vector2(6f, 14f), callInterval = new Vector2(40f, 90f),
            };
            // Meshy's dog_eat eats from a bowl: the nose stays 0.24 m up, over the lamb instead of in it (2026-12-11).
            // On the second (straight) jackal: chest and base of the neck bent down, upper neck and head pitched back
            // up (local x), so the nose drops to about 0.10 m and stays as far forward as the clip had it, instead of
            // curling under the chest; a chewing nod, six per 4.2 s loop.
            s.makeClips = (clips, log) =>
            {
                if (!clips.TryGetValue("Jackal_Eat", out var eat)) return;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{PredatorArt(s)}/Model/{s.modelFile}");
                clips["Jackal_Eat"] = BendClip(eat, model, $"{PredatorAnimDir(s)}/Jackal_Eat.anim", Vector3.right,
                    new (string, float, float)[] { ("chest", 20f, 0f), ("neck_01", 20f, 0f), ("neck2", -30f, 4f), ("head", -15f, -6f) },
                    nods: 6, log);
                if (clips.TryGetValue("Jackal_Idle", out var idle)) clips["Jackal_Dig"] = JackalDigClip(idle, model, $"{PredatorAnimDir(s)}/Jackal_Dig.anim", log);
            };
            s.dress = (model, log) =>
            {
                string dst = PredatorArt(s) + "/Textures/";
                // The coat (owner, 2026-12-11: "make its texture more prominent"): Meshy's colour map run through
                // Tools/Textures/coat_contrast.py (detail 1.0, darks 1.6, saturation 1.2) into
                // SourceAssets/Generated/Images/Animals/Jackal_v3_base_color_coat.png, which is what the project's copy holds
                var albedo = PredatorTexture(JackalSrc + "/Jackal_v3_base_color.png", dst + "T_Jackal_BaseColor.png", false, 1024, log);
                var normal = PredatorTexture(JackalSrc + "/Jackal_v3_normal.png", dst + "T_Jackal_Normal.png", true, 1024, log);
                var body = PredatorLit(s, "M_Jackal", albedo, normal, null, 0f, log);
                body.SetColor("_BaseColor", new Color(0.97f, 0.93f, 0.88f));   // a little less orange than Meshy's, without greying the coat
                body.SetFloat("_BumpScale", 1.5f);                              // the fur strands in relief
                EditorUtility.SetDirty(body);
                foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    r.sharedMaterials = new[] { body };
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                var bones = model.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                Transform B(string n) => bones.TryGetValue(n, out var t) ? t : null;
                string[] Leg(string side, params string[] chain) => chain.Select(c => $"{c}.{side}").ToArray();
                PredatorHitboxes(model.transform, B, "hips", "chest", "neck_01", "head",
                    new[]
                    {
                        Leg("L", "frontUpr", "frontLwr", "frontHorselink", "frontToe"), Leg("R", "frontUpr", "frontLwr", "frontHorselink", "frontToe"),
                        Leg("L", "rearUpr", "rearLwr", "rearHorselink", "rearToe"), Leg("R", "rearUpr", "rearLwr", "rearHorselink", "rearToe"),
                    },
                    bodyRadius: 0.1f, legRadius: 0.03f);
            };
            return s;
        }

        /// <summary>
        /// Hunt 8's opening: the jackal digging under the hen run's wire (2026-12-22; Meshy's library has no dig for any
        /// four-legged animal). Made from the standing idle's first frame: front end down and rear up (hips pitched),
        /// chest, neck and head low so the nose is at the hole, tail up; the front paws paddle in turn, three strokes a
        /// second each, half a stroke apart: a slow reach forward with the paw lifted and curled (forearm forward,
        /// wrist folded back), then a fast scrape back under the chest with the paw flat. Every bone turns about its
        /// local x (the jackal's right): positive pitches down, or swings a leg back.
        /// </summary>
        static AnimationClip JackalDigClip(AnimationClip idle, GameObject model, string path, StringBuilder log)
        {
            const float strokes = 3f, reach = 0.6f;   // strokes per loop; the part of a stroke spent reaching
            float Swing(float u, float ph)   // +1 back (end of the scrape) .. -1 forward (end of the reach)
            {
                float st = Mathf.Repeat(u * strokes + ph, 1f);
                return st < reach ? Mathf.Cos(Mathf.PI * st / reach) : -Mathf.Cos(Mathf.PI * (st - reach) / (1f - reach));
            }
            float Lift(float u, float ph)    // 0..1, the paw off the ground and curled while it reaches
            {
                float st = Mathf.Repeat(u * strokes + ph, 1f);
                return st < reach ? Mathf.Sin(Mathf.PI * st / reach) : 0f;
            }
            float Wave(float u, float perLoop, float offset = 0f) => Mathf.Sin(2f * Mathf.PI * perLoop * u + offset);
            var moves = new List<(string, Func<float, float>)>
            {
                ("hips", u => 11f), ("rearUpr.L", u => -11f), ("rearUpr.R", u => -11f),   // keeps the hind legs upright
                ("chest", u => 18f + 2f * Wave(u, 2f * strokes)), ("neck_01", u => 15f), ("neck2", u => -4f),
                ("head", u => 18f + 4f * Wave(u, strokes, 1f)), ("tail_01", u => -15f),
            };
            foreach (var (side, ph) in new[] { ("L", 0f), ("R", 0.5f) })
            {
                moves.Add(("frontUpr." + side, u => -4f + 24f * Swing(u, ph) - 14f * Lift(u, ph)));
                moves.Add(("frontLwr." + side, u => -30f * Lift(u, ph)));
                moves.Add(("frontHorselink." + side, u => 75f * Lift(u, ph)));
                moves.Add(("frontFoot." + side, u => 20f * Lift(u, ph)));
            }
            return PoseLoop(idle, 0f, model, path, 1f, Vector3.right, moves, log);
        }

        /// <summary>
        /// A looping clip of the given length: every bone held where the source has it at srcTime, the listed bones
        /// turned about one local axis by a function of the loop's phase (0..1, in degrees). Rotations are sampled at
        /// 30 per second. Saved as an .anim and updated in place on rebuilds (its GUID stays).
        /// </summary>
        static AnimationClip PoseLoop(AnimationClip source, float srcTime, GameObject model, string path, float length, Vector3 axis,
            List<(string bone, Func<float, float> degrees)> moves, StringBuilder log)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool created = !clip;
            if (created) clip = new AnimationClip { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            clip.ClearCurves();
            clip.frameRate = 30f;
            var bindings = AnimationUtility.GetCurveBindings(source);
            string[] props = { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };
            var moved = new HashSet<string>();
            int n = Mathf.Max(2, Mathf.RoundToInt(length * 30f));
            foreach (var group in moves.GroupBy(m => m.bone))
            {
                string bone = group.Key;
                string bonePath = bindings.Select(b => b.path).FirstOrDefault(p => p == bone || p.EndsWith("/" + bone));
                if (bonePath == null)
                {
                    var t = model ? model.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == bone) : null;
                    if (!t) { log.AppendLine($"WARNING: {clip.name}: no bone {bone}"); continue; }
                    bonePath = AnimationUtility.CalculateTransformPath(t, model.transform);
                }
                var src = props.Select(p => AnimationUtility.GetEditorCurve(source, EditorCurveBinding.FloatCurve(bonePath, typeof(Transform), p))).ToArray();
                Quaternion rest = src[0] != null
                    ? new Quaternion(src[0].Evaluate(srcTime), src[1].Evaluate(srcTime), src[2].Evaluate(srcTime), src[3].Evaluate(srcTime))
                    : (model && model.transform.Find(bonePath) ? model.transform.Find(bonePath).localRotation : Quaternion.identity);
                var keys = new[] { new Keyframe[n + 1], new Keyframe[n + 1], new Keyframe[n + 1], new Keyframe[n + 1] };
                Quaternion prev = Quaternion.identity;
                for (int i = 0; i <= n; i++)
                {
                    float u = (float)i / n, time = length * u;
                    float angle = group.Sum(m => m.degrees(u));
                    var q = (rest * Quaternion.AngleAxis(angle, axis)).normalized;
                    if (i > 0 && Quaternion.Dot(prev, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    prev = q;
                    keys[0][i] = new Keyframe(time, q.x); keys[1][i] = new Keyframe(time, q.y); keys[2][i] = new Keyframe(time, q.z); keys[3][i] = new Keyframe(time, q.w);
                }
                for (int k = 0; k < 4; k++)
                {
                    var curve = new AnimationCurve(keys[k]);
                    for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(bonePath, typeof(Transform), props[k]), curve);
                }
                moved.Add(bonePath);
            }
            foreach (var b in bindings)
            {
                if (b.path.Length == 0) continue;
                if (moved.Contains(b.path) && b.propertyName.StartsWith("m_LocalRotation")) continue;
                float v = AnimationUtility.GetEditorCurve(source, b).Evaluate(srcTime);
                AnimationUtility.SetEditorCurve(clip, b, new AnimationCurve(new Keyframe(0f, v), new Keyframe(length, v)));
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (created) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
            log.AppendLine($"made {path} from {source.name} ({moved.Count} bones moved)");
            return clip;
        }

        // A golden jackal: bolder than a fox and less sharp-eyed, an opportunist that comes back to a kill; runs far
        // when sure of the hunter, then settles. Never charges.
        static AnimalBehaviourSettings EnsureJackalBehaviour(AnimalBehaviourSettings wolf, StringBuilder log)
        {
            var t = EnsureAsset<AnimalBehaviourSettings>(AnimalsDataDir + "/Behaviour_Jackal.asset", log);
            string name = t.name;
            EditorUtility.CopySerialized(wolf, t);
            t.name = name;
            t.displayName = "Golden jackal";
            t.walkSpeed = 1f; t.fleeSpeed = 7f;
            t.roamRadius = 12f; t.feedSeconds = 600f; t.fleeDistance = 60f;
            t.fleeSettles = true; t.guardsKill = true;
            t.hearingMultiplier = 1f; t.hearingRate = 0.85f;
            t.smellRange = 32f; t.smellRate = 1.2f;
            t.sightRange = 36f; t.fieldOfView = 190f; t.sightRate = 0.9f; t.eyeHeight = 0.4f;
            t.stillVisibility = 0.08f; t.crouchVisibility = 0.36f;
            t.alertThreshold = 0.45f; t.suspicionDecay = 0.15f; t.panicDistance = 5f;
            t.maxHealth = 85f; t.woundedFleeDistance = 35f; t.recoverPerSecond = 0.15f;
            t.chargeDistance = 0f;
            t.answersCalls = true;   // the workshop's predator call brings it out to look
            EditorUtility.SetDirty(t);
            log.AppendLine("jackal: sight 36 m, smell 32 m, hearing x1.0, flees 60 m and settles, never charges");
            return t;
        }

        // A fox: sharp ears and nose, skittish, quick to run and slow to settle, never turns on the hunter. Small, so
        // a body shot is not always enough (70 health against 60 per body hit); a heart or head shot drops it.
        static AnimalBehaviourSettings EnsureFoxBehaviour(AnimalBehaviourSettings wolf, StringBuilder log)
        {
            var t = EnsureAsset<AnimalBehaviourSettings>(AnimalsDataDir + "/Behaviour_Fox.asset", log);
            string name = t.name;
            EditorUtility.CopySerialized(wolf, t);
            t.name = name;
            t.displayName = "Fox";
            t.walkSpeed = 0.9f; t.fleeSpeed = 6.5f;
            t.roamRadius = 10f; t.feedSeconds = 600f; t.fleeDistance = 55f;
            t.fleeSettles = true; t.guardsKill = true;
            t.hearingMultiplier = 1.1f; t.hearingRate = 0.95f;
            t.smellRange = 30f; t.smellRate = 1.2f;
            t.sightRange = 32f; t.fieldOfView = 200f; t.sightRate = 0.9f; t.eyeHeight = 0.32f;
            t.stillVisibility = 0.07f; t.crouchVisibility = 0.35f;
            t.alertThreshold = 0.42f; t.suspicionDecay = 0.15f; t.panicDistance = 5f;
            t.maxHealth = 70f; t.woundedFleeDistance = 30f; t.recoverPerSecond = 0.15f;
            t.chargeDistance = 0f;
            t.answersCalls = true;   // the workshop's predator call brings it out to look
            EditorUtility.SetDirty(t);
            log.AppendLine("fox: sight 32 m, smell 30 m, hearing x1.1, flees 55 m and settles, never charges");
            return t;
        }
    }
}
