using System.Linq;
using System.Text;
using Game.Animals;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The wild dog (game plan section 4: the Meadow's third predator; hunts 7 and 10): an Indian wild dog, the dhole,
    /// made new in the owner's Meshy account (2026-12-21) from a ChatGPT side-profile reference in a straight neutral
    /// pose (owner's rule), with Meshy's quadruped rig and ten library clips. Rusty red with a black brush of a tail,
    /// bigger and heavier than the fox. A pack animal: in a raid it is sent by the pack (AnimalBrain.Command), and a
    /// wounded one runs off for good.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string WildDogSrc = "Assets/_Incoming/Meshy/WildDog";

        static PredatorSpec WildDogSpec()
        {
            PredatorClip Clip(string take, string name, bool loop) => new PredatorClip { name = "WildDog_" + name, take = take, loop = loop };
            var s = new PredatorSpec
            {
                id = "WildDog", srcModel = WildDogSrc + "/WildDog_animations.fbx", modelFile = "WildDog.fbx", modelHasClips = true,
                clips =
                {
                    Clip("wolf_idle", "Idle", true), Clip("wolf_alert", "Alert", true), Clip("wolf_idle_fight", "Flinch", false),
                    Clip("wolf_walk_forward", "Walk", true), Clip("wolf_run_fight_forward", "Run", true),
                    Clip("dog_eat", "Eat", true), Clip("leopard_skill2", "Attack", false), Clip("leopard_lying", "Rest", false),
                    Clip("wolf_dead", "Death", false), Clip("wolf_idle1", "Howl", false),
                },
                // rigged at 0.75 m to the ear tips: about 0.5 m at the shoulder, a dhole's size, a head over the jackal
                scale = 1f,
                // the jackal's library clips measured 0.68 and 5 m/s on a 0.65 m rig; the same clips on this 0.75 m rig
                walkSpeed = 0.78f, runSpeed = 5.8f, maxPlaybackScale = 1.55f,
                idle = "WildDog_Idle", walk = "WildDog_Walk", run = "WildDog_Run", eat = "WildDog_Eat",
                alert = "WildDog_Alert", rest = "WildDog_Rest", death = "WildDog_Death", attack = "WildDog_Attack",
                hit = "WildDog_Flinch", sniff = null,
                agentRadius = 0.26f, agentHeight = 0.72f, halfLength = 0.32f, halfWidth = 0.08f,
                blobShadow = new Vector2(0.5f, 1.15f), tracks = "Tracks_Jackal.asset", trackRunSpeed = 3f,
                call = audioAssets?.wildDogCall, alarm = audioAssets?.wildDogAlarm, hurt = audioAssets?.wildDogHurt,
                mouthHeight = 0.45f, firstCall = new Vector2(8f, 20f), callInterval = new Vector2(30f, 70f),
            };
            // the same bowl-height eating clip as the jackal's: bent down to the ground (hunt 10's leader at its kill)
            s.makeClips = (clips, log) =>
            {
                if (!clips.TryGetValue("WildDog_Eat", out var eat)) return;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{PredatorArt(s)}/Model/{s.modelFile}");
                clips["WildDog_Eat"] = BendClip(eat, model, $"{PredatorAnimDir(s)}/WildDog_Eat.anim", Vector3.right,
                    new (string, float, float)[] { ("chest", 20f, 0f), ("neck_01", 20f, 0f), ("neck2", -30f, 4f), ("head", -15f, -6f) },
                    nods: 6, log);
            };
            s.dress = (model, log) =>
            {
                string dst = PredatorArt(s) + "/Textures/";
                var albedo = PredatorTexture(WildDogSrc + "/WildDog_base_color.png", dst + "T_WildDog_BaseColor.png", false, 1024, log);
                var normal = PredatorTexture(WildDogSrc + "/WildDog_normal.png", dst + "T_WildDog_Normal.png", true, 1024, log);
                var body = PredatorLit(s, "M_WildDog", albedo, normal, null, 0f, log);
                body.SetFloat("_BumpScale", 1.4f);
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
                    bodyRadius: 0.11f, legRadius: 0.032f);
                AddEyeShine(model, B("head"), log);
            };
            return s;
        }

        // Two small bright glints where its eyes are (shown by the lamp at night): placed from the head bone toward the
        // snout's tip, which is the mesh's foremost point in the rest pose.
        static void AddEyeShine(GameObject model, Transform head, StringBuilder log)
        {
            if (!head) { log.AppendLine("WARNING: wild dog: no head bone for the eye glints"); return; }
            var smr = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (!smr || !smr.sharedMesh) return;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            Vector3 nose = Vector3.negativeInfinity;
            var m = smr.transform.localToWorldMatrix;
            foreach (var v in baked.vertices)
            {
                var w = m.MultiplyPoint3x4(v);
                if (w.z > nose.z) nose = w;
            }
            Object.DestroyImmediate(baked);
            Vector3 root = model.transform.position;
            Vector3 h = head.position;
            // the eyes: a third of the way from the skull to the nose tip, a little up, either side
            Vector3 mid = Vector3.Lerp(h, nose, 0.42f) + Vector3.up * 0.035f;
            string path = $"{GrayboxMatDir}/GB_EyeShine.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "GB_EyeShine" };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", new Color(0.85f, 1f, 0.55f));   // the green-gold shine of a canid's eyes in a lamp
            EditorUtility.SetDirty(mat);
            var glints = new System.Collections.Generic.List<Renderer>();
            foreach (float side in new[] { -1f, 1f })
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.name = side < 0 ? "EyeShine_L" : "EyeShine_R";
                g.transform.SetParent(head, true);
                g.transform.position = mid + Vector3.right * (0.036f * side);
                g.transform.localScale = Vector3.one * 0.022f / Mathf.Max(0.001f, head.lossyScale.x);
                var r = g.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                glints.Add(r);
            }
            var shine = model.AddComponent<EyeShine>();
            var so = new SerializedObject(shine);
            var arr = so.FindProperty("glints");
            arr.arraySize = glints.Count;
            for (int i = 0; i < glints.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = glints[i];
            so.FindProperty("head").objectReferenceValue = head;
            so.FindProperty("faceAxis").vector3Value = head.InverseTransformDirection(model.transform.forward).normalized;
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"wild dog: eye glints {(mid - root):F2} from its feet");
        }

        // The wild dog in a raid (hunt 7): bold, fast, a pack animal. Sent by its pack, so its senses matter only after.
        // A body shot drives it off for good (wounded, it runs and does not come back tonight); heart, lungs or head drop it.
        static AnimalBehaviourSettings EnsureWildDogBehaviour(AnimalBehaviourSettings wolf, StringBuilder log)
        {
            var t = EnsureAsset<AnimalBehaviourSettings>(AnimalsDataDir + "/Behaviour_WildDog.asset", log);
            string name = t.name;
            EditorUtility.CopySerialized(wolf, t);
            t.name = name;
            t.displayName = "Wild dog";
            t.walkSpeed = 1.3f; t.fleeSpeed = 8.5f;
            t.roamRadius = 14f; t.feedSeconds = 600f; t.fleeDistance = 70f;
            t.fleeSettles = false; t.guardsKill = true;
            t.hearingMultiplier = 1.1f; t.hearingRate = 0.9f;
            t.smellRange = 38f; t.smellRate = 1.3f;
            t.sightRange = 48f; t.fieldOfView = 200f; t.sightRate = 1.0f; t.eyeHeight = 0.45f;
            t.stillVisibility = 0.09f; t.crouchVisibility = 0.4f;
            t.alertThreshold = 0.42f; t.suspicionDecay = 0.14f; t.panicDistance = 6f;
            t.maxHealth = 80f; t.woundedFleeDistance = 60f; t.recoverPerSecond = 0.2f;
            t.chargeDistance = 0f;
            t.answersCalls = false;
            t.woundedLeaves = true;
            EditorUtility.SetDirty(t);
            log.AppendLine("wild dog: sight 48 m, smell 38 m, a wounded one runs off for good, never charges");
            return t;
        }
    }
}
