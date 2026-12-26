using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// Makes a wide piece of the hunt screen smaller where the screen is too narrow for it (a tablet, an unfolded phone:
    /// the screen scales by height), so it stays clear of what stands at the sides.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class FitBetween : MonoBehaviour
    {
        [Tooltip("The space it has to fit in (the safe area).")]
        [SerializeField] RectTransform space;
        [Tooltip("Left free at each side of it (canvas units).")]
        [SerializeField] float sideRoom = 60f;

        float fittedTo = -1f;

        void OnEnable() => fittedTo = -1f;

        void LateUpdate()
        {
            float width = space ? space.rect.width : 0f;
            if (width <= 0f || Mathf.Approximately(width, fittedTo)) return;
            fittedTo = width;
            var r = (RectTransform)transform;
            float s = Mathf.Min(1f, Mathf.Max(0.4f, (width - 2f * sideRoom) / Mathf.Max(1f, r.rect.width)));
            r.localScale = new Vector3(s, s, 1f);
        }
    }
}
