using Game.Core.Settings;
using Game.Hunt;
using Game.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The guided hunt's marker (HuntGuide): a diamond over the next sign or the animal with its distance. A target off the
    /// screen or behind the hunter is held inside a frame that keeps clear of the buttons and the readouts at the top, with a
    /// needle pointing the way. Hidden when there is no target, when the hunter is close to a sign (its glow takes over), while
    /// scoped, and in unguided hunts (except, where the hunt asks for it, their first sign).
    /// </summary>
    public sealed class GuideMarkerView : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [Tooltip("Moves to the target; the diamond and the label are its children.")]
        [SerializeField] RectTransform marker;
        [SerializeField] Image diamond;
        [Tooltip("Points toward an off-screen target.")]
        [SerializeField] RectTransform arrow;
        [SerializeField] Image arrowImage;
        [SerializeField] TMP_Text label;
        [SerializeField] Color signColour = new Color(0.98f, 0.76f, 0.30f);
        [SerializeField] Color animalColour = new Color(0.98f, 0.44f, 0.33f);
        [Tooltip("Within this distance of a sign the marker hides (the sign's glow and the Inspect button take over).")]
        [SerializeField] float hideNearSign = 3f;
        [Tooltip("A target this far inside the screen's edge is marked where it is (canvas units).")]
        [SerializeField] float edgeMargin = 90f;
        [Header("Where the marker waits for a target that is off the screen: kept clear of each side (canvas units)")]
        [Tooltip("Sense, the dog and the tools.")]
        [SerializeField] float thumbSide = 380f;
        [SerializeField] float otherSide = 130f;
        [Tooltip("The wind, the messages and the ranger's words.")]
        [SerializeField] float topMargin = 400f;
        [Tooltip("The stick and the shooting buttons.")]
        [SerializeField] float bottomMargin = 590f;
        [SerializeField] float fadeSeconds = 0.25f;

        WeaponController weapon;
        RectTransform area;
        Canvas canvas;
        float held;            // 0: marked where it is, 1: held at the frame
        int shownMetres = -1;
        string shownName;

        void Awake()
        {
            area = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>().rootCanvas;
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
            bool wasShown = group.alpha > 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeSeconds));
            if (!show) return;

            Vector3 screen = cam.WorldToScreenPoint(guide.TargetPosition);
            bool behind = screen.z < 0f;
            if (behind) screen = new Vector3(cam.pixelWidth - screen.x, cam.pixelHeight - screen.y, 0f);   // mirror to the side it is on
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, canvas.worldCamera, out Vector2 local);

            Rect r = area.rect;
            Vector2 offset = local - r.center;
            bool offScreen = behind || Mathf.Abs(offset.x) > r.width * 0.5f - edgeMargin || Mathf.Abs(offset.y) > r.height * 0.5f - edgeMargin;
            if (behind && offset.sqrMagnitude < 1f) offset = Vector2.right;
            held = wasShown ? Mathf.MoveTowards(held, offScreen ? 1f : 0f, Time.unscaledDeltaTime * 5f) : offScreen ? 1f : 0f;

            Vector2 at = new Vector2(Mathf.Clamp(local.x, r.xMin + edgeMargin, r.xMax - edgeMargin), Mathf.Clamp(local.y, r.yMin + edgeMargin, r.yMax - edgeMargin));
            Rect frame = Frame(r);
            marker.anchoredPosition = held > 0f ? Vector2.Lerp(at, OnFrame(frame, offset), held) : at;

            arrow.gameObject.SetActive(offScreen);
            if (offScreen) arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg - 90f);

            var colour = guide.TargetIsAnimal ? animalColour : signColour;
            diamond.color = colour;
            if (arrowImage) arrowImage.color = colour;
            int metres = Mathf.RoundToInt(distance);
            if (metres == shownMetres && guide.TargetLabel == shownName) return;
            shownMetres = metres;
            shownName = guide.TargetLabel;
            label.text = $"{shownName}  {UiStrings.Metres.Format(metres)}";
        }

        /// <summary>The space between the controls, for a screen of this size (mirrored for the left-handed layout).</summary>
        Rect Frame(Rect r)
        {
            float left = thumbSide, right = otherSide;
            if (GameSettings.LeftHanded) (left, right) = (right, left);
            float yMin = Mathf.Min(r.yMin + bottomMargin, r.center.y + 40f), yMax = Mathf.Max(r.yMax - topMargin, yMin + 60f);
            return Rect.MinMaxRect(r.xMin + left, yMin, r.xMax - right, yMax);
        }

        /// <summary>Where a line from the frame's middle toward the target leaves the frame.</summary>
        static Vector2 OnFrame(Rect frame, Vector2 toward)
        {
            float x = Mathf.Max(0.001f, Mathf.Abs(toward.x)), y = Mathf.Max(0.001f, Mathf.Abs(toward.y));
            return frame.center + toward * Mathf.Min(frame.width * 0.5f / x, frame.height * 0.5f / y);
        }
    }
}
