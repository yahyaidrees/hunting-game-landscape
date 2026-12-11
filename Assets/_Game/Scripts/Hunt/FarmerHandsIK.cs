using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Puts the farmer's hands on something he holds or tends (the wounded goat in his arms, then on the table), on
    /// top of whatever his body is playing: Unity's humanoid IK bends the arms to reach the two goals, the elbow hints
    /// keep the elbows out and down, and the look-at turns his head, and some of his back, toward what he works on
    /// (a lean over the table). Weight 0 leaves the animation as it is.
    /// Needs the IK pass on the animator layer (FarmerMeshyBuilder turns it on).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class FarmerHandsIK : MonoBehaviour
    {
        [Range(0f, 1f)] public float weight;
        [Tooltip("How much the hands also turn to the goal rotations (0: only the arms reach, the wrists stay animated).")]
        [Range(0f, 1f)] public float rotationWeight;
        public Vector3 leftPosition, rightPosition;
        public Quaternion leftRotation = Quaternion.identity, rightRotation = Quaternion.identity;
        [Tooltip("Each hand's share of the weight (a bucket or a rope in one hand, the other hand left to the animation).")]
        [Range(0f, 1f)] public float leftScale = 1f, rightScale = 1f;

        [Tooltip("How much the elbows bend toward the hint points (scaled by weight).")]
        [Range(0f, 1f)] public float hintWeight;
        public Vector3 leftElbowHint, rightElbowHint;

        [Tooltip("0: the head and back play the animation; 1: they turn toward lookPosition.")]
        [Range(0f, 1f)] public float lookWeight;
        [Tooltip("Share of the turn the back takes (a lean toward a low target).")]
        [Range(0f, 1f)] public float lookBody;
        [Range(0f, 1f)] public float lookHead = 0.8f;
        public Vector3 lookPosition;

        Animator animator;

        // How a hand is turned: the humanoid IK goal is the hand bone's rotation times a fixed offset (the avatar's
        // normalisation), measured from frames with no IK at all; the finger and palm directions of each hand bone
        // come from the finger bones. So a hand can be aimed by where its fingers point and where its palm faces.
        readonly Quaternion[] goalOffset = { Quaternion.identity, Quaternion.identity };
        readonly bool[] measured = new bool[2];
        readonly Quaternion[] pendingGoal = new Quaternion[2];
        readonly Quaternion[] localFrame = { Quaternion.identity, Quaternion.identity };
        Transform[] hands = new Transform[2];
        bool usedIK, sawPass;

        void Awake()
        {
            animator = GetComponent<Animator>();
            hands[0] = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            hands[1] = animator.GetBoneTransform(HumanBodyBones.RightHand);
            localFrame[0] = HandFrame(hands[0], HumanBodyBones.LeftIndexProximal);
            localFrame[1] = HandFrame(hands[1], HumanBodyBones.RightIndexProximal);
        }

        // The hand bone's own frame as a rotation: z along the fingers, y out of the palm. The Mixamo auto-rig gives the
        // farmer mitten hands (one finger chain), so the palm is read off the avatar's T-pose, where the palms face down.
        Quaternion HandFrame(Transform hand, HumanBodyBones finger)
        {
            if (!hand) return Quaternion.identity;
            var f = animator.GetBoneTransform(finger);
            Vector3 fingers = f ? hand.InverseTransformDirection(f.position - hand.position).normalized
                                : (hand.childCount > 0 ? hand.GetChild(0).localPosition.normalized : Vector3.up);
            Vector3 palm = Quaternion.Inverse(BindRotation(hand)) * Vector3.down;
            palm = Vector3.ProjectOnPlane(palm, fingers);
            if (palm.sqrMagnitude < 1e-4f) return Quaternion.identity;
            return Quaternion.LookRotation(fingers, palm.normalized);
        }

        // a bone's rotation in the avatar's T-pose, relative to the character (from the avatar's skeleton description)
        Quaternion BindRotation(Transform bone)
        {
            var skeleton = animator.avatar ? animator.avatar.humanDescription.skeleton : null;
            Quaternion r = Quaternion.identity;
            var chain = new System.Collections.Generic.List<Transform>();
            for (var t = bone; t && t != transform; t = t.parent) chain.Add(t);
            for (int k = chain.Count - 1; k >= 0; k--)
            {
                var t = chain[k];
                Quaternion local = t.localRotation;
                if (skeleton != null)
                    foreach (var s in skeleton) if (s.name == t.name) { local = s.rotation; break; }
                r *= local;
            }
            return r;
        }

        /// <summary>The IK goal rotation that points a hand's fingers along <paramref name="fingers"/> with its palm
        /// facing <paramref name="palm"/> (world directions). Use with rotationWeight.</summary>
        public Quaternion HandAim(bool left, Vector3 fingers, Vector3 palm)
        {
            int h = left ? 0 : 1;
            Quaternion bone = Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(localFrame[h]);
            return bone * goalOffset[h];
        }

        /// <summary>True once the hand turn can be worked out (a frame without IK has been seen).</summary>
        public bool CanAim => measured[0] && measured[1];

        // Where he stood when the goals were set (in LateUpdate, from where the goat is). The IK pass that uses them comes
        // in the next frame, after he has walked on: so the goals move with him. Without it the hands trailed behind
        // the goat he carried by a frame's walk, and by 20 to 30 cm after a slow frame (owner, 2026-12-08).
        Vector3 anchorPos;
        Quaternion anchorRot = Quaternion.identity;
        bool anchored;

        void LateUpdate()
        {
            anchorPos = transform.position; anchorRot = transform.rotation; anchored = true;
            // a frame with no IK at all: the bones are the animation's, so the goal offset can be read off
            if (!sawPass || usedIK) return;
            for (int h = 0; h < 2; h++)
            {
                if (!hands[h]) continue;
                goalOffset[h] = Quaternion.Inverse(hands[h].rotation) * pendingGoal[h];
                measured[h] = true;
            }
        }

        void OnAnimatorIK(int layer)
        {
            if (!animator) return;
            usedIK = weight > 0f || lookWeight > 0f;   // what this frame's pass uses (the weights may change before LateUpdate)
            sawPass = true;
            pendingGoal[0] = animator.GetIKRotation(AvatarIKGoal.LeftHand);
            pendingGoal[1] = animator.GetIKRotation(AvatarIKGoal.RightHand);
            // from where he stood when they were set to where he stands now
            Quaternion turn = anchored ? transform.rotation * Quaternion.Inverse(anchorRot) : Quaternion.identity;
            Vector3 Moved(Vector3 p) => anchored ? transform.position + turn * (p - anchorPos) : p;
            Set(AvatarIKGoal.LeftHand, Moved(leftPosition), turn * leftRotation, weight * leftScale);
            Set(AvatarIKGoal.RightHand, Moved(rightPosition), turn * rightRotation, weight * rightScale);
            Hint(AvatarIKHint.LeftElbow, Moved(leftElbowHint));
            Hint(AvatarIKHint.RightElbow, Moved(rightElbowHint));
            animator.SetLookAtWeight(lookWeight, lookBody, lookHead, 1f, 0.6f);
            if (lookWeight > 0f) animator.SetLookAtPosition(Moved(lookPosition));
        }

        void Set(AvatarIKGoal goal, Vector3 position, Quaternion rotation, float w)
        {
            animator.SetIKPositionWeight(goal, w);
            animator.SetIKRotationWeight(goal, w * rotationWeight);
            if (w <= 0f) return;
            animator.SetIKPosition(goal, position);
            animator.SetIKRotation(goal, rotation);
        }

        void Hint(AvatarIKHint hint, Vector3 position)
        {
            float w = weight * hintWeight;
            animator.SetIKHintPositionWeight(hint, w);
            if (w > 0f) animator.SetIKHintPosition(hint, position);
        }

        /// <summary>Everything off: the animation plays as it is.</summary>
        public void Clear() { weight = 0f; hintWeight = 0f; lookWeight = 0f; leftScale = 1f; rightScale = 1f; }
    }
}
