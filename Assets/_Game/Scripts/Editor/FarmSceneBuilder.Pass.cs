using System.Text;
using Game.Economy;
using Game.Editor.UiKit;
using Game.UI.Farm;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// The hunter pass on the farm screen (Phase 2 plan, M5): its button over the camera's, there from the player's
    /// first season on, and the panel: the step and the time left on top, the steps side by side in the middle
    /// (everyone's rewards over the rail, premium's under it), "Take all" and premium at the bottom.
    /// </summary>
    public static partial class FarmSceneBuilder
    {
        const string PassConfigPath = "Assets/_Game/Data/Economy/Resources/" + PassConfig.ResourceName + ".asset";

        /// <summary>Creates the pass's values once (tuned values in the asset are kept).</summary>
        static void EnsurePassConfig(StringBuilder log)
        {
            if (AssetDatabase.LoadAssetAtPath<PassConfig>(PassConfigPath)) return;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<PassConfig>(), PassConfigPath);
            AssetDatabase.SaveAssets();
            log.Append("pass config created; ");
        }

        struct PassButtonRefs { public Button button; public TMP_Text title, line, count; public GameObject badge; }

        /// <summary>"Hunter pass" with the step under it, and a badge with the number of rewards waiting.</summary>
        static void PassButton(RectTransform safe, out PassButtonRefs refs)
        {
            var b = Kit.Button(safe, "PassButton", "", 'M', UiPalette.Forest, Parchment, Kit.Style.Outlined, "Pass");
            var r = (RectTransform)b.transform;
            Kit.Place(r, Vector2.zero, new Vector2(40f, 726f), new Vector2(340f, 104f), Vector2.zero);
            Object.DestroyImmediate(r.Find("Label").gameObject);
            Kit.Place((RectTransform)r.Find("Icon"), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(84f, 84f), new Vector2(0f, 0.5f));
            // the badge lies over the title's end of the button: the title stops before it
            var title = Kit.TextChild(r, "Title", "Hunter pass", Kit.Font.TitleSemi, 38f, Parchment, TextAlignmentOptions.BottomLeft, Kit.Style.Outlined);
            Kit.Stretch(title.rectTransform, 104f, 47f, 46f, 8f);
            FitOneLine(title, 24f);
            var line = Kit.TextChild(r, "Line", "Step 4 of 20", Kit.Font.BodyBold, 27f, Parchment, TextAlignmentOptions.TopLeft, Kit.Style.Outlined);
            Kit.Stretch(line.rectTransform, 104f, 10f, 16f, 57f);
            FitOneLine(line, 18f);
            var badge = NumberBadge(r, out var count);
            r.gameObject.SetActive(false);
            refs = new PassButtonRefs { button = b, title = title, line = line, count = count, badge = badge };
        }

        // the panel's measures: a body of 1624 x 736 under the header
        const float PassBodyWidth = 1624f, PassRowsTop = 142f, PassTile = 164f, PassTileHeight = 170f, PassRail = 72f, PassPitch = 176f, PassLabels = 164f;

        static PassPanel PassPanelUi(RectTransform root, StringBuilder log)
        {
            var p = Instance("Kit_Panel", root, "PassPanel");
            Kit.Stretch(p);
            var card = (RectTransform)p.Find("Card");
            card.sizeDelta = new Vector2(1720f, 900f);
            var body = (RectTransform)card.Find("Body");
            Vector2 topLeft = new Vector2(0f, 1f);
            RectTransform At(string name, Transform parent, float x, float y, float w, float h) =>
                Kit.Place(Kit.Rect(name, parent), topLeft, new Vector2(x, -y), new Vector2(w, h), topLeft);

            // ---- on top: the step and the way to the next, the time left and where points come from ----
            Kit.Image(At("Seal", body, 0f, -4f, 116f, 116f), Kit.Icon("PassPoint"), Color.white);
            var step = Kit.Text(At("Step", body, 136f, -4f, 560f, 56f), "Step 4 of 20", Kit.Font.Title, 46f, UiPalette.Forest, TextAlignmentOptions.MidlineLeft);
            FitOneLine(step, 28f);
            var bar = Kit.Bar(body, "Points", new Vector2(520f, 30f), UiPalette.Amber, 0.35f);
            Kit.Place(bar, topLeft, new Vector2(136f, -54f), new Vector2(520f, 30f), topLeft);
            var points = Kit.Text(At("PointsText", body, 136f, 86f, 560f, 38f), "35 of 100 points to the next step", Kit.Font.Body, 28f, SoftInk, TextAlignmentOptions.MidlineLeft);
            FitOneLine(points, 20f);
            const float right = 748f;
            Kit.Image(At("Clock", body, right, -4f, 56f, 56f), Kit.Icon("Timer"), Color.white);
            var time = Kit.Text(At("TimeLeft", body, right + 70f, -4f, 760f, 56f), "Ends in 12 days", Kit.Font.BodyBold, 36f, Ink, TextAlignmentOptions.MidlineLeft);
            FitOneLine(time, 24f);
            var how = Kit.Text(At("How", body, right, 56f, PassBodyWidth - right, 70f), "", Kit.Font.Body, 27f, SoftInk, TextAlignmentOptions.TopLeft);
            how.enableAutoSizing = true; how.fontSizeMin = 18f; how.fontSizeMax = 27f;

            // ---- the steps: a stripe for each row with its name, and the columns scrolling over them ----
            float premiumTop = PassRowsTop + PassTileHeight + PassRail, rowsHeight = 2f * PassTileHeight + PassRail;
            TMP_Text RowLabel(string name, string text, float y, Color stripe, bool locked, out GameObject padlock)
            {
                var row = At(name, body, 0f, y, PassBodyWidth, PassTileHeight);
                Kit.Image(row, null, stripe).preserveAspect = false;
                // the padlock over the name, and the name alone in the middle once it is gone
                var cell = Kit.Place(Kit.Rect("Name", row), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(PassLabels - 16f, PassTileHeight), new Vector2(0f, 0.5f));
                var v = cell.gameObject.AddComponent<VerticalLayoutGroup>();
                v.childAlignment = TextAnchor.MiddleCenter; v.spacing = 4f;
                v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = false; v.childForceExpandHeight = false;
                padlock = null;
                if (locked)
                {
                    var l = Kit.Rect("Padlock", cell);
                    Kit.Image(l, Kit.Icon("Privacy"), Color.white);
                    var le = l.gameObject.AddComponent<LayoutElement>();
                    le.preferredWidth = le.preferredHeight = 64f;
                    padlock = l.gameObject;
                }
                var t = Kit.TextChild(cell, "Label", text, Kit.Font.TitleSemi, 32f, locked ? UiPalette.Leather : UiPalette.Forest, TextAlignmentOptions.Center);
                t.enableAutoSizing = true; t.fontSizeMin = 20f; t.fontSizeMax = 32f;
                var size = t.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = PassLabels - 16f; size.preferredHeight = locked ? 50f : 120f;
                return t;
            }
            var freeLabel = RowLabel("FreeRow", "For everyone", PassRowsTop, new Color(Ink.r, Ink.g, Ink.b, 0.06f), false, out _);
            var premiumLabel = RowLabel("PremiumRow", "Premium", premiumTop, new Color(UiPalette.Amber.r, UiPalette.Amber.g, UiPalette.Amber.b, 0.2f), true, out var padlock);

            var viewport = At("Steps", body, PassLabels, PassRowsTop, PassBodyWidth - PassLabels, rowsHeight);
            var catcher = Kit.Image(viewport, null, new Color(1f, 1f, 1f, 0f), Image.Type.Simple, true);   // drags that begin between two tiles
            catcher.preserveAspect = false;
            const int edge = 18;   // the steps fade out here on both sides
            viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(edge, 0);
            var content = Kit.Rect("Content", viewport);
            content.anchorMin = Vector2.zero; content.anchorMax = new Vector2(0f, 1f); content.pivot = new Vector2(0f, 0.5f);
            content.anchoredPosition = Vector2.zero; content.sizeDelta = new Vector2(20f * PassPitch, 0f);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = true; scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            var column = PassColumn(content, edge);

            // ---- under them: take what is waiting, and premium ----
            var take = Kit.Button(body, "TakeAll", "Take all (3)", 'M', UiPalette.Amber, Ink);
            Kit.Place((RectTransform)take.transform, Vector2.zero, new Vector2(0f, 4f), new Vector2(360f, 104f), Vector2.zero);
            var takeLabel = Child<TMP_Text>(take.transform, "Label");
            FitOneLine(takeLabel, 26f);
            var nothing = Kit.TextChild(body, "Nothing", "", Kit.Font.Body, 28f, SoftInk, TextAlignmentOptions.MidlineLeft);
            Kit.Place(nothing.rectTransform, Vector2.zero, new Vector2(4f, -8f), new Vector2(372f, 128f), Vector2.zero);
            nothing.enableAutoSizing = true; nothing.fontSizeMin = 20f; nothing.fontSizeMax = 28f;

            const float offerX = 400f, offerWidth = PassBodyWidth - offerX;
            var offer = Kit.Place(Kit.Rect("Offer", body), Vector2.zero, new Vector2(offerX, -14f), new Vector2(offerWidth, 140f), Vector2.zero);
            Kit.Image(offer, null, new Color(UiPalette.Amber.r, UiPalette.Amber.g, UiPalette.Amber.b, 0.2f)).preserveAspect = false;
            float words = offerWidth - 24f - 372f;
            var offerTitle = Kit.TextChild(offer, "Title", "Premium: a second reward at every step", Kit.Font.TitleSemi, 38f, UiPalette.Forest, TextAlignmentOptions.MidlineLeft);
            Kit.Place(offerTitle.rectTransform, topLeft, new Vector2(24f, -10f), new Vector2(words, 50f), topLeft);
            FitOneLine(offerTitle, 26f);
            var offerNote = Kit.TextChild(offer, "Note", "", Kit.Font.Body, 26f, Ink, TextAlignmentOptions.TopLeft);
            Kit.Place(offerNote.rectTransform, topLeft, new Vector2(24f, -62f), new Vector2(words, 72f), topLeft);
            offerNote.enableAutoSizing = true; offerNote.fontSizeMin = 18f; offerNote.fontSizeMax = 26f;
            var buy = Kit.Button(offer, "Buy", "$4.99", 'M', UiPalette.Forest, Parchment);
            Kit.Place((RectTransform)buy.transform, new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(330f, 104f), new Vector2(1f, 0.5f));
            var price = Child<TMP_Text>(buy.transform, "Label");
            price.font = Kit.FontAsset(Kit.Font.BodyBold);
            price.fontSharedMaterial = Kit.FontAsset(Kit.Font.BodyBold).material;
            price.fontSize = 46f;
            FitOneLine(price, 24f);
            var bought = Kit.Place(Kit.Rect("Bought", offer), new Vector2(1f, 0.5f), new Vector2(-137f, 0f), new Vector2(92f, 92f), new Vector2(1f, 0.5f));
            Kit.Image(bought, Kit.Sprite("S_Circle"), UiPalette.Forest);
            Kit.Image(Kit.Place(Kit.Rect("Tick", bought), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(58f, 58f), new Vector2(0.5f, 0.5f)), Kit.Sprite("S_Check"), Parchment);
            bought.gameObject.SetActive(false);

            var comp = p.gameObject.AddComponent<PassPanel>();
            Kit.SetRefs(comp, ("panel", p.GetComponent<KitPanel>()), ("title", Child<TMP_Text>(card, "Header/Title")),
                ("step", step), ("points", points), ("pointsFill", bar.Find("Fill")), ("timeLeft", time), ("how", how),
                ("scroll", scroll), ("template", column), ("freeLabel", freeLabel), ("premiumLabel", premiumLabel), ("premiumLock", padlock),
                ("takeAll", take), ("takeAllLabel", takeLabel), ("nothing", nothing), ("offerTitle", offerTitle), ("offerNote", offerNote),
                ("buy", buy), ("price", price), ("bought", bought.gameObject), ("toast", PanelToast(card, 1100f)),
                ("takeCue", GrayboxR01Builder.EnsureToolSounds(log).purchase));
            var so = new SerializedObject(comp);
            so.FindProperty("pitch").floatValue = PassPitch;
            FillPictures(so.FindProperty("pictures"));
            so.ApplyModifiedPropertiesWithoutUndo();
            p.gameObject.SetActive(false);
            return comp;
        }

        /// <summary>A step, copied for each when the panel opens: the rail to the next step first, so that the next
        /// column's number covers its end.</summary>
        static PassStepColumn PassColumn(RectTransform content, float x)
        {
            Vector2 topLeft = new Vector2(0f, 1f);
            var c = Kit.Place(Kit.Rect("Step", content), topLeft, new Vector2(x, 0f), new Vector2(PassTile, 2f * PassTileHeight + PassRail), topLeft);
            float middle = PassTileHeight + PassRail / 2f;
            var rail = Kit.Bar(c, "Rail", new Vector2(PassPitch, 18f), UiPalette.Amber, 0.5f);
            Kit.Place(rail, topLeft, new Vector2(PassTile / 2f, -middle), new Vector2(PassPitch, 18f), new Vector2(0f, 0.5f));
            var free = PassTileUi(c, "Free", 0f, new Color(Ink.r, Ink.g, Ink.b, 0.08f));
            var premium = PassTileUi(c, "Premium", PassTileHeight + PassRail, new Color(UiPalette.Parchment.r, UiPalette.Parchment.g, UiPalette.Parchment.b, 0.55f));
            var circle = Kit.Place(Kit.Rect("Number", c), topLeft, new Vector2(PassTile / 2f, -middle), new Vector2(62f, 62f), new Vector2(0.5f, 0.5f));
            var disc = Kit.Image(circle, Kit.Sprite("S_Circle"), UiPalette.Leather);
            var number = Kit.TextChild(circle, "Text", "1", Kit.Font.BodyBold, 32f, Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(number.rectTransform);

            var comp = c.gameObject.AddComponent<PassStepColumn>();
            Kit.SetRefs(comp, ("free", free), ("premium", premium), ("number", number), ("circle", disc), ("rail", rail.gameObject), ("railFill", rail.Find("Fill")));
            c.gameObject.SetActive(false);
            return comp;
        }

        static PassRewardTile PassTileUi(RectTransform column, string name, float y, Color paper)
        {
            var r = Kit.Place(Kit.Rect(name, column), new Vector2(0.5f, 1f), new Vector2(0f, -y - PassTileHeight / 2f), new Vector2(PassTile, PassTileHeight), new Vector2(0.5f, 0.5f));
            var back = Kit.Image(r, null, paper, Image.Type.Simple, true);
            back.preserveAspect = false;
            var button = r.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var content = Kit.Stretch(Kit.Rect("Content", r));
            var group = content.gameObject.AddComponent<CanvasGroup>();
            var picture = Kit.Image(Kit.Place(Kit.Rect("Picture", content), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(94f, 94f), new Vector2(0.5f, 1f)), Kit.Icon("Coin"), Color.white);
            var amount = Kit.TextChild(content, "Amount", "150 coins", Kit.Font.BodyBold, 27f, Ink, TextAlignmentOptions.Center);
            Kit.Place(amount.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 5f), new Vector2(PassTile - 14f, 58f), new Vector2(0.5f, 0f));
            amount.enableAutoSizing = true; amount.fontSizeMin = 16f; amount.fontSizeMax = 27f;
            var frame = Frame(r, UiPalette.Amber, 6f);
            var tick = Kit.Place(Kit.Rect("Tick", r), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(68f, 68f), new Vector2(0.5f, 1f));
            Kit.Image(tick, Kit.Sprite("S_Circle"), UiPalette.Forest);
            Kit.Image(Kit.Place(Kit.Rect("Mark", tick), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f), new Vector2(0.5f, 0.5f)), Kit.Sprite("S_Check"), Parchment);
            tick.gameObject.SetActive(false);
            var padlock = Kit.Place(Kit.Rect("Padlock", r), Vector2.one, new Vector2(-6f, -6f), new Vector2(42f, 42f), Vector2.one);
            Kit.Image(padlock, Kit.Icon("Privacy"), Color.white);
            padlock.gameObject.SetActive(false);

            var t = r.gameObject.AddComponent<PassRewardTile>();
            Kit.SetRefs(t, ("button", button), ("back", back), ("picture", picture), ("amount", amount), ("frame", frame), ("tick", tick.gameObject),
                ("padlock", padlock.gameObject), ("content", group));
            var so = new SerializedObject(t);
            so.FindProperty("plain").colorValue = paper;
            so.FindProperty("ready").colorValue = new Color(UiPalette.Amber.r, UiPalette.Amber.g, UiPalette.Amber.b, 0.45f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return t;
        }
    }
}
