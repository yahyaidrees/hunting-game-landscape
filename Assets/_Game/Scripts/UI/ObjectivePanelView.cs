using Game.Hunt;
using Game.Tracking;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// Top-left objective (plan section 12, Hunt HUD: "clues found 2 of 4"). With a hunt running it shows the
    /// current step of the hunt chain; without one, plain clue progress.
    /// </summary>
    public sealed class ObjectivePanelView : MonoBehaviour
    {
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text progress;
        [Tooltip("Swells for a moment when the hunt goes on to its next step.")]
        [SerializeField] RectTransform slip;
        [SerializeField] string huntTitle = "Track the wolf";
        [SerializeField] string doneText = "The trail ends at a kill site. The wolf will come back to feed.";

        float newAt = -9f;

        void Update()
        {
            float t = (Time.unscaledTime - newAt) / 0.5f;
            if (slip) { float s = t < 1f ? 1f + 0.07f * Mathf.Sin(t * Mathf.PI) : 1f; slip.localScale = new Vector3(s, s, 1f); }
            var session = HuntSession.Active;
            if (session)
            {
                Set(session.ObjectiveTitle, session.ObjectiveDetail);
                return;
            }
            var sys = TrackingSystem.Active;
            if (!sys) return;
            int found = sys.CluesFound, total = sys.Clues.Count;
            Set(huntTitle, total > 0 && found >= total ? doneText : $"Clues found {found} of {total}");
        }

        void Set(string t, string p)
        {
            if (title.text != t) { title.text = t; newAt = Time.unscaledTime; }
            if (progress.text != p) progress.text = p;
        }
    }
}
