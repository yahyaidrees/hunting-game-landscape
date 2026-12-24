using System;
using Game.Core.Analytics;
using Game.Save;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>
    /// The workshop in the running game (Phase 2 plan, M4): <see cref="WorkshopRules"/> on the player's save, the
    /// phone's date (the same clock as <see cref="Daily"/>) and the save clock. The farm calls <see cref="Visit"/>
    /// when it opens; hunts use the tools through <see cref="Use"/>.
    /// </summary>
    public static class Workshop
    {
        static WorkshopConfig config;

        /// <summary>It began building, opened, or a craft started, finished early or was collected; or a tool was used.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { config = null; Changed = null; }

        public static WorkshopConfig Config
        {
            get
            {
                if (config) return config;
                config = Resources.Load<WorkshopConfig>(WorkshopConfig.ResourceName);
                if (!config)
                {
                    Debug.LogWarning("[workshop] no WorkshopConfig under Resources; using the defaults in code");
                    config = ScriptableObject.CreateInstance<WorkshopConfig>();
                }
                return config;
            }
        }

        static WorkshopData Data => SaveGame.Data.workshop;
        static long Now => SaveGame.Now;
        static readonly Func<string, bool> Owns = id => SaveGame.Data.Owns(id);
        static readonly Func<string, bool> HuntWon = id => SaveGame.Data.IsHuntDone(id);

        /// <summary>A farm visit: notes the first day, starts building the day after, gives the free tools once it
        /// is built. Returns what happened, for the farm to say so.</summary>
        public static WorkshopVisit Visit()
        {
            int today = Daily.Today;
            var happened = WorkshopVisit.Nothing;
            bool save = false;
            if (WorkshopRules.Begin(Data, today)) save = true;
            if (WorkshopRules.StartBuildIfDue(Data, today))
            {
                AnalyticsEvents.Log("workshop_build_start", ("first_day", Data.firstDay), ("day", today));
                happened = WorkshopVisit.BuildStarted;
                save = true;
            }
            if (WorkshopRules.GiveFree(Data, today, Config.freeWindCheckers))
            {
                AnalyticsEvents.Log("workshop_opened", ("build_day", Data.buildDay), ("day", today));
                happened = WorkshopVisit.Opened;
                save = true;
            }
            if (save) { SaveGame.Save(); Changed?.Invoke(); }
            return happened;
        }

        public static bool Building => WorkshopRules.Building(Data, Daily.Today);
        public static bool Built => WorkshopRules.Built(Data, Daily.Today);
        public static bool Crafting => WorkshopRules.Crafting(Data);
        public static bool Ready => WorkshopRules.Ready(Data, Now);
        public static string CraftingId => Data.crafting;
        public static long SecondsLeft => WorkshopRules.SecondsLeft(Data, Now);
        public static float Progress => WorkshopRules.Progress(Data, Now);
        public static int FinishNowGems => WorkshopRules.FinishNowGems(SecondsLeft, EconomyValues.FinishMinutesPerGem);

        public static Recipe[] Recipes => Config.recipes ?? Array.Empty<Recipe>();

        public static CraftBlock CanCraft(Recipe r)
            => WorkshopRules.CanCraft(Data, r, Daily.Today, Owns, Progression.HunterLevel, HuntWon);

        public static bool CanAfford(Recipe r)
            => Wallet.CanAfford(Currency.Coins, r.coins) && Wallet.CanAfford(Currency.Wood, r.wood)
            && Wallet.CanAfford(Currency.Iron, r.iron) && Wallet.CanAfford(Currency.Leather, r.leather);

        /// <summary>Pays for a recipe and puts it on the bench. False when it is blocked or the money is short.</summary>
        public static bool TryCraft(string id)
        {
            if (!Config.TryFind(id, out var r) || CanCraft(r) != CraftBlock.None || !CanAfford(r)) return false;
            string item = "craft_" + r.id;
            Wallet.TrySpend(Currency.Coins, r.coins, item, false);
            Wallet.TrySpend(Currency.Wood, r.wood, item, false);
            Wallet.TrySpend(Currency.Iron, r.iron, item, false);
            Wallet.TrySpend(Currency.Leather, r.leather, item, false);
            WorkshopRules.StartCraft(Data, r, Now);
            AnalyticsEvents.Log("workshop_craft_start", ("item", r.id), ("seconds", r.seconds), ("coins", r.coins),
                                ("wood", r.wood), ("iron", r.iron), ("leather", r.leather));
            SaveGame.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Finishes the craft on the bench for gems. False when there is none or the gems are short.</summary>
        public static bool TryFinishNow()
        {
            if (!Crafting || Ready) return false;
            int gems = FinishNowGems;
            if (!Wallet.TrySpend(Currency.Gems, gems, "finish_craft_" + Data.crafting, false)) return false;
            AnalyticsEvents.Log("workshop_finish_now", ("item", Data.crafting), ("gems", gems), ("seconds_left", (int)SecondsLeft));
            Data.craftEndsUtc = Now;
            SaveGame.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Takes time off the craft on the bench (the player watched an ad for it); with no more than that left
        /// it is ready. False when none is running.</summary>
        public static bool CutTimer(int seconds)
        {
            if (!Crafting || Ready || seconds <= 0) return false;
            AnalyticsEvents.Log("workshop_timer_cut", ("item", Data.crafting), ("seconds", seconds), ("seconds_left", (int)SecondsLeft));
            Data.craftEndsUtc = Math.Max(Now, Data.craftEndsUtc - seconds);
            SaveGame.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Takes the finished craft. Returns its recipe (default when nothing was ready).</summary>
        public static Recipe Collect()
        {
            if (!Ready || !Config.TryFind(Data.crafting, out var r)) return default;
            if (!WorkshopRules.Collect(Data, r, Now, id => SaveGame.Data.Grant(id))) return default;
            AnalyticsEvents.Log("workshop_collect", ("item", r.id), ("crafted", Data.crafted));
            SaveGame.Save();
            Changed?.Invoke();
            return r;
        }

        public static bool Has(string id) => SaveGame.Data.Owns(id);
        public static int Stock(string id) => WorkshopRules.Stock(Data, id);

        /// <summary>Uses one of a stock tool on a hunt (saved with the hunt's end). False when there is none.</summary>
        public static bool Use(string id, string where)
        {
            if (!WorkshopRules.Use(Data, id)) return false;
            AnalyticsEvents.Log("tool_used", ("tool", id), ("where", where ?? ""), ("left", Stock(id)));
            Changed?.Invoke();
            return true;
        }

        /// <summary>A story hunt that teaches a stock tool lends it: the stock is topped up to at least this many
        /// (hunt 8: three wind checker puffs; hunt 9: three calls). Saved with the hunt's end.</summary>
        public static void Lend(string id, int atLeast)
        {
            int have = Stock(id);
            if (have >= atLeast) return;
            WorkshopRules.AddStock(Data, id, atLeast - have);
            AnalyticsEvents.Log("tool_lent", ("tool", id), ("count", atLeast - have));
            Changed?.Invoke();
        }

        /// <summary>The store gives a workshop thing: an owned one, or uses added to the stock. The caller saves.</summary>
        public static void Give(string id, int uses, string source)
        {
            if (uses > 0) WorkshopRules.AddStock(Data, id, uses);
            else if (!SaveGame.Data.Grant(id)) return;
            AnalyticsEvents.Log("tool_given", ("tool", id), ("count", Math.Max(1, uses)), ("source", source ?? ""));
            SaveGame.MarkDirty();
            Changed?.Invoke();
        }

        public static bool TryRecipe(string id, out Recipe r) => Config.TryFind(id, out r);
    }

    public enum WorkshopVisit { Nothing, BuildStarted, Opened }
}
