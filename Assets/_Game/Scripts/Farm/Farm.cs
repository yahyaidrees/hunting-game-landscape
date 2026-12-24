using System;
using Game.Core.Analytics;
using Game.Economy;
using Game.Save;
using UnityEngine;

namespace Game.Farm
{
    /// <summary>Result of asking for an upgrade.</summary>
    public enum UpgradeResult { Started, Free, NotEnough, Blocked }

    /// <summary>
    /// The farm in the running game (Phase 2 plan, M2): <see cref="FarmRules"/> on the player's save, paid
    /// through the <see cref="Wallet"/>, logged to analytics, with events for the screens. The farm scene opens it
    /// with its catalog and ticks it; every change that costs or pays is saved at once, the income in between is
    /// saved with the next save (pause, quit, leaving the scene).
    /// </summary>
    public static class Farm
    {
        public static FarmCatalog Catalog { get; private set; }

        /// <summary>Anything shown on the farm screen changed (income, levels, timers, raid).</summary>
        public static event Action Changed;
        /// <summary>An upgrade finished: the building and its new level.</summary>
        public static event Action<BuildingDefinition, int> UpgradeFinished;
        /// <summary>The farm reached a new level: the level before and after (after the upgrade's own event).</summary>
        public static event Action<int, int> FarmLevelUp;

        static bool raidWas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Catalog = null; Changed = null; UpgradeFinished = null; FarmLevelUp = null; TrapChanged = null; raidWas = false;
        }

        public static FarmData Data => SaveGame.Data.farm;
        public static long Now => SaveGame.Now;

        public static FarmTuning Tuning => new FarmTuning
        {
            storageHours = EconomyValues.StorageHours,
            raidAfterHours = EconomyValues.RaidAfterHours,
            finishMinutesPerGem = EconomyValues.FinishMinutesPerGem,
            freeUpgrades = EconomyValues.FreeUpgrades,
            builders = EconomyValues.Builders,
            trapRaidLossScale = Workshop.Config.trapRaidLossScale,
            woodpileHours = EconomyValues.WoodpileHours,
            woodpileCap = EconomyValues.WoodpileCap,
            upgradeSeconds = EconomyValues.UpgradeSeconds,
        };

        /// <summary>Opens the farm with its buildings: sets it up on the first visit and counts the time away.</summary>
        public static void Open(FarmCatalog catalog)
        {
            Catalog = catalog;
            bool first = !Data.started;
            FarmRules.Setup(Data, catalog, Now);
            if (FarmRules.BeginWoodpile(Data, Tuning, Now)) SaveGame.Save();
            if (first)
            {
                // the tutorial hunt was won before the farm existed: the first raid comes a day after it
                AnalyticsEvents.Log("farm_start");
                SaveGame.Save();
            }
            raidWas = RaidActive;
            Tick();
        }

        /// <summary>Counts income and finishes due upgrades; call it often (the screen does every second).</summary>
        public static void Tick()
        {
            if (!Catalog) return;
            var t = Tuning;
            double before = Data.stored;
            int levelBefore = FarmLevel;
            var done = FarmRules.Advance(Data, Catalog, t, Now);
            if (Math.Abs(Data.stored - before) > 1e-9) SaveGame.MarkDirty();
            foreach (var b in done)
            {
                var def = Catalog.Find(b.id);
                AnalyticsEvents.Log("farm_upgrade_done", ("building", b.id), ("level", b.level));
                if (def) UpgradeFinished?.Invoke(def, b.level);
            }
            if (done.Count > 0)
            {
                int levelAfter = FarmLevel;
                if (levelAfter > levelBefore)
                {
                    AnalyticsEvents.Log("level_up", ("track", "farm"), ("level", levelAfter), ("source", "upgrade"));
                    FarmLevelUp?.Invoke(levelBefore, levelAfter);
                }
                SaveGame.Save();
            }

            bool raid = RaidActive;
            if (raid)
            {
                long start = FarmRules.RaidStartUtc(Data, t);
                if (Data.raidLoggedUtc != start)
                {
                    Data.raidLoggedUtc = start;
                    AnalyticsEvents.Log("farm_raid", ("hours_since_hunt", Mathf.RoundToInt((Now - Math.Max(Data.lastHuntWonUtc, Data.startedUtc)) / 3600f)),
                                        ("loss_pct", Mathf.RoundToInt((float)(FarmRules.RaidLoss(Data, Catalog) * 100))));
                    SaveGame.MarkDirty();
                }
            }
            if (done.Count > 0 || raid != raidWas || Math.Abs(Data.stored - before) > 1e-9) Changed?.Invoke();
            raidWas = raid;
        }

