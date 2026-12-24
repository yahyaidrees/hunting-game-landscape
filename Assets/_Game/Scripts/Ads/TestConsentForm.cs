#if UNITY_EDITOR
using System;
using Game.Core.Consent;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Ads
{
    /// <summary>
    /// The editor's consent form: a plain screen that stands in for Google's. The menu Game > Privacy says where the
    /// player is; the answer is kept between runs, as Google's library keeps it on a phone.
    /// </summary>
    public sealed class TestConsentForm : IConsentForm
    {
        public enum Place
        {
            /// <summary>Where nobody has to be asked.</summary>
            Elsewhere,
            Europe,
            /// <summary>In Europe, and the form's service cannot be reached.</summary>
            EuropeOffline,
        }

        const string PlaceKey = "fotj.test_consent.place", AnswerKey = "fotj.test_consent.answer";

        /// <summary>Where the player is.</summary>
        public static Place Where
        {
            get => (Place)EditorPrefs.GetInt(PlaceKey, 0);
            set => EditorPrefs.SetInt(PlaceKey, (int)value);
        }

        /// <summary>The four digits of the last answer; empty before one.</summary>
        static string Answer
        {
            get => EditorPrefs.GetString(AnswerKey, "");
            set => EditorPrefs.SetString(AnswerKey, value);
        }

        /// <summary>As if the form had never been shown on this device.</summary>
        public static void Forget() => EditorPrefs.DeleteKey(AnswerKey);

        // before the first scene, so that the first events already know where the player is; and a number for the Privacy
        // page, which on a phone comes from Firebase
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void SayWhere()
        {
            Privacy.RegionOverride = () => Where != Place.Elsewhere;
            void Number() => Privacy.SupportId = Privacy.Statistics ? "test-number-in-the-editor" : null;
            Privacy.Changed += Number;
            Number();
        }

        static ConsentState Now => Where switch
        {
            Place.Elsewhere => new ConsentState { known = true, values = ConsentValues.Parse("3333") },
            Place.Europe => new ConsentState { known = true, applies = true, due = Answer == "", values = ConsentValues.Parse(Answer) },
            _ => default,
        };

        // like a real one, the answer comes a moment later
        public void Check(Action<ConsentState> done) =>
            EditorApplication.delayCall += () => { if (EditorApplication.isPlaying) done(Now); };

        public void Show(Action<ConsentState> done) => FormScreen.Open(done);
        public void ShowAgain(Action<ConsentState> done) => FormScreen.Open(done);

        /// <summary>The stand-in: two switches, both off at first, and Google's three ways out.</summary>
        sealed class FormScreen : MonoBehaviour
        {
            Action<ConsentState> done;
            bool personal, statistics;
            Text personalLabel, statisticsLabel;

            public static void Open(Action<ConsentState> done)
            {
                var s = TestScreen.Open("TestConsentForm").AddComponent<FormScreen>();
                s.done = done;
                var was = ConsentValues.Parse(Answer);
                s.personal = was.personalAds == ConsentAnswer.Granted;
                s.statistics = was.statistics == ConsentAnswer.Granted;
                s.Build();
            }

            void Build()
            {
                TestScreen.Write("Title", transform, "TEST CONSENT FORM", 84, 380f, 110f);
                TestScreen.Write("Note", transform, "A stand-in for Google's form, in the editor only.", 36, 290f, 50f);
                TestScreen.Write("Question", transform, "May this game and its ad partners use your data?", 48, 190f, 70f);
                Button("Personal", 60f, 900f, 0f, () => personal = !personal, out personalLabel);
                Button("Statistics", -60f, 900f, 0f, () => statistics = !statistics, out statisticsLabel);
                Button("Deny", -260f, 480f, -520f, () => Say(false, false), out var l);
                l.text = "Do not consent";
                Button("Confirm", -260f, 480f, 0f, () => Say(personal, statistics), out l);
                l.text = "Confirm choices";
                Button("Accept", -260f, 480f, 520f, () => Say(true, true), out l);
                l.text = "Consent";
                Show();
            }

            void Button(string name, float y, float width, float x, Action pressed, out Text label) =>
                TestScreen.Button(name, transform, "", new Vector2(x, y), new Vector2(width, 96f), out label)
                    .onClick.AddListener(() => { pressed(); if (this) Show(); });

            void Show()
            {
                personalLabel.text = "Ads picked for me: " + (personal ? "yes" : "no");
                statisticsLabel.text = "Statistics and crash reports: " + (statistics ? "yes" : "no");
            }

            void Say(bool ads, bool stats)
            {
                string a = ads ? "1" : "2";
                Answer = a + a + a + (stats ? "1" : "2");
                Destroy(gameObject);
                // an answer needs no connection
                done(new ConsentState { known = true, applies = true, values = ConsentValues.Parse(Answer) });
            }
        }
    }
}
#endif
