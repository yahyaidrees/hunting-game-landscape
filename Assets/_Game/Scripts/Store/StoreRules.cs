using System;
using System.Collections.Generic;
using Game.Economy;
using Game.Save;

namespace Game.Store
{
    /// <summary>Why something sold for gems cannot be bought now (gems aside).</summary>
    public enum GoodLock { None, Owned, OnBench, Workshop, HunterLevel, Hunt }

    /// <summary>
    /// The store's rules on the player's save, with no billing, clock or wallet in them, so tests can play any case:
    /// when the starter pack is on offer, that an order pays out once, what a purchase turns into for a player who
    /// already has the item, and which gem pack is the best value at the prices Google Play gives.
    /// </summary>
    public static class StoreRules
    {
        /// <summary>One-time purchases are few; the gem packs' order ids are dropped after this many (a finished order never comes again).</summary>
        const int KeepOrders = 200;

        // ---------- the starter pack: 48 hours from day 1, once ----------

        /// <summary>Puts the starter pack on offer the day after the first farm visit. True when it began now.
        /// The caller checks that it can really be bought, so nobody loses hours of it to a missing connection.</summary>
        public static bool BeginStarter(StoreData s, int firstFarmDay, int today, long now)
        {
            if (s.starterFromUtc != 0 || firstFarmDay == 0 || today <= firstFarmDay || s.bought.Contains(StoreConfig.Starter)) return false;
            s.starterFromUtc = now;
            return true;
        }

        /// <summary>Seconds the offer still runs (0: not on offer). A clock moved back never makes it longer than it was.</summary>
        public static long StarterSecondsLeft(StoreData s, long now, double hours)
        {
            if (s.starterFromUtc == 0 || s.bought.Contains(StoreConfig.Starter)) return 0;
            long whole = (long)(hours * 3600.0);
            return Math.Max(0, Math.Min(whole, s.starterFromUtc + whole - now));
        }

        // ---------- orders ----------

        /// <summary>
        /// This order was paid out on this save: the same order id, or (an order the account already had, not bought
        /// just now) a one-time product this save has. A one-time product on a new save pays out again: the player
        /// changed phones or cleared the game, and it is theirs.
        /// </summary>
        public static bool AlreadyPaid(StoreData s, StoreProduct p, string orderId, bool restored) =>
            (!string.IsNullOrEmpty(orderId) && s.orders.Contains(orderId)) || (restored && p.oneTime && s.bought.Contains(p.id));

        /// <summary>Notes an order as paid out.</summary>
        public static void Note(StoreData s, StoreProduct p, string orderId)
        {
            if (!string.IsNullOrEmpty(orderId) && !s.orders.Contains(orderId)) s.orders.Add(orderId);
            if (p.oneTime && !s.bought.Contains(p.id)) s.bought.Add(p.id);
            s.purchases++;
            while (s.orders.Count > KeepOrders) s.orders.RemoveAt(0);
        }

        /// <summary>What a purchase gives this player: an item they have (or that is on the bench) turns into gems, and
        /// further items they have are left out.</summary>
        public static StoreGoods For(StoreGoods g, Func<string, bool> has)
        {
            if (g.moreItems != null) g.moreItems = Array.FindAll(g.moreItems, id => !has(id));
            if (!g.HasItem || !has(g.itemId)) return g;
            g.gems += g.ownedItemGems;
            g.itemId = g.itemTitle = "";
            g.ownedItemGems = 0;
            return g;
        }

        // ---------- sold for gems ----------

        /// <summary>A workshop thing opens in the store when its recipe opens in the workshop: paying saves the wait,
        /// it does not skip the way there.</summary>
        public static GoodLock LockOf(GemGood g, Recipe recipe, WorkshopData w, int today, Func<string, bool> owns, int hunterLevel, Func<string, bool> huntWon)
        {
            if (g.goods.HasItem && owns(g.goods.itemId)) return GoodLock.Owned;
            if (string.IsNullOrEmpty(g.recipe)) return GoodLock.None;
            if (g.goods.HasItem && w.crafting == g.recipe) return GoodLock.OnBench;
            if (!WorkshopRules.Built(w, today)) return GoodLock.Workshop;
            if (recipe.hunterLevel > 0 && hunterLevel < recipe.hunterLevel) return GoodLock.HunterLevel;
            if (!string.IsNullOrEmpty(recipe.afterHunt) && !huntWon(recipe.afterHunt)) return GoodLock.Hunt;
            return GoodLock.None;
        }

        // ---------- honest labels, worked out from the live prices ----------

        /// <summary>How many percent more a pack gives for the money than the base pack (rounded down, 0 if not more).</summary>
        public static int ExtraPercent(int amount, double price, int baseAmount, double basePrice)
        {
            if (amount <= 0 || price <= 0 || baseAmount <= 0 || basePrice <= 0) return 0;
            double extra = amount / price / (baseAmount / basePrice) - 1.0;
            return Math.Max(0, (int)Math.Floor(extra * 100.0 + 1e-6));
        }

        /// <summary>The pack that gives the most for the money (-1 when no prices are known or none stands out).</summary>
        public static int BestValue(IReadOnlyList<(int amount, double price)> packs)
        {
            int best = -1, priced = 0;
            double rate = 0;
            for (int i = 0; i < packs.Count; i++)
            {
                if (packs[i].amount <= 0 || packs[i].price <= 0) continue;
                priced++;
                double r = packs[i].amount / packs[i].price;
                if (best < 0 || r > rate * 1.0001) { best = i; rate = r; }
            }
            return priced > 1 ? best : -1;
        }
    }
}
