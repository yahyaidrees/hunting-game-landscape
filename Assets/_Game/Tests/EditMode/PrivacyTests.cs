using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Ads;
using Game.Core.Analytics;
using Game.Core.Consent;
using Game.Economy;
using Game.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Consent and privacy (Phase 2 plan, M5): where the law asks for a yes, nothing is sent and no ad is loaded before
    /// it; elsewhere both run until the player switches them off; and the player's last word always counts.
    /// </summary>
    public sealed class PrivacyTests
    {
        /// <summary>A form whose service and answers the test gives.</summary>
        sealed class FakeForm : IConsentForm
        {
            public int checks, shown, shownAgain;
            Action<ConsentState> done;

            public void Check(Action<ConsentState> d) { checks++; done = d; }
            public void Show(Action<ConsentState> d) { shown++; done = d; }
            public void ShowAgain(Action<ConsentState> d) { shownAgain++; done = d; }
            public void Say(ConsentState s) => done(s);
        }

        sealed class FakeAds : IAdNetwork
        {
            public string Name => "fake";
            public bool RewardedReady => true;
            public bool BetweenReady => true;
            public event Action ReadyChanged { add { } remove { } }
            public int started;
            public readonly List<bool> personal = new List<bool>();

            public void Start() => started++;
            public void SetPersonal(bool allowed) => personal.Add(allowed);
            public void ShowRewarded(string placement, Action<AdResult> e) { }
            public void ShowBetween(string placement, Action<AdResult> e) { }
        }

        sealed class Listener : IAnalyticsSink
        {
            public readonly List<string> heard = new List<string>();
            public void Send(string eventName, (string key, object value)[] parameters) => heard.Add(eventName);
        }

        static ConsentState NotAsked => new ConsentState { known = true, values = ConsentValues.Parse("3333") };
        static ConsentState Due => new ConsentState { known = true, applies = true, due = true };
        static ConsentState Answered(string digits) => new ConsentState { known = true, applies = true, values = ConsentValues.Parse(digits) };

        string dir;
        IAnalyticsSink sinkWas;
        IRemoteValues remoteWas;
        Listener listener;
        FakeForm form;
        FakeAds net;
        bool europe;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "fotj-privacy-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveGame.UsePath(Path.Combine(dir, SaveGame.FileName));
            sinkWas = AnalyticsEvents.Sink;
            remoteWas = RemoteTuning.Provider;
            RemoteTuning.Provider = null;
            Fresh();
            SaveGame.Data.huntsDone.Clear();   // the editor's own PlayerPrefs may bring some in
            listener.heard.Clear();            // the new save's event, and those other tests logged while nobody listened
        }

        /// <summary>The game has just been installed and started; the answers of an earlier run are gone.</summary>
        void Fresh(bool inEurope = false)
        {
            europe = inEurope;
            Ads.Ads.UseNetwork(null);
            Privacy.UseMemory(true);
            Privacy.RegionOverride = () => europe;
            Privacy.UseForm(form = new FakeForm());
            AnalyticsEvents.Sink = listener = new Listener();
            net = new FakeAds();
        }

        [TearDown]
        public void TearDown()
        {
            Ads.Ads.UseNetwork(null);
            Privacy.UseMemory(false);
            AnalyticsEvents.Sink = sinkWas;
            RemoteTuning.Provider = remoteWas;
            SaveGame.UsePath(null);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        static void WinTheFirstHunt() => SaveGame.Data.huntsDone.Add("R01_H01");

        // ---------- the rules ----------

        [Test]
        public void TheFormsFourDigits()
        {
            var v = ConsentValues.Parse("1234");
            Assert.AreEqual(ConsentAnswer.Granted, v.adStorage);
            Assert.AreEqual(ConsentAnswer.Denied, v.adUserData);
            Assert.AreEqual(ConsentAnswer.DoesNotApply, v.personalAds);
            Assert.AreEqual(ConsentAnswer.NotAsked, v.statistics);
            Assert.AreEqual("1234", v.ToString());
            foreach (var broken in new[] { null, "", "1", "11111", "yes!", "9999" })
                Assert.AreEqual(default(ConsentValues), ConsentValues.Parse(broken), "never read as a yes: " + broken);
        }

        [TestCase("de", "", "", ExpectedResult = true)]
        [TestCase("DE", "pk", "Asia/Karachi", ExpectedResult = true, Description = "a traveller")]
        [TestCase("pk", "gb", "Asia/Karachi", ExpectedResult = true, Description = "a British card abroad")]
        [TestCase("pk", "pk", "Asia/Karachi", ExpectedResult = false)]
        [TestCase("tr", "tr", "Europe/Istanbul", ExpectedResult = false, Description = "the network knows better than the clock")]
        [TestCase("us", "", "America/New_York", ExpectedResult = false)]
        [TestCase("", "", "Europe/Oslo", ExpectedResult = true, Description = "a tablet")]
        [TestCase("", "", "Atlantic/Canary", ExpectedResult = true)]
        [TestCase("", "", "America/Martinique", ExpectedResult = true)]
        [TestCase("", "", "Asia/Manila", ExpectedResult = false)]
        [TestCase("", "ph", "UTC", ExpectedResult = true, Description = "a clock that names no place")]
        [TestCase("", "", "Etc/GMT+3", ExpectedResult = true)]
        [TestCase(null, null, null, ExpectedResult = true, Description = "a phone that tells nothing")]
        public bool WherePlayersMustBeAsked(string network, string sim, string zone) =>
            PrivacyRules.MayNeedConsent(new RegionHints { network = network, sim = sim, timeZone = zone });

        [Test]
        public void WithoutAnAnswerTheLawOfThePlaceDecides()
        {
            foreach (var open in new[] { ConsentAnswer.None, ConsentAnswer.NotAsked })
            {
                Assert.IsFalse(PrivacyRules.Statistics(OwnChoice.None, open, true));
                Assert.IsTrue(PrivacyRules.Statistics(OwnChoice.None, open, false));
                Assert.IsFalse(PrivacyRules.PersonalAds(OwnChoice.On, open, true), "a switch is no consent to ad networks");
                Assert.IsTrue(PrivacyRules.PersonalAds(OwnChoice.None, open, false));
                Assert.IsFalse(PrivacyRules.PersonalAds(OwnChoice.Off, open, false));
            }
            Assert.IsTrue(PrivacyRules.Statistics(OwnChoice.On, ConsentAnswer.Denied, true), "the player's own switch is a yes");
            Assert.IsFalse(PrivacyRules.Statistics(OwnChoice.Off, ConsentAnswer.Granted, true));
        }

        [Test]
        public void TheLibrariesGetAPlainYesOrNo()
        {
            Assert.AreEqual("2222", PrivacyRules.Effective(OwnChoice.None, OwnChoice.None, default, true).ToString());
            Assert.AreEqual("1111", PrivacyRules.Effective(OwnChoice.None, OwnChoice.None, default, false).ToString());
            Assert.AreEqual("2221", PrivacyRules.Effective(OwnChoice.None, OwnChoice.Off, ConsentValues.Parse("3333"), false).ToString(), "no advertising id without personal ads");
            Assert.AreEqual("1122", PrivacyRules.Effective(OwnChoice.None, OwnChoice.None, ConsentValues.Parse("1122"), true).ToString(), "as the form says, one by one");
            Assert.AreEqual("1111", PrivacyRules.Effective(OwnChoice.On, OwnChoice.None, ConsentValues.Parse("1112"), true).ToString());
        }

        // ---------- statistics ----------

        [Test]
        public void ElsewhereStatisticsRunUntilThePlayerSwitchesThemOff()
        {
            Assert.IsTrue(Privacy.Statistics);
            AnalyticsEvents.Log("one");
            Privacy.SupportId = "abc";
            Privacy.Statistics = false;
            Assert.IsNull(Privacy.SupportId, "the number goes with them");
            AnalyticsEvents.Log("two");
            Privacy.Statistics = true;
            AnalyticsEvents.Log("three");
            CollectionAssert.AreEqual(new[] { "one", "three" }, listener.heard);
        }

        [Test]
        public void InEuropeNothingIsSentBeforeAYesNorKeptForLater()
        {
            Fresh(true);
            AnalyticsEvents.Sink = null;   // Firebase is still starting
            AnalyticsEvents.Log("start");
            AnalyticsEvents.Sink = listener;
            AnalyticsEvents.Log("first_hunt");
            CollectionAssert.IsEmpty(listener.heard);

            WinTheFirstHunt();
            Ads.Ads.UseNetwork(net);
            Ads.Ads.Prepare();
            form.Say(Due);
            Privacy.Ask();
            form.Say(Answered("1111"));
            CollectionAssert.AreEqual(new[] { "consent_answer" }, listener.heard, "from the answer on, nothing from before");
            AnalyticsEvents.Log("second_hunt");
            Assert.AreEqual(2, listener.heard.Count);
        }

        [Test]
        public void TheLastWordOnStatisticsCounts()
        {
            Fresh(true);
            WinTheFirstHunt();
            Ads.Ads.UseNetwork(net);
            Ads.Ads.Prepare();
            form.Say(Due);
            Privacy.Ask();
            form.Say(Answered("2222"));
            Assert.IsFalse(Privacy.Statistics);
            Privacy.Statistics = true;      // the switch in Settings, after the form
            Assert.IsTrue(Privacy.Statistics);
            Privacy.AskAgain();
            form.Say(Answered("1112"));     // the form, after the switch
            Assert.IsFalse(Privacy.Statistics);
            Assert.IsTrue(Privacy.PersonalAds);
            Privacy.AskAgain();
            form.Say(Answered("1114"));     // a form that does not ask about statistics leaves them as they are
            Assert.IsFalse(Privacy.Statistics);
        }

        // ---------- ads ----------

        [Test]
        public void ElsewhereAdsStartWithTheFirstWonHuntAndNobodyIsAsked()
        {
            Ads.Ads.UseNetwork(net);
            Ads.Ads.Prepare();
            Assert.AreEqual(0, net.started, "not in the tutorial");
            Assert.AreEqual(0, form.checks, "nor is anyone looked up");

            WinTheFirstHunt();
            Ads.Ads.Prepare();
            Assert.AreEqual(1, form.checks);
            Assert.AreEqual(0, net.started, "not before the service has said that nobody has to be asked");
            Assert.IsFalse(Ads.Ads.CanOffer(AdPlacement.Retry));
            form.Say(NotAsked);
            Assert.AreEqual(1, net.started);
            Assert.IsFalse(Privacy.FormDue);
            Assert.IsFalse(Privacy.CanAskAgain);
            Assert.IsTrue(Ads.Ads.CanOffer(AdPlacement.Retry));
            CollectionAssert.AreEqual(new[] { true }, net.personal);

            Privacy.PersonalAds = false;    // the switch in Settings
            CollectionAssert.AreEqual(new[] { true, false }, net.personal);
            Ads.Ads.Prepare();              // the farm opens again
            Assert.AreEqual(1, form.checks, "once a run");
            Assert.AreEqual(1, net.started);
        }

        [Test]
        public void InEuropeAdsWaitForTheAnswerAndANoStillAllowsThem()
        {
            Fresh(true);
            WinTheFirstHunt();
            Ads.Ads.UseNetwork(net);
            Ads.Ads.Prepare();
            form.Say(Due);
            Assert.IsTrue(Privacy.FormDue);
            Assert.AreEqual(0, net.started);
            Assert.IsFalse(Ads.Ads.CanOffer(AdPlacement.DoubleIncome));

            int closed = 0;
            Privacy.Ask(() => closed++);
            Assert.IsTrue(Privacy.Asking);
            Assert.IsFalse(Privacy.FormDue);
            Privacy.Ask();
            Assert.AreEqual(1, form.shown, "one form at a time");
            Assert.AreEqual(0, net.started);

            form.Say(Answered("2222"));
            form.Say(Answered("1111"));     // a library that answers twice
            Assert.AreEqual(1, closed);
            Assert.IsFalse(Privacy.Asking);
            Assert.IsFalse(Privacy.PersonalAds, "the first answer holds");
            Assert.AreEqual(1, net.started);
            CollectionAssert.AreEqual(new[] { false }, net.personal);
            Assert.IsTrue(Ads.Ads.CanOffer(AdPlacement.DoubleIncome));

            Privacy.PersonalAds = true;
            Assert.IsFalse(Privacy.PersonalAds, "only the form can allow it here");
            Assert.IsTrue(Privacy.CanAskAgain);
            Privacy.AskAgain();
            form.Say(Answered("1111"));
            Assert.IsTrue(Privacy.PersonalAds);
            Assert.IsTrue(net.personal.Last());
        }

        [Test]
        public void AFormThatWasNotAnsweredComesAgain()
        {
            Fresh(true);
            WinTheFirstHunt();
            Ads.Ads.UseNetwork(net);
            Ads.Ads.Prepare();
            form.Say(Due);
            Privacy.Ask();
            form.Say(default);              // it could not be shown
            Assert.IsFalse(Privacy.Asking);
            Assert.IsTrue(Privacy.FormDue);
            Assert.AreEqual(0, net.started);
        }

        [Test]
        public void WithoutAConnectionTheLastAnswerHoldsAndAFirstStartWaits()
        {
            Fresh(true);
            WinTheFirstHunt();
            Ads.Ads.UseNetwork(net);
            Ads.Ads.Prepare();
            form.Say(default);
            Assert.AreEqual(0, net.started, "never asked: nothing loads");
            Assert.IsFalse(Privacy.FormDue);
            Assert.IsFalse(Privacy.Statistics);

            Ads.Ads.Prepare();              // the farm opens again, with a connection now
            Assert.AreEqual(2, form.checks);
            form.Say(Due);
            Privacy.Ask();
            form.Say(Answered("1111"));
            Assert.AreEqual(1, net.started);

            Privacy.UseForm(form = new FakeForm());      // the next run of the game, offline
            Ads.Ads.UseNetwork(net = new FakeAds());
            Assert.AreEqual(1, net.started, "the answer from before is enough to begin");
            Ads.Ads.Prepare();
            form.Say(default);
            Assert.IsTrue(Privacy.AdsAllowed);
            Assert.IsTrue(Privacy.Statistics);
        }

        [Test]
        public void AnAnswerThatHasRunOutIsAskedForAgain()
        {
            Fresh(true);
            WinTheFirstHunt();
            Ads.Ads.UseNetwork(net);
            Ads.Ads.Prepare();
            form.Say(new ConsentState { known = true, applies = true, due = true, values = ConsentValues.Parse("1111") });
            Assert.IsTrue(Privacy.FormDue);
            Assert.IsFalse(Privacy.AdsAllowed);
            Assert.AreEqual(0, net.started);
        }

        [Test]
        public void ANetworkWithoutAFormStaysOffWherePlayersMustBeAsked()
        {
            Fresh(true);
            Privacy.UseForm(null);
            WinTheFirstHunt();
            Ads.Ads.UseNetwork(net);
            Ads.Ads.Prepare();
            Assert.AreEqual(0, net.started);

            Fresh();
            Privacy.UseForm(null);
            Ads.Ads.UseNetwork(net);
            Ads.Ads.Prepare();
            Assert.AreEqual(1, net.started);
        }

        // ---------- the privacy policy's address ----------

        [Test]
        public void OnlyAWholeSafeAddressIsEverOpened()
        {
            Assert.IsTrue(PrivacyConfig.IsWebAddress("https://example.com/privacy"));
            foreach (var bad in new[] { null, "", " ", "http://example.com/privacy", "example.com/privacy", "https://", "https://localhost/x", "file:///c:/x.html", "intent://x#Intent;end", "javascript:alert(1)" })
                Assert.IsFalse(PrivacyConfig.IsWebAddress(bad), bad ?? "null");
        }
    }
}
