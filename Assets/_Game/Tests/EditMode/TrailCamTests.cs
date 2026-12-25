using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Economy;
using Game.Hunt;
using Game.Save;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The trail camera's rules (M4): one camera out at a time, its photos after the wait, what they pay, the album.</summary>
    public sealed class TrailCamTests
    {
        const long Now = 1765800000;

        static TrailCamConfig Config(int albumMax = 24)
        {
            var c = ScriptableObject.CreateInstance<TrailCamConfig>();
            c.albumMax = albumMax;
            return c;
        }

        static List<TrailPhoto> Roll(string tag, int n = 3) =>
            Enumerable.Range(0, n).Select(i => new TrailPhoto { file = $"{tag}_{i}.jpg", species = "Wolf", minute = 120 + i }).ToList();

        [Test]
        public void OnlyOneCameraIsOutAtATime()
        {
            var d = new TrailCamData();
            var c = Config();
            Assert.IsTrue(TrailCamRules.Place(d, c, Now, "The goat pen", "R01_H01", Roll("a")));
            Assert.IsFalse(TrailCamRules.Place(d, c, Now + 10, "Elsewhere", "R01_H02", Roll("b")));
            Assert.AreEqual("The goat pen", d.place);
            Assert.AreEqual("a_0.jpg", d.roll[0].file);
            Assert.AreEqual(1, d.rolls);
            Assert.IsFalse(TrailCamRules.Place(new TrailCamData(), c, Now, "x", "y", new List<TrailPhoto>()), "no photos, no camera");
        }

        [Test]
        public void ThePhotosAreReadyAfterTheWait()
        {
            var d = new TrailCamData();
            var c = Config();
            TrailCamRules.Place(d, c, Now, "p", "h", Roll("a"));
            long wait = (long)(c.hoursToPhotos * 3600f);
            Assert.IsFalse(TrailCamRules.Ready(d, Now + wait - 1));
            Assert.AreEqual(1, TrailCamRules.SecondsLeft(d, Now + wait - 1));
            Assert.IsTrue(TrailCamRules.Ready(d, Now + wait));
            Assert.AreEqual(0, TrailCamRules.SecondsLeft(d, Now + wait + 50));
            Assert.IsFalse(TrailCamRules.Collect(d, c, Now + wait - 1, out _, out _, out _, out _), "not before they are ready");
            Assert.IsTrue(d.placed);
        }

        [Test]
        public void CollectingPaysPerPhotoFillsTheAlbumAndFreesTheCamera()
        {
            var d = new TrailCamData();
            var c = Config();
            TrailCamRules.Place(d, c, Now, "p", "h", Roll("a"));
            long later = Now + 5 * 3600;
            Assert.IsTrue(TrailCamRules.Collect(d, c, later, out int coins, out int xp, out var got, out var dropped));
            Assert.AreEqual(3 * c.coinsPerPhoto, coins);
            Assert.AreEqual(3 * c.xpPerPhoto, xp);
            Assert.AreEqual(3, got.Count);
            Assert.AreEqual(0, dropped.Count);
            Assert.AreEqual(3, d.album.Count);
            Assert.AreEqual(0, d.roll.Count);
            Assert.IsFalse(d.placed);
            Assert.IsFalse(TrailCamRules.Collect(d, c, later, out _, out _, out _, out _), "paid once");
            Assert.IsTrue(TrailCamRules.Place(d, c, later, "p2", "h2", Roll("b")), "the camera can go out again");
        }

        [Test]
        public void TheAlbumKeepsTheNewestAndDropsTheOldestFiles()
        {
            var d = new TrailCamData();
            var c = Config(albumMax: 4);
            TrailCamRules.Place(d, c, Now, "p", "h", Roll("a"));
            TrailCamRules.Collect(d, c, Now + 99999, out _, out _, out _, out _);
            TrailCamRules.Place(d, c, Now + 99999, "p", "h", Roll("b"));
            TrailCamRules.Collect(d, c, Now + 199999, out _, out _, out _, out var dropped);
            Assert.AreEqual(4, d.album.Count);
            CollectionAssert.AreEqual(new[] { "b_0.jpg", "b_1.jpg", "b_2.jpg", "a_0.jpg" }, d.album.Select(p => p.file).ToArray());
            CollectionAssert.AreEquivalent(new[] { "a_1.jpg", "a_2.jpg" }, dropped);
        }

        [Test]
        public void PhotoTimesAreInTheNightAndInOrder()
        {
            var c = Config();
            for (ulong seed = 1; seed < 200; seed++)
            {
                var t = TrailCamRules.Times(c, seed * 7919UL, 3);
                Assert.AreEqual(3, t.Length);
                foreach (int m in t) Assert.IsTrue(m >= c.nightFromMinute || m < c.nightToMinute, $"{TrailCamRules.Stamp(m)} is not at night");
                // in the night's order: the minutes after 21:00 come before those after midnight
                int Night(int m) => (m - c.nightFromMinute + 1440) % 1440;
                Assert.IsTrue(Night(t[0]) <= Night(t[1]) && Night(t[1]) <= Night(t[2]));
            }
            CollectionAssert.AreEqual(TrailCamRules.Times(c, 42, 3), TrailCamRules.Times(c, 42, 3), "the same seed, the same night");
        }

        [Test]
        public void StampsReadLikeACameraClock()
        {
            Assert.AreEqual("02:14", TrailCamRules.Stamp(2 * 60 + 14));
            Assert.AreEqual("21:00", TrailCamRules.Stamp(21 * 60));
            Assert.AreEqual("00:05", TrailCamRules.Stamp(1440 + 5));
        }

        [Test]
        public void VisitorsAreMostlyTheNextHuntsPredator()
        {
            CollectionAssert.AreEqual(new[] { "Fox", "Jackal", "Fox" }, TrailCamRules.Visitors(3, "Fox", "Jackal"));
            CollectionAssert.AreEqual(new[] { "Wolf", "Wolf", "Wolf" }, TrailCamRules.Visitors(3, "Wolf", "Wolf"));
            CollectionAssert.AreEqual(new[] { "Wolf", "Wolf", "Wolf" }, TrailCamRules.Visitors(3, "Wolf", null));
            CollectionAssert.AreEqual(new[] { "Jackal", "Jackal", "Jackal" }, TrailCamRules.Visitors(3, null, "Jackal"), "all hunts won: tomorrow's prowler");
        }

        [Test]
        public void TheDayAfterIsTheNextCalendarDay()
        {
            int day = DailyRules.DayKey(new System.DateTime(2026, 12, 31));
            Assert.AreEqual(DailyRules.DayKey(new System.DateTime(2027, 1, 1)), DailyHuntRules.DayAfter(day));
            Assert.AreEqual(day, DailyHuntRules.DayBefore(DailyHuntRules.DayAfter(day)));
        }

        [Test]
        public void PhotosOnThePlayersOtherPhoneArePaidButNotKept()
        {
            string dir = Path.Combine(Path.GetTempPath(), "fotj-camera-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveGame.UsePath(Path.Combine(dir, SaveGame.FileName));
            TrailCam.ClockOverride = () => Now + 99999;
            try
            {
                SaveGame.Data.wallet = new WalletData();
                var cam = SaveGame.Data.trailCam = new TrailCamData();
                cam.album.Add(new TrailPhoto { file = "old.jpg", species = "Fox", minute = 5 });   // kept before: a lost file stays a dark frame
                TrailCamRules.Place(cam, TrailCam.Config, Now, "The goat pen", "R01_H02", Roll("a"));
                Assert.IsTrue(TrailCam.WritePhoto("a_1.jpg", new byte[] { 1, 2, 3 }), "one of the three was taken here");
                Assert.IsTrue(TrailCam.PhotoPath("a_1.jpg").StartsWith(dir), "the photos lie beside the save");

                Assert.IsTrue(TrailCam.Collect(out int coins, out _));

                Assert.AreEqual(3 * TrailCam.Config.coinsPerPhoto, coins);
                Assert.AreEqual(coins, Wallet.Get(Currency.Coins));
                CollectionAssert.AreEqual(new[] { "a_1.jpg", "old.jpg" }, cam.album.Select(p => p.file).ToArray());
                Assert.IsFalse(TrailCam.Placed);
            }
            finally
            {
                TrailCam.ClockOverride = null;
                SaveGame.UsePath(null);
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void AnOldSaveHasNoCameraOut()
        {
            var d = JsonUtility.FromJson<SaveData>("{\"version\":2,\"hunterXp\":300}");
            Assert.IsNotNull(d.trailCam);
            Assert.IsFalse(d.trailCam.placed);
            Assert.IsNotNull(d.trailCam.roll);
            Assert.IsNotNull(d.trailCam.album);
            Assert.AreEqual(0, d.trailCam.album.Count);
        }
    }
}
