using Game.Save;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>Editor helpers for the player's save (the editor's own save, in the editor's persistent data folder).</summary>
    public static class SaveMenu
    {
        [MenuItem("Game/Save/Open Save Folder")]
        static void Open() => EditorUtility.RevealInFinder(SaveGame.FilePath);

        /// <summary>A new player: deletes the save and the PlayerPrefs it would import (the playtest keys). Settings stay.</summary>
        [MenuItem("Game/Save/Start As New Player")]
        public static void NewPlayer()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[save] stop Play mode first"); return; }
            SaveGame.DeleteFiles();
            foreach (var key in new[] { "intro_seen", "raid_seen" }) PlayerPrefs.DeleteKey(key);
            foreach (var id in LegacyPrefsImport.PrefsHuntIds) PlayerPrefs.DeleteKey("hunt_done_" + id);
            PlayerPrefs.Save();
            Debug.Log("[save] deleted: the next Play starts as a new player (night intro, tutorial)");
        }
    }
}
