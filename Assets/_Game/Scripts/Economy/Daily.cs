using System;
using System.Collections.Generic;
using Game.Core.Analytics;
using Game.Save;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>
    /// The daily loop in the running game (Phase 2 plan, M4): <see cref="DailyRules"/> on the player's save, the
    /// phone's local date and the <see cref="Wallet"/>. Hunts and the farm report what the player did through
    /// <see cref="Count"/>; the farm's daily panel shows the missions and the chest and pays them out.
    /// A new day starts at local midnight. Days only move forward: a clock moved back changes nothing, unless what was
    /// saved shows that it had been ahead (<see cref="CheckClock"/>).
    /// </summary>
    public static class Daily
    {
        static DailyConfig config;

        /// <summary>Anything on the daily panel changed (a new day, progress, a mission paid, the chest).</summary>
        public static event Action Changed;
        /// <summary>A mission reached its target (the hunt's result card and the farm show it).</summary>
        public static event Action<MissionDef> MissionDone;

        /// <summary>Tests and the editor's day skip: the local time to use instead of the phone's (null: the phone's).</summary>
        public static Func<DateTime> ClockOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { config = null; Changed = null; MissionDone = null; ClockOverride = null; }

        public static DailyConfig Config
        {
            get
            {
                if (config) return config;
                config = Resources.Load<DailyConfig>(DailyConfig.ResourceName);
                if (!config)
                {
                    Debug.LogWarning("[daily] no DailyConfig under Resources; using the defaults in code");
                    config = ScriptableObject.CreateInstance<DailyConfig>();
                }
                return config;
            }
        }

        public static IReadOnlyList<MissionDef> Pool => Config.missions ?? Array.Empty<MissionDef>();

        public static ChestTuning Chest => new ChestTuning
        {
            coinsMin = RemoteTuning.GetInt("daily_chest_coins_min", Config.chestCoinsMin),
            coinsMax = RemoteTuning.GetInt("daily_chest_coins_max", Config.chestCoinsMax),
            materialsMin = RemoteTuning.GetInt("daily_chest_materials_min", Config.chestMaterialsMin),
            materialsMax = RemoteTuning.GetInt("daily_chest_materials_max", Config.chestMaterialsMax),
            gems = RemoteTuning.GetInt("daily_chest_gems", Config.chestGems),
        };

        public static int BonusGems => Math.Max(0, RemoteTuning.GetInt("daily_bonus_gems", Config.bonusGems));

        static DailyData Data => SaveGame.Data.daily;
        static DateTime LocalNow => ClockOverride != null ? ClockOverride() : DateTime.Now;
        public static int Today => DailyRules.DayKey(LocalNow);
        /// <summary>Fixed per player, so a day always draws the same missions and chest for them.</summary>
        static int Seed => unchecked((int)SaveGame.Data.createdUtc);

        /// <summary>Seconds to the next local midnight: new missions and a new chest.</summary>
        public static long SecondsToNewDay
        {
            get
            {
                var now = LocalNow;
                return Math.Max(1, (long)(now.Date.AddDays(1) - now).TotalSeconds);
            }
        }

        /// <summary>Puts the whole save right if it was last played with the phone's date ahead (see <see cref="SaveClock"/>).
        /// The farm asks when it opens, and every second in case the date changes meanwhile.</summary>
        public static void CheckClock()
        {
            if (!SaveClock.SetRight(SaveGame.Data, Today, SaveGame.Now, out int hours, out int days)) return;
            Debug.Log($"[save] the phone's clock was ahead by {hours} hours, {days} days: the farm goes on from now");
            AnalyticsEvents.Log("clock_set_right", ("hours", hours), ("days", days));
            SaveGame.Save();
            Changed?.Invoke();
        }

        /// <summary>Starts today if the save is still on an earlier day. Call it whenever the panel or a count needs today.</summary>
        public static void Refresh()
        {
            var d = Data;
            // the day before left missions unpaid (analytics: how often a day's set is not finished)
            bool unfinished = d.day != 0 && d.missions.Exists(m => !m.claimed);
            if (!DailyRules.StartDay(d, Today, Seed, Pool)) return;
            AnalyticsEvents.Log("daily_missions_new", ("day", d.day), ("missions", string.Join(",", d.missions.ConvertAll(m => m.id))),
                                ("days", d.daysWithMissions), ("previous_unfinished", unfinished));
            SaveGame.Save();
            Changed?.Invoke();
        }

        public static IReadOnlyList<MissionData> Missions { get { Refresh(); return Data.missions; } }

        public static bool TryDef(MissionData m, out MissionDef def) => DailyRules.TryFind(Pool, m.id, out def);

        /// <summary>Something the missions count happened (a hunt won, signs read, coins collected). Returns the missions it finished.</summary>
        public static List<MissionDef> Count(MissionKind kind, int amount)
        {
            if (amount <= 0) return new List<MissionDef>();
            Refresh();
            var done = DailyRules.Count(Data, kind, amount, Pool);
            SaveGame.MarkDirty();
            foreach (var def in done)
            {
                AnalyticsEvents.Log("daily_mission_done", ("mission", def.id), ("tier", def.tier.ToString().ToLowerInvariant()), ("day", Data.day));
                MissionDone?.Invoke(def);
            }
            if (done.Count > 0) SaveGame.Save();
            Changed?.Invoke();
            return done;
        }

        /// <summary>Finished missions not yet paid, plus the chest and the bonus when ready: the farm's button shows the number.</summary>
        public static int Waiting
        {
            get
            {
                Refresh();
                return DailyRules.Claimable(Data, Pool) + (ChestReady ? 1 : 0) + (BonusReady ? 1 : 0);
            }
        }

        public static int Finished
        {
            get
            {
                int n = 0;
                foreach (var m in Missions) if (m.claimed || DailyRules.IsComplete(m, Pool)) n++;
                return n;
            }
        }

        public static bool ChestReady => DailyRules.ChestReady(Data, Today);
        public static bool BonusReady { get { Refresh(); return DailyRules.BonusReady(Data); } }
        public static bool BonusTaken => Data.bonusClaimed;

        /// <summary>Pays a finished mission (its index in <see cref="Missions"/>).</summary>
        public static bool Claim(int index, out MissionDef def)
        {
            Refresh();
            if (!DailyRules.Claim(Data, index, Pool, out def)) return false;
            string source = "daily_mission_" + def.id;
            Wallet.Add(Currency.Coins, def.coins, source, false);
            if (def.materials > 0) Wallet.Add(def.material, def.materials, source, false);
            HunterPass.Add(HunterPass.MissionPoints(def.tier), source);
            AnalyticsEvents.Log("daily_mission_claim", ("mission", def.id), ("tier", def.tier.ToString().ToLowerInvariant()),
                                ("coins", def.coins), ("materials", def.materials), ("claimed_total", Data.missionsClaimed));
            SaveGame.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Opens today's free chest and pays what is in it.</summary>
        public static bool OpenChest(out DailyReward reward)
        {
            if (!DailyRules.OpenChest(Data, Today, Seed, Chest, out reward)) return false;
            Pay(reward, "daily_chest");
            AnalyticsEvents.Log("daily_chest_open", ("coins", reward.coins), ("material", EconomyValues.Name(reward.material)),
                                ("materials", reward.materials), ("gems", reward.gems), ("opened_total", Data.chestsOpened));
            SaveGame.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Another chest beside the day's free one (the player watched an ad for it): its own draw.</summary>
        public static DailyReward OpenExtraChest()
        {
            var reward = DailyRules.ChestContents(Today, unchecked(Seed + 7919 * (Data.chestsOpened + 1)), Chest);
            Data.chestsOpened++;
            Pay(reward, "ad_second_chest");
            AnalyticsEvents.Log("daily_chest_extra", ("coins", reward.coins), ("material", EconomyValues.Name(reward.material)),
                                ("materials", reward.materials), ("gems", reward.gems), ("opened_total", Data.chestsOpened));
            SaveGame.Save();
            Changed?.Invoke();
            return reward;
        }

        /// <summary>Pays the bonus for finishing all three missions.</summary>
        public static bool TakeBonus(out DailyReward reward)
        {
            reward = new DailyReward { gems = BonusGems };
            Refresh();
            if (!DailyRules.TakeBonus(Data)) return false;
            Pay(reward, "daily_bonus");
            AnalyticsEvents.Log("daily_bonus", ("gems", reward.gems), ("day", Data.day));
            SaveGame.Save();
            Changed?.Invoke();
            return true;
        }

        static void Pay(DailyReward r, string source)
        {
            Wallet.Add(Currency.Coins, r.coins, source, false);
            if (r.materials > 0) Wallet.Add(r.material, r.materials, source, false);
            Wallet.Add(Currency.Gems, r.gems, source, false);
        }
    }
}
