using System.Collections;
using UnityEngine;

namespace Game.Animals
{
    /// <summary>
    /// A hurt farm animal lying on its side (owner, 2026-12-14: they rolled over and back like statues). The lying pose,
    /// the fall and the getting up are the livestock pack's death clip: its "Down" state played forward (the legs fold
    /// and it drops onto its side) and the same clip stepped backward (from its side up onto its feet).
    /// The body stays upright on the ground and the pose does the lying; while it lies, its chest rises and falls.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LyingAnimal : MonoBehaviour
    {
        public const string DownState = "Down";

        [Tooltip("Lies on its side from the start (an animal left hurt at a kill).")]
        [SerializeField] bool lyingAtStart = true;
        [Tooltip("How far the chest bends with each breath, in degrees.")]
        [SerializeField] float breathDegrees = 2f;
        [Tooltip("Breaths a second: slow and shallow, hurt.")]
        [SerializeField] float breathRate = 0.45f;

        Animator anim;
        Transform chest;
        bool lying;
        float downLength = 2.5f;

        /// <summary>On its side now (the end of the fall, until it starts to get up).</summary>
        public bool IsLying => lying;

        public Animator Animator
        {
            get
            {
                if (!anim)
                {
                    anim = GetComponentInChildren<Animator>(true);
                    if (anim && anim.runtimeAnimatorController)
                        foreach (var c in anim.runtimeAnimatorController.animationClips)
                            if (c && c.name == "Death") downLength = c.length;
                }
                return anim;
            }
        }

        /// <summary>Has the pack's lying clip (the goat, sheep and cow; not the chicken).</summary>
        public bool CanLie => Animator && Animator.HasState(0, Animator.StringToHash(DownState));

        void Awake()
        {
            // the bone the breath bends: the first spine bone above the pelvis
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith("Spine1") || (!chest && t.name.EndsWith("Spine"))) { chest = t; if (t.name.EndsWith("Spine1")) break; }
        }

        void OnEnable()
        {
            if (lyingAtStart) LieNow();
        }

        /// <summary>On its side at once (where a cutscene leaves it, or skipped to).</summary>
        public void LieNow()
        {
            var a = Animator;
            if (!CanLie) return;
            a.speed = 1f;
            a.Play(DownState, 0, 1f);
            a.Update(0f);
            lying = true;
        }

        /// <summary>It goes down where it stands, onto its side, in about this many seconds.</summary>
        public IEnumerator GoDown(float seconds)
        {
            var a = Animator;
            if (!CanLie) yield break;
            lying = false;
            a.speed = downLength / Mathf.Max(0.2f, seconds);
            a.CrossFadeInFixedTime(DownState, 0.15f);
            for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
            a.speed = 1f;
            lying = true;
        }

        /// <summary>From its side up onto its feet, in about this many seconds, then into the given idle.</summary>
        public IEnumerator StandUp(float seconds, params string[] idles)
        {
            var a = Animator;
            if (!CanLie) yield break;
            lying = false;
            // the fall backward, its time set every frame (a state at speed -1 started at its end jumped straight to
            // its first frame: the calf stood up in an instant). From where the body is down (the clip lies still
            // after LyingFrom) back to its first frame, standing: the legs unfold under it and it rises.
            a.speed = 0f;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float u = t / seconds;
                u = u * u * (3f - 2f * u) * 0.6f + u * 0.4f;   // eased, never still
                a.Play(DownState, 0, Mathf.Lerp(LyingFrom, 0f, u));
                yield return null;
            }
            a.Play(DownState, 0, 0f);
            a.speed = 1f;
            foreach (var s in idles)
                if (a.HasState(0, Animator.StringToHash(s))) { a.CrossFadeInFixedTime(s, 0.3f); break; }
        }

        // where in the pack's fall the body is down (the goat, sheep and cow clips all lie still from about 0.8)
        const float LyingFrom = 0.8f;

        /// <summary>Standing again without the clip (picked up and carried, or the story skipped past it).</summary>
        public void Release() => lying = false;

        void LateUpdate()
        {
            if (!lying || !chest) return;
            float s = Mathf.Sin(Time.time * breathRate * 2f * Mathf.PI);
            chest.localRotation *= Quaternion.Euler(0f, 0f, s * breathDegrees);
        }
    }
}
