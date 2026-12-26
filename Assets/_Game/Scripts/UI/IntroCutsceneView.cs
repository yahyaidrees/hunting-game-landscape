using Game.Hunt;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The intro's screen: black bars top and bottom, the speaker's subtitle with his portrait, captions (the place,
    /// first light), the fade to and from black, and a skip button. Everything runs on unscaled time: the briefing
    /// that follows pauses the world while the screen fades in.
    /// </summary>
    public sealed class IntroCutsceneView : MonoBehaviour
    {
        [SerializeField] IntroCutscene intro;
        [SerializeField] Canvas canvas;
        [Header("Bars")]
        [SerializeField] RectTransform topBar;
        [SerializeField] RectTransform bottomBar;
        [SerializeField] float barHeight = 120f;
        [Header("Subtitle")]
        [SerializeField] CanvasGroup subtitle;
        [SerializeField] TMP_Text speaker;
        [SerializeField] TMP_Text line;
        [SerializeField] Image portrait;
        [Header("Caption")]
        [SerializeField] CanvasGroup caption;
        [SerializeField] TMP_Text captionText;
        [Header("Fade and skip")]
        [SerializeField] Image black;
        [SerializeField] Button skip;
        [SerializeField] CanvasGroup skipGroup;
        [SerializeField] TMP_Text skipLabel;
        [SerializeField] float skipAfterSeconds = 1.5f;
        [Header("Photo and flash (hunt 6's trail camera)")]
        [SerializeField] CanvasGroup photo;
        [SerializeField] RawImage photoImage;
        [SerializeField] AspectRatioFitter photoFit;
        [SerializeField] Image flash;

        float photoUntil, flashStart, flashSeconds;
        float subtitleUntil, captionUntil, fadeFrom, fadeTo, fadeStart, fadeSeconds, bars, shownAt;

        void Awake()
        {
            if (!intro) intro = FindFirstObjectByType<IntroCutscene>();
            subtitle.alpha = 0f;
            caption.alpha = 0f;
            skipGroup.alpha = 0f;
            if (photo) photo.alpha = 0f;
            SetFlash(0f);
            skip.onClick.AddListener(() => { if (intro) intro.Skip(); });
            // the first-launch intro starts black; the later story cutscenes (the rescue, the treatment, the sheep
            // raid) switch the screen on when they start
            bool on = intro && intro.Pending;
            canvas.enabled = on;
            if (on) { black.color = Color.black; fadeFrom = fadeTo = 1f; }
            else SetBlack(0f);
        }

        void OnEnable()
        {
            if (!intro) return;
            intro.Subtitle += OnSubtitle;
            intro.Caption += OnCaption;
            intro.Fade += OnFade;
            intro.Started += OnStarted;
            intro.Photo += OnPhoto;
            intro.Flash += OnFlash;
        }

        void OnDisable()
        {
            if (!intro) return;
            intro.Subtitle -= OnSubtitle;
            intro.Caption -= OnCaption;
            intro.Fade -= OnFade;
            intro.Started -= OnStarted;
            intro.Photo -= OnPhoto;
            intro.Flash -= OnFlash;
        }

        void OnStarted()
        {
            shownAt = Time.unscaledTime;
            canvas.enabled = true;
            if (skipLabel) skipLabel.text = UiStrings.CutsceneSkip.Text;
        }

        void OnSubtitle(string who, Sprite picture, string text, float seconds)
        {
            speaker.text = who;
            line.text = text;
            portrait.sprite = picture;
            portrait.transform.parent.gameObject.SetActive(picture);
            subtitleUntil = Time.unscaledTime + seconds;
        }

        void OnCaption(string text, float seconds)
        {
            captionText.text = text;
            captionUntil = Time.unscaledTime + seconds;
        }

        void OnFade(float to, float seconds)
        {
            fadeFrom = black.color.a;
            fadeTo = to;
            fadeStart = Time.unscaledTime;
            fadeSeconds = seconds;
            if (seconds <= 0f) SetBlack(to);
        }

        // the photo at once (the frame freezes into it), over the picture and under the black
        void OnPhoto(Texture tex, float seconds)
        {
            if (!photo || !photoImage) return;
            photoImage.texture = tex;
            if (photoFit && tex && tex.height > 0) photoFit.aspectRatio = tex.width / (float)tex.height;
            photo.alpha = 1f;
            photoUntil = Time.unscaledTime + seconds;
        }

        void OnFlash(float seconds)
        {
            flashStart = Time.unscaledTime;
            flashSeconds = Mathf.Max(0.05f, seconds);
            SetFlash(1f);
        }

        void SetFlash(float a)
        {
            if (!flash) return;
            var c = flash.color; c.a = a; flash.color = c;
            flash.enabled = a > 0.001f;
        }

        void SetBlack(float a)
        {
            var c = black.color; c.a = a; black.color = c;
            black.raycastTarget = a > 0.01f;
        }

        void Update()
        {
            if (!canvas.enabled) return;   // nothing on screen between cutscenes
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            bool playing = intro && intro.IsPlaying;

            if (fadeSeconds > 0f) SetBlack(Mathf.Lerp(fadeFrom, fadeTo, Mathf.Clamp01((now - fadeStart) / fadeSeconds)));
            else SetBlack(fadeTo);

            if (flash && flash.enabled) SetFlash(1f - Mathf.Clamp01((now - flashStart) / flashSeconds));
            if (photo && photo.alpha > 0f)
            {
                photo.alpha = Mathf.MoveTowards(photo.alpha, now < photoUntil ? 1f : 0f, dt * 2.5f);
                if (photo.alpha <= 0f && photoImage) photoImage.texture = null;   // the story destroys it
            }
            subtitle.alpha = Mathf.MoveTowards(subtitle.alpha, now < subtitleUntil ? 1f : 0f, dt * 4f);
            caption.alpha = Mathf.MoveTowards(caption.alpha, now < captionUntil ? 1f : 0f, dt * 1.5f);
            bool canSkip = intro && intro.CanSkip && now - shownAt > skipAfterSeconds;
            skipGroup.alpha = Mathf.MoveTowards(skipGroup.alpha, canSkip ? 1f : 0f, dt * 3f);
            skipGroup.interactable = skipGroup.blocksRaycasts = canSkip;

            bars = Mathf.MoveTowards(bars, playing ? 1f : 0f, dt * 1.2f);
            float h = barHeight * Mathf.SmoothStep(0f, 1f, bars);
            topBar.sizeDelta = new Vector2(0f, h);
            bottomBar.sizeDelta = new Vector2(0f, h);

            // done: the picture is back and every overlay has gone
            if (!playing && black.color.a <= 0.001f && bars <= 0f && caption.alpha <= 0f && subtitle.alpha <= 0f && (!photo || photo.alpha <= 0f))
                canvas.enabled = false;
        }
    }
}
