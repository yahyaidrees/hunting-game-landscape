using System;
using Game.Save;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>What a purchase or a step of the hunter pass gives.</summary>
    [Serializable]
    public struct Goods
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
        [Tooltip("The hunter pass's premium rewards, for one season.")]
        public bool pass;

        public bool HasItem => !string.IsNullOrEmpty(itemId);
        public bool HasTool => !string.IsNullOrEmpty(toolId) && toolUses > 0;

        /// <summary>What they turn into for this player: an item they have (or that is on the bench) becomes gems, and
        /// further items they have are left out.</summary>
        public Goods For(Func<string, bool> has)
        {
            var g = this;
            if (g.moreItems != null) g.moreItems = Array.FindAll(g.moreItems, id => !has(id));
            if (!g.HasItem || !has(g.itemId)) return g;
            g.gems += g.ownedItemGems;
            g.itemId = g.itemTitle = "";
            g.ownedItemGems = 0;
            return g;
        }
    }

    /// <summary>Gives goods to the player: the wallet, the workshop, what is kept for good. The caller writes the save,
    /// once it has noted there what the goods were given for.</summary>
    public static class Payout
    {
        /// <summary>The player has this item, or it is on the workshop's bench.</summary>
        public static bool Has(string itemId) => SaveGame.Data.Owns(itemId) || Workshop.CraftingId == itemId;

        public static void Give(Goods g, string source)
        {
            if (g.coins > 0) Wallet.Add(Currency.Coins, g.coins, source, false);
            if (g.gems > 0) Wallet.Add(Currency.Gems, g.gems, source, false);
            if (g.wood > 0) Wallet.Add(Currency.Wood, g.wood, source, false);
            if (g.iron > 0) Wallet.Add(Currency.Iron, g.iron, source, false);
            if (g.leather > 0) Wallet.Add(Currency.Leather, g.leather, source, false);
            if (g.HasTool) Workshop.Give(g.toolId, g.toolUses, source);
            if (g.pass) HunterPass.GivePremium(source);
            KeepForGood(g, source);
        }

        /// <summary>The parts that are kept for good. True when any of them was missing.</summary>
        public static bool KeepForGood(Goods g, string source)
        {
            bool added = false;
            void Item(string id)
            {
                if (string.IsNullOrEmpty(id) || SaveGame.Data.Owns(id)) return;
                Workshop.Give(id, 0, source);
                added = true;
            }
            Item(g.itemId);
            if (g.moreItems != null) foreach (var id in g.moreItems) Item(id);
            if (g.noAds && !SaveGame.Data.entitlements.noAds) { SaveGame.Data.entitlements.noAds = true; added = true; }
            return added;
        }
    }
}
