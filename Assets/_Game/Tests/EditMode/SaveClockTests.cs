using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.Ads;
using Game.Economy;
using Game.Farm;
using Game.Hunt;
using Game.Save;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests
{
    /// <summary>A phone whose date was ahead for a while, and is right again: nothing stays locked until that date.</summary>
    public sealed class SaveClockTests
    {
        const long Hour = 3600, Day = 86400;
        /// <summary>A morning after the game began (2027-03-10, 10:00 UTC).</summary>
        static readonly DateTime Morning = new DateTime(2027, 3, 10, 10, 0, 0, DateTimeKind.Utc);
        static readonly long Now = new DateTimeOffset(Morning).ToUnixTimeSeconds();
        static int Key(int days) => DailyRules.DayKey(Morning.AddDays(days));

        FarmCatalog catalog;
        FarmTuning tuning;

        [SetUp]
        public void SetUp()
        {
            catalog = ScriptableObject.CreateInstance<FarmCatalog>();
            var pen = ScriptableObject.CreateInstance<BuildingDefinition>();
            pen.id = "goat_pen"; pen.kind = BuildingKind.Livestock;
            pen.levels = Enumerable.Range(0, 5).Select(i => new BuildingLevel { animals = 3 + i, incomePerHour = 60 }).ToArray();
            var fences = ScriptableObject.CreateInstance<BuildingDefinition>();
            fences.id = "fences"; fences.kind = BuildingKind.Defence;
            fences.levels = new[] { new BuildingLevel(), new BuildingLevel() };
            catalog.buildings = new List<BuildingDefinition> { pen, fences };
            tuning = Game.Farm.Farm.Tuning;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var b in catalog.buildings) Object.DestroyImmediate(b);
            Object.DestroyImmediate(catalog);
        }

        /// <summary>A farm three days old, last played an hour ago.</summary>
        SaveData Farm()
        {
            var d = new SaveData { createdUtc = Now - 3 * Day, savedUtc = Now - Hour };
            FarmRules.Setup(d.farm, catalog, Now - 3 * Day);
            FarmRules.BeginWoodpile(d.farm, tuning, Now - 3 * Day);
            d.login.startDay = d.dog.firstDay = d.workshop.firstDay = Key(-3);
            d.login.lastDay = d.dailyHunt.lastWonDay = Key(-1);
            d.login.claimed = 2;
            d.workshop.buildDay = Key(-2);
            d.dog.arrived = true;
            d.dog.arrivedUtc = Now - 2 * Day;
            d.farm.lastHuntWonUtc = Now - 2 * Hour;
            d.farm.countedToUtc = d.ads.lastSeenUtc = Now - Hour;
            d.daily.day = d.daily.chestDay = d.ads.day = Key(0);
            return d;
        }

        static string Json(SaveData d) => JsonUtility.ToJson(d, true);
        static bool SetRight(SaveData d, int day, long now) => SaveClock.SetRight(d, day, now, out _, out _);

        /// <summary>A visit to the farm: income, a won hunt, the day's reward, chest and missions, an upgrade, a craft and the camera.</summary>
        void Visit(SaveData d, int day, long now)
        {
            FarmRules.Advance(d.farm, catalog, tuning, now);
            d.farm.stored = 0;   // collected
            d.farm.lastHuntWonUtc = now;
            DailyRules.StartDay(d.daily, day, 7, DailyConfig.DefaultMissions());
            Assert.IsTrue(DailyRules.OpenChest(d.daily, day, 7, default, out _));
            Assert.IsTrue(LoginRules.Claim(d.login, day, ScriptableObject.CreateInstance<LoginConfig>(), _ => false, out _, out _));
            d.dailyHunt.lastWonDay = day;
            AdRules.StartDay(d.ads, day);
            d.ads.lastSeenUtc = now;
            var pen = d.farm.Find("goat_pen");
            pen.upgradeStartedUtc = now; pen.upgradeEndsUtc = now + 5 * Hour;
            d.workshop.crafting = "scope_6x"; d.workshop.craftStartUtc = now; d.workshop.craftEndsUtc = now + 8 * Hour;
            d.trailCam.placed = true; d.trailCam.placedUtc = now; d.trailCam.readyUtc = now + 6 * Hour;
            d.farm.trapUntilUtc = now + 24 * Hour;
            d.savedUtc = now;
        }

        [Test]
        public void ARightClockChangesNothing()
        {
            var d = Farm();
            string before = Json(d);
            Assert.IsFalse(SetRight(d, Key(0), Now));
            Visit(d, Key(1), Now + Day);
            string visited = Json(d);
            Assert.IsFalse(SetRight(d, Key(1), Now + Day + 60), "timers that still run are no sign of a wrong clock");
            Assert.IsFalse(SetRight(d, Key(30), Now + 30 * Day), "nor is a long time away");
            Assert.AreEqual(visited, Json(d));
            Assert.AreNotEqual(before, visited);
        }

        [Test]
        public void AVisitAYearAheadLocksNothing()
        {
            var d = Farm();
            Visit(d, Key(365), Now + 365 * Day);
            Assert.IsFalse(LoginRules.Ready(d.login, Key(1)), "the fault: locked for a year");

            // the date is right again, a quarter of an hour later
            long now = Now + 900;
            Assert.IsTrue(SaveClock.SetRight(d, Key(0), now, out int hours, out int days));
            Assert.AreEqual(365, days);
            Assert.AreEqual(365 * 24, hours, 1);

            // what was done on the wrong day counts as done today
            Assert.AreEqual(Key(0), d.daily.day);
            Assert.IsFalse(DailyRules.ChestReady(d.daily, Key(0)));
            Assert.IsFalse(LoginRules.Ready(d.login, Key(0)));
            Assert.IsTrue(DailyHuntRules.WonOn(d.dailyHunt, Key(0)));
            // and tomorrow is a day like any other
            Assert.IsTrue(DailyRules.ChestReady(d.daily, Key(1)));
            Assert.IsTrue(LoginRules.Ready(d.login, Key(1)));
            Assert.IsTrue(DailyRules.StartDay(d.daily, Key(1), 7, DailyConfig.DefaultMissions()));
            Assert.IsTrue(AdRules.StartDay(d.ads, Key(1)));
            Assert.AreEqual(3, d.login.claimed, "the ladder goes on where it was");

            // the timers have as long to run as they had
            Assert.AreEqual(5 * Hour, FarmRules.SecondsLeft(d.farm.Find("goat_pen"), now));
            Assert.AreEqual(8 * Hour, WorkshopRules.SecondsLeft(d.workshop, now));
            Assert.AreEqual(6 * Hour, TrailCamRules.SecondsLeft(d.trailCam, now));
            Assert.AreEqual(now + 24 * Hour, d.farm.trapUntilUtc);
            Assert.AreEqual(now, d.farm.lastHuntWonUtc);

            // the animals earn again from now on, and nothing for the time between
            Assert.AreEqual(0, d.farm.stored, 1e-6);
            FarmRules.Advance(d.farm, catalog, tuning, now + Hour);
            Assert.AreEqual(60, d.farm.stored, 1e-3);

            // what lies before the visit stayed where it was
            Assert.AreEqual(Key(-3), d.login.startDay);
            Assert.AreEqual(Key(-2), d.workshop.buildDay);
            Assert.AreEqual(Now - 2 * Day, d.dog.arrivedUtc);
            Assert.AreEqual(Now - 3 * Day, d.createdUtc);
            Assert.IsFalse(SetRight(d, Key(0), now + 1), "once is enough");
        }

        /// <summary>A phone that had the wrong date from the start: the player's first days keep their distance.</summary>
        [Test]
        public void TheFirstDaysOnAWrongDateAreKept()
        {
            var d = Farm();
            Shift(d, 400);
            Visit(d, Key(401), Now + 401 * Day);
            Assert.IsTrue(SetRight(d, Key(0), Now));
            Assert.AreEqual(Key(0), d.daily.day);
            Assert.AreEqual(Key(-4), d.login.startDay, "four days before the last one played");
            Assert.AreEqual(Key(-4), d.dog.firstDay);
            Assert.IsTrue(WorkshopRules.Built(d.workshop, Key(0)), "the workshop stays up");
            Assert.LessOrEqual(d.farm.startedUtc, Now - 4 * Day);
            Assert.AreEqual(4, LegendClues.DayNumber(d.login.startDay, Key(0)));

            // the pass's season, begun in those days, runs from today
            var pass = new PassData();
            Assert.IsTrue(PassRules.Turn(pass, Key(401), Key(397), true, 28, 100, out _));
            PassRules.Turn(pass, Key(0), d.login.startDay, true, 28, 100, out var ended);
            Assert.IsNull(ended);
            Assert.AreEqual(1, pass.season.number);
            Assert.AreEqual(Key(27), pass.season.lastDay);
        }

        static void Shift(SaveData d, int days)
        {
            foreach (var m in Moments(d))
                if (m.Value != 0) m.Value = m.isDay ? PassRules.AddDays((int)m.Value, days) : m.Value + days * Day;
        }

        [Test]
        public void SomeHoursAheadAreSetRightToo()
        {
            var d = Farm();
            Visit(d, Key(1), Now + 18 * Hour);   // the hour was wrong, and with it, past midnight, the day
            Assert.IsTrue(SaveClock.SetRight(d, Key(0), Now, out int hours, out int days));
            Assert.AreEqual(18, hours);
            Assert.AreEqual(1, days);
            Assert.AreEqual(Key(0), d.daily.day);
            Assert.AreEqual(Now, d.farm.countedToUtc);
            Assert.AreEqual(5 * Hour, FarmRules.SecondsLeft(d.farm.Find("goat_pen"), Now));
        }

        [Test]
        public void AFlatBatteryChangesNothing()
        {
            var d = Farm();
            string before = Json(d);
            Assert.IsFalse(SetRight(d, 20150101, new DateTimeOffset(2015, 1, 1, 0, 5, 0, TimeSpan.Zero).ToUnixTimeSeconds()));
            Assert.IsFalse(SetRight(d, 19700101, 300));
            Assert.AreEqual(before, Json(d));
        }

        [Test]
        public void AJourneyWestOrAFewMinutesChangeNothing()
        {
            var d = Farm();
            string before = Json(d);
            Assert.IsFalse(SetRight(d, Key(-1), Now), "over the date line: yesterday again, at the right time");
            Assert.IsFalse(SetRight(d, Key(0), Now - Hour - 20 * 60), "the clock was twenty minutes fast");
            Assert.AreEqual(before, Json(d));
        }

        [Test]
        public void ADayThatIsNoneDoesNotStopTheGame()
        {
            var d = Farm();
            d.daily.day = 99999999;
            d.login.lastDay = 20279999;
            Assert.IsFalse(SetRight(d, Key(0), Now), "nothing to measure by");
            d.savedUtc = Now + 10 * Day;
            d.ads.day = Key(10);
            Assert.IsTrue(SetRight(d, Key(0), Now));
            Assert.AreEqual(Key(0), d.daily.day);
            Assert.AreEqual(Key(0), d.login.lastDay);
        }

        // ---------- every part of the save ----------

        /// <summary>Kept as they are: what a new farm was made at (its luck comes from it), the pass (it looks after itself),
        /// the cloud's notes, and the notices (taken back at every return to the game).</summary>
        static readonly string[] leftAlone =
        {
            "createdUtc", "pass.season.firstDay", "pass.season.lastDay", "pass.before.firstDay", "pass.before.lastDay", "notify.sentUtc", "notify.plannedUtc",
            "cloud.marks.passFirstDay",
        };

        sealed class Moment
        {
            public string at;
            public bool isDay;
            public object owner;
            public FieldInfo field;
            public long Value
            {
                get => Convert.ToInt64(field.GetValue(owner));
                set => field.SetValue(owner, isDay ? (object)(int)value : value);
            }
        }

        /// <summary>Every day and time in the save: the fields called "day", "…Day" or "…Utc".</summary>
        static List<Moment> Moments(object o, string at = "", List<Moment> into = null)
        {
            into ??= new List<Moment>();
            foreach (var f in o.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                string path = at + f.Name;
                if (leftAlone.Contains(path)) continue;
                bool isDay = f.Name == "day" || f.Name.EndsWith("Day", StringComparison.Ordinal);
                if (f.FieldType == typeof(int) ? isDay : f.Name.EndsWith("Utc", StringComparison.Ordinal))
                {
                    Assert.That(f.FieldType == typeof(int) || f.FieldType == typeof(long), path + ": SaveClock must know what to do with it");
                    into.Add(new Moment { at = path, isDay = isDay, owner = o, field = f });
                    continue;
                }
                var value = f.GetValue(o);
                if (value is IList list) { foreach (var item in list) if (Ours(item)) Moments(item, path + ".", into); }
                else if (Ours(value)) Moments(value, path + ".", into);
            }
            return into;
        }

        static bool Ours(object o) => o != null && o.GetType().IsClass && o.GetType().Namespace == "Game.Save";

        /// <summary>A new day or time in the save must be known to SaveClock (or, with a reason, be left alone above).</summary>
        [Test]
        public void EveryDayAndTimeOfTheSaveGoesBack()
        {
            var d = Farm();
            d.surveys.Add(new HuntSurveyData { huntId = "R01_H06" });
            var all = Moments(d);
            Assert.That(all.Count(m => m.isDay), Is.GreaterThanOrEqualTo(9), string.Join(", ", all.Select(m => m.at)));
            Assert.That(all.Count(m => !m.isDay), Is.GreaterThanOrEqualTo(20), string.Join(", ", all.Select(m => m.at)));
            foreach (var m in all) m.Value = m.isDay ? Key(500) : Now + 500 * Day;
            Assert.IsTrue(SetRight(d, Key(0), Now));
            foreach (var m in all) Assert.AreEqual(m.isDay ? Key(0) : Now, m.Value, m.at);
        }

        // ---------- in the running game ----------

        [Test]
        public void TheFarmAsksAndSavesIt()
        {
            string dir = Path.Combine(Path.GetTempPath(), "fotj-clock-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            int told = 0;
            Action count = () => told++;
            Daily.Changed += count;
            try
            {
                SaveGame.UsePath(Path.Combine(dir, SaveGame.FileName));
                SaveGame.Replace(new SaveData());
                var d = SaveGame.Data;
                Daily.CheckClock();
                Assert.AreEqual(0, told, "a right clock");

                Daily.ClockOverride = () => DateTime.Now.AddDays(90);
                Login.Begin();
                Daily.Refresh();
                d.farm.started = true;
                d.farm.countedToUtc = SaveGame.Now + 90 * Day;
                Daily.ClockOverride = null;
                told = 0;
                Daily.CheckClock();
                Assert.AreEqual(1, told);
                Assert.AreEqual(Daily.Today, SaveGame.Data.daily.day);
                Assert.AreEqual(Daily.Today, SaveGame.Data.login.startDay);
                Assert.LessOrEqual(SaveGame.Data.farm.countedToUtc, SaveGame.Now);
                Daily.CheckClock();
                Assert.AreEqual(1, told);
            }
            finally
            {
                Daily.ClockOverride = null;
                Daily.Changed -= count;
                SaveGame.UsePath(null);
                Directory.Delete(dir, true);
            }
        }
    }
}
