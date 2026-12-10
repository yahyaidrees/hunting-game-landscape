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
        const string CatalogPath = "Assets/_Game/Data/Hunts/HuntCatalog_Story.asset";
        static readonly string[] StoryHunts =
        {
            "Assets/_Game/Data/Hunts/Hunt_R01_01_GoatPen.asset",
            "Assets/_Game/Data/Hunts/Hunt_R01_02_SheepThief.asset",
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
            EnsureCatalog(log);
            log.AppendLine().Append(LocalizationSetup.Sync()).AppendLine();
            AssetDatabase.SaveAssets();

            BuildScene(GameScenes.Boot, BuildBoot);
            BuildScene(GameScenes.Farm, BuildFarm);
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

        static void BuildFarm()
        {
            AddCamera();
            var safe = AddCanvas("FarmCanvas", true);

            // top bar: the wallet
            var bar = Rect("TopBar", safe);
            bar.anchorMin = new Vector2(0f, 1f); bar.anchorMax = Vector2.one; bar.pivot = new Vector2(0.5f, 1f);
            bar.anchoredPosition = Vector2.zero; bar.sizeDelta = new Vector2(0f, 110f);
            bar.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);
            var coins = Label("Coins", bar, "0 coins", 44, Amber, TextAnchor.MiddleLeft, FontStyle.Bold);
            Place(coins.rectTransform, new Vector2(0f, 0.5f), new Vector2(60f, 0f), new Vector2(420f, 90f), new Vector2(0f, 0.5f));
            var gems = Label("Gems", bar, "0 gems", 44, new Color32(0x8F, 0xD3, 0xC9, 0xFF), TextAnchor.MiddleLeft, FontStyle.Bold);
            Place(gems.rectTransform, new Vector2(0f, 0.5f), new Vector2(500f, 0f), new Vector2(380f, 90f), new Vector2(0f, 0.5f));
            var mats = Label("Materials", bar, "", 34, Parchment, TextAnchor.MiddleRight);
            Place(mats.rectTransform, new Vector2(1f, 0.5f), new Vector2(-60f, 0f), new Vector2(820f, 90f), new Vector2(1f, 0.5f));

            // left: the farm (the 3D farm arrives in M2)
            var title = Label("Title", safe, UiStrings.FarmTitle.english, 76, Parchment, TextAnchor.UpperLeft, FontStyle.Bold);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(90f, -180f), new Vector2(760f, 110f), new Vector2(0f, 1f));
            var soon = Label("ComingSoon", safe, UiStrings.FarmComingSoon.english, 34, new Color(Parchment.r, Parchment.g, Parchment.b, 0.7f), TextAnchor.UpperLeft);
            Place(soon.rectTransform, new Vector2(0f, 1f), new Vector2(90f, -300f), new Vector2(700f, 200f), new Vector2(0f, 1f));

            // right: the next hunt
            var card = Card("HuntCard", safe, new Vector2(860f, 640f));
            Place(card, new Vector2(1f, 0.5f), new Vector2(-90f, -50f), new Vector2(860f, 640f), new Vector2(1f, 0.5f));
            var huntLabel = Line("Label", card, 32, Forest, 44f, 44f, FontStyle.Bold);
            var huntTitle = Line("Title", card, 60, Ink, 92f, 80f, FontStyle.Bold);
            var huntBody = Line("Body", card, 32, Ink, 190f, 250f);
            var huntButton = ButtonOn("HuntButton", card, UiStrings.FarmGoHunting.english, Amber, new Vector2(460f, 116f), 46);

            // the veteran welcome (decision 7), over everything
            var welcome = Rect("Welcome", safe.parent);
            Stretch(welcome);
            welcome.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.78f);
            var wCard = Card("Card", welcome, new Vector2(1240f, 760f));
            Place(wCard, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240f, 760f));
            var wTitle = Line("Title", wCard, 64, Ink, 56f, 86f, FontStyle.Bold, TextAnchor.UpperCenter);
            var wBody = Line("Body", wCard, 34, Ink, 170f, 380f, FontStyle.Normal, TextAnchor.UpperCenter);
            var wOk = ButtonOn("OkButton", wCard, UiStrings.WelcomeOk.english, Amber, new Vector2(380f, 104f), 42);
            welcome.gameObject.SetActive(false);

            // the loading cover while the hunt scene loads
            var cover = Rect("Loading", safe.parent);
            Stretch(cover);
            cover.gameObject.AddComponent<Image>().color = new Color(Night.r, Night.g, Night.b, 0.92f);
            var loading = Label("Text", cover, UiStrings.Loading.english, 40, Parchment, TextAnchor.MiddleCenter);
            Stretch(loading.rectTransform);
            cover.gameObject.SetActive(false);

            var view = safe.gameObject.AddComponent<FarmHomeView>();
            SetRefs(view, ("catalog", AssetDatabase.LoadAssetAtPath<HuntCatalog>(CatalogPath)),
                ("coins", coins), ("gems", gems), ("materials", mats),
                ("title", title), ("comingSoon", soon), ("huntLabel", huntLabel), ("huntTitle", huntTitle), ("huntBody", huntBody), ("huntButton", huntButton),
                ("welcome", welcome.gameObject), ("welcomeTitle", wTitle), ("welcomeBody", wBody), ("welcomeOk", wOk),
                ("loadingCover", cover.gameObject), ("loadingText", loading));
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

        /// <summary>A parchment card with the forest band along its top.</summary>
        static RectTransform Card(string name, Transform parent, Vector2 size)
        {
            var card = Rect(name, parent);
            card.sizeDelta = size;
            card.gameObject.AddComponent<Image>().color = new Color(Parchment.r, Parchment.g, Parchment.b, 0.97f);
            var band = Rect("Band", card);
            band.anchorMin = new Vector2(0f, 1f); band.anchorMax = Vector2.one; band.pivot = new Vector2(0.5f, 1f);
            band.anchoredPosition = Vector2.zero; band.sizeDelta = new Vector2(0f, 14f);
            band.gameObject.AddComponent<Image>().color = Forest;
            return card;
        }

        /// <summary>A text line across a card, <paramref name="top"/> pixels from its top.</summary>
        static Text Line(string name, RectTransform card, int size, Color color, float top, float height,
                         FontStyle style = FontStyle.Normal, TextAnchor align = TextAnchor.UpperLeft)
        {
            var t = Label(name, card, "", size, color, align, style);
            var r = t.rectTransform;
            r.anchorMin = new Vector2(0f, 1f); r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0f, -top); r.sizeDelta = new Vector2(-100f, height);
            return t;
        }

        static Button ButtonOn(string name, RectTransform card, string label, Color color, Vector2 size, int fontSize)
        {
            var r = Rect(name, card);
            Place(r, new Vector2(0.5f, 0f), new Vector2(0f, 60f + size.y * 0.5f), size);
            var img = r.gameObject.AddComponent<Image>();
            img.color = color;
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var t = Label("Label", r, label, fontSize, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(t.rectTransform);
            return b;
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
