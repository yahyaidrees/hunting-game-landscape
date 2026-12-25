using Game.Cloud;
using Game.Hunt;
using Game.Save;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>Editor helpers for the player's save (the editor's own save, in the editor's persistent data folder).</summary>
    public static class SaveMenu
    {
        const string StoryCatalogPath = "Assets/_Game/Data/Hunts/HuntCatalog_Story.asset";
        const string OpenMenu = "Game/Save/Open Hunts Up To/";

        [MenuItem("Game/Save/Open Save Folder")]
        static void Open() => EditorUtility.RevealInFinder(SaveGame.FilePath);

        /// <summary>A new player: deletes the save and the PlayerPrefs it would import (the playtest keys). Settings stay.</summary>
        [MenuItem("Game/Save/Start As New Player")]
        public static void NewPlayer()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[save] stop Play mode first"); return; }
            SaveGame.DeleteFiles();
            CloudSave.ForgetNotes();
            foreach (var key in new[] { "intro_seen", "raid_seen" }) PlayerPrefs.DeleteKey(key);
            foreach (var id in LegacyPrefsImport.PrefsHuntIds) PlayerPrefs.DeleteKey("hunt_done_" + id);
            PlayerPrefs.Save();
            Debug.Log("[save] deleted: the next Play starts as a new player (night intro, tutorial)" + CloudHint);
        }

        /// <summary>A farm in the test cloud comes back into any save that is started here.</summary>
        static string CloudHint => TestCloud.On ? ". The test cloud is on: its farm comes back into this save, unless you empty it first (Game > Cloud)" : "";

        [MenuItem(OpenMenu + "Hunt 2")] static void Open2() => OpenHuntsUpTo(2);
        [MenuItem(OpenMenu + "Hunt 3")] static void Open3() => OpenHuntsUpTo(3);
        [MenuItem(OpenMenu + "Hunt 4")] static void Open4() => OpenHuntsUpTo(4);
        [MenuItem(OpenMenu + "Hunt 5")] static void Open5() => OpenHuntsUpTo(5);
        [MenuItem(OpenMenu + "Hunt 6")] static void Open6() => OpenHuntsUpTo(6);
        [MenuItem(OpenMenu + "Hunt 7")] static void Open7() => OpenHuntsUpTo(7);
        [MenuItem(OpenMenu + "Hunt 8")] static void Open8() => OpenHuntsUpTo(8);
        [MenuItem(OpenMenu + "Hunt 9")] static void Open9() => OpenHuntsUpTo(9);
        [MenuItem(OpenMenu + "Hunt 10")] static void Open10() => OpenHuntsUpTo(10);

        /// <summary>Marks the story hunts before hunt <paramref name="number"/> (1 = the tutorial) as won in the
        /// editor's save, so the hunt board opens on that hunt. Nothing is paid; Start As New Player undoes it.</summary>
        public static void OpenHuntsUpTo(int number)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<HuntCatalog>(StoryCatalogPath);
            if (!catalog || number < 1 || number > catalog.story.Length || !catalog.story[number - 1].hunt)
            {
                Debug.LogWarning($"[save] no story hunt {number} in {StoryCatalogPath}");
                return;
            }
            // out of Play mode, read the file as it is now (a copy kept in memory from earlier may be old)
            if (!EditorApplication.isPlaying) SaveGame.UsePath(null);
            int marked = catalog.OpenUpTo(SaveGame.Data, number - 1);
            SaveGame.Save();
            var hunt = catalog.story[number - 1].hunt;
            Debug.Log($"[save] hunt {number} \"{hunt.title}\" is open: {marked} earlier hunt(s) marked as won (nothing paid)" +
                      (EditorApplication.isPlaying ? ". Close and reopen the hunt board to see it." : ". Press Play and open the hunt board.") + CloudHint);
        }
    }
}
