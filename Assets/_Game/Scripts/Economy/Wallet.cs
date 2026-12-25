using System;
using Game.Core.Analytics;
using Game.Save;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>
    /// The player's coins, gems and materials (Phase 2 plan, M1). Balances live in the save; every change is
    /// written at once and logged to analytics as Firebase's recommended events (earn_virtual_currency /
    /// spend_virtual_currency) with where it came from or what it bought.
    /// </summary>
    public static class Wallet
    {
        /// <summary>Raised after a balance changes: the currency and its new balance.</summary>
        public static event Action<Currency, int> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;

        /// <summary>The once-only grants (new-player balance, the veteran reward), before the first scene.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AtStart() => GiveOnceGrants();

        public static int Get(Currency c) => SaveGame.Data.wallet.Get(c);

        public static bool CanAfford(Currency c, int amount) => amount <= 0 || Get(c) >= amount;

        /// <summary>Adds to a balance. <paramref name="source"/> says where it came from (hunt_R01_H01, veteran, purchase_gems_s).</summary>
        public static void Add(Currency c, int amount, string source, bool save = true)
        {
            if (amount <= 0) return;
            var w = SaveGame.Data.wallet;
            int balance = (int)Math.Min(int.MaxValue, (long)w.Get(c) + amount);
            w.Set(c, balance);
            AnalyticsEvents.Log("earn_virtual_currency", ("virtual_currency_name", EconomyValues.Name(c)), ("value", amount),
                                ("source", source ?? ""), ("balance", balance));
            if (save) SaveGame.Save(); else SaveGame.MarkDirty();
            Changed?.Invoke(c, balance);
        }

        /// <summary>Takes from a balance if there is enough. <paramref name="item"/> says what it paid for.</summary>
        public static bool TrySpend(Currency c, int amount, string item, bool save = true)
        {
            if (amount <= 0) return true;
            var w = SaveGame.Data.wallet;
            int have = w.Get(c);
            if (have < amount) return false;
            w.Set(c, have - amount);
            AnalyticsEvents.Log("spend_virtual_currency", ("virtual_currency_name", EconomyValues.Name(c)), ("value", amount),
                                ("item_name", item ?? ""), ("balance", have - amount));
            if (save) SaveGame.Save(); else SaveGame.MarkDirty();
            Changed?.Invoke(c, have - amount);
            return true;
        }

        /// <summary>
        /// The new-player balance, then (decision 7) a player of the old game gets the veteran reward: gems and the
        /// veteran's rifle, once. The rifle goes straight into the hunter's hands unless another gun was chosen; the
        /// briefing's gun button changes back. Safe to call again: each part is flagged in the save.
        /// </summary>
        public static void GiveOnceGrants()
        {
            var d = SaveGame.Data;
            bool changed = false;
            if (!d.wallet.startGiven)
            {
                d.wallet.startGiven = true;
                Add(Currency.Coins, EconomyValues.StartCoins, "start", false);
                Add(Currency.Gems, EconomyValues.StartGems, "start", false);
                changed = true;
            }
            var v = d.veteran;
            if (v.isVeteran && !v.rewardGiven)
            {
                v.rewardGiven = true;
                Add(Currency.Gems, EconomyValues.VeteranGems, "veteran", false);
                d.Grant(EconomyValues.VeteranSkin);
                if (string.IsNullOrEmpty(d.huntWeapon)) d.huntWeapon = EconomyValues.VeteranSkin;
                AnalyticsEvents.Log("veteran_reward", ("gems", EconomyValues.VeteranGems), ("skin", EconomyValues.VeteranSkin), ("old_coins", v.oldCoins),
                                    ("no_ads", d.entitlements.noAds), ("unlock_all", d.entitlements.unlockAll));
                changed = true;
            }
            if (changed) SaveGame.Save();
        }
    }
}
