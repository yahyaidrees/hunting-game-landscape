using System;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>A step on the hunter pass: what everyone gets there, and what premium adds.</summary>
    [Serializable]
    public struct PassStep
    {
        public Goods free, premium;
    }

    /// <summary>
    /// The hunter pass's values (Phase 2 plan, M5; decision 6: one placeholder season with rewards from what the game
    /// has), as one data asset under Resources. Each value can be overridden from Remote Config under the key in its
    /// tooltip; the steps ship with the game. A running season keeps the length and the points per step it began with.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Pass Config", fileName = "PassConfig")]
    public sealed class PassConfig : ScriptableObject
    {
        public const string ResourceName = "PassConfig";

        [Header("The season: each player's own, the first from the day the workshop opens")]
        [Tooltip("pass_on (0 or 1). Off: no season begins and premium is not sold; a running season goes on to its end")]
        public bool on = true;
        [Tooltip("pass_days")] [Min(1)] public int days = 28;
        [Tooltip("pass_step_points: from one step to the next (the first is open at once)")] [Min(1)] public int stepPoints = 100;

        [Header("Points")]
        [Tooltip("pass_points_hunt: a hunt won")] [Min(0)] public int huntPoints = 10;
        [Tooltip("pass_points_star: each star of that play")] [Min(0)] public int starPoints = 5;
        [Tooltip("pass_points_daily_hunt: the daily hunt's paid win, on top")] [Min(0)] public int dailyHuntPoints = 15;
        [Tooltip("pass_points_easy: an easy daily mission")] [Min(0)] public int easyPoints = 15;
        [Tooltip("pass_points_medium")] [Min(0)] public int mediumPoints = 25;
        [Tooltip("pass_points_hard")] [Min(0)] public int hardPoints = 35;

        [Header("The steps")]
        public PassStep[] steps = DefaultSteps();

        /// <summary>
        /// The placeholder season (2026-12-24). A day with the three missions, the daily hunt and two more hunts brings
        /// about 150 points, so the last step (1,900) takes about two weeks of such days, or three with the missions and
        /// one hunt a day. Everyone's rewards add up to 2,100 coins, 45 gems, materials and tools; premium adds 500
        /// gems, 5,000 coins, materials, tools and the cage trap: about twice what its price buys in gems.
        /// </summary>
        public static PassStep[] DefaultSteps() => new[]
        {
            Step(Coins(150), Gems(60)),
            Step(Puffs(5), Coins(300)),
            Step(Wood(3), Wood(8)),
            Step(Coins(200), Gems(25)),
            Step(Gems(5), new Goods { itemId = WorkshopConfig.CageTrap, itemTitle = "Cage trap", ownedItemGems = 25 }),
            Step(Iron(3), Coins(500)),
            Step(Coins(200), Gems(30)),
            Step(Calls(3), Iron(8)),
            Step(Leather(3), Puffs(10)),
            Step(Gems(10), Gems(60)),
            Step(Coins(250), Coins(700)),
            Step(Wood(4), Leather(8)),
            Step(Puffs(5), Gems(35)),
            Step(Coins(250), Calls(6)),
            Step(Gems(5), Coins(900)),
            Step(Iron(4), Gems(40)),
            Step(Coins(300), Wood(10)),
            Step(Calls(3), Coins(1100)),
            Step(Leather(4), Gems(50)),
            Step(new Goods { coins = 750, gems = 25 }, new Goods { coins = 1500, gems = 200 }),
        };

        static PassStep Step(Goods free, Goods premium) => new PassStep { free = free, premium = premium };
        static Goods Coins(int n) => new Goods { coins = n };
        static Goods Gems(int n) => new Goods { gems = n };
        static Goods Wood(int n) => new Goods { wood = n };
        static Goods Iron(int n) => new Goods { iron = n };
        static Goods Leather(int n) => new Goods { leather = n };
        static Goods Puffs(int n) => new Goods { toolId = WorkshopConfig.WindChecker, toolUses = n };
        static Goods Calls(int n) => new Goods { toolId = WorkshopConfig.PredatorCall, toolUses = n };
    }
}
