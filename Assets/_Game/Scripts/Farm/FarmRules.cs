using System;
using System.Collections.Generic;
using Game.Save;

namespace Game.Farm
{
    /// <summary>The economy values the farm rules use (from <see cref="Game.Economy.EconomyValues"/> in the game, fixed in tests).</summary>
    public struct FarmTuning
    {
        public double storageHours;
        public double raidAfterHours;
        public double finishMinutesPerGem;
        public int freeUpgrades;
        public int builders;
        /// <summary>While the cage trap is set, a raid takes this share of what it would (1: no trap effect).</summary>
        public double trapRaidLossScale;
        /// <summary>The woodpile gathers one wood in this many hours, up to <see cref="woodpileCap"/>.</summary>
        public double woodpileHours;
        public int woodpileCap;
        /// <summary>Seconds to build from a level (0-based: 0 is the upgrade from level 1 to 2).</summary>
        public Func<int, int> upgradeSeconds;
    }

    /// <summary>Why an upgrade cannot start.</summary>
    public enum UpgradeBlock { None, MaxLevel, Upgrading, BuildersBusy, NotEnough, Unknown }

    /// <summary>
    /// The farm's rules (plan sections 8 and 9), on the saved <see cref="FarmData"/> and the clock alone, so they
    /// run the same in the game, in tests and for any time away:
    /// - healthy livestock earn coins every hour into a storage that fills in about 8 hours;
    /// - a day after the last won hunt a raid starts, and takes a share of the income until the next win
    ///   (fences lower that share); animals are never lost;
    /// - upgrades run on timers, finish while the game is closed, and the first ones are free.
    /// </summary>
    public static class FarmRules
    {
        /// <summary>Sets the farm up on its first visit and adds any building it does not have yet, at level 1.</summary>
        public static void Setup(FarmData f, FarmCatalog catalog, long now)
        {
            if (!f.started)
            {
                f.started = true;
                f.startedUtc = now;
                f.countedToUtc = now;
            }
            foreach (var def in catalog.buildings)
                if (def && f.Find(def.id) == null) f.buildings.Add(new BuildingData { id = def.id, level = 1 });
        }

        // ---------- the woodpile ----------

        static long WoodSeconds(FarmTuning t) => Math.Max(60L, (long)Math.Round(t.woodpileHours * 3600.0));

        /// <summary>Starts the woodpile with one wood ready (the first visit shows what it does). True when it started now.</summary>
        public static bool BeginWoodpile(FarmData f, FarmTuning t, long now)
        {
            if (f.woodFromUtc != 0) return false;
            f.woodFromUtc = now - WoodSeconds(t);
            return true;
        }

        /// <summary>Wood waiting at the woodpile (0 to the cap).</summary>
        public static int WoodReady(FarmData f, FarmTuning t, long now)
        {
            if (f.woodFromUtc == 0 || now <= f.woodFromUtc) return 0;
            return (int)Math.Min(Math.Max(1, t.woodpileCap), (now - f.woodFromUtc) / WoodSeconds(t));
        }

        /// <summary>Seconds until the next wood (0 when the woodpile is full).</summary>
        public static long WoodNextSeconds(FarmData f, FarmTuning t, long now)
        {
            if (WoodReady(f, t, now) >= Math.Max(1, t.woodpileCap)) return 0;
            long step = WoodSeconds(t);
            if (f.woodFromUtc == 0 || now < f.woodFromUtc) return step;
            return step - (now - f.woodFromUtc) % step;
        }

        /// <summary>How far the next wood is (0..1; 1 when full).</summary>
        public static float WoodProgress(FarmData f, FarmTuning t, long now)
        {
            long step = WoodSeconds(t);
            return (float)(1.0 - WoodNextSeconds(f, t, now) / (double)step);
        }

        /// <summary>
        /// Takes the wood waiting. Time toward the next one is kept, except when the pile was full (it stopped
        /// gathering then, so the count starts again now). A clock moved back restarts it too. Returns the wood taken.
        /// </summary>
        public static int CollectWood(FarmData f, FarmTuning t, long now)
        {
            if (f.woodFromUtc > now) { f.woodFromUtc = now; return 0; }
            int n = WoodReady(f, t, now);
            if (n <= 0) return 0;
            if (n >= Math.Max(1, t.woodpileCap)) f.woodFromUtc = now;
            else f.woodFromUtc += n * WoodSeconds(t);
            return n;
        }

        // ---------- raids ----------

        /// <summary>When the current raid starts (or started): a set time after the last won hunt, or after the farm's start.</summary>
        public static long RaidStartUtc(FarmData f, FarmTuning t)
        {
            long from = Math.Max(f.lastHuntWonUtc, f.startedUtc);
            return from + (long)Math.Round(t.raidAfterHours * 3600.0);
        }

