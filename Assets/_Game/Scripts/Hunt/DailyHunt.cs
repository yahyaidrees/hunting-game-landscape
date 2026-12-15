using Game.Core.Analytics;
using Game.Economy;
using Game.Save;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// The daily hunt at run time (M4): today's plan, whether it is open and already won, its words filled in, and
    /// the win paid once a day with the weekly streak. The layout in the region scene is <see cref="DailyHuntLayout"/>.
    /// </summary>
    public static class DailyHunt
    {
        static DailyHuntConfig config;

        public static DailyHuntConfig Config
        {
            get
            {
                if (!config) config = Resources.Load<DailyHuntConfig>(DailyHuntConfig.ResourceName);
                return config;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => config = null;

        public static string HuntId => Config && Config.hunt ? Config.hunt.huntId : "";
        public static bool IsDaily(string huntId) => !string.IsNullOrEmpty(huntId) && huntId == HuntId;

        /// <summary>The story hunt that opens it has been won.</summary>
        public static bool Opens => Config && DailyHuntRules.Opens(SaveGame.Data, Config);
        public static bool WonToday => DailyHuntRules.WonOn(SaveGame.Data.dailyHunt, Daily.Today);
        /// <summary>The streak day the next win is (1..7).</summary>
        public static int StreakDay => DailyHuntRules.StreakDay(SaveGame.Data.dailyHunt);

        public static bool Today(out DailyHuntPlan plan) => DailyHuntRules.Plan(Config, SaveGame.Data, Daily.Today, out plan);

        public static DailyHuntConfig.Species SpeciesOf(DailyHuntPlan p) => Config.species[p.species];
        public static DailyHuntConfig.Pen PenOf(DailyHuntPlan p) => Config.pens[p.pen];

        public static string Fill(string s, DailyHuntPlan p) => DailyHuntRules.Fill(s, SpeciesOf(p), PenOf(p));

        /// <summary>A copy of the daily hunt's text with the day's predator, place and goals in it.</summary>
        public static HuntDefinition MakeHunt(DailyHuntPlan p)
        {
            var h = Object.Instantiate(Config.hunt);
            h.name = Config.hunt.name;
            var sp = SpeciesOf(p);
            string F(string s) => Fill(s, p);
            h.title = F(h.title); h.targetName = F(h.targetName); h.predator = sp.name; if (sp.icon) h.predatorIcon = sp.icon;
            h.summary = F(h.summary); h.briefing = F(h.briefing);
            h.investigateTitle = F(h.investigateTitle); h.investigateDetail = F(h.investigateDetail);
            h.trackTitle = F(h.trackTitle); h.trackDetail = F(h.trackDetail);
            h.stalkTitle = F(h.stalkTitle); h.stalkDetail = F(h.stalkDetail);
            h.followBloodTitle = F(h.followBloodTitle); h.followBloodDetail = F(h.followBloodDetail);
            h.cleanKillTitle = F(h.cleanKillTitle); h.cleanKillText = F(h.cleanKillText);
            h.killTitle = F(h.killTitle); h.killText = F(h.killText);
            h.escapedTitle = F(h.escapedTitle); h.escapedText = F(h.escapedText);
            h.goals = p.goals;
            h.rescueAfterKill = false;
            return h;
        }

        /// <summary>What a won daily hunt adds: nothing when its day was already paid.</summary>
        public struct WinBonus
        {
            public bool paid;
            public int streakDay, percent, gems;
        }

        /// <summary>Records the win for its day and works out the streak's bonus (the caller pays it).</summary>
        public static WinBonus Win(DailyHuntPlan p)
        {
            var b = new WinBonus();
            var h = SaveGame.Data.dailyHunt;
            b.paid = DailyHuntRules.Win(h, p.day, out b.streakDay);
            if (!b.paid) return b;
            b.percent = DailyHuntRules.StreakPercent(Config, b.streakDay);
            b.gems = DailyHuntRules.Gems(Config, b.streakDay);
            AnalyticsEvents.Log("daily_hunt_win", ("day", p.day), ("streak_day", b.streakDay), ("wins", h.wins),
                                ("species", SpeciesOf(p).name), ("pen", p.pen), ("dawn", p.dawn));
            return b;
        }
    }
}
