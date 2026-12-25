using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Ads;
using Game.Core.Analytics;
using Game.Core.Consent;
using Game.Editor;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Real ads (M5): what the game does around AppLovin's library, Google's consent form and the key in a build.</summary>
    public class MaxAdsTests
    {
        sealed class FakeLibrary : IMaxLibrary
        {
            public readonly List<string> calls = new List<string>();
            public readonly HashSet<AdKind> ready = new HashSet<AdKind>();
            public Action<bool> started;

            public event Action<AdKind> Loaded;
            public event Action<AdKind, string> NotLoaded;
            public event Action<AdKind> Closed;
            public event Action<AdKind, string> NotShown;
            public event Action Earned;
            public event Action<AdPaid> Paid;

            public void SetPersonal(bool allowed) => calls.Add("personal " + allowed);
            public void Start(Action<bool> s) { calls.Add("start"); started = s; }
            public void Load(AdKind kind) => calls.Add("load " + kind);
            public bool Ready(AdKind kind) => ready.Contains(kind);
            public void Show(AdKind kind, string placement) { calls.Add("show " + kind + " " + placement); ready.Remove(kind); }

            public void Load_(AdKind kind) { ready.Add(kind); Loaded?.Invoke(kind); }
            public void Refuse(AdKind kind) => NotLoaded?.Invoke(kind, "no fill");
            public void Close(AdKind kind) => Closed?.Invoke(kind);
            public void Break(AdKind kind) => NotShown?.Invoke(kind, "broken");
            public void Earn() => Earned?.Invoke();
            public void Pay(AdPaid p) => Paid?.Invoke(p);
            public int Count(string call) => calls.Count(c => c == call);
        }

        FakeLibrary lib;
        MaxAds ads;
        readonly List<(float after, Action run)> waiting = new List<(float, Action)>();
        readonly List<AdResult> results = new List<AdResult>();

        [SetUp]
        public void SetUp()
        {
            waiting.Clear();
            results.Clear();
            lib = new FakeLibrary();
            ads = new MaxAds(lib, (after, run) => waiting.Add((after, run)));
            ads.Start();
            lib.started(true);
        }

        [TearDown] public void TearDown() => Privacy.UseMemory(false);

        void RunWaiting()
        {
            var now = waiting.ToArray();
            waiting.Clear();
            foreach (var w in now) w.run();
        }

        void Watch() { lib.Load_(AdKind.Rewarded); ads.ShowRewarded("sense", results.Add); }

        [Test]
        public void LoadsOneOfEachOnceStarted()
        {
            var fresh = new FakeLibrary();
            var a = new MaxAds(fresh, (_, _) => { });
            a.SetPersonal(false);
            a.Start();
            Assert.AreEqual(new[] { "personal False", "start" }, fresh.calls.ToArray(), "nothing is loaded before the library has started");
            fresh.started(true);
            Assert.AreEqual(1, fresh.Count("load Rewarded"));
            Assert.AreEqual(1, fresh.Count("load Between"));
            Assert.IsFalse(a.RewardedReady);
        }

        [Test]
        public void ReadyFollowsTheLibrary()
        {
            int changed = 0;
            ads.ReadyChanged += () => changed++;
            lib.Load_(AdKind.Rewarded);
            Assert.IsTrue(ads.RewardedReady);
            Assert.IsFalse(ads.BetweenReady);
            Assert.AreEqual(1, changed);
        }

        [Test]
        public void TriesAgainMoreAndMoreSlowly()
        {
            var waits = new List<float>();
            for (int i = 0; i < 8; i++)
            {
                lib.Refuse(AdKind.Between);
                waits.Add(waiting.Single().after);
                RunWaiting();
            }
            Assert.AreEqual(new float[] { 2, 4, 8, 16, 32, 64, 64, 64 }, waits.ToArray());
            Assert.AreEqual(9, lib.Count("load Between"));
            lib.Load_(AdKind.Between);
            lib.Refuse(AdKind.Between);
            Assert.AreEqual(2f, waiting.Single().after, "a loaded ad starts the count over");
        }

        [Test]
        public void WatchedToTheEndPaysAndLoadsTheNext()
        {
            Watch();
            Assert.IsFalse(ads.RewardedReady, "used up");
            lib.Earn();
            Assert.IsEmpty(results, "the answer waits until the ad is closed");
            lib.Close(AdKind.Rewarded);
            Assert.AreEqual(new[] { AdResult.Finished }, results.ToArray());
            Assert.AreEqual(2, lib.Count("load Rewarded"));
        }

        [Test]
        public void ARewardThatComesAfterTheCloseStillPays()
        {
            Watch();
            lib.Close(AdKind.Rewarded);
            Assert.IsEmpty(results);
            Assert.AreEqual(MaxAds.RewardGrace, waiting.Single().after);
            lib.Earn();
            Assert.AreEqual(new[] { AdResult.Finished }, results.ToArray());
            RunWaiting();
            Assert.AreEqual(1, results.Count, "answered once");
        }

        [Test]
        public void ClosedEarlyPaysNothing()
        {
            Watch();
            lib.Close(AdKind.Rewarded);
            RunWaiting();
            lib.Earn();
            Assert.AreEqual(new[] { AdResult.ClosedEarly }, results.ToArray());
        }

        [Test]
        public void AnAdThatCannotBeShownFails()
        {
            Watch();
            lib.Break(AdKind.Rewarded);
            Assert.AreEqual(new[] { AdResult.Failed }, results.ToArray());
            Assert.AreEqual(2, lib.Count("load Rewarded"));
        }

        [Test]
        public void AnAdThatRanOutInTheMeantimeFails()
        {
            lib.Load_(AdKind.Rewarded);
            lib.ready.Clear();
            ads.ShowRewarded("sense", results.Add);
            RunWaiting();
            Assert.AreEqual(0, lib.Count("show Rewarded sense"));
            Assert.AreEqual(new[] { AdResult.Failed }, results.ToArray());
            Assert.AreEqual(2, lib.Count("load Rewarded"));
        }

        [Test]
        public void TheGameGoesOnWhenNothingAppears()
        {
            Watch();
            ads.GameRan(MaxAds.NothingAppeared - 1f);
            Assert.IsEmpty(results);
            ads.GameRan(2f);
            Assert.AreEqual(new[] { AdResult.Failed }, results.ToArray());
            lib.Close(AdKind.Rewarded);
            RunWaiting();
            Assert.AreEqual(1, results.Count, "a late answer changes nothing");
        }

        [Test]
        public void BetweenHuntsNeedsNoReward()
        {
            lib.Load_(AdKind.Between);
            ads.ShowBetween("hunt_end", results.Add);
            lib.Close(AdKind.Rewarded);   // not the one that is up
            Assert.IsEmpty(results);
            lib.Close(AdKind.Between);
            Assert.AreEqual(new[] { AdResult.Finished }, results.ToArray());
        }

        [Test]
        public void EarningsGoToTheStatisticsOnlyWhenAllowed()
        {
            Privacy.UseMemory(true);
            Privacy.RegionOverride = () => false;
            var logged = new List<string>();
            void Hear(string name) => logged.Add(name);
            AnalyticsEvents.Logged += Hear;
            var was = AnalyticsEvents.Sink;
            var sink = new Sink();
            AnalyticsEvents.Sink = sink;
            sink.sent.Clear();   // (the first one gets what was waiting for it)
            try
            {
                lib.Pay(new AdPaid { value = -1 });
                Assert.IsEmpty(logged, "an unknown value is not reported");
                lib.Pay(new AdPaid { kind = AdKind.Rewarded, placement = "sense", source = "AdMob", unit = "u", value = 0.01 });
                Assert.AreEqual(1, sink.sent.Count);
                Assert.AreEqual(0.01, sink.sent[0]["value"]);
                Assert.AreEqual("USD", sink.sent[0]["currency"]);
                Privacy.Statistics = false;
                lib.Pay(new AdPaid { value = 0.01 });
                Assert.AreEqual(1, sink.sent.Count);
            }
            finally { AnalyticsEvents.Logged -= Hear; AnalyticsEvents.Sink = was; }
        }

        sealed class Sink : IAnalyticsSink
        {
            public readonly List<Dictionary<string, object>> sent = new List<Dictionary<string, object>>();
            public void Send(string name, (string key, object value)[] p) => sent.Add(p.ToDictionary(x => x.key, x => x.value));
        }

        [Test]
        public void GooglesFormIsReadCarefully()
        {
            var unknown = GoogleConsent.State(GoogleConsent.Unknown, "1111");
            Assert.IsFalse(unknown.known);

            var elsewhere = GoogleConsent.State(GoogleConsent.NotRequired, "");
            Assert.IsTrue(elsewhere.known);
            Assert.IsFalse(elsewhere.applies || elsewhere.due);

            var due = GoogleConsent.State(GoogleConsent.Required, "1111");
            Assert.IsTrue(due.known && due.applies && due.due);
            Assert.AreEqual(default(ConsentValues), due.values, "an answer that ran out no longer counts");

            var yes = GoogleConsent.State(GoogleConsent.Obtained, "1121");
            Assert.IsTrue(yes.applies && !yes.due);
            Assert.AreEqual(ConsentAnswer.Denied, yes.values.personalAds);
            Assert.AreEqual(ConsentAnswer.Granted, yes.values.statistics);

            var silent = GoogleConsent.State(GoogleConsent.Obtained, "");
            Assert.IsFalse(PrivacyRules.PersonalAds(OwnChoice.None, silent.values.personalAds, silent.applies), "no answer is never a yes");
        }

        [Test]
        public void TheKeyGoesOnlyIntoTheBuild()
        {
            string file = Path.Combine(Path.GetTempPath(), "fotj-max-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                Assert.IsNotNull(AdsBuild.WriteKey(file, "made-up-key"), "no settings file");
                Assert.IsFalse(File.Exists(file));
                File.WriteAllText(file, "{\"sdk_key\":\"\",\"render_outside_safe_area\":true}");
                StringAssert.Contains(AdsBuild.KeyVariable, AdsBuild.WriteKey(file, null));
                Assert.IsNull(AdsBuild.WriteKey(file, "made-up-key"));
                string text = File.ReadAllText(file);
                StringAssert.Contains("\"sdk_key\":\"made-up-key\"", text);
                StringAssert.Contains("\"render_outside_safe_area\":true", text);
            }
            finally { File.Delete(file); }
            Assert.That(AppLovinSettingsKey(), Is.Null.Or.Empty, "the key must not be in the project");
        }

        [Test]
        public void AppLovinsDetailedLogStaysOutOfBuilds()
        {
            string file = Path.Combine(Path.GetTempPath(), "fotj-max-" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                Assert.IsFalse(AdsBuild.QuietLog(file), "no manifest");
                File.WriteAllText(file, "<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\"><application>"
                    + "<meta-data android:name=\"applovin.sdk.verbose_logging\" android:value=\"True\" /><meta-data android:name=\"other\" android:value=\"1\" />"
                    + "</application></manifest>");
                Assert.IsTrue(AdsBuild.QuietLog(file));
                string text = File.ReadAllText(file);
                StringAssert.DoesNotContain("verbose_logging", text);
                StringAssert.Contains("\"other\"", text);
                Assert.IsFalse(AdsBuild.QuietLog(file), "nothing left to take out");
            }
            finally { File.Delete(file); }
        }

        // AppLovin's settings are found by name: the test assembly does not know the plugin
        static string AppLovinSettingsKey()
        {
            const string path = "Assets/MaxSdk/Resources/AppLovinSettings.asset";
            if (!File.Exists(path)) return null;
            string line = File.ReadLines(path).FirstOrDefault(l => l.TrimStart().StartsWith("sdkKey:"));
            return line?.Substring(line.IndexOf(':') + 1).Trim();
        }
    }
}
