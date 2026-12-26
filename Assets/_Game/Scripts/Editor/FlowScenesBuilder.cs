using System.IO;
using System.Text;
using Game.Economy;
using Game.Editor.UiKit;
using Game.Hunt;
using Game.UI;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// Builds the M1 flow (Phase 2 plan): the economy and story-hunt data, the "UI" string table, the Boot scene
    /// and the Farm scene (the home screen; M2 turns it into the 3D farm), and the build's scene order. The scenes
    /// are rebuilt from scratch each time; the data assets are created once and then only completed, so values
    /// tuned in the editor stay.
    /// </summary>
    public static class FlowScenesBuilder
    {
        const string EconomyPath = "Assets/_Game/Data/Economy/Resources/" + EconomyConfig.ResourceName + ".asset";
        const string ProgressionPath = "Assets/_Game/Data/Economy/Resources/" + ProgressionConfig.ResourceName + ".asset";
        const string CatalogPath = "Assets/_Game/Data/Hunts/HuntCatalog_Story.asset";
        static readonly string[] StoryHunts =
        {
            "Assets/_Game/Data/Hunts/Hunt_R01_01_GoatPen.asset",
            "Assets/_Game/Data/Hunts/Hunt_R01_02_SheepThief.asset",
            "Assets/_Game/Data/Hunts/Hunt_R01_03_HenHouse.asset",
            "Assets/_Game/Data/Hunts/Hunt_R01_04_Jackal.asset",
            "Assets/_Game/Data/Hunts/Hunt_R01_05_GreyWolf.asset",
            "Assets/_Game/Data/Hunts/Hunt_R01_06_Vixen.asset",
            "Assets/_Game/Data/Hunts/Hunt_R01_07_Pack.asset", "Assets/_Game/Data/Hunts/Hunt_R01_08_JackalCache.asset",
            "Assets/_Game/Data/Hunts/Hunt_R01_09_FoxGrass.asset",
            "Assets/_Game/Data/Hunts/Hunt_R01_10_PackLeader.asset",
        };

        static readonly Color Night = new Color32(0x16, 0x1F, 0x18, 0xFF);

        [MenuItem("Game/Flow/Build Boot and Farm Scenes")]
        static void Menu() => Debug.Log(Build());

        public static string Build()
        {
            var log = new StringBuilder("[flow] ");
            EnsureEconomy(log);
            EnsureProgression(log);
            EnsureCatalog(log);
            log.AppendLine().Append(LocalizationSetup.Sync()).AppendLine();
            AssetDatabase.SaveAssets();

            BuildScene(GameScenes.Boot, BuildBoot);
            log.AppendLine().Append(FarmSceneBuilder.Build()).AppendLine();
            GameScenes.ApplyToBuildSettings();
            log.Append("scenes in the build: ").Append(string.Join(", ", GameScenes.Paths));
            return log.ToString();
        }

        // ---------- data ----------

        static void EnsureEconomy(StringBuilder log)
        {
            if (AssetDatabase.LoadAssetAtPath<EconomyConfig>(EconomyPath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(EconomyPath));
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<EconomyConfig>(), EconomyPath);
            log.Append("economy config created; ");
        }

        static void EnsureProgression(StringBuilder log)
        {
            if (AssetDatabase.LoadAssetAtPath<ProgressionConfig>(ProgressionPath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(ProgressionPath));
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<ProgressionConfig>(), ProgressionPath);
            log.Append("progression config created; ");
        }

        static void EnsureCatalog(StringBuilder log)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<HuntCatalog>(CatalogPath);
            if (!catalog)
            {
                catalog = ScriptableObject.CreateInstance<HuntCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
                log.Append("hunt catalog created; ");
            }
            var entries = new HuntCatalog.Entry[StoryHunts.Length];
            for (int i = 0; i < StoryHunts.Length; i++)
            {
                var hunt = AssetDatabase.LoadAssetAtPath<HuntDefinition>(StoryHunts[i]);
                if (!hunt) Debug.LogError("[flow] missing hunt " + StoryHunts[i]);
                entries[i] = new HuntCatalog.Entry { hunt = hunt, scene = Game.Core.Flow.SceneFlow.MeadowScene };
            }
            catalog.story = entries;
            EditorUtility.SetDirty(catalog);
        }

        // ---------- scenes ----------

        /// <summary>Builds a scene beside whatever is open (the other open scenes are not touched), saves it and closes it. If
        /// the scene itself is open, the new one takes its place: Unity does not save over an open scene.</summary>
        static void BuildScene(string path, System.Action fill)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var previous = SceneManager.GetActiveScene();
            var open = SceneManager.GetSceneByPath(path);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try { fill(); }
            finally
            {
                bool stays = open.IsValid() && open.isLoaded;
                if (stays) EditorSceneManager.CloseScene(open, true);
                if (!EditorSceneManager.SaveScene(scene, path)) Debug.LogError("[flow] could not save " + path);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                if (!stays) EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void AddCamera()
        {
            var cam = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Night;
            cam.tag = "MainCamera";
            cam.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
        }

        /// <summary>The title card: the game's name on a wooden sign, over the night the game opens in.</summary>
        static void BuildBoot()
        {
            AddCamera();
            var root = new GameObject("BootCanvas", typeof(RectTransform));
            root.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;   // plan section 12: scale by height
            Kit.Image(Kit.Stretch(Kit.Rect("Background", root.transform)), null, Night);
            // the picture fills the screen whatever its shape; on a wide one more of its foot is cut than of its sky
            var picture = Kit.Stretch(Kit.Rect("Picture", root.transform));
            picture.pivot = new Vector2(0.5f, 0.76f);
            Kit.Image(picture, StartArt.Picture, Color.white).preserveAspect = false;
            var fill = picture.gameObject.AddComponent<AspectRatioFitter>();
            fill.aspectRatio = StartArt.Picture.rect.width / StartArt.Picture.rect.height;
            fill.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            Kit.Image(Kit.Stretch(Kit.Rect("Shade", root.transform)), Kit.Sprite("S_Vignette"), new Color(Night.r, Night.g, Night.b, 0.8f), Image.Type.Sliced);
            var safe = Kit.Stretch(Kit.Rect("SafeArea", root.transform));
            safe.gameObject.AddComponent<SafeAreaFitter>();

            // the title in the sky, right of the farmer and the oak
            var sky = Kit.Rect("Sky", safe);
            sky.anchorMin = new Vector2(0.29f, 1f); sky.anchorMax = Vector2.one; sky.pivot = new Vector2(0.5f, 1f);
            sky.offsetMin = new Vector2(0f, -250f); sky.offsetMax = new Vector2(-60f, -40f);
            var title = Kit.TextChild(sky, "Title", "Farmer of the Jungle", Kit.Font.Title, 128f, UiPalette.Parchment, TextAlignmentOptions.Center);
            title.fontSharedMaterial = StartArt.TitleStyle;
            Kit.Stretch(title.rectTransform, 0f, 40f, 0f, 0f);
            FarmSceneBuilder.FitOneLine(title, 60f);
            var middle = new Vector2(0.5f, 0.5f);
            Kit.Image(Kit.Place(Kit.Rect("Line", sky), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(700f, 10f), middle),
                      Kit.Sprite("S_Divider"), UiPalette.Amber, Image.Type.Sliced);
            var tag = Kit.Place(Kit.Rect("StatusTag", safe), new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(620f, 72f), middle);
            Kit.Image(tag, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            var status = Kit.TextChild(tag, "Status", UiStrings.Loading.english, Kit.Font.BodyBold, 34f, UiPalette.Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(status.rectTransform, 30f, 2f, 30f, 4f);
            FarmSceneBuilder.FitOneLine(status, 20f);

            var view = new GameObject("Boot").AddComponent<BootView>();
            SetRefs(view, ("catalog", AssetDatabase.LoadAssetAtPath<HuntCatalog>(CatalogPath)), ("status", status));
        }

        static void SetRefs(Object target, params (string field, Object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in refs)
            {
                var p = so.FindProperty(field);
                if (p == null) { Debug.LogError($"[flow] {target.GetType().Name} has no field '{field}'"); continue; }
                p.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
