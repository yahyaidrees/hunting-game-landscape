using System.Text;
using Game.UI;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>The hunt screen's own menu: building it alone, and the developer's readout (state, distances, wind), which
    /// players never see.</summary>
    static class HudMenu
    {
        /// <summary>The screen alone, in seconds. A meadow build makes it too; the scene holds the prefab, so it follows.</summary>
        [MenuItem("Game/UI/Build The Hunt Screen")]
        static void BuildScreen()
        {
            var log = new StringBuilder("[hunt screen]\n");
            HuntHudBuilder.Build(log);
            AssetDatabase.SaveAssets();
            Debug.Log(log);
        }

        const string Readout = "Game/UI/Hunt Readout For Developers";

        [MenuItem(Readout)]
        static void ToggleReadout()
        {
            PlayerPrefs.SetInt(DevOverlay.ShowKey, PlayerPrefs.GetInt(DevOverlay.ShowKey, 0) == 1 ? 0 : 1);
            PlayerPrefs.Save();
        }

        [MenuItem(Readout, true)]
        static bool ReadoutState()
        {
            Menu.SetChecked(Readout, PlayerPrefs.GetInt(DevOverlay.ShowKey, 0) == 1);
            return true;
        }
    }
}
