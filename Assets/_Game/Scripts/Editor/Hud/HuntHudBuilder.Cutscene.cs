using System.Text;
using Game.Editor.UiKit;
using Game.Hunt;
using Game.UI;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>The cutscenes' own screen: bars, the speaker's words with their portrait, captions, the fade, Skip, and hunt 6's
    /// photo and flash.</summary>
    internal static partial class HuntHudBuilder
    {
        public static void CutsceneScreen(Scene scene, IntroCutscene intro, StringBuilder log)
        {
            foreach (var g in scene.GetRootGameObjects()) if (g.name == "HUD_Intro") Object.DestroyImmediate(g);
            var go = new GameObject("HUD_Intro", typeof(RectTransform)) { layer = 5 };
            SceneManager.MoveGameObjectToScene(go, scene);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            var root = (RectTransform)go.transform;

            RectTransform Bar(string name, float edge)
            {
                var r = Kit.Rect(name, root);
                r.anchorMin = new Vector2(0f, edge); r.anchorMax = new Vector2(1f, edge); r.pivot = new Vector2(0.5f, edge);
                r.anchoredPosition = Vector2.zero; r.sizeDelta = Vector2.zero;
                Plain(r, Color.black);
                return r;
            }
            var top = Bar("TopBar", 1f);
            var bottom = Bar("BottomBar", 0f);
            var safe = Kit.Stretch(Kit.Rect("SafeArea", root));
            safe.gameObject.AddComponent<SafeAreaFitter>();

            // who speaks and what they say, low in the frame over the bottom bar
            var sub = Fitted(safe, "Subtitle", BottomMiddle, new Vector2(0f, 112f), new Vector2(1280f, 128f), 40f, safe);
            var subGroup = Group(sub, false, 0f);
            var (_, picture) = Portrait(sub, LeftMiddle, Vector2.zero, 118f);
            var who = Kit.TextChild(sub, "Speaker", "", Kit.Font.TitleSemi, 32f, UiPalette.Amber, TextAlignmentOptions.TopLeft, Kit.Style.Outlined);
            FromTop(who.rectTransform, 2f, 38f, 142f, 0f);
            var said = Kit.TextChild(sub, "Line", "", Kit.Font.BodyBold, 38f, Parchment, TextAlignmentOptions.TopLeft, Kit.Style.Outlined);
            Kit.Stretch(said.rectTransform, 142f, 0f, 0f, 40f);
            said.lineSpacing = -10f;
            FitLines(said, 26f);

            // the black screen (over the picture, under Skip), with the trail camera's photo (hunt 6) under it and the flash over both
            var photo = Kit.Stretch(Kit.Rect("Photo", root));
            Plain(photo, Color.black);
            var photoGroup = Group(photo, false, 0f);
            var image = Kit.Stretch(Kit.Rect("Picture", photo)).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            var fit = image.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 16f / 9f;
            var black = Plain(Kit.Stretch(Kit.Rect("Black", root)), Color.black, true);
            var flash = Plain(Kit.Stretch(Kit.Rect("Flash", root)), new Color(1f, 1f, 1f, 0f));
            flash.enabled = false;

            // the place and the time, over the black too
            var cap = Kit.Place(Kit.Rect("Caption", root), Middle, new Vector2(0f, 230f), new Vector2(1500f, 100f), Middle);
            var capGroup = Group(cap, false, 0f);
            var capText = Kit.TextChild(cap, "Text", "", Kit.Font.Title, 60f, Parchment, TextAlignmentOptions.Center, Kit.Style.Outlined);
            Kit.Stretch(capText.rectTransform);
            FarmSceneBuilder.FitOneLine(capText, 34f);

            safe.SetAsLastSibling();
            var skip = Kit.Button(safe, "Skip", UiStrings.CutsceneSkip.english, 'S', UiPalette.Leather, Parchment, Kit.Style.Outlined);
            Kit.Place((RectTransform)skip.transform, TopRight, new Vector2(-30f, -24f), new Vector2(224f, 84f), TopRight);
            skip.image.raycastPadding = Vector4.one * -20f;
            var word = LabelOf(skip);
            word.fontSize = 38f;
            Kit.Stretch(word.rectTransform, 22f, 6f, 82f, 6f);
            FarmSceneBuilder.FitOneLine(word, 22f);
            Kit.Image(Kit.Place(Kit.Rect("Arrow", skip.transform), new Vector2(1f, 0.5f), new Vector2(-26f, 0f), new Vector2(44f, 44f), new Vector2(1f, 0.5f)), Kit.Sprite("S_Arrow"), Parchment);
            var skipGroup = Group((RectTransform)skip.transform, true, 0f);

            Kit.SetRefs(go.AddComponent<IntroCutsceneView>(), ("intro", intro), ("canvas", canvas), ("topBar", top), ("bottomBar", bottom),
                ("subtitle", subGroup), ("speaker", who), ("line", said), ("portrait", picture), ("caption", capGroup), ("captionText", capText),
                ("black", black), ("skip", skip), ("skipGroup", skipGroup), ("skipLabel", word),
                ("photo", photoGroup), ("photoImage", image), ("photoFit", fit), ("flash", flash));
            log.AppendLine("cutscene screen: bars, subtitle with portrait, caption, fade, skip, photo and flash");
        }
    }
}
