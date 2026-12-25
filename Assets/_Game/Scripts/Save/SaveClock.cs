using System;
using System.Globalization;

namespace Game.Save
{
    /// <summary>
    /// A phone's date can be wrong for a while: set ahead by hand (some do it for another game), or a phone that has not
    /// been online yet. What is saved then lies in days and hours still to come, and as nothing is ever given twice, all
    /// that waits for a time would wait for that date: the farm's income, upgrades, the daily missions, the login reward.
    /// So once the date is right again the save goes back with it: the last day played counts as today, what happened
    /// last happened just now, and every timer has as long to run as it had when the game was last played. The hunter
    /// pass looks after its own season (Game.Economy.PassRules), since premium is paid for.
    /// </summary>
    public static class SaveClock
    {
        /// <summary>2026-12-25 (Unix seconds). The game is no older: an earlier date is itself wrong, as after a flat battery,
        /// and changes nothing.</summary>
        public const long GameBegan = 1798156800;

        /// <summary>Clocks are put right by seconds or minutes all the time.</summary>
        const long Slack = 3600;
        /// <summary>Days a journey west can take the phone's date back while its time is right.</summary>
        const int Journey = 2;

        delegate void OnTime(ref long utc);
        delegate void OnDay(ref int day);

        /// <summary>When things happened: never later than now, unless the clock was ahead.</summary>
        static void Happened(SaveData d, OnTime on)
        {
            on(ref d.savedUtc);
            on(ref d.farm.startedUtc); on(ref d.farm.countedToUtc); on(ref d.farm.woodFromUtc);
            on(ref d.farm.lastHuntWonUtc); on(ref d.farm.raidLoggedUtc);
            foreach (var b in d.farm.buildings) on(ref b.upgradeStartedUtc);
            foreach (var s in d.surveys) on(ref s.setUtc);
            on(ref d.trailCam.placedUtc);
            on(ref d.dog.arrivedUtc);
            on(ref d.workshop.craftStartUtc);
            on(ref d.store.starterFromUtc);
            on(ref d.ads.lastSeenUtc); on(ref d.ads.lastRewardedUtc); on(ref d.ads.lastBetweenUtc);
            on(ref d.notify.lastAskUtc);
        }

        /// <summary>When things will be over.</summary>
        static void Ends(SaveData d, OnTime on)
        {
            on(ref d.farm.trapUntilUtc);
            foreach (var b in d.farm.buildings) on(ref b.upgradeEndsUtc);
            on(ref d.trailCam.readyUtc);
            on(ref d.workshop.craftEndsUtc);
        }

        /// <summary>The local days something was done on (yyyymmdd).</summary>
        static void Days(SaveData d, OnDay on)
        {
            on(ref d.daily.day); on(ref d.daily.chestDay);
            on(ref d.login.startDay); on(ref d.login.lastDay);
            on(ref d.dailyHunt.lastWonDay);
            on(ref d.dog.firstDay);
            on(ref d.workshop.firstDay); on(ref d.workshop.buildDay);
            on(ref d.ads.day);
        }

        /// <summary>
        /// Puts a save right that was played with the clock ahead. <paramref name="today"/> is the phone's local day
        /// (yyyymmdd). True when it had to; <paramref name="hours"/> and <paramref name="days"/> are how far it went back.
        /// </summary>
        public static bool SetRight(SaveData d, int today, long now, out int hours, out int days)
        {
            hours = days = 0;
            if (now < GameBegan || !TryDate(today, out var date)) return false;

            long last = 0;
            Happened(d, (ref long t) => last = Math.Max(last, t));
            long ahead = last - now;
            if (ahead <= Slack) ahead = 0;

            var lastDay = date;
            Days(d, (ref int day) => { if (day > today && TryDate(day, out var x) && x > lastDay) lastDay = x; });
            int back = (lastDay - date).Days;
            if (ahead == 0 && back <= Journey) return false;

            if (ahead > 0)
            {
                OnTime goBack = (ref long t) => { if (t > now) t = Math.Max(1, t - ahead); };
                Happened(d, goBack);
                Ends(d, goBack);
            }
            if (back > 0)
                Days(d, (ref int day) => { if (day > today) day = TryDate(day, out var x) ? Key(x.AddDays(-back)) : today; });
            hours = (int)Math.Min(int.MaxValue, ahead / 3600);
            days = back;
            return true;
        }

        static int Key(DateTime d) => d.Year * 10000 + d.Month * 100 + d.Day;

        static bool TryDate(int day, out DateTime date) =>
            DateTime.TryParseExact(day.ToString(CultureInfo.InvariantCulture), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }
}
