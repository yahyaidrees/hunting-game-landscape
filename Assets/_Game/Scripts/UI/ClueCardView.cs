using Game.Tracking;
using Game.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The card that opens when a clue or a print is inspected: what it is, how fresh it is, and what it teaches.
    /// Closes with its button, when the hunter walks away, and when the scope or the map needs its place.
    /// </summary>
    public sealed class ClueCardView : MonoBehaviour
    {
        [SerializeField] RectTransform panel;
        [Tooltip("The card grows upwards with its words, up to this height; beyond it the words get smaller.")]
        [SerializeField] float mostHeight = 380f;
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text freshness;
        [SerializeField] TMP_Text body;
        [SerializeField] Button closeButton;
        [Tooltip("Closes by itself when the hunter is this far beyond the inspect range.")]
        [SerializeField] float closeWhenBeyondRange = 3f;

        ClueInteractor interactor;
        WeaponController weapon;
        bool showing;
        Vector3 shownAt;
        float leastHeight;

        void Awake()
        {
            closeButton.onClick.AddListener(Hide);
            leastHeight = panel.sizeDelta.y;
            panel.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!interactor)
            {
                interactor = FindFirstObjectByType<ClueInteractor>();
                if (interactor) { interactor.Inspected += Show; interactor.PrintInspected += ShowPrint; }
            }
            if (!showing) return;
            if (!weapon) weapon = FindFirstObjectByType<WeaponController>();
            if (MapPanelView.OnScreen || (weapon && weapon.IsScoped)) { Hide(); return; }
            var sys = TrackingSystem.Active;
            if (sys && interactor &&
                Vector3.Distance(shownAt, interactor.transform.position) > sys.Settings.inspectRange + closeWhenBeyondRange)
                Hide();
        }

        void OnDestroy()
        {
            if (interactor) { interactor.Inspected -= Show; interactor.PrintInspected -= ShowPrint; }
        }

        void Show(Clue clue)
        {
            var sys = TrackingSystem.Active;
            if (!sys) return;
            sys.Describe(clue, out string t, out string f, out string b);
            Open(t, f, b, clue.Position);
        }

        void ShowPrint(Footprint print)
        {
            var sys = TrackingSystem.Active;
            if (!sys) return;
            sys.DescribePrint(print, out string t, out string f, out string b);
            Open(t, f, b, print.position);
        }

        void Open(string t, string f, string b, Vector3 at)
        {
            title.text = t;
            freshness.text = f;
            body.text = b;
            showing = true;
            shownAt = at;
            var words = body.rectTransform;   // stretched inside the card: what the card has besides it stays
            float around = words.offsetMin.y - words.offsetMax.y;
            float high = around + body.GetPreferredValues(b, words.rect.width, 0f).y;
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, Mathf.Clamp(high, leastHeight, mostHeight));
            panel.gameObject.SetActive(true);
        }

        void Hide()
        {
            showing = false;
            panel.gameObject.SetActive(false);
        }
    }
}
