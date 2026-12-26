using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// A hunt control's answer to a touch: its picture dips while it is held and springs back. Only the picture inside the
    /// control moves, because the player's button size and the tutorial's pulse scale the control itself.
    /// </summary>
    public sealed class HudPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] RectTransform visual;
        [SerializeField] float pressedScale = 0.9f;
        [SerializeField] float speed = 16f;

        Selectable selectable;
        float now = 1f, target = 1f;

        void Awake() => selectable = GetComponent<Selectable>();   // a thumb control of the Input System has none

        void OnDisable()
        {
            now = target = 1f;
            if (visual) visual.localScale = Vector3.one;
        }

        public void OnPointerDown(PointerEventData e) { if (!selectable || selectable.IsInteractable()) target = pressedScale; }
        public void OnPointerUp(PointerEventData e) => target = 1f;

        void Update()
        {
            if (now == target || !visual) return;
            now = Mathf.Lerp(now, target, 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
            if (Mathf.Abs(now - target) < 0.002f) now = target;
            visual.localScale = new Vector3(now, now, 1f);
        }
    }
}