        // ---------- what the screen shows ----------

        public static bool RaidActive => Catalog && FarmRules.RaidActive(Data, Tuning, Now);
        /// <summary>The raid's share of the income now (the cage trap halves it while set).</summary>
        public static double RaidLoss => Catalog ? FarmRules.RaidLossAt(Data, Catalog, Tuning, Now) : 0;
        public static double IncomePerHour => Catalog ? FarmRules.IncomePerHour(Data, Catalog, Tuning, Now) : 0;

        // ---------- the cage trap (M4, workshop) ----------

        // ---------- the woodpile ----------

        public static int WoodReady => FarmRules.WoodReady(Data, Tuning, Now);
        public static long WoodNextSeconds => FarmRules.WoodNextSeconds(Data, Tuning, Now);
        public static float WoodProgress => FarmRules.WoodProgress(Data, Tuning, Now);

        /// <summary>Takes the wood at the woodpile into the wallet. Returns how much (0 when none is ready).</summary>
        public static int CollectWood()
        {
            int n = FarmRules.CollectWood(Data, Tuning, Now);
            if (n <= 0) { SaveGame.Save(); return 0; }
            Wallet.Add(Currency.Wood, n, "woodpile", false);
            AnalyticsEvents.Log("woodpile_collect", ("wood", n));
            SaveGame.Save();
            Changed?.Invoke();
            return n;
        }

        /// <summary>The cage trap was set, or sprang.</summary>
        public static event Action TrapChanged;

        public static bool HasTrap => Workshop.Has(WorkshopConfig.CageTrap);
        public static bool TrapActive => FarmRules.TrapActive(Data, Now);
        public static long TrapSecondsLeft => Math.Max(0, Data.trapUntilUtc - Now);
        /// <summary>The trap has been set at least once (before that its tag says "tap to set", not "sprung").</summary>
        public static bool TrapEverSet => Data.trapUntilUtc > 0;

        /// <summary>Sets the cage trap by the paddock for its hours. False when there is none or it is already set.</summary>
        public static bool SetTrap()
        {
            if (!HasTrap || TrapActive) return false;
            Tick();
            Data.trapUntilUtc = Now + (long)Math.Round(Workshop.Config.trapHours * 3600.0);
            AnalyticsEvents.Log("trap_set", ("raid", RaidActive), ("hours", Workshop.Config.trapHours));
            SaveGame.Save();
            TrapChanged?.Invoke();
            Changed?.Invoke();
            return true;
        }
        public static double Capacity => Catalog ? FarmRules.Capacity(Data, Catalog, Tuning) : 0;
        public static int Waiting => FarmRules.Waiting(Data);
        public static bool NextIsFree => FarmRules.NextIsFree(Data, Tuning);
        /// <summary>Farm XP from the buildings and livestock (0 before the farm is open).</summary>
        public static int FarmXp => Catalog ? FarmRules.FarmXp(Data, Catalog, Progression.FarmXpPerLevel, Progression.FarmXpPerAnimal) : 0;
        public static int FarmLevel => Progression.FarmCurve.Level(FarmXp);
        public static float FarmLevelProgress => Progression.FarmCurve.Progress(FarmXp);
        /// <summary>True when the farm level opens this unlock id (a region); ids no level opens are open.</summary>
        public static bool IsUnlocked(string id)
        {
            int level = Progression.LevelFor(id, out var track);
            if (level <= 0) return true;
            return track == UnlockTrack.Farm ? FarmLevel >= level : Progression.HunterLevel >= level;
        }

        public static BuildingData State(BuildingDefinition def) => def ? Data.Find(def.id) : null;

        public static BuildingLevel Cost(BuildingDefinition def)
        {
            var b = State(def);
            return b == null ? default : FarmRules.UpgradeCost(Data, def, b, Tuning);
        }

        public static UpgradeBlock Block(BuildingDefinition def) => FarmRules.CanStart(Data, def, State(def), Tuning);

        public static bool CanAfford(BuildingLevel cost) =>
            Wallet.CanAfford(Currency.Coins, cost.coins) && Wallet.CanAfford(Currency.Leather, cost.leather) &&
            Wallet.CanAfford(Currency.Wood, cost.wood) && Wallet.CanAfford(Currency.Iron, cost.iron);

