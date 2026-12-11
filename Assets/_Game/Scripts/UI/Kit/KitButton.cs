using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI.Kit
{
    /// <summary>
    /// The kit's press feedback: the leather tag dips while held and springs back (plan section 12: nothing blocks
    /// input, every action gives feedback). Works on any Selectable; unscaled time, so it also works on paused screens.
    /// </summary>
    [RequireComponent(typeof(Selectable))]
    public sealed class KitButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] float pressedScale = 0.94f;
        [SerializeField] float speed = 18f;

        Selectable selectable;
        float target = 1f, current = 1f;

        void Awake() => selectable = GetComponent<Selectable>();

        void OnDisable() { target = current = 1f; transform.localScale = Vector3.one; }

        public void OnPointerDown(PointerEventData e) { if (selectable.IsInteractable()) target = pressedScale; }
        public void OnPointerUp(PointerEventData e) => target = 1f;
        public void OnPointerExit(PointerEventData e) => target = 1f;

        void Update()
        {
            if (Mathf.Approximately(current, target)) return;
            current = Mathf.MoveTowards(current, target, speed * Time.unscaledDeltaTime * Mathf.Max(0.05f, Mathf.Abs(target - current)) + 0.002f);
            transform.localScale = new Vector3(current, current, 1f);
        }
    }
}
