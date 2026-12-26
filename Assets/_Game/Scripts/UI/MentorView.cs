using Game.Hunt;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The subtitle of whoever speaks (the mentor or the farmer): their portrait, name and line, fading in and out
    /// (plan: always with subtitles). Without a portrait the picture frame is hidden and the text uses the full box.
    /// </summary>
    public sealed class MentorView : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] TMP_Text speaker;
        [SerializeField] TMP_Text line;
        [Tooltip("The speaker's picture, left of the text (optional).")]
        [SerializeField] Image portrait;
        [Tooltip("Shown with the picture (its frame); the picture's own object when empty.")]
        [SerializeField] GameObject portraitFrame;
        [Tooltip("Text blocks moved right of the portrait when one is shown.")]
        [SerializeField] RectTransform[] textBlocks;
        [SerializeField] float portraitWidth = 120f;
        [SerializeField] float fadeSeconds = 0.3f;

        float hideAt;
        float[] textLeft;

        void Awake()
        {
            group.alpha = 0f;
            if (textBlocks != null)
            {
                textLeft = new float[textBlocks.Length];
                for (int i = 0; i < textBlocks.Length; i++) textLeft[i] = textBlocks[i] ? textBlocks[i].offsetMin.x : 0f;
            }
        }

        void OnEnable() => MentorDirector.Said += OnSaid;
        void OnDisable() => MentorDirector.Said -= OnSaid;

        void OnSaid(string who, Sprite picture, MentorLine said, float seconds)
        {
            speaker.text = who;
            line.text = said.text;
            hideAt = Time.unscaledTime + seconds;
            bool hasPicture = portrait && picture;
            if (portrait)
            {
                portrait.sprite = picture;
                (portraitFrame ? portraitFrame : portrait.gameObject).SetActive(hasPicture);
            }
            if (textBlocks != null && textLeft != null)
                for (int i = 0; i < textBlocks.Length; i++)
                    if (textBlocks[i])
                    {
                        var min = textBlocks[i].offsetMin;
                        min.x = textLeft[i] + (hasPicture ? portraitWidth : 0f);
                        textBlocks[i].offsetMin = min;
                    }
        }

        void Update()
        {
            float target = Time.unscaledTime < hideAt && !MapPanelView.OnScreen ? 1f : 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeSeconds));
        }
    }
}
