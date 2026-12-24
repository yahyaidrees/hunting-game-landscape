#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Ads
{
    /// <summary>
    /// The editor's ads: a plain screen that stands in for a real ad. One for a reward runs a few seconds and pays only
    /// when it has run to its end; one between hunts can be closed at once. The menu Game > Ads picks what the next one does.
    /// </summary>
    public sealed class TestAds : IAdNetwork
    {
        public enum Answer { Plays, FailsToShow, NoneLoaded }

        const string AnswerKey = "fotj.test_ads.answer";
        const float RewardSeconds = 3f;

        static TestAds active;
        bool started;

        /// <summary>What the next test ad does.</summary>
        public static Answer Next
        {
            get => (Answer)SessionState.GetInt(AnswerKey, 0);
            set { SessionState.SetInt(AnswerKey, (int)value); active?.ReadyChanged?.Invoke(); }
        }

        public TestAds() => active = this;

        public string Name => "test";
        public bool RewardedReady => started && Next != Answer.NoneLoaded;
        public bool BetweenReady => RewardedReady;
        public event Action ReadyChanged;

        public void Start() => started = true;

        public void ShowRewarded(string placement, Action<AdResult> ended) => Show(placement, RewardSeconds, ended);
        public void ShowBetween(string placement, Action<AdResult> ended) => Show(placement, 0f, ended);

        static void Show(string placement, float seconds, Action<AdResult> ended)
        {
            if (Next != Answer.FailsToShow) { AdScreen.Open(placement, seconds, ended); return; }
            // like a real one: nothing appears, and the answer comes a moment later
            EditorApplication.delayCall += () => { if (EditorApplication.isPlaying) ended(AdResult.Failed); };
        }

        /// <summary>The stand-in: over everything, on the clock that runs while the game stands still.</summary>
        sealed class AdScreen : MonoBehaviour
        {
            Action<AdResult> ended;
            float endsAt;
            bool forReward;
            Text line;

            public static void Open(string placement, float seconds, Action<AdResult> ended)
            {
                var root = new GameObject("TestAd", typeof(RectTransform));
                DontDestroyOnLoad(root);
                var s = root.AddComponent<AdScreen>();
                s.ended = ended;
                s.forReward = seconds > 0f;
                s.endsAt = Time.unscaledTime + seconds;
                s.Build(placement);
            }

            void Build(string placement)
            {
                var canvas = gameObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 30000;
                var scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 1f;
                gameObject.AddComponent<GraphicRaycaster>();

                Box("Back", transform, new Color(0.09f, 0.11f, 0.14f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                Write("Title", "TEST AD", 110, 190f, 140f);
                Write("Note", "A stand-in for a real ad, in the editor only. It earns nothing.", 38, 60f, 60f);
                Write("Placement", placement, 38, -20f, 60f);
                line = Write("Line", "", 54, -150f, 90f);

                var close = Box("Close", transform, new Color(0.85f, 0.87f, 0.9f), Vector2.one, Vector2.one, new Vector2(-100f, -100f), new Vector2(120f, 120f));
                close.gameObject.AddComponent<Button>().onClick.AddListener(Close);
                var x = Write("X", "X", 64, 0f, 120f);
                x.color = Color.black;
                x.rectTransform.SetParent(close.transform, false);
                Update();
            }

            void Update()
            {
                int left = Mathf.CeilToInt(endsAt - Time.unscaledTime);
                line.text = !forReward ? "" : left > 0 ? $"Your reward in {left}. Closing now gives nothing." : "Reward earned. Close the ad.";
            }

            void Close()
            {
                bool early = forReward && Time.unscaledTime < endsAt;
                Destroy(gameObject);
                ended(early ? AdResult.ClosedEarly : AdResult.Finished);
            }

            static Image Box(string name, Transform parent, Color color, Vector2 min, Vector2 max, Vector2 pos, Vector2 size)
            {
                var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
                r.SetParent(parent, false);
                r.anchorMin = min; r.anchorMax = max;
                r.anchoredPosition = pos; r.sizeDelta = size;
                var image = r.gameObject.AddComponent<Image>();
                image.color = color;
                return image;
            }

            Text Write(string name, string text, int size, float y, float height)
            {
                var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
                r.SetParent(transform, false);
                r.anchorMin = new Vector2(0f, 0.5f); r.anchorMax = new Vector2(1f, 0.5f);
                r.anchoredPosition = new Vector2(0f, y); r.sizeDelta = new Vector2(0f, height);
                var t = r.gameObject.AddComponent<Text>();
                t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                t.fontSize = size; t.text = text; t.alignment = TextAnchor.MiddleCenter; t.color = Color.white;
                t.raycastTarget = false;
                return t;
            }
        }
    }
}
#endif
