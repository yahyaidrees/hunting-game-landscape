using System;
using System.Collections.Generic;
using Game.Core.Analytics;
using Game.Save;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>What a farm visit found on the pass, for the farm to say so.</summary>
    public struct PassNews
    {
        /// <summary>The season that is over (0: none), the step it came to, and its rewards that were still waiting: they
        /// have been paid now.</summary>
        public int ended, endedStep;
        public List<Goods> paid;
        /// <summary>The season that began (0: none).</summary>
        public int began;
    }

    /// <summary>
    /// The hunter pass in the running game (Phase 2 plan, M5): <see cref="PassRules"/> on the player's save, the phone's
    /// date (the same clock as <see cref="Daily"/>) and the wallet. Every player has seasons of their own: the first
    /// begins on the farm visit that finds the workshop open, the next on the first visit after the last one's end.
    /// Won hunts and claimed missions bring points; each step gives a reward to everyone and a second one with premium,
    /// which the store sells for the season (<see cref="Goods.pass"/>).
    /// </summary>
    public static class HunterPass
    {
        static PassConfig config;

        /// <summary>A season began or ended, points came in, a reward was taken, or premium was bought.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { config = null; Changed = null; }

        public static PassConfig Config
        {
            get
            {
                if (config) return config;
                config = Resources.Load<PassConfig>(PassConfig.ResourceName);
                if (!config)
                {
                    Debug.LogWarning("[pass] no PassConfig under Resources; using the defaults in code");
                    config = ScriptableObject.CreateInstance<PassConfig>();
                }
                return config;
            }
        }

        static PassData Data => SaveGame.Data.pass;
        static PassSeasonData Now => Data.season;
        static bool On => RemoteTuning.GetBool("pass_on", Config.on);

        // ---------- the season ----------

        /// <summary>The farm calls it when it opens and while it is open: closes a season that is over, pays what was
        /// still waiting in it, and begins the next.</summary>
        public static PassNews Visit()
        {
            bool began = PassRules.Turn(Data, Daily.Today, SaveGame.Data.login.startDay, On && Workshop.Built && Steps > 0,
                                        RemoteTuning.GetInt("pass_days", Config.days), RemoteTuning.GetInt("pass_step_points", Config.stepPoints), out var over);
            var news = new PassNews();
            if (over != null)
            {
                news.ended = over.number;
                news.endedStep = PassRules.Reached(over, Steps);
                AnalyticsEvents.Log("pass_season_end", ("season", over.number), ("step", news.endedStep), ("points", over.points),
                                    ("premium", over.premium), ("untaken", PassRules.Waiting(over, Steps)));
                news.paid = TakeWaiting(over);
            }
            if (began)
            {
                news.began = Number;
                AnalyticsEvents.Log("pass_season_start", ("season", Number), ("days", PassRules.DaysBetween(Now.firstDay, Now.lastDay) + 1), ("premium", Premium));
            }
            if (over == null && !began) return news;
            SaveGame.Save();
            Changed?.Invoke();
            return news;
        }

        /// <summary>There is a season: the pass shows on the farm.</summary>
        public static bool Open => Now.number > 0;
        /// <summary>The season's number, from 1.</summary>
        public static int Number => Now.number;

        /// <summary>To local midnight after the season's last day. While the phone's date is wrong, never more than a whole season.</summary>
        public static long SecondsLeft
        {
            get
            {
                if (!Open) return 0;
                int days = Math.Min(PassRules.DaysBetween(Daily.Today, Now.lastDay), PassRules.DaysBetween(Now.firstDay, Now.lastDay));
                return days < 0 ? 0 : days * 86400L + Daily.SecondsToNewDay;
            }
        }

        // ---------- points ----------

        /// <summary>What a won hunt brings (0 while there is no season).</summary>
        public static int HuntPoints(int stars, bool dailyHunt) => !Open ? 0
            : Math.Max(0, RemoteTuning.GetInt("pass_points_hunt", Config.huntPoints) + StarPoints * stars + (dailyHunt ? DailyHuntPoints : 0));
        public static int StarPoints => RemoteTuning.GetInt("pass_points_star", Config.starPoints);
        public static int DailyHuntPoints => RemoteTuning.GetInt("pass_points_daily_hunt", Config.dailyHuntPoints);

        /// <summary>What a claimed daily mission brings (0 while there is no season).</summary>
        public static int MissionPoints(MissionTier tier) => !Open ? 0 : Math.Max(0, tier switch
        {
            MissionTier.Easy => RemoteTuning.GetInt("pass_points_easy", Config.easyPoints),
            MissionTier.Medium => RemoteTuning.GetInt("pass_points_medium", Config.mediumPoints),
            _ => RemoteTuning.GetInt("pass_points_hard", Config.hardPoints),
        });

        /// <summary>Adds points and returns them (0 while there is no season). The caller saves.</summary>
        public static int Add(int points, string source)
        {
            if (!Open || points <= 0) return 0;
            int before = Reached;
            Now.points += points;
            SaveGame.MarkDirty();
            if (Reached > before)
                AnalyticsEvents.Log("pass_step", ("season", Number), ("step", Reached), ("points", Now.points), ("source", source ?? ""),
                                    ("day", PassRules.DaysBetween(Now.firstDay, Daily.Today) + 1), ("premium", Premium));
            Changed?.Invoke();
            return points;
        }

        // ---------- steps and rewards (counted from 0) ----------

        public static int Steps => Math.Min(PassRules.MaxSteps, Config.steps?.Length ?? 0);
        /// <summary>Steps reached: their rewards can be taken.</summary>
        public static int Reached => PassRules.Reached(Now, Steps);

        /// <summary>Points toward the next step, and how many it takes. Full once every step is reached.</summary>
        public static (int have, int need) Progress =>
            Reached >= Steps ? (Now.stepPoints, Now.stepPoints) : (Now.points % Math.Max(1, Now.stepPoints), Now.stepPoints);

        /// <summary>Points still missing to a step (0: reached).</summary>
        public static int PointsTo(int step) => Math.Max(0, step * Now.stepPoints - Now.points);

        /// <summary>A step's reward for this player. An item they already have shows as gems, unless they took it here.</summary>
        public static Goods RewardAt(int step, bool premium)
        {
            var r = premium ? Config.steps[step].premium : Config.steps[step].free;
            return Taken(step, premium) ? r : r.For(Payout.Has);
        }

        public static bool Taken(int step, bool premium) => PassRules.Taken(Now, step, premium);
        public static bool CanTake(int step, bool premium) => PassRules.CanTake(Now, step, premium, Steps);
        /// <summary>Rewards that can be taken now: the farm's button shows the number.</summary>
        public static int Waiting => PassRules.Waiting(Now, Steps);

        /// <summary>Takes a step's reward and pays it.</summary>
        public static bool Take(int step, bool premium, out Goods got)
        {
            if (!Pay(Now, step, premium, out got)) return false;
            SaveGame.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Takes everything that is waiting.</summary>
        public static List<Goods> TakeAll()
        {
            var got = TakeWaiting(Now);
            if (got.Count == 0) return got;
            SaveGame.Save();
            Changed?.Invoke();
            return got;
        }

        static List<Goods> TakeWaiting(PassSeasonData s)
        {
            var got = new List<Goods>();
            for (int i = 0; i < Steps; i++)
            {
                if (Pay(s, i, false, out var g)) got.Add(g);
                if (Pay(s, i, true, out g)) got.Add(g);
            }
            return got;
        }

        static bool Pay(PassSeasonData s, int step, bool premium, out Goods got)
        {
            got = default;
            if (!PassRules.CanTake(s, step, premium, Steps)) return false;
            got = (premium ? Config.steps[step].premium : Config.steps[step].free).For(Payout.Has);
            PassRules.Take(s, step, premium, Steps);
            string source = $"pass_{(premium ? "premium" : "free")}_{step + 1}";
            Payout.Give(got, source);
            AnalyticsEvents.Log("pass_take", ("season", s.number), ("step", step + 1), ("premium", premium));
            return true;
        }

        // ---------- premium ----------

        public static bool Premium => Now.premium;
        /// <summary>A payment that comes in now counts for this season. Otherwise it is kept for the next.</summary>
        public static bool TakesPremium => Open && !Premium;
        /// <summary>The store may offer it: there is a season to use it in.</summary>
        public static bool OnSale => On && TakesPremium && SecondsLeft > 0;

        /// <summary>Everything premium adds over the season, for this player.</summary>
        public static List<Goods> PremiumGoods
        {
            get
            {
                var all = new List<Goods>();
                for (int i = 0; i < Steps; i++) all.Add(RewardAt(i, true));
                return all;
            }
        }

        /// <summary>Paid for: this season's premium rewards, those of the steps already reached at once. The caller saves.</summary>
        public static void GivePremium(string source)
        {
            bool now = TakesPremium;
            if (now) Now.premium = true;
            else Data.premiumWaiting++;
            AnalyticsEvents.Log("pass_premium", ("season", Number), ("kept_for_next", !now), ("step", Reached), ("source", source ?? ""));
            SaveGame.MarkDirty();
            Changed?.Invoke();
        }
    }
}