        public static bool RaidActive(FarmData f, FarmTuning t, long now) => f.started && now >= RaidStartUtc(f, t);

        /// <summary>The raid's share of the income (0 to 1): the best defence building's, or the catalog's default.</summary>
        public static double RaidLoss(FarmData f, FarmCatalog c)
        {
            int best = -1;
            foreach (var def in c.buildings)
            {
                if (!def || def.kind != BuildingKind.Defence) continue;
                var b = f.Find(def.id);
                if (b == null) continue;
                int loss = def.Level(b.level).raidLossPercent;
                best = best < 0 ? loss : Math.Min(best, loss);
            }
            return Math.Clamp(best < 0 ? c.raidLossWithoutDefence : best, 0, 100) / 100.0;
        }

        // ---------- income ----------

        /// <summary>Coins an hour from all livestock, with the raid's loss taken off when <paramref name="raid"/>.</summary>
        /// <summary>The cage trap guards the paddock at this moment.</summary>
        public static bool TrapActive(FarmData f, long now) => now < f.trapUntilUtc;

        /// <summary>The raid's share of the income at a moment: the defence's share, scaled down while the trap is set.</summary>
        public static double RaidLossAt(FarmData f, FarmCatalog c, FarmTuning t, long now)
            => RaidLoss(f, c) * (TrapActive(f, now) ? Math.Clamp(t.trapRaidLossScale, 0.0, 1.0) : 1.0);

        public static double IncomePerHour(FarmData f, FarmCatalog c, FarmTuning t, long now)
            => IncomePerHour(f, c, RaidActive(f, t, now), RaidLossAt(f, c, t, now));

        public static double IncomePerHour(FarmData f, FarmCatalog c, bool raid) => IncomePerHour(f, c, raid, RaidLoss(f, c));

        static double IncomePerHour(FarmData f, FarmCatalog c, bool raid, double loss)
        {
            double sum = 0;
            foreach (var def in c.buildings)
            {
                if (!def || def.kind != BuildingKind.Livestock) continue;
                var b = f.Find(def.id);
                if (b != null) sum += def.Level(b.level).incomePerHour;
            }
            return raid ? sum * (1.0 - loss) : sum;
        }

        /// <summary>The storage: what the healthy farm earns in the storage time.</summary>
        public static double Capacity(FarmData f, FarmCatalog c, FarmTuning t) => IncomePerHour(f, c, false) * t.storageHours;

        public static int Waiting(FarmData f) => (int)Math.Floor(f.stored + 1e-6);

        /// <summary>
        /// Counts the income up to <paramref name="now"/> and finishes the upgrades whose time has come, in the order
        /// things happened: income before an upgrade finishes is paid at the old rate, a raid lowers the income from
        /// the moment it starts. A clock set back changes nothing (and gives nothing twice when set forward again).
        /// Returns the buildings whose upgrade finished.
        /// </summary>
        public static List<BuildingData> Advance(FarmData f, FarmCatalog c, FarmTuning t, long now)
        {
            var finished = new List<BuildingData>();
            if (!f.started) return finished;
            long from = f.countedToUtc;
            FinishDue(f, c, from, finished);
            while (from < now)
            {
                long next = now;
                foreach (var b in f.buildings)
                    if (b.Upgrading && b.upgradeEndsUtc > from && b.upgradeEndsUtc < next) next = b.upgradeEndsUtc;
                long raidAt = RaidStartUtc(f, t);
                if (raidAt > from && raidAt < next) next = raidAt;
                if (f.trapUntilUtc > from && f.trapUntilUtc < next) next = f.trapUntilUtc;   // the trap springs

                double rate = IncomePerHour(f, c, t, from);
                double cap = Capacity(f, c, t);
                double add = rate * (next - from) / 3600.0;
                if (f.stored < cap) f.stored = Math.Min(cap, f.stored + add);

                from = next;
                FinishDue(f, c, from, finished);
            }
            if (now > f.countedToUtc) f.countedToUtc = now;
            return finished;
        }

        static void FinishDue(FarmData f, FarmCatalog c, long at, List<BuildingData> finished)
        {
            foreach (var b in f.buildings)
            {
                if (!b.Upgrading || b.upgradeEndsUtc > at) continue;
                var def = c.Find(b.id);
                b.level = def ? Math.Min(def.MaxLevel, b.level + 1) : b.level + 1;
                b.upgradeEndsUtc = 0;
                b.upgradeStartedUtc = 0;
                f.upgradesDone++;
                finished.Add(b);
            }
        }

