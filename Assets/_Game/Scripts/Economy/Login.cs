using System;
using Game.Core.Analytics;
using Game.Save;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>
    /// The login ladder in the running game (Phase 2 plan, M4): <see cref="LoginRules"/> on the player's save, the
    /// phone's local date (the same clock as <see cref="Daily"/>, so its override moves both) and the wallet.
    /// The ladder begins on the first farm visit and pays its first reward the next day.
    /// </summary>
    public static class Login
    {
        static LoginConfig config;

        /// <summary>A reward was taken, or the ladder began.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { config = null; Changed = null; }

        public static LoginConfig Config
        {
            get
            {
                if (config) return config;
                config = Resources.Load<LoginConfig>(LoginConfig.ResourceName);
                if (!config)
                {
                    Debug.LogWarning("[login] no LoginConfig under Resources; using the defaults in code");
                    config = ScriptableObject.CreateInstance<LoginConfig>();
                }
                return config;
            }
        }

        static LoginData Data => SaveGame.Data.login;
        static readonly Func<string, bool> Owns = id => SaveGame.Data.Owns(id);

        /// <summary>Notes the first day (the farm calls it when it opens).</summary>
        public static void Begin()
        {
            if (!LoginRules.Begin(Data, Daily.Today)) return;
            AnalyticsEvents.Log("login_ladder_start", ("day", Data.startDay));
            SaveGame.Save();
            Changed?.Invoke();
        }

        public static bool Ready => LoginRules.Ready(Data, Daily.Today);
        public static bool Started => Data.startDay != 0;

        /// <summary>The week on show and how many of its days are taken.</summary>
        public static void View(out int week, out int taken) => LoginRules.View(Data, Daily.Today, out week, out taken);

        public static LoginReward RewardAt(int week, int step, bool taken) => LoginRules.RewardAt(Config, week, step, taken, Owns);

        /// <summary>Takes today's reward and pays it.</summary>
        public static bool Claim(out LoginReward reward, out int step)
        {
            int week = LoginRules.Week(Data);
            if (!LoginRules.Claim(Data, Daily.Today, Config, Owns, out reward, out step)) return false;
            string source = "login_day_" + (step + 1);
            if (reward.coins > 0) Wallet.Add(Currency.Coins, reward.coins, source, false);
            if (reward.gems > 0) Wallet.Add(Currency.Gems, reward.gems, source, false);
            if (reward.materials > 0) Wallet.Add(reward.material, reward.materials, source, false);
            if (reward.HasItem) SaveGame.Data.Grant(reward.itemId);
            AnalyticsEvents.Log("login_claim", ("day", step + 1), ("week", week + 1), ("claimed_total", Data.claimed),
                                ("coins", reward.coins), ("gems", reward.gems), ("material", EconomyValues.Name(reward.material)),
                                ("materials", reward.materials), ("item", reward.itemId ?? ""));
            SaveGame.Save();
            Changed?.Invoke();
            return true;
        }
    }
}
