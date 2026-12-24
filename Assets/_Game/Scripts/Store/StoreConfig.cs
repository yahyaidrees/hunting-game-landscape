using System;
using UnityEngine;

namespace Game.Store
{
    /// <summary>The store's tabs, in their order on the screen. The hunter pass gets its own when it is built; style items come in Phase 3.</summary>
    public enum StoreTab { Offers, Gems, Coins, Gear, Farm }

    /// <summary>What a purchase gives.</summary>
    [Serializable]
    public struct StoreGoods
    {
        [Min(0)] public int coins, gems, wood, iron, leather;
        [Tooltip("An item kept for good (SaveData.owned), e.g. scope_6x. Never change it once shipped.")]
        public string itemId;
        [Tooltip("The item's name on the card (English; moves to the string table with the other content text).")]
        public string itemTitle;
        [Tooltip("Gems given instead when the player already has the item.")]
        [Min(0)] public int ownedItemGems;
        [Tooltip("More items kept for good (the old game's unlock stands for two).")]
        public string[] moreItems;
        [Tooltip("A workshop tool used up as it goes (wind_checker, predator_call), and how many uses.")]
        public string toolId;
        [Min(0)] public int toolUses;
        [Tooltip("No ads between hunts, for good.")]
        public bool noAds;

        public bool HasItem => !string.IsNullOrEmpty(itemId);
        public bool HasTool => !string.IsNullOrEmpty(toolId) && toolUses > 0;
    }

    /// <summary>Something sold for money through Google Play. The price is set in Play Console, never here.</summary>
    [Serializable]
    public struct StoreProduct
    {
        [Tooltip("The product id in Play Console. It can never be changed or used again once created there.")]
        public string id;
        public string title;
        public StoreTab tab;
        [Tooltip("Bought once and kept (Play: a one-time product that is not consumed). Off: bought again and again.")]
        public bool oneTime;
        [Tooltip("Never on sale; honoured for the players who bought it in the old game.")]
        public bool restoreOnly;
        [Tooltip("The planned price in US dollars: shown by the editor's test store only.")]
        [Min(0f)] public float plannedUsd;
        public StoreGoods goods;
    }

    /// <summary>Something sold for gems.</summary>
    [Serializable]
    public struct GemGood
    {
        [Tooltip("Used in analytics and as the picture's key.")]
        public string id;
        public string title;
        public StoreTab tab;
        [Min(1)] public int price;
        [Tooltip("The workshop recipe that makes the same thing (empty: none): it opens here when the recipe opens there.")]
        public string recipe;
        public StoreGoods goods;
    }

    /// <summary>
    /// The store's values (Phase 2 plan, M5; prices and packs decided 2026-12-10), as one data asset under Resources:
    /// what is sold for money and for gems. Amounts can be overridden from Remote Config: <c>store_gems_1</c>... and
    /// <c>store_starter_pack</c> for a product's gems, <c>store_price_coins_1</c>... for a gem price, <c>store_starter_hours</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Store Config", fileName = "StoreConfig")]
    public sealed class StoreConfig : ScriptableObject
    {
        public const string ResourceName = "StoreConfig";

        public const string Starter = "starter_pack";
        public const string NoAds = "no_ads";
        /// <summary>The old game's two products (Docs/OldProjectInventory.md).</summary>
        public const string OldRemoveAds = "removeads", OldUnlockAll = "unlockall";

        [Tooltip("store_starter_hours: how long the starter pack stays on offer after it first appears (day 1)")]
        [Min(1f)] public float starterHours = 48f;

        [Header("Sold for money (Google Play)")]
        public StoreProduct[] products = DefaultProducts();

        [Header("Sold for gems")]
        public GemGood[] gemGoods = DefaultGemGoods();

