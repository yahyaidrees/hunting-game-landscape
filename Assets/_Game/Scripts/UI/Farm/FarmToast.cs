using TMPro;
using UnityEngine;

namespace Game.UI.Farm
{
    /// <summary>A short message under the top bar that fades away (upgrade started, not enough coins).</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class FarmToast : MonoBehaviour
    {
        [SerializeField] TMP_Text text;
        [SerializeField] float seconds = 2.6f;

        CanvasGroup group;
        float shownAt = -100f;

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
        }

        void Update()
        {
            float t = Time.unscaledTime - shownAt;
            group.alpha = t < 0.15f ? t / 0.15f : t < seconds ? 1f : Mathf.Clamp01(1f - (t - seconds) / 0.4f);
        }
    }
}
