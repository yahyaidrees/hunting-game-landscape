using System;
using Game.Save;

namespace Game.Ads
{
    /// <summary>Why no ad shows between two hunts.</summary>
    public enum BetweenBlock
    {
        None,
        /// <summary>Switched off for everyone (Remote Config).</summary>
        Off,
        /// <summary>The player bought them off.</summary>
        Bought,
        /// <summary>The first visit, or not enough play yet.</summary>
        NewPlayer,
        /// <summary>The hunt was lost, was the tutorial, or did not end in a result.</summary>
        NotHere,
        /// <summary>An ad was watched for a reward a moment ago.</summary>
        AfterReward,
        /// <summary>The last one was a moment ago.</summary>
        TooSoon,
        DayFull,
    }

    /// <summary>The values <see cref="AdRules.Between"/> works with (the config's, tuned from Remote Config).</summary>
    public struct BetweenTuning
    {
        public bool on, afterLoss;
        public int fromSession, gapSeconds, afterRewardSeconds, perDay;
        public double afterPlaySeconds;
    }

    /// <summary>The end of a hunt, where an ad may show on the way out.</summary>
    public struct HuntBreak
    {
        public bool won;
        /// <summary>The tutorial's own first win.</summary>
        public bool tutorial;
        /// <summary>An ad was already watched on this result card.</summary>
        public bool rewardWatched;
    }

    /// <summary>When ads may show (game plan section 11). Pure rules on the save's data, for the tests.</summary>
    public static class AdRules
    {
        /// <summary>The game is on screen now: a new visit begins after a while away. True when one did.</summary>
        public static bool Seen(AdsData d, long now, double awaySeconds)
        {
            bool fresh = d.sessions == 0 || now - d.lastSeenUtc > awaySeconds;
            if (fresh) d.sessions++;
            d.lastSeenUtc = now;
            return fresh;
        }

        /// <summary>A new day starts its counts at nothing. Days only move forward: a clock moved back gives no new ads.</summary>
        public static bool StartDay(AdsData d, int today)
        {
            if (today <= d.day) return false;
            d.day = today;
            d.watched.Clear();
            d.betweenToday = 0;
            return true;
        }

        /// <summary>Ads watched for a reward on the save's day.</summary>
        public static int Watched(AdsData d, string key)
        {
            foreach (var c in d.watched) if (c.key == key) return c.count;
            return 0;
        }

        /// <summary>How many more the day has for a reward.</summary>
        public static int Left(AdsData d, string key, int perDay) => Math.Max(0, perDay - Watched(d, key));

        /// <summary>An ad was watched to the end for a reward.</summary>
        public static void CountWatched(AdsData d, string key)
        {
            d.watchedTotal++;
            foreach (var c in d.watched)
                if (c.key == key) { c.count++; return; }
            d.watched.Add(new AdCountData { key = key, count = 1 });
        }

        public static void CountBetween(AdsData d, long now)
        {
            d.betweenToday++;
            d.betweenTotal++;
            d.lastBetweenUtc = now;
        }

        /// <summary>Whether an ad may show at the end of a hunt, or why not.</summary>
        public static BetweenBlock Between(AdsData d, HuntBreak at, BetweenTuning t, bool bought, long now)
        {
            if (!t.on) return BetweenBlock.Off;
            if (bought) return BetweenBlock.Bought;
            if (d.sessions < t.fromSession || d.playSeconds < t.afterPlaySeconds) return BetweenBlock.NewPlayer;
            if (at.tutorial || (!at.won && !t.afterLoss)) return BetweenBlock.NotHere;
            if (at.rewardWatched || Within(d.lastRewardedUtc, t.afterRewardSeconds, now)) return BetweenBlock.AfterReward;
            if (Within(d.lastBetweenUtc, t.gapSeconds, now)) return BetweenBlock.TooSoon;
            return d.betweenToday >= t.perDay ? BetweenBlock.DayFull : BetweenBlock.None;
        }

        // a time still ahead comes from a clock that was moved back since: it does not count
        static bool Within(long then, int seconds, long now) => then > 0 && now >= then && now - then < seconds;
    }
}