        /// <summary>
        /// When the storage will be full if nobody collects: counted forward on a copy of the farm, so raids, the
        /// trap and finishing upgrades all count. 0 when it is already full, earns nothing, or will not fill within
        /// <paramref name="withinHours"/>. Exact to <paramref name="stepSeconds"/>.
        /// </summary>
        public static long StorageFullUtc(FarmData f, FarmCatalog c, FarmTuning t, long now, double withinHours = 72, int stepSeconds = 300)
        {
            if (f == null || !c || !f.started) return 0;
            var copy = UnityEngine.JsonUtility.FromJson<FarmData>(UnityEngine.JsonUtility.ToJson(f));
            Advance(copy, c, t, now);
            if (copy.stored >= Capacity(copy, c, t) - 1e-6 || IncomePerHour(copy, c, false) <= 0) return 0;
            long end = now + (long)(withinHours * 3600.0), step = Math.Max(60, stepSeconds);
            for (long at = now + step; at <= end; at += step)
            {
                Advance(copy, c, t, at);
                if (copy.stored >= Capacity(copy, c, t) - 1e-6) return at;
            }
            return 0;
        }

        /// <summary>Takes the whole coins out of the storage (fractions stay) and returns them.</summary>
        public static int TakeStored(FarmData f)
        {
            int n = Waiting(f);
            if (n > 0) f.stored = Math.Max(0, f.stored - n);
            return n;
        }

        // ---------- upgrades ----------

        public static bool NextIsFree(FarmData f, FarmTuning t) => f.upgradesStarted < t.freeUpgrades;

        /// <summary>The price of the next level (all zero when the next upgrade is free, or at the top level).</summary>
        public static BuildingLevel UpgradeCost(FarmData f, BuildingDefinition def, BuildingData b, FarmTuning t)
        {
            if (b.level >= def.MaxLevel || NextIsFree(f, t)) return default;
            return def.Level(b.level + 1);
        }

        public static int UpgradeSeconds(BuildingData b, FarmTuning t) => Math.Max(0, t.upgradeSeconds?.Invoke(b.level - 1) ?? 0);

        public static int BusyBuilders(FarmData f)
        {
            int n = 0;
            foreach (var b in f.buildings) if (b.Upgrading) n++;
            return n;
        }

        /// <summary>Whether an upgrade could start, money aside (the wallet is checked by the caller).</summary>
        public static UpgradeBlock CanStart(FarmData f, BuildingDefinition def, BuildingData b, FarmTuning t)
        {
            if (!def || b == null) return UpgradeBlock.Unknown;
            if (b.Upgrading) return UpgradeBlock.Upgrading;
            if (b.level >= def.MaxLevel) return UpgradeBlock.MaxLevel;
            if (BusyBuilders(f) >= Math.Max(1, t.builders)) return UpgradeBlock.BuildersBusy;
            return UpgradeBlock.None;
        }

        public static void StartUpgrade(FarmData f, BuildingData b, FarmTuning t, long now)
        {
            b.upgradeStartedUtc = now;
            b.upgradeEndsUtc = now + Math.Max(1, UpgradeSeconds(b, t));
            f.upgradesStarted++;
        }

        public static long SecondsLeft(BuildingData b, long now) => b.Upgrading ? Math.Max(0, b.upgradeEndsUtc - now) : 0;

        /// <summary>0 to 1 through the running upgrade.</summary>
        public static float Progress(BuildingData b, long now)
        {
            if (!b.Upgrading) return 0f;
            double total = Math.Max(1, b.upgradeEndsUtc - b.upgradeStartedUtc);
            return (float)Math.Clamp((now - b.upgradeStartedUtc) / total, 0, 1);
        }

        /// <summary>Gems to finish now: one per started block of minutes left, at least one while time is left.</summary>
        public static int FinishNowGems(long secondsLeft, FarmTuning t)
        {
            if (secondsLeft <= 0) return 0;
            double per = Math.Max(0.1, t.finishMinutesPerGem) * 60.0;
            return Math.Max(1, (int)Math.Ceiling(secondsLeft / per));
        }

        // ---------- the farm level (M3: earned from buildings and livestock, plan section 9) ----------

        /// <summary>
        /// Farm XP, worked out from what stands on the farm: a building reaching level L gives <paramref name="perLevel"/> × L
        /// (levels 2 and up), and every animal beyond the starting herd gives <paramref name="perAnimal"/>. Nothing is
        /// saved for it, so it always matches the buildings.
        /// </summary>
        public static int FarmXp(FarmData f, FarmCatalog c, int perLevel, int perAnimal)
        {
            long xp = 0;
            foreach (var def in c.buildings)
            {
                if (!def) continue;
                var b = f.Find(def.id);
                int level = b != null ? Math.Min(b.level, def.MaxLevel) : 1;
                for (int l = 2; l <= level; l++) xp += (long)perLevel * l;
                if (def.kind == BuildingKind.Livestock)
                    xp += (long)perAnimal * Math.Max(0, def.Level(level).animals - def.Level(1).animals);
            }
            return (int)Math.Min(int.MaxValue, Math.Max(0, xp));
        }
    }
}
