using System.Collections;
using Game.Core.Analytics;
using Game.Core.Flow;
using Game.Economy;
using Game.Hunt;
using Game.Save;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The Boot scene (Phase 2 plan, M1): a title card while the save, the wallet's once-only grants and the
    /// string table get ready, then the first scene. A new player (tutorial not finished) goes straight into the
    /// night intro and the tutorial, with no menu before the first hunt; everyone else opens on the farm.
    /// Asset packs: everything the first session needs is in the base download (plan section 5); the content
    /// delivery check joins here with Region 2.
    /// </summary>
    public sealed class BootView : MonoBehaviour
    {
        [SerializeField] HuntCatalog catalog;
        [SerializeField] Text status;
        [Tooltip("Longest wait for the string table before going on in English.")]
        [SerializeField] float maxTableWait = 2f;

        IEnumerator Start()
        {
            float started = Time.realtimeSinceStartup;
            if (status) status.text = UiStrings.Loading.english;
            SaveGame.EnsureLoaded();
            Wallet.GiveOnceGrants();
            float saveReady = Time.realtimeSinceStartup;
            UiText.Preload();
            float until = Time.realtimeSinceStartup + maxTableWait;
            while (LocalizationSettings.HasSettings && !LocalizationSettings.InitializationOperation.IsDone && Time.realtimeSinceStartup < until)
                yield return null;
            float tableReady = Time.realtimeSinceStartup;
            if (status) status.text = UiStrings.Loading.Text;
            yield return null;   // the title card is on screen before the long load

            var save = SaveGame.Data;
            string scene, hunt = null;
#if GAME_PERFLAB
            bool perfLab = true;   // performance builds measure the hunt
#else
            bool perfLab = false;
#endif
            if (perfLab || !catalog || !catalog.TutorialDone(save) || !SceneFlow.CanLoad(SceneFlow.FarmScene))
            {
                var first = catalog ? catalog.Next(save) : default;
                scene = !string.IsNullOrEmpty(first.scene) ? first.scene : SceneFlow.MeadowScene;
                hunt = first.hunt ? first.hunt.huntId : null;
            }
            else scene = SceneFlow.FarmScene;

            AnalyticsEvents.Log("boot", ("to", scene), ("new_save", SaveGame.CreatedThisLaunch), ("veteran", save.veteran.isVeteran),
                                ("hunts_done", save.huntsDone.Count), ("ms", Ms(started, Time.realtimeSinceStartup)), ("save_ms", Ms(started, saveReady)), ("text_ms", Ms(saveReady, tableReady)),
                                ("since_launch_ms", Ms(0f, started)));
            if (hunt != null) SceneFlow.ToHunt(scene, hunt); else SceneFlow.Load(scene);
        }

        static int Ms(float from, float to) => Mathf.RoundToInt((to - from) * 1000f);
    }
}
