using System;
using Game.Save;

namespace Game.Economy
{
    /// <summary>
    /// The hunter pass's rules on a <see cref="PassData"/>, with no clock, wallet or Unity in them, so tests can play
    /// any number of seasons (<see cref="HunterPass"/> runs them on the real save, the phone's date and the wallet).
    /// Days are yyyymmdd, as in <see cref="DailyRules"/>.
    /// </summary>
    public static class PassRules
    {
        /// <summary>The steps taken are kept as the bits of an int.</summary>
        public const int MaxSteps = 31;

        // ---------- days ----------

        static DateTime Date(int day) => new DateTime(day / 10000, day / 100 % 100, day % 100);
        public static int AddDays(int day, int n) => DailyRules.DayKey(Date(day).AddDays(n));
        /// <summary>Days from one day to another (negative when it is earlier).</summary>
        public static int DaysBetween(int from, int to) => (Date(to) - Date(from)).Days;

        // ---------- seasons ----------

        /// <summary>
        /// Brings the pass to today: a season that is over is closed (<paramref name="ended"/>, whose untaken rewards are
        /// still to be paid) and, if one may, the next begins. True when a season began.
        /// </summary>
        public static bool Turn(PassData d, int today, int firstFarmDay, bool mayBegin, int days, int stepPoints, out PassSeasonData ended)
        {
            ended = null;
            LookAtTheClock(d, today, firstFarmDay);
            if (d.season.number > 0 && today > d.season.lastDay)
            {
                ended = d.before = d.season;
                d.season = new PassSeasonData();
            }
            if (d.season.number > 0 || !mayBegin) return false;
            d.season = new PassSeasonData
            {
                number = d.before.number + 1, firstDay = today, lastDay = AddDays(today, Math.Max(1, days) - 1), stepPoints = Math.Max(1, stepPoints),
            };
            if (d.premiumWaiting > 0) { d.premiumWaiting--; d.season.premium = true; }
            return true;
        }

        /// <summary>
        /// A phone's date can be wrong for a while, and premium is paid for. If this season began on a day that is still
        /// to come, the date was ahead then: the season cut short by it goes on, with what was earned and bought
        /// meanwhile, or, if that one is over by now, this one begins today. A day from before the player's last season
        /// (or first farm visit) is itself wrong: an empty battery sets a phone back by years. Then nothing changes
        /// until the date is right again.
        /// </summary>
        static void LookAtTheClock(PassData d, int today, int firstFarmDay)
        {
            var now = d.season;
            var before = d.before;
            const int flightWest = 2;   // days a journey can take a phone back
            if (now.number == 0 || DaysBetween(today, now.firstDay) <= flightWest) return;
            if (before.number > 0 && today >= before.firstDay && today <= before.lastDay)
            {
                before.points += now.points;
                if (now.premium) { if (before.premium) d.premiumWaiting++; else before.premium = true; }
                d.season = before;
                d.before = new PassSeasonData();
            }
            else if (today > (before.number > 0 ? before.lastDay : firstFarmDay))
            {
                int more = DaysBetween(now.firstDay, now.lastDay);
                now.firstDay = today;
                now.lastDay = AddDays(today, more);
            }
        }

        // ---------- steps (counted from 0; the first is open from the season's start) ----------

        /// <summary>How many steps the points have reached.</summary>
        public static int Reached(PassSeasonData s, int steps) => s.number == 0 ? 0 : Math.Min(steps, 1 + s.points / Math.Max(1, s.stepPoints));

        public static bool Taken(PassSeasonData s, int step, bool premium) => ((premium ? s.premiumTaken : s.freeTaken) & (1 << step)) != 0;

        public static bool CanTake(PassSeasonData s, int step, bool premium, int steps) =>
            step >= 0 && step < Reached(s, steps) && (!premium || s.premium) && !Taken(s, step, premium);

        /// <summary>Marks a step's reward as taken. False when it cannot be.</summary>
        public static bool Take(PassSeasonData s, int step, bool premium, int steps)
        {
            if (!CanTake(s, step, premium, steps)) return false;
            if (premium) s.premiumTaken |= 1 << step; else s.freeTaken |= 1 << step;
            return true;
        }

        /// <summary>Rewards that can be taken now.</summary>
        public static int Waiting(PassSeasonData s, int steps)
        {
            int n = 0;
            for (int i = 0; i < Reached(s, steps); i++)
            {
                if (CanTake(s, i, false, steps)) n++;
                if (CanTake(s, i, true, steps)) n++;
            }
            return n;
        }
    }
}
