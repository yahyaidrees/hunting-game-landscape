using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The rifles' reloads, made from the hunting rifle's own clips. Its file has the reload of a gun that is not empty in three
    /// parts (open the bolt, push a round in, close the bolt); here they are one clip. And all of them load from above, into an
    /// open receiver: with a closed receiver and a scope over it, the hand went through both. For those rifles it comes in
    /// from the right.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string RifleClipDir = "Assets/_Game/Animation/Weapons";
        const string ClosedRifleOverridePath = "Assets/_Game/Animation/Controllers/FP_ClosedRifle.overrideController";

        /// <summary>The clips of the rifles with a closed receiver (the bolt-action rifle, the new guns). Set by EnsureRifleKit.</summary>
        static AnimatorOverrideController closedRifleClips;

        /// <summary>From this second of a clip on: turned about the bore to the right (degrees), and moved to the right (m).</summary>
        struct Aside
        {
            public float from, turn, right;
            public Aside(float from, float turn, float right) { this.from = from; this.turn = turn; this.right = right; }

            /// <summary>Gently from one to the next.</summary>
            public static Aside At(Aside[] steps, float t)
            {
                int next = System.Array.FindIndex(steps, s => s.from > t);
                if (next == 0) return steps[0];
                if (next < 0) return steps[steps.Length - 1];
                Aside a = steps[next - 1], b = steps[next];
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.from, b.from, t));
                return new Aside(t, Mathf.Lerp(a.turn, b.turn, k), Mathf.Lerp(a.right, b.right, k));
            }
        }

        /// <summary>The three clips: a reload of a gun that is not empty, the same from the right, and the empty gun's from the right.</summary>
        static (AnimationClip whole, AnimationClip wholeRight, AnimationClip emptyRight) EnsureReloads(string model, AnimationClip open, AnimationClip push, AnimationClip close, AnimationClip empty)
        {
            EnsureFolder(RifleClipDir);
            var rig = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(model));
            rig.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var arm = new LoadingArm(rig);
                Transform hand = arm["Hand.R"], round = arm["Bullet1"], strip = arm["Magazine"], five = arm["Bullet2"];

                // the round lies out of sight; it comes up in the fingers, and once it is pushed in it is gone
                var parts = new[] { open, push, close };
                open.SampleAnimation(rig, 0f);
                var away = new Held(round, round.parent);
                push.SampleAnimation(rig, 0f);
                var inFingers = new Held(round, hand);
                float fetched = open.length * 0.75f, inGun = open.length + push.length * 0.66f, seconds = parts.Sum(p => p.length);
                void Whole(float t)
                {
                    float at = t; int part = 0;
                    while (part < 2 && at > parts[part].length) at -= parts[part++].length;
                    parts[part].SampleAnimation(rig, at);
                    if (t < fetched || t > inGun) away.Put(round, round.parent);
                    else if (part == 0) inFingers.Put(round, hand);
                }
                var whole = RecordClip("FP_Reload", rig, seconds, Whole);

                var push1 = new[] { new Aside(1.2f, 0f, 0f), new Aside(1.5f, 8f, 0.026f), new Aside(2.35f, 8f, 0.026f), new Aside(2.6f, 0f, 0f) };
                var wholeRight = RecordClip("FP_Reload_Right", rig, seconds, t =>
                {
                    Whole(t);
                    if (t >= fetched && t <= inGun) arm.Set(round, Aside.At(push1, t));
                    arm.SetHand(Aside.At(push1, t));
                });

                // the strip with five rounds: set on from the right, the rounds go on into the gun, the hand takes the strip away
                // again and drops it
                var push5 = new[] { new Aside(1.1f, 0f, 0f), new Aside(1.5f, 50f, 0.022f), new Aside(2.25f, 48f, 0.028f), new Aside(2.62f, 0f, 0f) };
                var setOn = push5.Take(2).ToArray();
                var rounds = setOn.Concat(new[] { new Aside(1.92f, 50f, 0.022f), new Aside(2.06f, 0f, 0f) }).ToArray();
                const float taken = 2.12f, dropped = 2.42f, gone = 2.92f;
                empty.SampleAnimation(rig, 0f);
                Held stripAway = new Held(strip, strip.parent), fiveAway = new Held(five, five.parent), inHand = null, fell = null;
                var emptyRight = RecordClip("FP_ReloadEmpty_Right", rig, empty.length, t =>
                {
                    empty.SampleAnimation(rig, t);
                    arm.Set(strip, Aside.At(setOn, t));
                    arm.Set(five, Aside.At(rounds, t));
                    if (t > dropped) fiveAway.Put(five, five.parent);
                    arm.SetHand(Aside.At(push5, t));
                    if (t < taken) return;
                    inHand ??= new Held(strip, hand);
                    if (t <= dropped) { inHand.Put(strip, hand); fell = new Held(strip, rig.transform); return; }
                    if (t > gone) { stripAway.Put(strip, strip.parent); return; }
                    float s = t - dropped;
                    fell.Put(strip, rig.transform);
                    strip.position += new Vector3(0.3f * s, -0.3f * s - 4.9f * s * s, 0f);
                    strip.rotation = Quaternion.Euler(300f * s, 0f, 200f * s) * strip.rotation;
                });
                return (whole, wholeRight, emptyRight);
            }
            finally { Object.DestroyImmediate(rig); }
        }

        /// <summary>How a bone lies on another one.</summary>
        sealed class Held
        {
            readonly Vector3 at; readonly Quaternion turn;
            public Held(Transform bone, Transform on) { at = on.InverseTransformPoint(bone.position); turn = Quaternion.Inverse(on.rotation) * bone.rotation; }
            public void Put(Transform bone, Transform on) => bone.SetPositionAndRotation(on.TransformPoint(at), on.rotation * turn);
        }

        /// <summary>The right arm of the rifles' rig, and the gun it works on.</summary>
        sealed class LoadingArm
        {
            readonly Dictionary<string, Transform> bones;
            readonly Transform gun, upper, fore, hand;

            public LoadingArm(GameObject rig)
            {
                bones = rig.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                gun = bones["Weapon"]; upper = bones["UpperArm.R"]; fore = bones["Forearm.R"]; hand = bones["Hand.R"];
            }

            public Transform this[string bone] => bones[bone];

            /// <summary>The gun's own directions: x right, y up, z to the muzzle.</summary>
            Quaternion Frame => gun.rotation * OnWeaponBone;
            Quaternion Turn(Aside a) => Frame * Quaternion.AngleAxis(-a.turn, Vector3.forward) * Quaternion.Inverse(Frame);
            Vector3 Place(Vector3 at, Aside a)
            {
                Vector3 bore = gun.position + Frame * (Vector3.up * BoreOverBone);
                return bore + Turn(a) * (at - bore) + Frame * (Vector3.right * a.right);
            }

            public void Set(Transform bone, Aside a) => bone.SetPositionAndRotation(Place(bone.position, a), Turn(a) * bone.rotation);

            /// <summary>The hand, with its arm: the shoulder stays where it is (or comes along when the arm is too short, it is out of
            /// sight), the elbow goes out to the right and down.</summary>
            public void SetHand(Aside a)
            {
                if (a.turn == 0f && a.right == 0f) return;
                Vector3 shoulder = upper.position, elbow = fore.position, wrist = hand.position, to = Place(wrist, a);
                Quaternion turn = Turn(a), foreWas = fore.rotation, handWas = hand.rotation;
                float first = Vector3.Distance(shoulder, elbow), second = Vector3.Distance(elbow, wrist);
                float reach = Mathf.Min(Vector3.Distance(shoulder, to), (first + second) * 0.995f);
                Vector3 along = (to - shoulder).normalized, from = to - along * reach;

                // the elbow lies on a circle about the line from the shoulder to the hand
                float x = (first * first - second * second + reach * reach) / (2f * reach), radius = Mathf.Sqrt(Mathf.Max(0f, first * first - x * x));
                Vector3 was = Vector3.ProjectOnPlane(elbow - shoulder, along).normalized, aside = Vector3.ProjectOnPlane(Frame * new Vector3(1f, -0.7f, 0f), along).normalized;
                Vector3 bend = from + along * x + Vector3.Slerp(was, aside, Mathf.Abs(a.turn) / 40f) * radius;

                upper.SetPositionAndRotation(from, Quaternion.FromToRotation(elbow - shoulder, bend - from) * upper.rotation);
                fore.rotation = Quaternion.FromToRotation(turn * (wrist - elbow), to - bend) * turn * foreWas;
                hand.rotation = turn * handWas;
            }
        }

        /// <summary>
        /// A clip of the rig as this poses it, frame by frame, saved in its file (an old one keeps its id). Of the rig only the bones
        /// that carry something; between the frames straight lines, without the frames that lie on one.
        /// </summary>
        static AnimationClip RecordClip(string name, GameObject rig, float seconds, System.Action<float> pose)
        {
            const float rate = 30f;
            var used = new HashSet<Transform>();
            foreach (var r in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (int i in r.sharedMesh.boneWeights.SelectMany(w => new[] { w.boneIndex0, w.weight1 > 0f ? w.boneIndex1 : w.boneIndex0, w.weight2 > 0f ? w.boneIndex2 : w.boneIndex0, w.weight3 > 0f ? w.boneIndex3 : w.boneIndex0 }).Distinct())
                    for (var t = r.bones[i]; t && t != rig.transform; t = t.parent) used.Add(t);
            var bones = rig.GetComponentsInChildren<Transform>(true).Where(used.Contains).ToArray();

            int frames = Mathf.CeilToInt(seconds * rate - 0.01f);
            var values = bones.Select(_ => Enumerable.Range(0, 7).Select(__ => new float[frames + 1]).ToArray()).ToArray();
            for (int f = 0; f <= frames; f++)
            {
                pose(Mathf.Min(f / rate, seconds));
                for (int b = 0; b < bones.Length; b++)
                {
                    var v = values[b]; var p = bones[b].localPosition; var q = bones[b].localRotation;
                    if (f > 0 && q.x * v[3][f - 1] + q.y * v[4][f - 1] + q.z * v[5][f - 1] + q.w * v[6][f - 1] < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    for (int c = 0; c < 3; c++) v[c][f] = p[c];
                    for (int c = 0; c < 4; c++) v[3 + c][f] = q[c];
                }
            }

            string path = $"{RifleClipDir}/{name}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool created = !clip;
            if (created) clip = new AnimationClip { name = name };
            clip.ClearCurves();
            clip.frameRate = rate;
            var bindings = new List<EditorCurveBinding>(); var curves = new List<AnimationCurve>();
            for (int b = 0; b < bones.Length; b++)
            {
                string bone = AnimationUtility.CalculateTransformPath(bones[b], rig.transform);
                foreach (var (what, axes, first, near) in new[] { ("m_LocalPosition.", "xyz", 0, 0.0002f), ("m_LocalRotation.", "xyzw", 3, 0.0006f) })   // (0.2 mm, 0.07 degrees)
                {
                    curves.AddRange(StraightLines(values[b].Skip(first).Take(axes.Length).ToArray(), near, rate, seconds));
                    bindings.AddRange(axes.Select(axis => EditorCurveBinding.FloatCurve(bone, typeof(Transform), what + axis)));
                }
            }
            AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());
            if (created) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
            return clip;
        }

        // the values that belong together (a place, a turn) keep the same frames
        static IEnumerable<AnimationCurve> StraightLines(float[][] values, float near, float rate, float seconds)
        {
            int last = values[0].Length - 1;
            var keep = new List<int> { 0 };
            for (int i = 1; i < last; i++)
            {
                int from = keep[keep.Count - 1], to = i + 1;
                if (Enumerable.Range(from + 1, i - from).Any(k => values.Any(v => Mathf.Abs(Mathf.Lerp(v[from], v[to], (k - from) / (float)(to - from)) - v[k]) > near))) keep.Add(i);
            }
            keep.Add(last);
            return values.Select(v =>
            {
                var keys = keep.Select(i => new Keyframe(Mathf.Min(i / rate, seconds), v[i])).ToArray();
                for (int i = 1; i < keys.Length; i++) keys[i].inTangent = keys[i - 1].outTangent = (keys[i].value - keys[i - 1].value) / (keys[i].time - keys[i - 1].time);
                return new AnimationCurve(keys);
            });
        }
    }
}
