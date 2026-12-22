using UnityEngine;

namespace Game.Animals
{
    /// <summary>
    /// A predator's eyes catching a lamp at night (hunt 7, shooting by lamplight): two small bright points on its head
    /// that show only while the lamp is on, its beam is on the animal, and the animal looks roughly toward it. The
    /// lamp is set by whoever switches it on (the watch post).
    /// </summary>
    public sealed class EyeShine : MonoBehaviour
    {
        [Tooltip("The glints (unlit spheres on the head), shown and hidden together.")]
        [SerializeField] Renderer[] glints;
        [Tooltip("The head the glints sit on: its forward is where the animal looks.")]
        [SerializeField] Transform head;
        [Tooltip("The head bone's own axis that points out of the face (Meshy rigs: up the bone).")]
        [SerializeField] Vector3 faceAxis = Vector3.up;

        /// <summary>The lamp whose beam makes eyes shine, or null (no lamp out).</summary>
        public static Light Lamp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Lamp = null;

        bool shown = true;

        void LateUpdate()
        {
            bool on = false;
            var lamp = Lamp;
            if (lamp && lamp.enabled && lamp.isActiveAndEnabled && head)
            {
                Vector3 toEye = head.position - lamp.transform.position;
                float d = toEye.magnitude;
                if (d < lamp.range && Vector3.Angle(lamp.transform.forward, toEye) < lamp.spotAngle * 0.5f)
                    on = Vector3.Dot(head.TransformDirection(faceAxis).normalized, -toEye / d) > 0.15f;
            }
            if (on == shown) return;
            shown = on;
            foreach (var g in glints) if (g) g.enabled = on;
        }
    }
}
