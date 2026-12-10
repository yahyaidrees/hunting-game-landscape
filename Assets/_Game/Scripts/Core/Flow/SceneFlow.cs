using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Core.Flow
{
    /// <summary>
    /// Moves between the game's scenes (Phase 2 plan, M1): Boot, then the Farm (home), then a hunt in a region,
    /// then the result, then back to the Farm. The first launch goes from Boot straight into the night intro and
    /// the tutorial. Scenes are in the base download (Boot, Farm, the Meadow); region scenes from Region 2 on
    /// will load through Addressables and their asset packs (plan section 5), behind this same call.
    /// </summary>
    public static class SceneFlow
    {
        public const string BootScene = "Boot";
        public const string FarmScene = "Farm";
        public const string MeadowScene = "R01_Meadow_Graybox";

        /// <summary>The hunt the next region scene plays (from the farm, Hunt again); null: its first unfinished hunt.</summary>
        public static string RequestedHunt { get; set; }

        /// <summary>Raised just before a scene change (the save writes anything pending).</summary>
        public static event Action<string> Leaving;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { RequestedHunt = null; Leaving = null; Loading = false; }

        public static void ToFarm() => Load(FarmScene);

        /// <summary>Plays a hunt: <paramref name="huntId"/> in <paramref name="scene"/> (null: the region's next unfinished hunt).</summary>
        public static void ToHunt(string scene, string huntId)
        {
            if (Loading) return;
            RequestedHunt = huntId;
            Load(string.IsNullOrEmpty(scene) ? MeadowScene : scene);
        }

        /// <summary>A scene is loading (taps on the old one are ignored until it is in).</summary>
        public static bool Loading { get; private set; }

        /// <summary>Loads in the background, so the old scene keeps drawing (and Android sees a live app) meanwhile.</summary>
        public static void Load(string scene)
        {
            if (Loading) return;
            Loading = true;
            Leaving?.Invoke(scene);
            Time.timeScale = 1f;
            var op = SceneManager.LoadSceneAsync(scene);
            if (op == null) { Loading = false; Debug.LogError($"[flow] scene '{scene}' is not in the build"); return; }
            op.completed += _ => Loading = false;
        }

        /// <summary>The scene is in the build (the editor can play scenes that are not).</summary>
        public static bool CanLoad(string scene) => Application.CanStreamedLevelBeLoaded(scene);
    }
}
