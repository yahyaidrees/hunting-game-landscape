using System;
using Game.Save;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>One day on the login ladder: coins, gems, a material, or an item kept for good (the rifle).</summary>
    [Serializable]
    public struct LoginReward
    {
        [Min(0)] public int coins;
        [Min(0)] public int gems;
        public Currency material;
        [Tooltip("The material's amount (none when 0).")]
        [Min(0)] public int materials;
        [Tooltip("An item given for good (SaveData.owned), e.g. weapon_bolt_rifle. Never change it once shipped.")]
        public string itemId;
        [Tooltip("The item's name on the day card (English; moves to the string table with the other content text).")]
        public string itemTitle;

        public bool HasItem => !string.IsNullOrEmpty(itemId);
    }

    /// <summary>
    /// The 7-day login ladder's values (Phase 2 plan, M4; plan section 13: a forgiving streak ending in a weapon),
    /// as one data asset under Resources. The first week ends in the bolt-action rifle; every week after that
    /// repeats a smaller set that ends in gems and coins.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Login Config", fileName = "LoginConfig")]
    public sealed class LoginConfig : ScriptableObject
    {
        public const string ResourceName = "LoginConfig";
        public const int Days = 7;

        [Tooltip("The first week (days 1 to 7). Day 7: the bolt-action rifle (owner, 2026-12-15).")]
        public LoginReward[] firstWeek = DefaultFirstWeek();
        [Tooltip("Every week after the first.")]
        public LoginReward[] repeatWeek = DefaultRepeatWeek();
        [Tooltip("Paid instead of an item the player already owns (bought or given some other way).")]
        [Min(0)] public int ownedItemGems = 25;

        public static LoginReward[] DefaultFirstWeek() => new[]
        {
            R(coins: 100),
            R(material: Currency.Wood, materials: 3),
            R(gems: 5),
            R(coins: 150, material: Currency.Iron, materials: 2),
            R(material: Currency.Leather, materials: 3),
            R(gems: 10),
            new LoginReward { itemId = LoginRules.RifleId, itemTitle = "Bolt-action rifle" },
        };

        public static LoginReward[] DefaultRepeatWeek() => new[]
        {
            R(coins: 100),
            R(material: Currency.Wood, materials: 2),
            R(gems: 3),
            R(coins: 150),
            R(material: Currency.Iron, materials: 2),
            R(gems: 5),
            R(coins: 300, gems: 15),
        };

        static LoginReward R(int coins = 0, int gems = 0, Currency material = Currency.Wood, int materials = 0) =>
            new LoginReward { coins = coins, gems = gems, material = material, materials = materials };
    }

    /// <summary>
    /// The login ladder's rules on a <see cref="LoginData"/>, with no clock, wallet or Unity in them (tests play
    /// any number of days; Game.Economy.Login runs them on the real save, the phone's date and the wallet).
    /// </summary>
    public static class LoginRules
    {
        /// <summary>The bolt-action rifle (the same id hunter level 5 used to name).</summary>
        public const string RifleId = "weapon_bolt_rifle";

        /// <summary>Notes the first day the ladder was seen. True the first time.</summary>
        public static bool Begin(LoginData d, int today)
        {
            if (d.startDay != 0) return false;
            d.startDay = today;
            return true;
        }

        /// <summary>A reward can be taken: the ladder has begun, it is a later day than its start, and today's was not taken.</summary>
        public static bool Ready(LoginData d, int today) => d.startDay != 0 && today > d.startDay && today > d.lastDay;

        /// <summary>The week the next reward belongs to (0: the first week).</summary>
        public static int Week(LoginData d) => d.claimed / LoginConfig.Days;

        /// <summary>The next reward's day on the ladder (0 to 6).</summary>
        public static int Step(LoginData d) => d.claimed % LoginConfig.Days;

        /// <summary>
        /// The week the panel shows and how many of its days are taken. The day a week is finished it stays on show,
        /// all seven ticked; the next week appears when its first reward is ready.
        /// </summary>
        public static void View(LoginData d, int today, out int week, out int taken)
        {
            if (d.claimed > 0 && Step(d) == 0 && !Ready(d, today)) { week = (d.claimed - 1) / LoginConfig.Days; taken = LoginConfig.Days; }
            else { week = Week(d); taken = Step(d); }
        }

        public static LoginReward[] Ladder(LoginConfig c, int week) => week == 0 ? c.firstWeek : c.repeatWeek;

        /// <summary>A day's reward. An item the player already owns, not yet taken from the ladder, turns into gems.</summary>
        public static LoginReward RewardAt(LoginConfig c, int week, int step, bool taken, Func<string, bool> owns)
        {
            var ladder = Ladder(c, week);
            var r = ladder != null && step >= 0 && step < ladder.Length ? ladder[step] : default;
            if (r.HasItem && !taken && owns != null && owns(r.itemId))
                r = new LoginReward { coins = r.coins, gems = r.gems + c.ownedItemGems, material = r.material, materials = r.materials };
            return r;
        }

        /// <summary>Takes today's reward: moves the ladder one day on. False when none is ready.</summary>
        public static bool Claim(LoginData d, int today, LoginConfig c, Func<string, bool> owns, out LoginReward reward, out int step)
        {
            step = Step(d);
            reward = default;
            if (!Ready(d, today)) return false;
            reward = RewardAt(c, Week(d), step, false, owns);
            d.claimed++;
            d.lastDay = today;
            return true;
        }
    }
}
