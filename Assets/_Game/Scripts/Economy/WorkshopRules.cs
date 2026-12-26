using System;
using Game.Save;

namespace Game.Economy
{
    /// <summary>Why a recipe cannot start now (money aside: the wallet is checked by the caller).</summary>
    public enum CraftBlock { None, NotBuilt, Busy, Owned, HunterLevel, Hunt, Unknown }

    /// <summary>
    /// The workshop's rules (Phase 2 plan, M4), on the save alone so they can be tested: it starts building on the
    /// first farm visit from the day after the first one and is ready the next day; one craft at a time, each with a
    /// timer; a finished craft waits on the bench until collected; stock items are used up one at a time.
    /// </summary>
    public static class WorkshopRules
    {
        /// <summary>Notes the first farm visit. True when it was newly noted.</summary>
        public static bool Begin(WorkshopData w, int today)
        {
            if (w.firstDay != 0 || today <= 0) return false;
            w.firstDay = today;
            return true;
        }

        /// <summary>Starts building on a visit from the day after the first. True when it started now.</summary>
        public static bool StartBuildIfDue(WorkshopData w, int today)
        {
            if (w.buildDay != 0 || w.firstDay == 0 || today <= w.firstDay) return false;
            w.buildDay = today;
            return true;
        }

        /// <summary>Building today (ready tomorrow).</summary>
        public static bool Building(WorkshopData w, int today) => w.buildDay != 0 && today <= w.buildDay;

        public static bool Built(WorkshopData w, int today) => w.buildDay != 0 && today > w.buildDay;

        /// <summary>Gives the free tools once it is built. True when they were given now.</summary>
        public static bool GiveFree(WorkshopData w, int today, int windCheckers)
        {
            if (w.freeGiven || !Built(w, today)) return false;
            w.freeGiven = true;
            if (windCheckers > 0) AddStock(w, WorkshopConfig.WindChecker, windCheckers);
            return true;
        }

        public static bool Crafting(WorkshopData w) => !string.IsNullOrEmpty(w.crafting);

        /// <summary>A craft is finished and waiting to be collected.</summary>
        public static bool Ready(WorkshopData w, long now) => Crafting(w) && now >= w.craftEndsUtc;

        public static long SecondsLeft(WorkshopData w, long now) => Crafting(w) ? Math.Max(0, w.craftEndsUtc - now) : 0;

        /// <summary>How far the craft on the bench is (0..1).</summary>
        public static float Progress(WorkshopData w, long now)
        {
            if (!Crafting(w)) return 0f;
            long total = w.craftEndsUtc - w.craftStartUtc;
            if (total <= 0) return 1f;
            return (float)Math.Min(1.0, Math.Max(0.0, (now - w.craftStartUtc) / (double)total));
        }

        public static CraftBlock CanCraft(WorkshopData w, Recipe r, int today, Func<string, bool> owns, int hunterLevel, Func<string, bool> huntWon)
        {
            if (string.IsNullOrEmpty(r.id)) return CraftBlock.Unknown;
            if (!Built(w, today)) return CraftBlock.NotBuilt;
            if (r.kind == CraftKind.Owned && owns(r.id)) return CraftBlock.Owned;
            if (r.hunterLevel > 0 && hunterLevel < r.hunterLevel) return CraftBlock.HunterLevel;
            if (!string.IsNullOrEmpty(r.afterHunt) && !huntWon(r.afterHunt)) return CraftBlock.Hunt;
            if (Crafting(w)) return CraftBlock.Busy;
            return CraftBlock.None;
        }

        public static void StartCraft(WorkshopData w, Recipe r, long now)
        {
            w.crafting = r.id;
            w.craftStartUtc = now;
            w.craftEndsUtc = now + Math.Max(0, r.seconds);
        }

        /// <summary>Takes the finished craft off the bench: an owned thing is granted, stock uses are added.
        /// False when nothing is ready.</summary>
        public static bool Collect(WorkshopData w, Recipe r, long now, Func<string, bool> grant)
        {
            if (!Ready(w, now) || w.crafting != r.id) return false;
            if (r.kind == CraftKind.Owned) grant(r.id);
            else AddStock(w, r.id, Math.Max(1, r.gives));
            w.crafting = "";
            w.craftStartUtc = w.craftEndsUtc = 0;
            w.crafted++;
            return true;
        }

        /// <summary>Gems to finish now: one per started block of minutes left, at least one while time is left
        /// (the building upgrades' rate).</summary>
        public static int FinishNowGems(long secondsLeft, double minutesPerGem)
        {
            if (secondsLeft <= 0) return 0;
            double per = Math.Max(0.1, minutesPerGem) * 60.0;
            return Math.Max(1, (int)Math.Ceiling(secondsLeft / per));
        }

        public static int Stock(WorkshopData w, string id)
        {
            foreach (var s in w.stock) if (s.id == id) return s.count;
            return 0;
        }

        public static void AddStock(WorkshopData w, string id, int n)
        {
            if (n <= 0 || string.IsNullOrEmpty(id)) return;
            foreach (var s in w.stock)
                if (s.id == id) { s.count += n; return; }
            w.stock.Add(new StockData { id = id, count = n });
        }

        /// <summary>Uses one. False when there is none.</summary>
        public static bool Use(WorkshopData w, string id)
        {
            foreach (var s in w.stock)
            {
                if (s.id != id || s.count <= 0) continue;
                s.count--;
                return true;
            }
            return false;
        }
    }
}
