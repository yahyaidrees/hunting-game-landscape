using Game.Hunt;
using Game.Tracking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The hunter's map: the piece of the region's painted map round this hunt (the hunt board's own map, drawn by the farm's
    /// builder), with the trail that was read, the signs and the hunter on it. The hunt goes on while it is open.
    /// </summary>
    public sealed class MapPanelView : MonoBehaviour
    {
        [SerializeField] Button toggleButton, closeButton;
        [SerializeField] GameObject panel;
        [SerializeField] TrailMapGraphic map;
        [Tooltip("The painted map; it shows the part round the hunt.")]
        [SerializeField] RawImage paper;
        [Tooltip("The hunter: a needle on the map, pointing the way they face.")]
        [SerializeField] RectTransform hunter;
        [Tooltip("Knows the painted map and the ground it covers.")]
        [SerializeField] HuntCatalog catalog;
        [SerializeField] TMP_Text title, you, sign, trail;
        [Tooltip("The painted map's edge, a share of its width, is not shown: it is bare paper with a frame.")]
        [SerializeField] float edge = 0.05f;
        [Tooltip("The most ground shown to each side, when the hunter has gone far from the trail (m).")]
        [SerializeField] float mostHalf = 85f;

        const float DrawEvery = 0.1f;

        float nextDraw;

        /// <summary>The map is on screen (the tutorial coach's map lesson).</summary>
        public bool IsOpen => panel && panel.activeSelf;

        /// <summary>The map covers the middle of the screen: tips and the speaker's words step aside, a sign's card closes.</summary>
        public static bool OnScreen { get; private set; }

        void Awake()
        {
            toggleButton.onClick.AddListener(() => Show(!panel.activeSelf));
            closeButton.onClick.AddListener(() => Show(false));
            panel.SetActive(false);
        }

        void Show(bool on)
        {
            if (on)
            {
                title.text = UiStrings.MapTitle.Text;
                you.text = UiStrings.MapYou.Text;
                sign.text = UiStrings.MapSign.Text;
                trail.text = UiStrings.MapTrail.Text;
                Draw();
            }
            panel.SetActive(on);
            OnScreen = on;
        }

        void OnDisable() => OnScreen = false;

        void Update()
        {
            if (panel.activeSelf && Time.unscaledTime >= nextDraw) Draw();
        }

        void Draw()
        {
            nextDraw = Time.unscaledTime + DrawEvery;
            var sys = TrackingSystem.Active;
            if (!sys) return;
            Vector3 centre = sys.transform.position;
            float half = sys.Settings.mapHalfSizeMetres;
            if (sys.Player)
            {
                Vector3 off = sys.Player.position - centre;
                half = Mathf.Clamp(Mathf.Max(Mathf.Abs(off.x), Mathf.Abs(off.z)) + 6f, half, Mathf.Max(half, mostHalf));
            }

            bool painted = catalog && catalog.map && catalog.mapSize > 1f;
            paper.enabled = painted;
            if (painted)
            {
                float size = catalog.mapSize, inside = size * edge;
                half = Mathf.Min(half, size * 0.5f - inside);
                centre.x = Mathf.Clamp(centre.x, catalog.mapMin.x + inside + half, catalog.mapMin.x + size - inside - half);
                centre.z = Mathf.Clamp(centre.z, catalog.mapMin.y + inside + half, catalog.mapMin.y + size - inside - half);
                paper.texture = catalog.map;
                paper.uvRect = new Rect((centre.x - half - catalog.mapMin.x) / size, (centre.z - half - catalog.mapMin.y) / size, 2f * half / size, 2f * half / size);
            }
            map.Look(centre, half);

            hunter.gameObject.SetActive(sys.Player);
            if (!sys.Player) return;
            Vector2 at = map.At(sys.Player.position);
            Rect r = map.rectTransform.rect;
            hunter.anchoredPosition = new Vector2(Mathf.Clamp(at.x, r.xMin + 16f, r.xMax - 16f), Mathf.Clamp(at.y, r.yMin + 16f, r.yMax - 16f)) - r.center;
            hunter.localRotation = Quaternion.Euler(0f, 0f, -sys.Player.eulerAngles.y);
        }
    }
}
