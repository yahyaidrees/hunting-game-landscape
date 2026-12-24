using Game.Economy;
using Game.Save;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The hunter pass in the editor's save (<see cref="HunterPass"/>): start over, points, and a season's end without
    /// waiting four weeks for it. Works in Play mode too: the farm looks at the pass every second. Nothing here is in a
    /// build.
    /// </summary>
    public static class PassMenu
    {
        /// <summary>The save forgets its seasons. The first begins at the next farm visit, for which the workshop must
        /// stand (it is put up here if it does not).</summary>
        [MenuItem("Game/Pass/Start Over With The First Season")]
        static void StartOver()
        {
            Load();
            SaveGame.Data.pass = new PassData();
            bool built = !Workshop.Built;
            if (built) SaveGame.Data.workshop.buildDay = PassRules.AddDays(Daily.Today, -1);
            SaveGame.Save();
            Debug.Log("[pass] forgotten: the first season begins at the next farm visit" + (built ? " (and the workshop stands now)" : "") + ". What was taken stays");
        }

        [MenuItem("Game/Pass/Add 100 Points")]
        static void Points()
        {
            Load();
            if (HunterPass.Add(100, "editor_menu") == 0) { Debug.LogWarning("[pass] no season yet: it begins at the farm once the workshop stands"); return; }
            SaveGame.Save();
            Debug.Log($"[pass] 100 points: step {HunterPass.Reached} of {HunterPass.Steps}, {HunterPass.Waiting} reward(s) waiting");
        }

        /// <summary>As if today were the day after the season's last: the farm pays what is waiting, shows the card, and
        /// the next season begins.</summary>
        [MenuItem("Game/Pass/End The Season Now")]
        static void End()
        {
            Load();
            if (!HunterPass.Open) { Debug.LogWarning("[pass] no season is running"); return; }
            var s = SaveGame.Data.pass.season;
            int days = PassRules.DaysBetween(s.firstDay, s.lastDay);
            s.lastDay = PassRules.AddDays(Daily.Today, -1);
            s.firstDay = PassRules.AddDays(s.lastDay, -days);
            SaveGame.Save();
            Debug.Log($"[pass] season {s.number} ended yesterday: the farm says so at the next visit");
        }

        /// <summary>The file as it is now, not a copy from earlier.</summary>
        static void Load()
        {
            if (!EditorApplication.isPlaying) SaveGame.UsePath(null);
        }
    }
}
