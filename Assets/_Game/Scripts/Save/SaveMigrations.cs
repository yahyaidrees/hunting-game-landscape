using System;
using System.Collections.Generic;

namespace Game.Save
{
    /// <summary>
    /// Brings a save written by an older game version up to <see cref="SaveData.CurrentVersion"/>, one step per
    /// version. A file from a NEWER version (a player went back to an old build) is read as it is: unknown fields
    /// are dropped by JsonUtility, so it is not written back until the player is on the newer build again
    /// (see <see cref="SaveGame"/>).
    /// </summary>
    public static class SaveMigrations
    {
        /// <summary>Step from version N to N+1, keyed by N.</summary>
        static readonly Dictionary<int, Action<SaveData>> steps = new Dictionary<int, Action<SaveData>>
        {
            // 2 (M3): hunter XP arrived. Players who already won hunts get what those wins and stars would have paid at
            // the first values (100 a win, 50 a star), so nobody starts again at level 1.
            { 1, d => { if (d.hunterXp == 0) d.hunterXp = d.huntsDone.Count * 100 + d.TotalStars * 50; } },
        };

        /// <summary>True when anything changed.</summary>
        public static bool Migrate(SaveData data)
        {
            data.FillNulls();
            if (data.version <= 0) data.version = 1;
            bool changed = false;
            while (data.version < SaveData.CurrentVersion)
            {
                if (steps.TryGetValue(data.version, out var step)) step(data);
                data.version++;
                changed = true;
            }
            return changed;
        }
    }

    /// <summary>The PlayerPrefs calls the importer needs (PlayerPrefs itself in the game, a dictionary in tests).</summary>
    public interface IPrefsReader
    {
        bool HasKey(string key);
        int GetInt(string key, int fallback);
    }

    /// <summary>
    /// Reads progress kept in PlayerPrefs before the save file existed, once, when the save is created:
    /// <list type="bullet">
    /// <item>the relaunch's own playtest keys (intro_seen, raid_seen, hunt_done_&lt;id&gt;), so testers keep their place;</item>
    /// <item>the old game's keys (same app id, so an update keeps them): a player with any of them is a veteran
    /// (decision 7: a rifle skin and 100 gems, given by the wallet), <c>ShowAds = 0</c> means ads were removed and
    /// <c>BuyEverything = 1</c> means everything was unlocked (Phase 2 plan, M1).</item>
    /// </list>
    /// The old keys are only read, never changed or deleted.
    /// </summary>
    public static class LegacyPrefsImport
    {
        /// <summary>Hunts that were saved as hunt_done_&lt;id&gt; in PlayerPrefs (playtest builds 101 to 105).</summary>
        public static readonly string[] PrefsHuntIds = { "R01_H01", "R01_H02" };

        /// <summary>Keys only the old game wrote (docs: OldProjectInventory, "Main keys").</summary>
        public static readonly string[] OldGameKeys = { "Coins", "OpenLevels", "levelno", "Gun", "OtherGun", "LevelSelected", "ModeSelected" };

        public static void Import(SaveData data, IPrefsReader prefs)
        {
            if (prefs.GetInt("intro_seen", 0) == 1) data.story.introSeen = true;
            if (prefs.GetInt("raid_seen", 0) == 1) data.story.raidSeen = true;
            foreach (var id in PrefsHuntIds)
                if (prefs.GetInt("hunt_done_" + id, 0) == 1) data.MarkHuntDone(id);

            var v = data.veteran;
            if (v.oldSaveChecked) return;
            v.oldSaveChecked = true;
            foreach (var key in OldGameKeys)
                if (prefs.HasKey(key)) { v.isVeteran = true; break; }
            if (prefs.HasKey("Coins")) v.oldCoins = Math.Max(0, prefs.GetInt("Coins", 0));
            if (prefs.HasKey("ShowAds") && prefs.GetInt("ShowAds", 1) == 0) data.entitlements.noAds = true;
            if (prefs.GetInt("BuyEverything", 0) == 1) data.entitlements.unlockAll = true;
            if (data.entitlements.noAds || data.entitlements.unlockAll) v.isVeteran = true;
        }
    }
}
