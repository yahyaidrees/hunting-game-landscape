using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Game.Cloud;
using Game.Core.Consent;
using Game.Editor;
using Game.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>The cloud save in the game (Phase 2 plan, M6): when it may start, when it asks, and what goes into a build.
    /// What it does with the farms is in <see cref="CloudSyncTests"/> and <see cref="SaveJoinTests"/>.</summary>
    public sealed class CloudSaveTests
    {
        const long Day = 86400;

        sealed class NoPrefs : IPrefsReader
        {
            public bool HasKey(string key) => false;
            public int GetInt(string key, int fallback) => fallback;
        }

        string dir;
        bool europe;
        StandInCloud.Server server;
        StandInCloud.Phone service;
        readonly List<bool> joined = new List<bool>();

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "fotj-cloud-tests-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            europe = false;
            server = new StandInCloud.Server();
            service = new StandInCloud.Phone();
            joined.Clear();
            Privacy.UseMemory(true);
            Privacy.RegionOverride = () => europe;
            NewApp();
        }

        [TearDown]
        public void TearDown()
        {
            CloudSave.UseService(null);
            CloudSave.Joined -= joined.Add;
            CloudSave.MayReplace = null;
            SaveGame.UsePath(null);
            Privacy.UseMemory(false);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        /// <summary>The app starts on this phone, with the save and the notes that are on its disk.</summary>
        void NewApp()
        {
            CloudSave.UseService(null);
            CloudSave.Joined -= joined.Add;
            SaveGame.UsePath(Path.Combine(dir, SaveGame.FileName));
            SaveGame.Load(new NoPrefs());
            CloudSave.UseService(new StandInCloud(server, service));
            CloudSave.Joined += joined.Add;
            CloudSave.MayReplace = () => true;
        }

        static void Play(int hunts)
        {
            for (int i = 1; i <= hunts; i++) SaveGame.Data.MarkHuntDone($"R01_H{i:00}");
            SaveGame.Data.farm.started = true;
            SaveGame.Data.wallet.coins += 100 * hunts;
            SaveGame.Save();
        }

        string InCloud => server.Of(service.account).text;

        // ---------- when it may start ----------

        [Test]
        public void ASignedInPlayersFarmIsStoredWithoutAsking_AndToldOnce()
        {
            Play(3);
            CloudSave.StartQuietly();
            Assert.AreEqual(CloudState.On, CloudSave.State);
            Assert.AreNotEqual("", InCloud);
            Assert.IsTrue(CloudSave.ToTell);
            CloudSave.Told();
            NewApp();
            CloudSave.StartQuietly();
            Assert.AreEqual(CloudState.On, CloudSave.State);
            Assert.IsFalse(CloudSave.ToTell, "told once, not at every start");
        }

        [Test]
        public void WherePlayersMustBeAsked_NothingStartsBeforeTheTap()
        {
            europe = true;
            Assert.IsFalse(CloudSave.MayRestore, "not even on a new phone");
            Play(3);
            CloudSave.StartQuietly();
            CloudSave.FarmOpened();
            CloudSave.Tick();
            Assert.AreEqual(CloudState.Off, CloudSave.State);
            Assert.AreEqual("", InCloud);
            Assert.IsTrue(CloudSave.ShouldAsk);

            CloudSave.Connect();
            Assert.AreEqual(CloudState.On, CloudSave.State);
            Assert.AreNotEqual("", InCloud);
            Assert.IsFalse(CloudSave.ToTell, "whoever tapped for it knows");
            NewApp();
            CloudSave.StartQuietly();
            Assert.AreEqual(CloudState.On, CloudSave.State, "the yes is remembered on this phone");
        }

        [Test]
        public void TheOneQuietTryWaitsForAConnection()
        {
            service.online = false;
            Assert.IsFalse(CloudSave.MayRestore, "a new phone does not wait for a farm that cannot come");
            Play(3);
            CloudSave.FarmOpened();
            CloudSave.Tick();
            Assert.AreEqual(CloudState.Off, CloudSave.State);
            Assert.AreEqual("", CloudSave.Problem);
            Assert.IsFalse(CloudSave.ShouldAsk, "nobody is asked for something that would fail now");
            Assert.IsTrue(CloudSave.Settled, "the shop does not wait");
            service.online = true;
            CloudSave.Tick();
            Assert.AreEqual(CloudState.On, CloudSave.State);
            Assert.AreNotEqual("", InCloud);
        }

        [Test]
        public void TurnedOffItStaysOff()
        {
            Play(3);
            CloudSave.StartQuietly();
            CloudSave.TurnOff();
            string there = InCloud;
            NewApp();
            CloudSave.FarmOpened();
            Assert.AreEqual(CloudState.Off, CloudSave.State);
            Assert.IsFalse(CloudSave.ShouldAsk, "the player has answered");
            Assert.AreEqual(there, InCloud, "what is stored stays the player's");
        }

        [Test]
        public void ClosingTheServicesWindowIsNoYes()
        {
            europe = true;
            service.signedIn = service.online = false;   // the sign-in does not come about
            Play(3);
            CloudSave.Connect();
            Assert.AreEqual(CloudState.Off, CloudSave.State);
            service.signedIn = service.online = true;
            NewApp();
            CloudSave.StartQuietly();
            Assert.AreEqual(CloudState.Off, CloudSave.State);
        }

        [Test]
        public void ANewPhoneGetsTheFarmBack()
        {
            Play(3);
            CloudSave.StartQuietly();
            var stored = service;
            Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            service = new StandInCloud.Phone { account = stored.account };
            NewApp();
            Assert.IsTrue(CloudSave.MayRestore);
            CloudSave.StartQuietly();
            Assert.AreEqual(3, SaveGame.Data.huntsDone.Count);
            CollectionAssert.AreEqual(new[] { true }, joined);
            Assert.IsFalse(CloudSave.MayRestore, "it has a farm now");
        }

        [Test]
        public void WithoutAServiceNothingShows()
        {
            CloudSave.UseService(null);
            Play(3);
            Assert.IsFalse(CloudSave.Present);
            Assert.IsFalse(CloudSave.ShouldAsk);
            Assert.IsTrue(CloudSave.Settled, "the shop does not wait");
            CloudSave.Connect(); CloudSave.StoreNow(); CloudSave.TurnOff(); CloudSave.FarmOpened(); CloudSave.Tick();
            Assert.AreEqual(CloudState.Off, CloudSave.State);
        }

        // ---------- the question ----------

        [Test]
        public void TheQuestionComesAfterTwoHunts_AndOnceMoreAWeekLater()
        {
            bool Ask(CloudNotes n, int hunts, long now) => CloudRules.ShouldAsk(n, hunts, now, 2, 7, 2);
            var notes = new CloudNotes();
            Assert.IsFalse(Ask(notes, 1, 100 * Day));
            Assert.IsTrue(Ask(notes, 2, 100 * Day));
            notes.asks = 1; notes.lastAskUtc = 100 * Day;
            Assert.IsFalse(Ask(notes, 5, 106 * Day));
            Assert.IsTrue(Ask(notes, 5, 107 * Day));
            Assert.IsTrue(Ask(notes, 5, 50 * Day), "the phone's date was wrong when it was asked");
            notes.asks = 2; notes.lastAskUtc = 107 * Day;
            Assert.IsFalse(Ask(notes, 9, 300 * Day), "twice is enough");
            Assert.IsFalse(Ask(new CloudNotes { choice = 1 }, 5, 100 * Day));
            Assert.IsFalse(Ask(new CloudNotes { choice = 2 }, 5, 100 * Day));
            Assert.IsFalse(CloudRules.ShouldAsk(new CloudNotes(), 9, 100 * Day, 0, 7, 2), "switched off from outside");
        }

        // ---------- the build ----------

        [TestCase("123456789012", true)]
        [TestCase("", false)]
        [TestCase(null, false)]
        [TestCase("12345", false)]
        [TestCase("1234567 ", false)]
        [TestCase("12345678a", false)]
        [TestCase("１２３４５６７８", false)]
        public void OnlyTheGamesNumberCounts(string id, bool good) => Assert.AreEqual(good, CloudConfig.IsNumber(id));

        static readonly XNamespace android = "http://schemas.android.com/apk/res/android", tools = "http://schemas.android.com/tools";

        string Write(string file, string text)
        {
            string path = Path.Combine(dir, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
            return path;
        }

        [Test]
        public void GooglesOwnEarlyStartIsTakenOut()
        {
            string launcher = Write("launcher.xml", "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\"><application android:label=\"@string/app_name\"><provider android:name=\"other.Provider\" /></application></manifest>");
            CloudBuild.Quiet(launcher);
            CloudBuild.Quiet(launcher);   // twice is no harm
            var app = XDocument.Load(launcher).Root.Element("application");
            Assert.AreEqual("@string/app_name", (string)app.Attribute(android + "label"));
            var google = app.Elements("provider").Where(p => ((string)p.Attribute(android + "name")).Contains("PlayGamesInitProvider")).ToList();
            Assert.AreEqual(1, google.Count);
            Assert.AreEqual("remove", (string)google[0].Attribute(tools + "node"));
            Assert.AreEqual(2, app.Elements("provider").Count(), "nobody else's is touched");
        }

        [Test]
        public void TheGamesNumberGoesIntoTheBuild()
        {
            string library = Path.Combine(dir, "unityLibrary");
            string manifest = Write("unityLibrary/src/main/AndroidManifest.xml", "<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\"><application /></manifest>");
            CloudBuild.WriteId(library, "111111111111");
            CloudBuild.WriteId(library, "123456789012");
            var texts = XDocument.Load(Path.Combine(library, "src/main/res/values/play_games.xml")).Root.Elements("string").ToList();
            Assert.AreEqual(1, texts.Count);
            Assert.AreEqual("123456789012", texts[0].Value);
            var meta = XDocument.Load(manifest).Root.Element("application").Elements("meta-data")
                .ToDictionary(m => (string)m.Attribute(android + "name"), m => (string)m.Attribute(android + "value"));
            Assert.AreEqual("@string/" + (string)texts[0].Attribute("name"), meta["com.google.android.gms.games.APP_ID"]);
            Assert.AreEqual("true", meta["com.google.android.gms.games.SUPPRESS_GAME_PROFILE_CREATION"]);
        }
    }
}
