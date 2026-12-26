using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.Weapons;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// How far a gun jumps back at its shot. The clip was made for the hunting rifle, whose scope lies far forward: with the
    /// recoil it comes back by 12 cm. The other rifles' eyepieces lie 12 to 14 cm before the eye: they came into it, and the
    /// camera cut them open on every shot (seen in the hunt, 2026-12-26). They make a share of the jump, measured here.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        /// <summary>At a shot the scope stays at least this far from the eye (m).</summary>
        const float EyeRoom = 0.085f;

        static void MeasureKick(WeaponKit kit, StringBuilder log)
        {
            var moments = Kick(kit);
            float share = 1f;
            while (share > 0.25f && Nearest(moments, share) < EyeRoom) share -= 0.05f;
            kit.kickBack = Mathf.Round(share * 20f) / 20f;
            kit.gunAtRest = moments[0].gun;
            log.AppendLine($"{kit.name}: the scope {moments[0].near * 100f:0.0} cm before the eye, {Nearest(moments, 1f) * 100f:0.0} at a shot; with {kit.kickBack:0%} of the jump {Nearest(moments, kit.kickBack) * 100f:0.0}");
        }

        /// <summary>How near the scope comes to the eye while the gun is shot from the hip (m).</summary>
        public static float ScopeToEye(WeaponKit kit) => Nearest(Kick(kit), kit.kickBack);

        static float Nearest(List<(float near, float jump, Vector3 gun)> moments, float share) => moments.Min(m => m.near + (1f - share) * m.jump);

        /// <summary>The gun held still, and then moment by moment through its shot: the scope's distance from the eye when it makes
        /// the whole jump, how much of that is the jump back, and where the gun's bone lies in the model.</summary>
        static List<(float near, float jump, Vector3 gun)> Kick(WeaponKit kit)
        {
            var go = Object.Instantiate(kit.viewModel);
            go.hideFlags = HideFlags.HideAndDontSave;
            var baked = new Mesh();
            var moments = new List<(float, float, Vector3)>();
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var bone = go.GetComponentsInChildren<Transform>(true).First(t => t.name == WeaponViewModel.GunBone);
                var parts = go.GetComponentsInChildren<Renderer>(true).Where(r => r.name != "Arms" && r.name != "RifleClip").ToArray();
                Vector3 rest = default;
                void Look(AnimationClip clip, float t, float recoil)
                {
                    clip.SampleAnimation(go, t);
                    var toGun = Matrix4x4.TRS(bone.position, bone.rotation * OnWeaponBone, Vector3.one).inverse;
                    if (moments.Count == 0) rest = bone.position;
                    var toEye = Matrix4x4.TRS(kit.hipPosition + WeaponController.KickMove(recoil, 1f), WeaponController.KickTurn(recoil), Vector3.one) * Matrix4x4.Translate(kit.modelOffset);
                    float near = float.MaxValue;
                    foreach (var r in parts)
                    {
                        var skin = r as SkinnedMeshRenderer;
                        if (skin) skin.BakeMesh(baked, true);
                        var place = skin ? Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one) : r.transform.localToWorldMatrix;
                        foreach (var p in (skin ? baked : r.GetComponent<MeshFilter>().sharedMesh).vertices)
                        {
                            var at = place.MultiplyPoint3x4(p);
                            if (toGun.MultiplyPoint3x4(at).y > BoreOverBone + 0.026f) near = Mathf.Min(near, toEye.MultiplyPoint3x4(at).z);
                        }
                    }
                    moments.Add((near, Mathf.Max(0f, rest.z - bone.position.z) - WeaponController.KickMove(recoil, 1f).z, bone.position));
                }
                Look(kit.animations[WeaponViewModel.RoleClip(WeaponViewModel.Idle)], 0f, 0f);
                var fire = kit.animations[WeaponViewModel.RoleClip(WeaponViewModel.Fire)];
                const float step = 1f / 60f;
                float left = kit.definition.recoilDegrees;
                for (float t = step; t < 0.5f; t += step) { left = WeaponController.Settle(left, step); Look(fire, t, left); }
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(baked); }
            return moments;
        }
    }
}
