using System.Text;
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
    /// The legend's sign on the farm screen (Gate C): the page of the farmer's journal with the drawing of the track, and
    /// the hunt board's page about the pine forest, the region that comes next.
    /// </summary>
    public static partial class FarmSceneBuilder
    {
        /// <summary>A loose sheet of paper, a little askew, with the drawing of the track on it.</summary>
        static RectTransform TrackSheet(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float turn, float margin)
        {
            var sheet = Kit.Place(Kit.Rect("Sheet", parent), anchor, pos, size, anchor);
            sheet.localRotation = Quaternion.Euler(0f, 0f, turn);
            float s = Mathf.Min(size.x, size.y) / 500f;
            Kit.Image(Kit.Stretch(Kit.Rect("Shadow", sheet), -26f * s, -34f * s, -26f * s, -16f * s), Kit.Sprite("S_Shadow"), new Color(1f, 1f, 1f, 0.75f), Image.Type.Sliced);
            Kit.Image(Kit.Stretch(Kit.Rect("Paper", sheet)), Kit.Sprite("S_Panel"), new Color(1f, 0.985f, 0.95f), Image.Type.Tiled);
            var drawing = Kit.Stretch(Kit.Rect("Track", sheet), margin, margin, margin, margin);
            Kit.Image(drawing, LegendArt.Track, Color.white);
            // the tack that holds it
            var tack = Kit.Place(Kit.Rect("Tack", sheet), new Vector2(0.5f, 1f), new Vector2(0f, -18f * s), Vector2.one * Mathf.Max(18f, 38f * s), new Vector2(0.5f, 0.5f));
            Kit.Image(tack, Kit.Sprite("S_Circle"), UiPalette.Bark);
            Kit.Image(Kit.Stretch(Kit.Rect("Brass", tack), 3f, 3f, 3f, 3f), Kit.Sprite("S_Circle"), UiPalette.Amber);
            var shine = Kit.Place(Kit.Rect("Shine", tack), new Vector2(0.36f, 0.66f), Vector2.zero, tack.sizeDelta * 0.26f, new Vector2(0.5f, 0.5f));
            Kit.Image(shine, Kit.Sprite("S_Circle"), new Color(1f, 0.95f, 0.8f, 0.9f));
            return sheet;
        }

        static LegendPanel LegendPanelUi(RectTransform root, StringBuilder log)
        {
            var p = Instance("Kit_Panel", root, "LegendPanel");
            Kit.Stretch(p);
            var card = (RectTransform)p.Find("Card");
            card.sizeDelta = new Vector2(1560f, 880f);
            var body = (RectTransform)card.Find("Body");   // 1464 by 716

            TrackSheet(body, new Vector2(0f, 0.5f), new Vector2(20f, 2f), new Vector2(540f, 600f), 2.4f, 34f);

            var page = Kit.Stretch(Kit.Rect("Page", body), 620f, 0f, 0f, 0f);   // 844 wide
            var heading = Kit.TextChild(page, "Heading", "A track with three toes", Kit.Font.Title, 54f, Ink, TextAlignmentOptions.TopLeft);
            Kit.Place(heading.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -4f), new Vector2(844f, 70f), new Vector2(0f, 1f));
            FitOneLine(heading, 36f);
            var line = Kit.Place(Kit.Rect("Divider", page), new Vector2(0f, 1f), new Vector2(0f, -84f), new Vector2(844f, 8f), new Vector2(0f, 1f));
            Kit.Image(line, Kit.Sprite("S_Divider"), new Color(Ink.r, Ink.g, Ink.b, 0.5f), Image.Type.Sliced);
            var note = Kit.TextChild(page, "Note", "", Kit.Font.Body, 34f, Ink, TextAlignmentOptions.TopLeft);
            Kit.Stretch(note.rectTransform, 0f, 150f, 0f, 112f);
            note.fontStyle = FontStyles.Italic;
            note.lineSpacing = 6f;
            note.enableAutoSizing = true; note.fontSizeMin = 24f; note.fontSizeMax = 34f;

            // the signs found so far, left of the button
            var count = Kit.TextChild(page, "Count", "Three-Toes: sign 1 of 5", Kit.Font.BodyBold, 29f, UiPalette.Forest, TextAlignmentOptions.BottomLeft);
            Kit.Place(count.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 74f), new Vector2(330f, 44f), new Vector2(0f, 0f));
            FitOneLine(count, 22f);
            var signs = new Image[Game.Economy.LegendClues.ThreeToesTotal];
            for (int i = 0; i < signs.Length; i++)
                signs[i] = Kit.Image(Kit.Place(Kit.Rect("Sign" + i, page), new Vector2(0f, 0f), new Vector2(i * 64f, 4f), new Vector2(62f, 62f), new Vector2(0f, 0f)), LegendArt.Track, Color.white);

            var ok = Instance("Kit_ButtonMain", page, "ToBoard");
            Kit.Place(ok, new Vector2(1f, 0f), Vector2.zero, new Vector2(500f, 120f), new Vector2(1f, 0f));
            var okLabel = Child<TMP_Text>(ok, "Label");
            FitOneLine(okLabel, 26f);

            var comp = p.gameObject.AddComponent<LegendPanel>();
            Kit.SetRefs(comp, ("panel", p.GetComponent<KitPanel>()), ("title", Child<TMP_Text>(card, "Header/Title")), ("heading", heading), ("note", note),
                        ("count", count), ("button", ok.GetComponent<Button>()), ("buttonLabel", okLabel), ("voice", GrayboxR01Builder.EnsureLegendVoice(log)));
            var so = new SerializedObject(comp);
            var list = so.FindProperty("signs");
            list.arraySize = signs.Length;
            for (int i = 0; i < signs.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = signs[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            p.gameObject.SetActive(false);
            return comp;
        }

        /// <summary>The hunt board's page about the region that comes next, in the place of a hunt's (780 by 796).</summary>
        static void NextRegionPage(HuntBoardPanel board, RectTransform huntPage)
        {
            var page = Kit.Rect("NextRegionPage", huntPage.parent);
            page.anchorMin = huntPage.anchorMin; page.anchorMax = huntPage.anchorMax;
            page.offsetMin = huntPage.offsetMin; page.offsetMax = huntPage.offsetMax;

            TMP_Text Line(string name, string text, Kit.Font font, float size, Color color, float top, float height)
            {
                var t = Kit.TextChild(page, name, text, font, size, color, TextAlignmentOptions.TopLeft);
                var r = t.rectTransform;
                r.anchorMin = new Vector2(0f, 1f); r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 1f);
                r.offsetMin = new Vector2(0f, -top - height); r.offsetMax = new Vector2(0f, -top);
                return t;
            }
            var soon = Line("Soon", "Coming next", Kit.Font.BodyBold, 32f, UiPalette.Slate, 0f, 44f);
            var divider = Kit.Rect("Divider", page);
            divider.anchorMin = new Vector2(0f, 1f); divider.anchorMax = Vector2.one; divider.pivot = new Vector2(0.5f, 1f);
            divider.offsetMin = new Vector2(0f, -60f); divider.offsetMax = new Vector2(0f, -52f);
            Kit.Image(divider, Kit.Sprite("S_Divider"), new Color(Ink.r, Ink.g, Ink.b, 0.5f), Image.Type.Sliced);

            // the picture keeps its shape on a card of any width
            var frame = Kit.Rect("PictureFrame", page);
            frame.anchorMin = new Vector2(0f, 1f); frame.anchorMax = Vector2.one; frame.pivot = new Vector2(0.5f, 1f);
            frame.offsetMin = new Vector2(0f, -472f); frame.offsetMax = new Vector2(0f, -78f);
            Kit.Image(frame, null, new Color(Ink.r, Ink.g, Ink.b, 0.55f)).preserveAspect = false;
            Kit.Image(Kit.Stretch(Kit.Rect("Picture", frame), 4f, 4f, 4f, 4f), LegendArt.Forest, Color.white).preserveAspect = false;

            var title = Line("Title", "The pine forest", Kit.Font.Title, 52f, Ink, 486f, 66f);
            FitOneLine(title, 34f);
            var text = Line("Text", "", Kit.Font.Body, 31f, Ink, 556f, 124f);
            text.enableAutoSizing = true; text.fontSizeMin = 23f; text.fontSizeMax = 31f;

            // the legend's sign: the drawing hangs here once it was found
            var drawing = TrackSheet(page, new Vector2(0f, 0f), new Vector2(8f, 0f), new Vector2(108f, 112f), -4f, 8f);
            var clue = Kit.TextChild(page, "Clue", "", Kit.Font.BodyBold, 29f, UiPalette.Forest, TextAlignmentOptions.MidlineLeft);
            var cr = clue.rectTransform;
            cr.anchorMin = Vector2.zero; cr.anchorMax = new Vector2(1f, 0f); cr.pivot = new Vector2(0.5f, 0f);
            cr.offsetMin = new Vector2(140f, 4f); cr.offsetMax = new Vector2(-244f, 104f);
            clue.enableAutoSizing = true; clue.fontSizeMin = 21f; clue.fontSizeMax = 29f;
            var read = Instance("Kit_ButtonSmall", page, "ReadClue");
            Kit.Place(read, new Vector2(1f, 0f), new Vector2(0f, 12f), new Vector2(220f, 84f), new Vector2(1f, 0f));

            Kit.SetRefs(board, ("huntPage", huntPage.gameObject), ("regionPage", page.gameObject), ("regionPicture", LegendArt.ForestPin),
                        ("regionSoon", soon), ("regionTitle", title), ("regionText", text), ("clueText", clue), ("clueDrawing", drawing.gameObject),
                        ("clueButton", read.GetComponent<Button>()), ("clueButtonLabel", Child<TMP_Text>(read, "Label")));
            page.gameObject.SetActive(false);
        }
    }
}
