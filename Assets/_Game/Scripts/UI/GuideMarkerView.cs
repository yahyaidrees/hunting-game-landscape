using Game.Hunt;
using Game.Weapons;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The guided hunt's marker (HuntGuide): a diamond over the next sign or the animal with its distance, held at the
    /// screen edge with an arrow when the target is off screen or behind the hunter. Hidden when there is no target,
    /// when the hunter is close to a sign (its glow takes over), while scoped, and in unguided hunts (except, where the
    /// hunt asks for it, their first sign).
    /// </summary>
    public sealed class GuideMarkerView : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [Tooltip("Moves to the target; the diamond and the label are its children.")]
        [SerializeField] RectTransform marker;
        [SerializeField] Image diamond;
        [Tooltip("Points from the screen centre toward an off-screen target.")]
        [SerializeField] RectTransform arrow;
        [SerializeField] Text label;
        [SerializeField] Color signColour = new Color(0.95f, 0.72f, 0.25f);
        [SerializeField] Color animalColour = new Color(0.92f, 0.36f, 0.27f);
        [Tooltip("Within this distance of a sign the marker hides (the sign's glow and the Inspect button take over).")]
        [SerializeField] float hideNearSign = 3f;
        [Tooltip("Distance kept from the screen edge, in canvas units.")]
        [SerializeField] float edgeMargin = 90f;
        [Tooltip("Distance kept from the top edge: clear of the wind panel and the alarm compass under it.")]
        [SerializeField] float topMargin = 210f;
        [SerializeField] float fadeSeconds = 0.25f;

        WeaponController weapon;
        RectTransform area;

        void Awake()
        {
            area = (RectTransform)transform;
            group.alpha = 0f;
        }

        void LateUpdate()
        {
            var guide = HuntGuide.Active;
            var cam = Camera.main;
            if (!weapon) weapon = FindFirstObjectByType<WeaponController>();
            bool show = guide && guide.HasTarget && cam && !(weapon && weapon.IsScoped);
            float distance = 0f;
            if (show)
            {
                Vector3 to = guide.TargetPosition - cam.transform.position;
                distance = new Vector2(to.x, to.z).magnitude;
                if (!guide.TargetIsAnimal && distance < hideNearSign) show = false;
            }
            group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeSeconds));
            if (!show) return;

            Vector3 screen = cam.WorldToScreenPoint(guide.TargetPosition);
            bool behind = screen.z < 0f;
            if (behind) screen = new Vector3(Screen.width - screen.x, Screen.height - screen.y, 0f);   // mirror to the side it is on
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, null, out Vector2 local);

            Rect r = area.rect;
            Vector2 centre = r.center;
            float side = r.width * 0.5f - edgeMargin, top = r.height * 0.5f - topMargin, bottom = r.height * 0.5f - edgeMargin;
            Vector2 offset = local - centre;
            bool offScreen = behind || Mathf.Abs(offset.x) > side || offset.y > top || offset.y < -bottom;
            if (offScreen)
            {
                if (behind && offset.sqrMagnitude < 1f) offset = Vector2.down;
                float limitY = offset.y > 0f ? top : bottom;
                float scale = Mathf.Min(side / Mathf.Max(0.001f, Mathf.Abs(offset.x)), limitY / Mathf.Max(0.001f, Mathf.Abs(offset.y)));
                offset *= Mathf.Min(1f, scale);
            }
            marker.anchoredPosition = centre + offset;

            if (arrow)
            {
                arrow.gameObject.SetActive(offScreen);
                if (offScreen) arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg - 90f);
            }
            var colour = guide.TargetIsAnimal ? animalColour : signColour;
            if (diamond) diamond.color = colour;
            if (label)
            {
                label.text = $"{guide.TargetLabel}  {distance:0} m";
                label.color = colour;
            }
        }
    }
}
