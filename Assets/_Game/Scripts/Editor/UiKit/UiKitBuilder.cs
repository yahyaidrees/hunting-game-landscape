using System.IO;
using System.Text;
using Game.Save;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Editor.UiKit
{
    /// <summary>
    /// Builds the field-journal UI kit (Phase 2 plan, M2): sprites and icons from the generated art, the
    /// TextMesh Pro fonts, the shared prefabs in Prefabs/UI/Kit, and a preview scene (Scenes/Sandbox/UiKitPreview)
    /// showing the farm's top bar and a building panel over a render of the farm, for the owner's style check.
    /// </summary>
    public static class UiKitBuilder
    {
        public const string PreviewScene = "Assets/_Game/Scenes/Sandbox/UiKitPreview/UiKitPreview.unity";
        const string Backdrop = "Assets/_Game/Scenes/Sandbox/UiKitPreview/T_PreviewBackdrop.jpg";

        static Color Ink => UiPalette.Ink;
        static Color Parchment => UiPalette.Parchment;

        [MenuItem("Game/UI/Build UI Kit")]
        static void Menu() => Debug.Log(Build(true));

        public static string Build(bool sprites)
        {
            var log = new StringBuilder("[ui kit]\n");
            if (sprites) log.AppendLine(UiKitSprites.Build());
            log.AppendLine(Kit.EnsureFonts());
            BuildPrefabs(log);
            BuildPreview(log);
            return log.ToString();
        }

        // ---------- prefabs ----------

        static GameObject mainButton, secondaryButton, smallButton, roundButton, counter, panel, statRow, levelBadge;

        static void BuildPrefabs(StringBuilder log)
        {
            mainButton = Kit.SavePrefab(Kit.Button(null, "Kit_ButtonMain", "Upgrade", 'L', UiPalette.Amber, Ink).gameObject, "Kit_ButtonMain");
            secondaryButton = Kit.SavePrefab(Kit.Button(null, "Kit_ButtonSecondary", "Details", 'M', UiPalette.Leather, Parchment, Kit.Style.Outlined).gameObject, "Kit_ButtonSecondary");
            smallButton = Kit.SavePrefab(Kit.Button(null, "Kit_ButtonSmall", "Collect", 'S', UiPalette.Leather, Parchment, Kit.Style.Outlined).gameObject, "Kit_ButtonSmall");
            roundButton = Kit.SavePrefab(Kit.RoundButton(null, "Kit_RoundButton", Kit.Icon("Settings"), UiPalette.Leather, Color.white).gameObject, "Kit_RoundButton");
            counter = Kit.SavePrefab(MakeCounter(), "Kit_CurrencyCounter");
            panel = Kit.SavePrefab(MakePanel(), "Kit_Panel");
            statRow = Kit.SavePrefab(MakeStatRow(), "Kit_StatRow");
            levelBadge = Kit.SavePrefab(MakeLevelBadge(), "Kit_LevelBadge");
            log.AppendLine("prefabs: main, secondary and small buttons, round button, currency counter, panel, stat row, level badge");
        }

        /// <summary>A dark pill with the currency icon over its left end, the balance, and a small amber plus.</summary>
        static GameObject MakeCounter()
        {
            var r = Kit.Rect("Kit_CurrencyCounter", null);
            r.sizeDelta = new Vector2(300f, 72f);
            Kit.Image(r, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            var icon = Kit.Place(Kit.Rect("Icon", r), new Vector2(0f, 0.5f), new Vector2(-18f, 0f), new Vector2(96f, 96f), new Vector2(0f, 0.5f));
            Kit.Image(icon, Kit.Icon("Coin"), Color.white);
            var amount = Kit.TextChild(r, "Amount", "0", Kit.Font.BodyBold, 42f, Parchment, TextAlignmentOptions.MidlineLeft, Kit.Style.Outlined);
            Kit.Stretch(amount.rectTransform, 88f, 0f, 70f, 0f);
            var plus = Kit.RoundButton(r, "Plus", Kit.Sprite("S_Plus"), UiPalette.Amber, Ink, 60f, 0.55f);
            Kit.Place((RectTransform)plus.transform, new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(60f, 60f), new Vector2(1f, 0.5f));
            var c = r.gameObject.AddComponent<CurrencyCounter>();
            Kit.SetRefs(c, ("amount", amount), ("plus", plus));
            return r.gameObject;
        }

        /// <summary>
        /// A full-screen panel: dim backdrop (tap to close), drop shadow, parchment card, wooden header with the
        /// title, a round close button, and an empty Body to fill.
        /// </summary>
        static GameObject MakePanel()
        {
            var root = Kit.Rect("Kit_Panel", null);
            Kit.Stretch(root);
            root.gameObject.AddComponent<CanvasGroup>();
            var dim = Kit.Stretch(Kit.Rect("Dim", root));
            var dimImg = Kit.Image(dim, null, new Color(0.04f, 0.05f, 0.04f, 0.62f), Image.Type.Simple, true);
            dimImg.preserveAspect = false;
            var dimButton = dim.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;

            var card = Kit.Place(Kit.Rect("Card", root), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 700f), new Vector2(0.5f, 0.5f));
            var shadow = Kit.Stretch(Kit.Rect("Shadow", card), -34f, -46f, -34f, -22f);
            Kit.Image(shadow, Kit.Sprite("S_Shadow"), Color.white, Image.Type.Sliced);
            var paper = Kit.Stretch(Kit.Rect("Paper", card));
            Kit.Image(paper, Kit.Sprite("S_Panel"), Color.white, Image.Type.Tiled, true);
            var header = Kit.Rect("Header", card);
            header.anchorMin = new Vector2(0f, 1f); header.anchorMax = Vector2.one; header.pivot = new Vector2(0.5f, 1f);
            header.offsetMin = new Vector2(5f, -97f); header.offsetMax = new Vector2(-5f, -5f);
            Kit.Image(header, Kit.Sprite("S_Header"), Color.white, Image.Type.Tiled);
            var title = Kit.TextChild(header, "Title", "Title", Kit.Font.Title, 52f, Parchment, TextAlignmentOptions.Center, Kit.Style.Outlined);
            Kit.Stretch(title.rectTransform, 120f, 4f, 120f, 0f);
            var close = Kit.RoundButton(card, "Close", Kit.Sprite("S_Cross"), UiPalette.Leather, Parchment, 104f, 0.5f);
            Kit.Place((RectTransform)close.transform, Vector2.one, new Vector2(26f, 26f), new Vector2(104f, 104f), Vector2.one);
            var body = Kit.Rect("Body", card);
            Kit.Stretch(body, 48f, 40f, 48f, 124f);

            var p = root.gameObject.AddComponent<KitPanel>();
            Kit.SetRefs(p, ("card", card), ("closeButton", close), ("backdrop", dimButton));
            return root.gameObject;
        }

        /// <summary>Icon, label, current value → next value (the next in forest green).</summary>
        static GameObject MakeStatRow()
        {
            var r = Kit.Rect("Kit_StatRow", null);
            r.sizeDelta = new Vector2(620f, 76f);
            var icon = Kit.Place(Kit.Rect("Icon", r), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(68f, 68f), new Vector2(0f, 0.5f));
            Kit.Image(icon, Kit.Icon("Income"), Color.white);
            var label = Kit.TextChild(r, "Label", "Label", Kit.Font.Body, 34f, new Color(Ink.r, Ink.g, Ink.b, 0.78f), TextAlignmentOptions.MidlineLeft);
            Kit.Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(88f, 0f), new Vector2(230f, 60f), new Vector2(0f, 0.5f));
            var value = Kit.TextChild(r, "Value", "0", Kit.Font.BodyBold, 36f, Ink, TextAlignmentOptions.MidlineRight);
            Kit.Place(value.rectTransform, new Vector2(0f, 0.5f), new Vector2(318f, 0f), new Vector2(130f, 60f), new Vector2(0f, 0.5f));
            var arrow = Kit.Place(Kit.Rect("Arrow", r), new Vector2(0f, 0.5f), new Vector2(462f, 0f), new Vector2(40f, 40f), new Vector2(0f, 0.5f));
            Kit.Image(arrow, Kit.Sprite("S_Arrow"), UiPalette.Slate);
            var next = Kit.TextChild(r, "Next", "0", Kit.Font.BodyBold, 38f, UiPalette.Forest, TextAlignmentOptions.MidlineLeft);
            Kit.Place(next.rectTransform, new Vector2(0f, 0.5f), new Vector2(514f, 0f), new Vector2(160f, 60f), new Vector2(0f, 0.5f));
            var row = r.gameObject.AddComponent<KitStatRow>();
            Kit.SetRefs(row, ("icon", icon.GetComponent<Image>()), ("label", label), ("value", value), ("arrow", arrow.gameObject), ("next", next));
            return r.gameObject;
        }

        static GameObject MakeLevelBadge()
        {
            var r = Kit.Rect("Kit_LevelBadge", null);
            r.sizeDelta = new Vector2(124f, 124f);
            Kit.Image(r, Kit.Icon("Badge"), Color.white);
            var n = Kit.TextChild(r, "Level", "1", Kit.Font.BodyBold, 50f, Parchment, TextAlignmentOptions.Center, Kit.Style.Outlined);
            Kit.Stretch(n.rectTransform, 0f, 6f, 0f, 0f);
            return r.gameObject;
        }

        // ---------- the preview for the owner's style check ----------

        static void BuildPreview(StringBuilder log)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PreviewScene));
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var cam = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.tag = "MainCamera";
                cam.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;

                var canvasGo = new GameObject("Canvas", typeof(RectTransform));
                canvasGo.layer = 5;
                var canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 1f;
                canvasGo.AddComponent<GraphicRaycaster>();
                var root = (RectTransform)canvasGo.transform;

                var bg = Kit.Stretch(Kit.Rect("Backdrop", root));
                var bgImg = Kit.Image(bg, AssetDatabase.LoadAssetAtPath<Sprite>(Backdrop), Color.white);
                bgImg.preserveAspect = false;

                var safe = Kit.Stretch(Kit.Rect("SafeArea", root));
                safe.gameObject.AddComponent<Game.UI.SafeAreaFitter>();
                BuildTopBar(safe);
                BuildSide(safe);
                BuildBuildingPanel(root);
            }
            finally
            {
                EditorSceneManager.SaveScene(scene, PreviewScene);
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
            log.AppendLine("preview: " + PreviewScene);
        }

        static RectTransform Instance(GameObject prefab, Transform parent, string name = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (name != null) go.name = name;
            return (RectTransform)go.transform;
        }

        static void SetText(Transform t, string child, string text) => t.Find(child).GetComponent<TMP_Text>().text = text;
        static void SetIcon(Transform t, string child, Sprite s) => t.Find(child).GetComponent<Image>().sprite = s;

        /// <summary>The farm's top bar (plan section 12): level at the left; coins, gems and settings at the right.</summary>
        static void BuildTopBar(RectTransform safe)
        {
            var bar = Kit.Rect("TopBar", safe);
            bar.anchorMin = new Vector2(0f, 1f); bar.anchorMax = Vector2.one; bar.pivot = new Vector2(0.5f, 1f);
            bar.offsetMin = new Vector2(0f, -150f); bar.offsetMax = Vector2.zero;

            var badge = Instance(levelBadge, bar, "Level");
            Kit.Place(badge, new Vector2(0f, 1f), new Vector2(28f, -14f), new Vector2(124f, 124f), new Vector2(0f, 1f));
            SetText(badge, "Level", "3");
            var name = Kit.TextChild(bar, "FarmName", "Hill Farm", Kit.Font.Title, 40f, Parchment, TextAlignmentOptions.BottomLeft, Kit.Style.Outlined);
            Kit.Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(166f, -18f), new Vector2(360f, 54f), new Vector2(0f, 1f));
            var xp = Kit.Bar(bar, "Xp", new Vector2(300f, 28f), UiPalette.Amber, 0.42f);
            Kit.Place(xp, new Vector2(0f, 1f), new Vector2(168f, -84f), new Vector2(300f, 28f), new Vector2(0f, 1f));

            var settings = Instance(roundButton, bar, "Settings");
            Kit.Place(settings, Vector2.one, new Vector2(-26f, -18f), new Vector2(104f, 104f), Vector2.one);
            var gems = Instance(counter, bar, "Gems");
            Kit.Place(gems, Vector2.one, new Vector2(-158f, -34f), new Vector2(250f, 72f), Vector2.one);
            SetIcon(gems, "Icon", Kit.Icon("Gem"));
            SetCurrency(gems, Currency.Gems, "100");
            var coins = Instance(counter, bar, "Coins");
            Kit.Place(coins, Vector2.one, new Vector2(-448f, -34f), new Vector2(300f, 72f), Vector2.one);
            SetCurrency(coins, Currency.Coins, "1,250");
        }

        static void SetCurrency(RectTransform counterRect, Currency c, string preview)
        {
            var cc = counterRect.GetComponent<CurrencyCounter>();
            var so = new SerializedObject(cc);
            so.FindProperty("currency").enumValueIndex = (int)c;
            so.ApplyModifiedPropertiesWithoutUndo();
            SetText(counterRect, "Amount", preview);
        }

        /// <summary>The right side: a raid alert above the big Hunt button.</summary>
        static void BuildSide(RectTransform safe)
        {
            var hunt = Kit.Button(safe, "HuntButton", "Hunt", 'L', UiPalette.Amber, Ink);
            Kit.Place((RectTransform)hunt.transform, new Vector2(1f, 0f), new Vector2(-40f, 40f), new Vector2(460f, 120f), new Vector2(1f, 0f));
            var alert = Kit.Button(safe, "RaidAlert", "Wolves near the paddock!", 'M', UiPalette.Alert, Parchment, Kit.Style.Outlined);
            var ar = (RectTransform)alert.transform;
            Kit.Place(ar, new Vector2(1f, 0f), new Vector2(-40f, 180f), new Vector2(460f, 104f), new Vector2(1f, 0f));
            ar.Find("Label").GetComponent<TMP_Text>().fontSize = 34f;

            var collect = Instance(smallButton, safe, "Collect");
            Kit.Place(collect, new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(300f, 84f), Vector2.zero);
            SetText(collect, "Label", "Collect 180");
        }

        /// <summary>One building panel: the goat pen's upgrade.</summary>
        static void BuildBuildingPanel(RectTransform root)
        {
            var p = Instance(panel, root, "GoatPenPanel");
            Kit.Stretch(p);
            var card = p.Find("Card");
            SetText(card.Find("Header"), "Title", "Goat Pen");
            var body = card.Find("Body");

            var pic = Kit.Place(Kit.Rect("Picture", body), new Vector2(0f, 1f), new Vector2(0f, -10f), new Vector2(300f, 300f), new Vector2(0f, 1f));
            Kit.Image(pic, Kit.Icon("GoatPen"), Color.white);
            var level = Kit.TextChild(body, "Level", "Level 2  ›  3", Kit.Font.BodyBold, 38f, Ink, TextAlignmentOptions.Center);
            Kit.Place(level.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -318f), new Vector2(300f, 56f), new Vector2(0f, 1f));

            (string icon, string label, string now, string next)[] rows =
            {
                ("Income", "Income", "40/h", "55/h"),
                ("GoatPen", "Goats", "6", "8"),
                ("Timer", "Build time", "", "5 min"),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var row = Instance(statRow, body, "Stat_" + rows[i].label);
                Kit.Place(row, new Vector2(0f, 1f), new Vector2(360f, -16f - i * 92f), new Vector2(620f, 76f), new Vector2(0f, 1f));
                SetIcon(row, "Icon", Kit.Icon(rows[i].icon));
                SetText(row, "Label", rows[i].label);
                SetText(row, "Value", rows[i].now);
                SetText(row, "Next", rows[i].next);
                if (rows[i].now == "") row.Find("Arrow").gameObject.SetActive(false);
            }
            var divider = Kit.Rect("Divider", body);
            divider.anchorMin = new Vector2(0f, 0f); divider.anchorMax = new Vector2(1f, 0f); divider.pivot = new Vector2(0.5f, 0f);
            divider.offsetMin = new Vector2(0f, 150f); divider.offsetMax = new Vector2(0f, 158f);
            Kit.Image(divider, Kit.Sprite("S_Divider"), new Color(Ink.r, Ink.g, Ink.b, 0.5f), Image.Type.Sliced);

            var costLabel = Kit.TextChild(body, "CostLabel", "Cost", Kit.Font.Body, 34f, new Color(Ink.r, Ink.g, Ink.b, 0.78f), TextAlignmentOptions.MidlineLeft);
            Kit.Place(costLabel.rectTransform, Vector2.zero, new Vector2(0f, 34f), new Vector2(100f, 76f), Vector2.zero);
            float x = 100f;
            foreach (var (icon, amount) in new[] { ("Coin", "300"), ("Wood", "5") })
            {
                var ic = Kit.Place(Kit.Rect("Cost_" + icon, body), Vector2.zero, new Vector2(x, 34f), new Vector2(76f, 76f), Vector2.zero);
                Kit.Image(ic, Kit.Icon(icon), Color.white);
                var t = Kit.TextChild(body, "CostAmount_" + icon, amount, Kit.Font.BodyBold, 42f, Ink, TextAlignmentOptions.MidlineLeft);
                Kit.Place(t.rectTransform, Vector2.zero, new Vector2(x + 82f, 34f), new Vector2(120f, 76f), Vector2.zero);
                x += 210f;
            }
            var up = Instance(mainButton, body, "Upgrade");
            Kit.Place(up, new Vector2(1f, 0f), new Vector2(0f, 14f), new Vector2(460f, 120f), new Vector2(1f, 0f));
            SetText(up, "Label", "Upgrade");
            var note = Kit.TextChild(body, "Note", "Healthy goats earn coins while you are away.", Kit.Font.Body, 28f, UiPalette.Slate, TextAlignmentOptions.TopLeft);
            Kit.Place(note.rectTransform, new Vector2(0f, 0f), new Vector2(360f, 176f), new Vector2(620f, 44f), Vector2.zero);
        }
    }
}
