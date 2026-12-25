using TMPro;
using UnityEngine;

namespace Game.UI.Farm
{
    /// <summary>A short message under the top bar that fades away (upgrade started, not enough coins).</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class FarmToast : MonoBehaviour
    {
        [SerializeField] TMP_Text text;
        [Tooltip("At least this long; a long message stays as long as it takes to read.")]
        [SerializeField] float seconds = 2.6f;

        const float ReadPerLetter = 0.06f;

        CanvasGroup group;
        float shownAt = -100f, stays;

        /// <summary>A message is still being read.</summary>
        public bool Showing => Time.unscaledTime - shownAt < stays;

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
        }

        public void Show(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            text.text = message;
            shownAt = Time.unscaledTime;
            stays = Mathf.Max(seconds, message.Length * ReadPerLetter);
        }

        /// <summary>Takes the message away at once.</summary>
        public void Clear()
        {
            shownAt = -100f;
            stays = 0f;
            if (group) group.alpha = 0f;
        }

        void Update()
        {
            float t = Time.unscaledTime - shownAt;
            group.alpha = t < 0.15f ? t / 0.15f : t < stays ? 1f : Mathf.Clamp01(1f - (t - stays) / 0.4f);
        }
    }
}
