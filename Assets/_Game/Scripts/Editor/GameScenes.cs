using System.IO;
using System.Linq;
using UnityEditor;

namespace Game.Editor
{
    /// <summary>
    /// The scenes in the build, in order (Phase 2 plan, M1): Boot first (it opens the save and chooses the next
    /// scene), then the Farm, then the Meadow. Every build and the scene builders use this list, so the editor's
    /// build settings and the phone builds always agree. Scenes not built yet are left out.
    /// </summary>
    public static class GameScenes
    {
        public const string Boot = "Assets/_Game/Scenes/Boot/Boot.unity";
        public const string Farm = "Assets/_Game/Scenes/Farm/Farm.unity";
        public const string Meadow = "Assets/_Game/Scenes/Graybox/R01_Meadow_Graybox.unity";

        static readonly string[] order = { Boot, Farm, Meadow };

        /// <summary>The scenes that exist, in build order.</summary>
        public static string[] Paths => order.Where(File.Exists).ToArray();

        /// <summary>Puts the game's scenes first in the editor's build settings (any others stay after them, off).</summary>
        public static void ApplyToBuildSettings()
        {
            var paths = Paths;
            var list = paths.Select(p => new EditorBuildSettingsScene(p, true)).ToList();
            list.AddRange(EditorBuildSettings.scenes.Where(s => !paths.Contains(s.path)).Select(s => new EditorBuildSettingsScene(s.path, false)));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
