using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Kit
{
    /// <summary>
    /// A kit panel (parchment with a wooden header): opens with a short slide and fade like a turning page
    /// (plan section 12: about 0.2 s, input never blocked longer than half a second) and closes the same way.
    /// The dim behind it closes it too.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class KitPanel : MonoBehaviour
    {
        [SerializeField] RectTransform card;
        [SerializeField] Button closeButton;
        [Tooltip("The dark backdrop: tapping it closes the panel.")]
        [SerializeField] Button backdrop;
        [SerializeField] float seconds = 0.2f;
        [SerializeField] float slide = 60f;

        CanvasGroup group;
        Vector2 rest;
        float t, dir;

        public bool IsOpen => gameObject.activeSelf && dir >= 0f;

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            if (card) rest = card.anchoredPosition;
            if (closeButton) closeButton.onClick.AddListener(Close);
            if (backdrop) backdrop.onClick.AddListener(Close);
        }

        public void Open()
        {
            if (!group) Awake();
            gameObject.SetActive(true);
            dir = 1f; t = 0f;
            Apply();
        }

        public void Close()
        {
            if (!gameObject.activeSelf) return;
            dir = -1f;
            group.interactable = false;
        }

        void Update()
        {
            if (dir == 0f) return;
            t = Mathf.Clamp01(t + dir * Time.unscaledDeltaTime / Mathf.Max(0.01f, seconds));
            Apply();
            if (dir > 0f && t >= 1f) { dir = 0f; group.interactable = true; }
            else if (dir < 0f && t <= 0f) { dir = 0f; gameObject.SetActive(false); }
        }

        void Apply()
        {
            float e = 1f - (1f - t) * (1f - t);   // ease out
            group.alpha = e;
            group.blocksRaycasts = true;
            if (card) card.anchoredPosition = rest + new Vector2(0f, -slide * (1f - e));
        }
    }
}
