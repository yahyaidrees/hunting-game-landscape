using System.IO;
using System.Text;
using Game.Economy;
using Game.Hunt;
using Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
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

        static readonly Color Parchment = new Color32(0xEF, 0xE4, 0xCC, 0xFF);
        static readonly Color Forest = new Color32(0x2F, 0x4A, 0x36, 0xFF);
        static readonly Color Ink = new Color32(0x24, 0x2A, 0x22, 0xFF);
        static readonly Color Amber = new Color32(0xE9, 0xA2, 0x3B, 0xFF);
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

        /// <summary>Builds a scene beside whatever is open (the open scenes are not touched), saves it and closes it.</summary>
        static void BuildScene(string path, System.Action fill)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try { fill(); }
            finally
            {
                EditorSceneManager.SaveScene(scene, path);
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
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

        static RectTransform AddCanvas(string name, bool input)
        {
            var root = new GameObject(name, typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;   // plan section 12: scale by height
            if (input)
            {
                root.AddComponent<GraphicRaycaster>();
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.AddComponent<InputSystemUIInputModule>();
            }
            var bg = Rect("Background", root.transform);
            Stretch(bg);
            bg.gameObject.AddComponent<Image>().color = Night;
            var safe = Rect("SafeArea", root.transform);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            return safe;
        }

        static void BuildBoot()
        {
            AddCamera();
            var safe = AddCanvas("BootCanvas", false);
            var title = Label("Title", safe, "Farmer of the Jungle", 96, Parchment, TextAnchor.MiddleCenter, FontStyle.Bold);
            Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1600f, 140f));
            var band = Rect("Band", safe);
            Place(band, new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(520f, 8f));
            band.gameObject.AddComponent<Image>().color = Amber;
            var status = Label("Status", safe, UiStrings.Loading.english, 34, new Color(Parchment.r, Parchment.g, Parchment.b, 0.7f), TextAnchor.MiddleCenter);
            Place(status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(900f, 60f));

            var view = new GameObject("Boot").AddComponent<BootView>();
            SetRefs(view, ("catalog", AssetDatabase.LoadAssetAtPath<HuntCatalog>(CatalogPath)), ("status", status));
        }

        // ---------- small UI helpers ----------

        static Font font;
        static Font UiFont => font ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform r, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            r.anchoredPosition = position;
            r.sizeDelta = size;
        }

        static Text Label(string name, Transform parent, string text, int size, Color color, TextAnchor align, FontStyle style = FontStyle.Normal)
        {
            var t = Rect(name, parent).gameObject.AddComponent<Text>();
            t.font = UiFont; t.text = text; t.fontSize = size; t.color = color; t.alignment = align; t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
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