        /// <summary>The first currency the player is short of for a price (coins first).</summary>
        public static Currency ShortOf(BuildingLevel cost) =>
            !Wallet.CanAfford(Currency.Coins, cost.coins) ? Currency.Coins
            : !Wallet.CanAfford(Currency.Leather, cost.leather) ? Currency.Leather
            : !Wallet.CanAfford(Currency.Wood, cost.wood) ? Currency.Wood : Currency.Iron;

        public static int UpgradeSeconds(BuildingDefinition def)
        {
            var b = State(def);
            return b == null ? 0 : FarmRules.UpgradeSeconds(b, Tuning);
        }

        public static long SecondsLeft(BuildingDefinition def)
        {
            var b = State(def);
            return b == null ? 0 : FarmRules.SecondsLeft(b, Now);
        }

        public static float Progress(BuildingDefinition def)
        {
            var b = State(def);
            return b == null ? 0f : FarmRules.Progress(b, Now);
        }

        public static int FinishNowGems(BuildingDefinition def) => FarmRules.FinishNowGems(SecondsLeft(def), Tuning);

        // ---------- what the player does ----------

        /// <summary>Puts the waiting income in the wallet, twice over when <paramref name="doubled"/> (the player watched
        /// an ad for it). Returns the coins it came to.</summary>
        public static int Collect(bool doubled = false)
        {
            Tick();
            int n = FarmRules.TakeStored(Data);
            if (n <= 0) return 0;
            Wallet.Add(Currency.Coins, n, "farm_income", false);
            if (doubled) Wallet.Add(Currency.Coins, n, "ad_double_income", false);
            AnalyticsEvents.Log("farm_collect", ("coins", n), ("raid", RaidActive), ("doubled", doubled));
            if (doubled) n *= 2;
            Daily.Count(MissionKind.CollectIncome, n);
            SaveGame.Save();
            Changed?.Invoke();
            return n;
        }

        public static UpgradeResult TryUpgrade(BuildingDefinition def)
        {
            Tick();
            var b = State(def);
            if (FarmRules.CanStart(Data, def, b, Tuning) != UpgradeBlock.None) return UpgradeResult.Blocked;
            bool free = NextIsFree;
            var cost = Cost(def);
            if (!CanAfford(cost)) return UpgradeResult.NotEnough;
            string item = $"upgrade_{def.id}_{b.level + 1}";
            Wallet.TrySpend(Currency.Coins, cost.coins, item, false);
            Wallet.TrySpend(Currency.Leather, cost.leather, item, false);
            Wallet.TrySpend(Currency.Wood, cost.wood, item, false);
            Wallet.TrySpend(Currency.Iron, cost.iron, item, false);
            FarmRules.StartUpgrade(Data, b, Tuning, Now);
            AnalyticsEvents.Log("farm_upgrade_start", ("building", def.id), ("to_level", b.level + 1), ("free", free),
                                ("coins", cost.coins), ("leather", cost.leather), ("wood", cost.wood), ("iron", cost.iron),
                                ("seconds", (int)(b.upgradeEndsUtc - b.upgradeStartedUtc)));
            SaveGame.Save();
            Changed?.Invoke();
            return free ? UpgradeResult.Free : UpgradeResult.Started;
        }

        /// <summary>Finishes the running upgrade for gems. False when there is none or the gems are short.</summary>
        public static bool TryFinishNow(BuildingDefinition def)
        {
            Tick();
            var b = State(def);
            if (b == null || !b.Upgrading) return false;
            int gems = FinishNowGems(def);
            if (!Wallet.TrySpend(Currency.Gems, gems, $"finish_{def.id}_{b.level + 1}", false)) return false;
            AnalyticsEvents.Log("farm_finish_now", ("building", def.id), ("to_level", b.level + 1), ("gems", gems),
                                ("seconds_left", (int)FarmRules.SecondsLeft(b, Now)));
            b.upgradeEndsUtc = Now;
            Tick();
            SaveGame.Save();
            return true;
        }

        /// <summary>Takes time off the running upgrade (the player watched an ad for it); with no more than that left it
        /// is finished. False when none is running.</summary>
        public static bool CutTimer(BuildingDefinition def, int seconds)
        {
            Tick();
            var b = State(def);
            if (b == null || !b.Upgrading || seconds <= 0) return false;
            AnalyticsEvents.Log("farm_timer_cut", ("building", def.id), ("to_level", b.level + 1), ("seconds", seconds),
                                ("seconds_left", (int)FarmRules.SecondsLeft(b, Now)));
            b.upgradeEndsUtc = Math.Max(Now, b.upgradeEndsUtc - seconds);
            Tick();
            SaveGame.Save();
            Changed?.Invoke();
            return true;
        }
    }
}