        /// <summary>
        /// The first set (2026-12-24). A gem is worth about ten minutes of a timer or 20 coins. Each gem pack gives
        /// more per dollar than the one before; the last is the best by far. The starter pack is worth about twice
        /// its price in gems. The old "unlock all" stands for the hunting gear the new game has so far.
        /// </summary>
        public static StoreProduct[] DefaultProducts() => new[]
        {
            new StoreProduct
            {
                id = Starter, title = "Starter pack", tab = StoreTab.Offers, oneTime = true, plannedUsd = 1.99f,
                goods = new StoreGoods { itemId = "scope_6x", itemTitle = "6x scope", ownedItemGems = 40, gems = 250, coins = 1000 },
            },
            new StoreProduct
            {
                id = NoAds, title = "No ads between hunts", tab = StoreTab.Offers, oneTime = true, plannedUsd = 2.99f,
                goods = new StoreGoods { noAds = true },
            },
            Gems("gems_1", "Handful of gems", 80, 0.99f),
            Gems("gems_2", "Pouch of gems", 260, 2.99f),
            Gems("gems_3", "Sack of gems", 460, 4.99f),
            Gems("gems_4", "Strongbox of gems", 1000, 9.99f),
            Gems("gems_5", "Chest of gems", 2400, 19.99f),
            new StoreProduct { id = OldRemoveAds, title = "No ads (old game)", oneTime = true, restoreOnly = true, goods = new StoreGoods { noAds = true } },
            new StoreProduct { id = OldUnlockAll, title = "Everything unlocked (old game)", oneTime = true, restoreOnly = true,
                               goods = new StoreGoods { noAds = true, itemId = "weapon_bolt_rifle", itemTitle = "Bolt-action rifle", moreItems = new[] { "scope_6x" } } },
        };

        public static GemGood[] DefaultGemGoods() => new[]
        {
            Good("coins_1", "Pouch of coins", StoreTab.Coins, 15, new StoreGoods { coins = 300 }),
            Good("coins_2", "Sack of coins", StoreTab.Coins, 45, new StoreGoods { coins = 1000 }),
            Good("coins_3", "Chest of coins", StoreTab.Coins, 120, new StoreGoods { coins = 3000 }),
            Good("wind_checker", "Wind checker", StoreTab.Gear, 5, new StoreGoods { toolId = "wind_checker", toolUses = 5 }, "wind_checker"),
            Good("predator_call", "Predator call", StoreTab.Gear, 10, new StoreGoods { toolId = "predator_call", toolUses = 3 }, "predator_call"),
            Good("cage_trap", "Cage trap", StoreTab.Gear, 25, new StoreGoods { itemId = "cage_trap", itemTitle = "Cage trap" }, "cage_trap"),
            Good("scope_6x", "6x scope", StoreTab.Gear, 40, new StoreGoods { itemId = "scope_6x", itemTitle = "6x scope" }, "scope_6x"),
            Good("wood_5", "Timber", StoreTab.Farm, 12, new StoreGoods { wood = 5 }),
            Good("iron_5", "Iron", StoreTab.Farm, 15, new StoreGoods { iron = 5 }),
            Good("leather_5", "Leather", StoreTab.Farm, 15, new StoreGoods { leather = 5 }),
            Good("builders_load", "Builder's load", StoreTab.Farm, 35, new StoreGoods { wood = 5, iron = 5, leather = 5 }),
        };

        static StoreProduct Gems(string id, string title, int gems, float usd) =>
            new StoreProduct { id = id, title = title, tab = StoreTab.Gems, plannedUsd = usd, goods = new StoreGoods { gems = gems } };

        static GemGood Good(string id, string title, StoreTab tab, int price, StoreGoods goods, string recipe = "") =>
            new GemGood { id = id, title = title, tab = tab, price = price, goods = goods, recipe = recipe };

        public bool TryProduct(string id, out StoreProduct product)
        {
            if (products != null)
                foreach (var p in products)
                    if (p.id == id) { product = p; return true; }
            product = default;
            return false;
        }

        public bool TryGood(string id, out GemGood good)
        {
            if (gemGoods != null)
                foreach (var g in gemGoods)
                    if (g.id == id) { good = g; return true; }
            good = default;
            return false;
        }
    }
}
