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

        const string AnswerKey = "fotj.test_ads.answer", PluginKey = "fotj.test_ads.plugin";
        const float RewardSeconds = 3f;

        static TestAds active;
        static bool personal;
        bool started;

        /// <summary>What the next test ad does.</summary>
        public static Answer Next
        {
            get => (Answer)SessionState.GetInt(AnswerKey, 0);
            set { SessionState.SetInt(AnswerKey, (int)value); active?.ReadyChanged?.Invoke(); }
        }

        /// <summary>From the next Play on: AppLovin's own stand-ins instead, to try the game's way through its plugin.</summary>
        public static bool UsePlugin
        {
            get => SessionState.GetBool(PluginKey, false);
            set => SessionState.SetBool(PluginKey, value);
        }

        public TestAds() => active = this;

        public string Name => "test";
        public bool RewardedReady => started && Next != Answer.NoneLoaded;
        public bool BetweenReady => RewardedReady;
        public event Action ReadyChanged;

        public void Start() => started = true;
        public void SetPersonal(bool allowed) => personal = allowed;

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
                var s = TestScreen.Open("TestAd").AddComponent<AdScreen>();
                s.ended = ended;
                s.forReward = seconds > 0f;
                s.endsAt = Time.unscaledTime + seconds;
                s.Build(placement);
            }

            void Build(string placement)
            {
                TestScreen.Write("Title", transform, "TEST AD", 110, 190f, 140f);
                TestScreen.Write("Note", transform, "A stand-in for a real ad, in the editor only. It earns nothing.", 38, 60f, 60f);
                TestScreen.Write("Placement", transform, placement + (personal ? "  (picked for this player)" : "  (not picked for this player)"), 38, -20f, 60f);
                line = TestScreen.Write("Line", transform, "", 54, -150f, 90f);

                var close = TestScreen.Box("Close", transform, TestScreen.Light, Vector2.one, Vector2.one, new Vector2(-100f, -100f), new Vector2(120f, 120f));
                close.gameObject.AddComponent<Button>().onClick.AddListener(Close);
                TestScreen.Write("X", close.transform, "X", 64, 0f, 120f).color = Color.black;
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
        }
    }
}
#endif
