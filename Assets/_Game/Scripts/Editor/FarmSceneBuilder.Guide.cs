using Game.Editor.UiKit;
using Game.UI;
using Game.UI.Farm;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>The ranger's words on a new player's first farm visit (Gate C): the strip with their picture, and the arrow.</summary>
    public static partial class FarmSceneBuilder
    {
        const string RangerPortrait = "Assets/_Game/Art/UI/Portraits/P_Ranger.png";

        static FarmGuide GuideUi(RectTransform safe)
        {
            var guide = Kit.Stretch(Kit.Rect("Guide", safe));
            var strip = Card(guide, "Strip", new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(872f, 176f));   // FarmGuide sets its place and width
            var paper = Child<Image>(strip, "Paper");
            var button = strip.gameObject.AddComponent<Button>();
            button.targetGraphic = paper;
            strip.gameObject.AddComponent<KitButton>();
            var group = strip.gameObject.AddComponent<CanvasGroup>();

            var frame = Kit.Place(Kit.Rect("Portrait", strip), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(124f, 124f), new Vector2(0f, 0.5f));
            Kit.Image(frame, null, new Color(Ink.r, Ink.g, Ink.b, 0.55f));
            Kit.Image(Kit.Stretch(Kit.Rect("Picture", frame), 4f, 4f, 4f, 4f), AssetDatabase.LoadAssetAtPath<Sprite>(RangerPortrait), Color.white);
            var speaker = Kit.TextChild(strip, "Speaker", "Ranger", Kit.Font.BodyBold, 27f, UiPalette.Forest, TextAlignmentOptions.MidlineLeft);
            var sr = speaker.rectTransform;
            sr.anchorMin = new Vector2(0f, 1f); sr.anchorMax = Vector2.one; sr.pivot = new Vector2(0.5f, 1f);
            sr.offsetMin = new Vector2(174f, -54f); sr.offsetMax = new Vector2(-30f, -20f);
            var line = Kit.TextChild(strip, "Line", "", Kit.Font.Body, 31f, Ink, TextAlignmentOptions.TopLeft);
            Kit.Stretch(line.rectTransform, 174f, 18f, 30f, 56f);
            line.enableAutoSizing = true; line.fontSizeMin = 22f; line.fontSizeMax = 31f;   // two lines, three in longer languages

            // the hunts' arrow (GrayboxR01Builder's coach)
            var pointer = Kit.Place(Kit.Rect("Pointer", guide), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 116f), new Vector2(0.5f, 0.5f));
            pointer.gameObject.AddComponent<CanvasRenderer>();
            var arrow = pointer.gameObject.AddComponent<ArrowGraphic>();
            arrow.color = UiPalette.Amber;
            arrow.raycastTarget = false;
            var shade = pointer.gameObject.AddComponent<Shadow>();
            shade.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shade.effectDistance = new Vector2(3f, -3f);
            pointer.gameObject.SetActive(false);

            var comp = guide.gameObject.AddComponent<FarmGuide>();
            Kit.SetRefs(comp, ("strip", strip), ("group", group), ("button", button), ("speaker", speaker), ("line", line), ("pointer", pointer));
            return comp;
        }
    }
}
