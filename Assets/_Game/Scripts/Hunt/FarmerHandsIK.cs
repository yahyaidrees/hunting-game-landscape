using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Puts the farmer's hands on something he holds (the wounded goat in his arms), on top of whatever his body is
    /// playing: Unity's humanoid IK bends the arms to reach the two grip points. Weight 0 leaves the animation as it is.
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

        Animator animator;

        void Awake() => animator = GetComponent<Animator>();

        void OnAnimatorIK(int layer)
        {
            if (!animator) return;
            Set(AvatarIKGoal.LeftHand, leftPosition, leftRotation);
            Set(AvatarIKGoal.RightHand, rightPosition, rightRotation);
        }

        void Set(AvatarIKGoal goal, Vector3 position, Quaternion rotation)
        {
            animator.SetIKPositionWeight(goal, weight);
            animator.SetIKRotationWeight(goal, weight * rotationWeight);
            if (weight <= 0f) return;
            animator.SetIKPosition(goal, position);
            animator.SetIKRotation(goal, rotation);
        }
    }
}
