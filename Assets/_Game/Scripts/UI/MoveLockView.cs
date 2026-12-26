using Game.Player;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// The move stick and the noise it makes, put away while the hunter is held in place (the watchtower's platform in
    /// hunt 7, a hide in hunt 8): walking does nothing there, so they are not shown and take no touches.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class MoveLockView : MonoBehaviour
    {
        CanvasGroup group;
        FirstPersonController hunter;
        bool locked;
        float lookAgainAt;

        void Awake() => group = GetComponent<CanvasGroup>();

        void Update()
        {
            if (!hunter && Time.unscaledTime >= lookAgainAt)
            {
                hunter = FindFirstObjectByType<FirstPersonController>();
                lookAgainAt = Time.unscaledTime + 1f;
            }
            bool now = hunter && hunter.MoveLocked;
            if (now == locked) return;
            locked = now;
            group.alpha = locked ? 0f : 1f;
            group.blocksRaycasts = !locked;
            group.interactable = !locked;
        }
    }
}
