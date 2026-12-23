using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    /// <summary>
    /// Gaits the fox's pack does not have, made from its own clips (2026-12-23, owner on hunt 9's opening: the fox's walk
    /// to the hen "is not good and not realistic"; the pack's walk moves the legs under a back that never moves at all):
    /// a walk in place of the pack's own, a low stalk and a trot. Each paw keeps the path the pack's walk gives it (the
    /// reach, the lift, the curl of the foot), replayed at its own moment of the step: the walk in four even beats, the
    /// stalk the same but slow, with three paws down, the trot in diagonal pairs. The body is another clip's pose (the
    /// crouch, or the walk) with a step's small moves on it: the weight from side to side, the shoulder blades rising in
    /// turn, the head held still. Then the legs are bent to reach from that body to the paws. A paw goes straight back at
    /// one speed while it is down, so at that speed none slides.
    /// Saved as .anim files, updated in place on rebuilds.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        sealed class Gait
        {
            public string name;
            public float cycle;                 // seconds for one whole step of all four legs
            public float duty;                  // the part of it each paw is on the ground
            public float stride;                // how far a paw goes back under the body while it is down (m)
            public float lift = 1f;             // the paw's height off the ground, against the walk's
            public float narrow = 1f;           // how far apart the left and right paws land, against the walk's
            public float leftHind, leftFront, rightHind, rightFront;   // when in the cycle each paw comes down (0..1)
            public AnimationClip body;          // the body's pose: this clip's first moment
            public float frontAt, hindAt;       // the middle of each paw's time on the ground (m ahead of the root)
            public float drop, bob, bobAt;      // the body lower; its rise and fall twice a cycle (lowest at bobAt)
            public float level;                 // the rump lowered against the shoulders (degrees)
            public float neckDown;              // the neck carried lower than the pose has it, the head still level (degrees)
            public float sway, roll, hipYaw, chestYaw, swayAt;   // the weight from side to side, once a cycle
            public float blade;                 // the shoulder blade's rise while its leg bears weight (m)
            public float hockLean;              // the hocks bent further back than the walk's (degrees)
            public float tailRaise, tailSway, tailBob;   // the tail lifted from the pose, and its swing (degrees)
            public bool mouthShut;              // the jaw as the walk has it
            /// <summary>The ground speed it is made for, at scale 1 (m/s).</summary>
            public float Speed => stride / (duty * cycle);
        }

        // its walk, wherever it walks: hind paw, front paw, then the other side; the neck low, the weight going from side to
        // side over the paws, the tail out behind
        static Gait FoxAmble(AnimationClip walk) => new Gait
        {
            name = "Fox_Amble", cycle = 0.6f, duty = 0.62f, stride = 0.3f, lift = 1.05f, narrow = 0.7f,
            leftHind = 0f, leftFront = 0.25f, rightHind = 0.5f, rightFront = 0.75f,
            body = walk, frontAt = 0.142f, hindAt = -0.19f, neckDown = 10f,
            drop = 0.014f, bob = 0.005f, bobAt = 0.1f,
            sway = 0.004f, roll = 2f, hipYaw = 4f, chestYaw = 1.5f, swayAt = 0.1f,
            blade = 0.010f, tailRaise = 22f, tailSway = 5f, tailBob = 1.5f,
        };

        // low behind the grass: three paws down at a time, the belly near the ground, the head level and still
        static Gait FoxStalk(AnimationClip crouch) => new Gait
        {
            name = "Fox_Stalk", cycle = 1.3f, duty = 0.68f, stride = 0.2f, lift = 0.85f, narrow = 0.8f,
            leftHind = 0f, leftFront = 0.25f, rightHind = 0.5f, rightFront = 0.75f,
            body = crouch, mouthShut = true, frontAt = 0.145f, hindAt = -0.19f,
            drop = 0.028f, level = 9f, bob = 0.003f, bobAt = 0.1f,
            sway = 0.006f, roll = 1.5f, hipYaw = 2.5f, chestYaw = 1f, swayAt = 0.1f,
            blade = 0.014f, hockLean = 14f, tailRaise = 30f, tailSway = 3f,
        };

        // a fox going somewhere: diagonal pairs, the paws nearly in one line, the tail out behind
        static Gait FoxTrot(AnimationClip walk) => new Gait
        {
            name = "Fox_Trot", cycle = 14f / 30f, duty = 0.47f, stride = 0.3f, lift = 1.15f, narrow = 0.6f,
            leftHind = 0f, rightFront = 0f, rightHind = 0.5f, leftFront = 0.5f,
            body = walk, frontAt = 0.125f, hindAt = -0.19f,
            drop = 0.015f, bob = 0.010f, bobAt = 0.235f,
            sway = 0.002f, roll = 1f, hipYaw = 2f, chestYaw = 0.5f,
            blade = 0.006f, tailRaise = 38f, tailSway = 2f, tailBob = 3f,
        };

        sealed class GaitLeg
        {
            public bool hind;
            public float touch, lift, offset;                  // the walk's own moments this paw comes down and leaves (phase), and the gait's
            public Transform root, mid, end, tip, blade;
            public Vector3 from, to;                            // the paw at those moments
            public Vector3 tipPos, endFromTip;
            public Quaternion endRot, tipRot, bladeRot, bladeMean;
        }

        /// <summary>Makes a gait's clip from the walk's paws and a body pose (a "3ds Max biped" skeleton, as the fox pack's).</summary>
        static AnimationClip GaitClip(Gait g, AnimationClip walk, GameObject model, string prefix, string path, StringBuilder log)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool created = !clip;
            if (created) clip = new AnimationClip { name = System.IO.Path.GetFileNameWithoutExtension(path) };
            clip.ClearCurves();
            clip.frameRate = 30f;
            var go = Object.Instantiate(model);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            try
            {
                var bones = go.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(x => x.Key, x => x.First());
                Transform B(string n) => bones[prefix + n];
                void Walk(float phase) => walk.SampleAnimation(go, Mathf.Repeat(phase, 1f) * walk.length);
                GaitLeg Hind(string s, float touch, float lift, float off) => new GaitLeg
                    { hind = true, touch = touch, lift = lift, offset = off, root = B(s + " Thigh"), mid = B(s + " Calf"), end = B(s + " HorseLink"), tip = B(s + " Foot") };
                GaitLeg Front(string s, float touch, float lift, float off) => new GaitLeg
                    { touch = touch, lift = lift, offset = off, root = B(s + " UpperArm"), mid = B(s + " Forearm"), end = B(s + " Hand"), tip = B(s + " Finger0"), blade = B(s + " Clavicle") };
                // (when each paw is down in Fox_Walk, measured from its height and speed)
                var legs = new[] { Hind("L", 0.15f, 0.60f, g.leftHind), Front("L", 0.50f, 1.00f, g.leftFront), Hind("R", 0.65f, 1.10f, g.rightHind), Front("R", 0f, 0.50f, g.rightFront) };
                foreach (var l in legs)
                {
                    Walk(l.touch); l.from = l.tip.position;
                    Walk(l.lift); l.to = l.tip.position;
                    if (!l.blade) continue;
                    // the shoulder blade's middle position, so its swing can be put onto another pose
                    Vector4 sum = Vector4.zero; Quaternion first = Quaternion.identity;
                    for (int k = 0; k < 20; k++)
                    {
                        Walk(k / 20f);
                        var q = l.blade.localRotation;
                        if (k == 0) first = q;
                        if (Quaternion.Dot(first, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                        sum += new Vector4(q.x, q.y, q.z, q.w);
                    }
                    sum.Normalize();
                    l.bladeMean = new Quaternion(sum.x, sum.y, sum.z, sum.w);
                }
                Transform pelvis = B("Pelvis"), chest = B("Spine1"), neck = B("Neck"), head = B("Head");
                bones.TryGetValue(prefix + "Queue de cheval 1", out var jaw);   // (the pack's own name for it)
                Quaternion jawRot = Quaternion.identity;
                if (jaw) { Walk(0f); jawRot = jaw.localRotation; }
                var tail = new[] { "Tail", "Tail1", "Tail2", "Tail3", "Tail4" }.Select(B).ToArray();
                g.body.SampleAnimation(go, 0f);
                Quaternion headRot = head.rotation;
                var moved = bones.Values.Where(t => t != go.transform && t.name.StartsWith(prefix.TrimEnd())).ToArray();
                int n = Mathf.RoundToInt(g.cycle * 30f);
                var rot = moved.ToDictionary(t => t, t => new Quaternion[n]);
                var pos = moved.ToDictionary(t => t, t => new Vector3[n]);
                float worst = 0f;
                for (int i = 0; i < n; i++)
                {
                    float u = i / (float)n;
                    // each paw as the walk has it at this leg's own moment of the step
                    foreach (var l in legs)
                    {
                        float p = Mathf.Repeat(u - l.offset, 1f);
                        bool down = p < g.duty;
                        Walk(down ? Mathf.Lerp(l.touch, l.lift, p / g.duty) : Mathf.Lerp(l.lift, l.touch + 1f, (p - g.duty) / (1f - g.duty)));
                        float middle = (l.from.z + l.to.z) * 0.5f, scale = g.stride / (l.from.z - l.to.z), ground = l.from.y;
                        float z = down ? Mathf.Lerp(l.from.z, l.to.z, p / g.duty) : l.tip.position.z;
                        l.tipPos = new Vector3(l.tip.position.x * g.narrow, ground + (l.tip.position.y - ground) * (down ? 1f : g.lift),
                                               (l.hind ? g.hindAt : g.frontAt) + (z - middle) * scale);
                        l.endFromTip = l.end.position - l.tip.position;
                        l.endRot = l.end.rotation; l.tipRot = l.tip.rotation;
                        if (l.blade) l.bladeRot = Quaternion.Inverse(l.bladeMean) * l.blade.localRotation;
                    }
                    // the body, with the step in it
                    g.body.SampleAnimation(go, 0f);
                    float wave = Mathf.Sin(2f * Mathf.PI * (u - g.swayAt)), twice = -Mathf.Cos(4f * Mathf.PI * (u - g.bobAt));
                    pelvis.position += new Vector3(g.sway * wave, -g.drop + g.bob * twice, 0f);
                    pelvis.rotation = Quaternion.AngleAxis(g.hipYaw * wave, Vector3.up) * Quaternion.AngleAxis(-g.roll * wave, Vector3.forward) *
                                      Quaternion.AngleAxis(-g.level, Vector3.right) * pelvis.rotation;
                    chest.rotation = Quaternion.AngleAxis(-(g.hipYaw + g.chestYaw) * wave, Vector3.up) * Quaternion.AngleAxis(2f * g.roll * wave, Vector3.forward) *
                                     Quaternion.AngleAxis(g.level, Vector3.right) * chest.rotation;
                    neck.rotation = Quaternion.AngleAxis(g.neckDown, Vector3.right) * Quaternion.AngleAxis(g.chestYaw * wave, Vector3.up) * neck.rotation;
                    head.rotation = headRot;   // its eyes stay where they are, whatever the body does
                    if (jaw && g.mouthShut) jaw.localRotation = jawRot;
                    for (int k = 0; k < tail.Length; k++)
                    {
                        float lag = k * 0.07f;
                        float yaw = g.tailSway * Mathf.Sin(2f * Mathf.PI * (u - g.swayAt - lag));
                        float pitch = (k == 0 ? g.tailRaise : 0f) - g.tailBob * Mathf.Cos(4f * Mathf.PI * (u - g.bobAt - lag));
                        tail[k].rotation = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, Vector3.right) * tail[k].rotation;
                    }
                    // the legs, from that body down to the paws
                    foreach (var l in legs)
                    {
                        float p = Mathf.Repeat(u - l.offset, 1f);
                        if (l.blade)
                        {
                            l.blade.localRotation = l.blade.localRotation * l.bladeRot;
                            float rise = p < g.duty ? Mathf.Sin(Mathf.PI * p / g.duty) : -0.35f * Mathf.Sin(Mathf.PI * (p - g.duty) / (1f - g.duty));
                            l.blade.position += Vector3.up * (g.blade * rise);
                        }
                        var lean = Quaternion.AngleAxis(l.hind ? -g.hockLean : 0f, Vector3.right);
                        float shortBy = ReachLeg(l.root, l.mid, l.end, l.tipPos + lean * l.endFromTip, l.hind ? new Vector3(0f, 0.2f, 1f) : new Vector3(0f, 0.25f, -1f));
                        worst = Mathf.Max(worst, shortBy);
                        l.end.rotation = lean * l.endRot;
                        l.tip.rotation = l.tipRot;
                    }
                    foreach (var t in moved) { rot[t][i] = t.localRotation; pos[t][i] = t.localPosition; }
                }

                // the curves, closed loops (the slope at the join is the slope across it)
                var bindings = new List<EditorCurveBinding>();
                var curves = new List<AnimationCurve>();
                const float dt = 1f / 30f;
                void Add(string at, string property, Func<int, float> v)
                {
                    var keys = new Keyframe[n + 1];
                    for (int i = 0; i <= n; i++)
                    {
                        float slope = (v((i + 1) % n) - v((i + n - 1) % n)) / (2f * dt);
                        keys[i] = new Keyframe(i * dt, v(i % n), slope, slope);
                    }
                    bindings.Add(EditorCurveBinding.FloatCurve(at, typeof(Transform), property));
                    curves.Add(new AnimationCurve(keys));
                }
                foreach (var t in moved)
                {
                    string at = AnimationUtility.CalculateTransformPath(t, go.transform);
                    var q = rot[t]; var v = pos[t];
                    for (int i = 1; i < n; i++) if (Quaternion.Dot(q[i - 1], q[i]) < 0f) q[i] = new Quaternion(-q[i].x, -q[i].y, -q[i].z, -q[i].w);
                    Add(at, "m_LocalRotation.x", i => q[i].x); Add(at, "m_LocalRotation.y", i => q[i].y);
                    Add(at, "m_LocalRotation.z", i => q[i].z); Add(at, "m_LocalRotation.w", i => q[i].w);
                    var rest = model.transform.Find(at);
                    if (rest && v.All(x => (x - rest.localPosition).sqrMagnitude < 1e-10f)) continue;   // where the model has it: no curve needed
                    Add(at, "m_LocalPosition.x", i => v[i].x); Add(at, "m_LocalPosition.y", i => v[i].y); Add(at, "m_LocalPosition.z", i => v[i].z);
                }
                AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                if (created) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
                log.AppendLine($"made {path}: {n / 30f:0.00} s, {g.Speed:0.00} m/s at scale 1, a paw at most {worst * 1000f:0} mm short of its place");
                return clip;
            }
            finally { Object.DestroyImmediate(go); }
        }

        // Bends a leg (root, mid, end) so that its end is at the target, the middle joint out toward `bend`. Returns how
        // far short it fell (m): the leg is only so long.
        static float ReachLeg(Transform root, Transform mid, Transform end, Vector3 target, Vector3 bend)
        {
            float a = Vector3.Distance(root.position, mid.position), b = Vector3.Distance(mid.position, end.position);
            Vector3 to = target - root.position;
            float want = to.magnitude, d = Mathf.Clamp(want, Mathf.Abs(a - b) + 1e-4f, (a + b) * 0.999f);
            Vector3 dir = to / Mathf.Max(1e-5f, want), side = Vector3.ProjectOnPlane(bend, dir).normalized;
            float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f), sin = Mathf.Sqrt(1f - cos * cos);
            Vector3 joint = root.position + dir * (a * cos) + side * (a * sin), at = root.position + dir * d;
            root.rotation = Quaternion.FromToRotation(mid.position - root.position, joint - root.position) * root.rotation;
            mid.rotation = Quaternion.FromToRotation(end.position - mid.position, at - mid.position) * mid.rotation;
            return Mathf.Abs(want - d);
        }
    }
}
