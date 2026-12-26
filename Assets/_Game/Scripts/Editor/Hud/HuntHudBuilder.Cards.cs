using System.Linq;
using Game.Editor.UiKit;
using Game.UI;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>The hunt screen's cards: the briefing, the result with its tabs, and the question about an ad for Hunter Sense.</summary>
    internal static partial class HuntHudBuilder
    {
        const float CardSide = 48f;

        /// <summary>A dark cover over the whole screen (it catches touches) with a sheet on it.</summary>
        static RectTransform CardOn(Transform parent, string name, Vector2 size, float dim, out GameObject screen, out TextMeshProUGUI title)
        {
            var cover = Kit.Stretch(Kit.Rect(name, parent));
            Plain(cover, new Color(0.04f, 0.05f, 0.04f, dim), true);
            screen = cover.gameObject;
            var card = Kit.Sheet(cover, "Card", size, out title);
            FarmSceneBuilder.FitOneLine(title, 32f);
            return card;
        }

        static TextMeshProUGUI Words(RectTransform card, string name, Kit.Font font, float size, Color color, TextAlignmentOptions align, float top, float height,
                                     float left = CardSide, float right = CardSide)
        {
            var t = Kit.TextChild(card, name, "", font, size, color, align);
            FromTop(t.rectTransform, top, height, left, right);
            return t;
        }

        /// <summary>A big button at a card's foot.</summary>
        static Button Foot(RectTransform card, string name, string label, Vector2 at, Vector2 size, bool main)
        {
            var b = main ? Kit.Button(card, name, label, 'L', UiPalette.Amber, Ink) : Kit.Button(card, name, label, 'L', UiPalette.Leather, Parchment, Kit.Style.Outlined);
            Kit.Place((RectTransform)b.transform, BottomMiddle, at, size, Middle);
            var l = FarmSceneBuilder.Child<TMP_Text>(b.transform, "Label");
            l.fontSize = 46f;
            FarmSceneBuilder.FitOneLine(l, 26f);
            return b;
        }

        static TMP_Text LabelOf(Button b) => FarmSceneBuilder.Child<TMP_Text>(b.transform, "Label");

        // ---------- the goals: a star and a line each ----------

        static HuntFlowView.GoalRow[] GoalRows(RectTransform card, float top, float step, float left, float width, float text, bool marksNew)
        {
            var rows = new HuntFlowView.GoalRow[Game.Hunt.HuntGoals.Max];
            for (int i = 0; i < rows.Length; i++)
            {
                var r = Kit.Place(Kit.Rect("Goal" + i, card), TopLeft, new Vector2(left, -top - i * step), new Vector2(width, step), TopLeft);
                var star = Kit.Image(Kit.Place(Kit.Rect("Star", r), LeftMiddle, Vector2.zero, Vector2.one * (step - 2f), LeftMiddle), Kit.Sprite("S_StarInk"), UiPalette.Amber);
                var words = Kit.TextChild(r, "Text", "", Kit.Font.Body, text, Ink, TextAlignmentOptions.MidlineLeft);
                Kit.Stretch(words.rectTransform, step + 14f, 0f, marksNew ? 130f : 0f, 0f);
                FarmSceneBuilder.FitOneLine(words, 20f);
                TMP_Text fresh = null;
                if (marksNew)
                {
                    fresh = Kit.TextChild(r, "New", "", Kit.Font.BodyBold, text, UiPalette.Forest, TextAlignmentOptions.MidlineRight);
                    Kit.Place(fresh.rectTransform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(120f, step), new Vector2(1f, 0.5f));
                    FarmSceneBuilder.FitOneLine(fresh, 18f);
                }
                rows[i] = new HuntFlowView.GoalRow { root = r.gameObject, star = star, text = words, fresh = fresh };
            }
            return rows;
        }

        static void Write(SerializedProperty list, HuntFlowView.GoalRow[] rows)
        {
            list.arraySize = rows.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("root").objectReferenceValue = rows[i].root;
                e.FindPropertyRelative("star").objectReferenceValue = rows[i].star;
                e.FindPropertyRelative("text").objectReferenceValue = rows[i].text;
                e.FindPropertyRelative("fresh").objectReferenceValue = rows[i].fresh;
            }
        }

        // ---------- the briefing and the result ----------

        /// <summary>Both cards and their view. Returns the briefing's gear button, which opens the settings.</summary>
        static Button HuntFlow(RectTransform root, out HuntFlowView view)
        {
            var others = root.Cast<Transform>().Select(t => (Object)t.gameObject).ToArray();   // the hunt's own parts, hidden under a card
            var flow = Kit.Stretch(Kit.Rect("HuntFlow", root));
            view = flow.gameObject.AddComponent<HuntFlowView>();
            var gear = Briefing(flow, view);
            Result(flow, view);
            var so = new SerializedObject(view);
            SetArray(so.FindProperty("hideWithCards"), others);
            so.ApplyModifiedPropertiesWithoutUndo();
            return gear;
        }

        static Button Briefing(RectTransform flow, HuntFlowView view)
        {
            const float wide = 1240f, high = 990f, inner = wide - 2f * CardSide;
            var card = CardOn(flow, "Briefing", new Vector2(wide, high), 0.62f, out var screen, out var title);
            Group(card, true);
            card.gameObject.AddComponent<HudPopIn>();

            // the suspect, and the air
            var (_, suspectPicture) = Portrait(card, TopLeft, new Vector2(CardSide, -122f), 136f);
            var suspect = Words(card, "Suspect", Kit.Font.Title, 46f, Ink, TextAlignmentOptions.BottomLeft, 126f, 62f, CardSide + 162f);
            FarmSceneBuilder.FitOneLine(suspect, 28f);
            var needle = Kit.Place(Kit.Rect("WindNeedle", card), TopLeft, new Vector2(CardSide + 186f, -222f), new Vector2(50f, 50f), Middle);
            Kit.Image(needle, Kit.Sprite("S_Needle"), UiPalette.Slate);
            var wind = Words(card, "Wind", Kit.Font.Body, 32f, FarmSceneBuilder.SoftInk, TextAlignmentOptions.MidlineLeft, 197f, 50f, CardSide + 224f);
            FarmSceneBuilder.FitOneLine(wind, 22f);
            Divider(card, 272f, CardSide);

            var body = Words(card, "Body", Kit.Font.Body, 34f, Ink, TextAlignmentOptions.TopLeft, 294f, 288f);
            FitLines(body, 24f);
            // hunt 6, part two: the trail camera's night photo beside the story (the view shows it only then)
            var photo = Kit.Place(Kit.Rect("Photo", card), Vector2.one, new Vector2(-CardSide, -298f), new Vector2(392f, 224f), Vector2.one);
            Plain(photo, Ink);
            var picture = Kit.Stretch(Kit.Rect("Picture", photo), 5f, 5f, 5f, 5f).gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            var caption = Kit.TextChild(photo, "Caption", "", Kit.Font.BodyBold, 26f, UiPalette.Forest, TextAlignmentOptions.Top);
            caption.rectTransform.anchorMin = Vector2.zero; caption.rectTransform.anchorMax = BottomRight; caption.rectTransform.pivot = TopMiddle;
            caption.rectTransform.offsetMin = new Vector2(0f, -44f); caption.rectTransform.offsetMax = new Vector2(0f, -8f);
            FarmSceneBuilder.FitOneLine(caption, 18f);
            photo.gameObject.SetActive(false);

            Divider(card, 594f, CardSide);
            var goalsTitle = Words(card, "GoalsTitle", Kit.Font.TitleSemi, 33f, UiPalette.Forest, TextAlignmentOptions.MidlineLeft, 611f, 42f);
            FarmSceneBuilder.FitOneLine(goalsTitle, 22f);
            var goals = GoalRows(card, 658f, 48f, CardSide, inner, 31f, false);

            // the gun taken along, and Start
            const float foot = 100f, startWide = 470f, gunWide = 644f;
            var start = Foot(card, "StartButton", UiStrings.BriefStart.english, new Vector2((inner - startWide) * 0.5f, foot), new Vector2(startWide, 124f), true);
            var slip = Kit.Place(Kit.Rect("GunButton", card), BottomMiddle, new Vector2(-(inner - gunWide) * 0.5f, foot), new Vector2(gunWide, 124f), Middle);
            var slipBack = Kit.Image(slip, Kit.Sprite("S_Panel"), new Color(0.93f, 0.9f, 0.84f), Image.Type.Tiled, true);
            var gun = slip.gameObject.AddComponent<Button>();
            gun.targetGraphic = slipBack;
            gun.transition = Selectable.Transition.None;
            slip.gameObject.AddComponent<KitButton>();
            var gunPicture = Kit.Image(Kit.Place(Kit.Rect("Picture", slip), LeftMiddle, new Vector2(18f, 0f), new Vector2(262f, 104f), LeftMiddle), Kit.Icon("Rifle"), Color.white);
            var gunName = Kit.TextChild(slip, "Label", "", Kit.Font.TitleSemi, 34f, Ink, TextAlignmentOptions.MidlineLeft);
            Kit.Stretch(gunName.rectTransform, 296f, 10f, 176f, 10f);
            FitLines(gunName, 22f);
            var tag = Kit.Place(Kit.Rect("Change", slip), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(154f, 74f), new Vector2(1f, 0.5f));
            Kit.Image(tag, Kit.Sprite("S_Btn_S"), UiPalette.TintFor(UiPalette.Leather), Image.Type.Sliced);
            var change = Kit.TextChild(tag, "Text", UiStrings.BriefGunChange.english, Kit.Font.TitleSemi, 30f, Parchment, TextAlignmentOptions.Center, Kit.Style.Outlined);
            Kit.Stretch(change.rectTransform, 10f, 4f, 10f, 4f);
            FarmSceneBuilder.FitOneLine(change, 18f);

            var gear = Kit.RoundButton(card, "SettingsButton", Kit.Icon("Settings"), UiPalette.Leather, Color.white, 104f, 0.66f);
            Kit.Place((RectTransform)gear.transform, Vector2.one, new Vector2(26f, 26f), new Vector2(104f, 104f), Vector2.one);

            Kit.SetRefs(view, ("briefing", screen), ("briefingTitle", title), ("briefingBody", body), ("suspectIcon", suspectPicture), ("suspect", suspect),
                ("windNeedle", needle), ("wind", wind), ("goalsTitle", goalsTitle), ("startButton", start), ("startLabel", LabelOf(start)),
                ("gunButton", gun), ("gunPicture", gunPicture), ("gunLabel", gunName), ("gunChange", change), ("anyGun", Kit.Icon("Rifle")),
                ("briefingPhotoFrame", photo), ("briefingPhoto", picture), ("briefingPhotoCaption", caption));
            var so = new SerializedObject(view);
            Write(so.FindProperty("briefingGoals"), goals);
            so.ApplyModifiedPropertiesWithoutUndo();
            return gear;
        }

        static void Result(RectTransform flow, HuntFlowView view)
        {
            const float wide = 1240f, high = 990f;
            var card = CardOn(flow, "Result", new Vector2(wide, high), 0.62f, out var screen, out var title);
            var group = Group(card, true);

            // three stars, the middle one a little larger; in their place, the trap and the camera of a first visit
            var stars = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                float size = i == 1 ? 138f : 116f;
                var s = Kit.Place(Kit.Rect("Star" + i, card), TopMiddle, new Vector2((i - 1) * 140f, i == 1 ? -174f : -181f), Vector2.one * size, Middle);
                stars[i] = Kit.Image(s, Kit.Sprite("S_StarInk"), UiPalette.Amber);
            }
            var set = Kit.Place(Kit.Rect("SetPictures", card), TopMiddle, new Vector2(0f, -176f), new Vector2(330f, 138f), Middle);
            Kit.Image(Kit.Place(Kit.Rect("Trap", set), LeftMiddle, Vector2.zero, new Vector2(138f, 138f), LeftMiddle), Kit.Icon("CageTrap"), Color.white);
            Kit.Image(Kit.Place(Kit.Rect("Camera", set), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(138f, 138f), new Vector2(1f, 0.5f)), Kit.Icon("TrailCam"), Color.white);
            set.gameObject.SetActive(false);

            var body = Words(card, "Body", Kit.Font.Body, 32f, Ink, TextAlignmentOptions.Center, 250f, 82f, 80f, 80f);
            FitLines(body, 24f);

            // the figures, in the middle however many there are
            var row = FromTop(Kit.Rect("Figures", card), 340f, 88f, CardSide, CardSide);
            var line = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            line.spacing = 20f;
            line.childAlignment = TextAnchor.MiddleCenter;
            line.childControlWidth = line.childControlHeight = false;
            line.childForceExpandWidth = line.childForceExpandHeight = false;
            var figures = new HuntFlowView.Figure[4];
            for (int i = 0; i < figures.Length; i++)
            {
                var f = Kit.Rect("Figure" + i, row);
                f.sizeDelta = new Vector2(271f, 88f);
                Plain(f, new Color(Ink.r, Ink.g, Ink.b, 0.075f));
                var value = Kit.TextChild(f, "Value", "", Kit.Font.BodyBold, 40f, Ink, TextAlignmentOptions.Center);
                Kit.Stretch(value.rectTransform, 10f, 32f, 10f, 3f);
                FarmSceneBuilder.FitOneLine(value, 24f);
                var label = Kit.TextChild(f, "Label", "", Kit.Font.Body, 25f, FarmSceneBuilder.SoftInk, TextAlignmentOptions.Center);
                Kit.Stretch(label.rectTransform, 8f, 3f, 8f, 54f);
                FarmSceneBuilder.FitOneLine(label, 17f);
                figures[i] = new HuntFlowView.Figure { root = f.gameObject, value = value, label = label };
            }

            var goals = GoalRows(card, 438f, 44f, 210f, wide - 420f, 30f, true);
            Divider(card, 580f, CardSide);

            // the pay: coins and the material, in the middle of what an offer beside them leaves free
            var pay = FromTop(Kit.Rect("Pay", card), 592f, 84f, CardSide, CardSide);
            var sums = Kit.Stretch(Kit.Rect("Sums", pay));
            var across = sums.gameObject.AddComponent<HorizontalLayoutGroup>();
            across.spacing = 10f;
            across.childAlignment = TextAnchor.MiddleCenter;
            across.childControlWidth = across.childControlHeight = true;
            across.childForceExpandWidth = across.childForceExpandHeight = false;
            Image Picture(string name, Sprite sprite, float size)
            {
                var r = Kit.Rect(name, sums);
                var e = r.gameObject.AddComponent<LayoutElement>();
                e.preferredWidth = e.preferredHeight = size;
                return Kit.Image(r, sprite, Color.white);
            }
            TMP_Text Sum(string name)
            {
                var t = Kit.TextChild(sums, name, "+0", Kit.Font.BodyBold, 50f, UiPalette.Forest, TextAlignmentOptions.MidlineLeft);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.margin = new Vector4(0f, 0f, 26f, 0f);
                return t;
            }
            var coin = Picture("Coin", Kit.Icon("Coin"), 80f);
            var coins = Sum("Coins");
            var material = Picture("Material", Kit.Icon("Wood"), 76f);
            var materials = Sum("Materials");
            var twice = Kit.Rect("Doubled", sums);
            var twiceSize = twice.gameObject.AddComponent<LayoutElement>();
            twiceSize.preferredWidth = 92f; twiceSize.preferredHeight = 60f;
            Kit.Image(twice, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            var twiceText = Kit.TextChild(twice, "Text", "×2", Kit.Font.BodyBold, 36f, UiPalette.Amber, TextAlignmentOptions.Center);
            Kit.Stretch(twiceText.rectTransform);
            twice.gameObject.SetActive(false);
            var note = Kit.TextChild(pay, "Note", "", Kit.Font.TitleSemi, 42f, UiPalette.Forest, TextAlignmentOptions.Center);
            Kit.Stretch(note.rectTransform, 10f, 0f, 10f, 0f);
            FarmSceneBuilder.FitOneLine(note, 24f);
            // M5: beside the pay, an ad for the same once more; in its place after a lost hunt, one for another go
            var offerAt = new Vector2(-CardSide, -592f);
            var doubled = FarmSceneBuilder.AdOffer(card, "DoubleOffer", 'M', Vector2.one, offerAt, new Vector2(360f, 88f));
            var retry = FarmSceneBuilder.AdOffer(card, "RetryOffer", 'M', Vector2.one, offerAt, new Vector2(440f, 88f));

            // up to five lines: the streak, experience and level, what comes next, the day's missions, the pass
            var level = Words(card, "Level", Kit.Font.BodyBold, 29f, Ink, TextAlignmentOptions.Center, 684f, 154f);
            FitLines(level, 19f);

            var again = Foot(card, "AgainButton", UiStrings.ResultHuntAgain.english, new Vector2(-250f, 86f), new Vector2(470f, 112f), false);
            var farm = Foot(card, "FarmButton", UiStrings.ResultToFarm.english, new Vector2(250f, 86f), new Vector2(470f, 112f), true);

            // tabs on the card's edges: after a win, the trail camera (M4) on the right; on the left the pine forest's legend (Gate C)
            RectTransform Tab(string name, bool left, Sprite picture)
            {
                var tab = FarmSceneBuilder.Card(card, name, new Vector2(left ? 0f : 1f, 0f), new Vector2(left ? -20f : 20f, 40f), new Vector2(300f, 360f));
                tab.pivot = new Vector2(left ? 1f : 0f, 0f);
                Kit.Image(Kit.Place(Kit.Rect("Icon", tab), TopMiddle, new Vector2(0f, -22f), new Vector2(176f, 176f), TopMiddle), picture, Color.white);
                tab.gameObject.SetActive(false);
                return tab;
            }
            var camera = Tab("CameraButton", false, Kit.Icon("TrailCam"));
            var leather = Kit.Rect("Leather", camera);
            leather.anchorMin = Vector2.zero; leather.anchorMax = BottomRight; leather.pivot = BottomMiddle;
            leather.offsetMin = new Vector2(20f, 20f); leather.offsetMax = new Vector2(-20f, 144f);
            var leatherBack = Kit.Image(leather, Kit.Sprite("S_Btn_M"), UiPalette.TintFor(UiPalette.Leather), Image.Type.Sliced, true);
            var cameraLabel = Kit.TextChild(leather, "Label", UiStrings.CamLeave.english, Kit.Font.TitleSemi, 34f, Parchment, TextAlignmentOptions.Center, Kit.Style.Outlined);
            Kit.Stretch(cameraLabel.rectTransform, 14f, 8f, 14f, 8f);
            FitLines(cameraLabel, 20f);
            var cameraButton = camera.gameObject.AddComponent<Button>();
            cameraButton.targetGraphic = leatherBack;
            camera.gameObject.AddComponent<KitButton>();
            var clue = Tab("LegendClue", true, LegendArt.Track);
            var clueLabel = Kit.TextChild(clue, "Label", UiStrings.LegendResult.english, Kit.Font.BodyBold, 29f, Ink, TextAlignmentOptions.Center);
            clueLabel.rectTransform.anchorMin = Vector2.zero; clueLabel.rectTransform.anchorMax = BottomRight; clueLabel.rectTransform.pivot = BottomMiddle;
            clueLabel.rectTransform.offsetMin = new Vector2(18f, 18f); clueLabel.rectTransform.offsetMax = new Vector2(-18f, 156f);
            FitLines(clueLabel, 20f);

            Kit.SetRefs(view, ("result", screen), ("resultCard", group), ("resultTitle", title), ("setPictures", set.gameObject), ("resultBody", body),
                ("pay", sums), ("coinIcon", coin.gameObject), ("coins", coins), ("materialIcon", material), ("materials", materials), ("doubledTag", twice.gameObject),
                ("payNote", note), ("wood", Kit.Icon("Wood")), ("iron", Kit.Icon("Iron")), ("leather", Kit.Icon("Leather")), ("resultLevel", level),
                ("againButton", again), ("againLabel", LabelOf(again)), ("farmButton", farm), ("farmLabel", LabelOf(farm)),
                ("cameraButton", cameraButton), ("cameraLabel", cameraLabel), ("clueTab", clue), ("clueLabel", clueLabel),
                ("doubleOffer", doubled), ("retryOffer", retry));
            var so = new SerializedObject(view);
            SetArray(so.FindProperty("resultStars"), stars);
            Write(so.FindProperty("resultGoals"), goals);
            var list = so.FindProperty("figures");
            list.arraySize = figures.Length;
            for (int i = 0; i < figures.Length; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("root").objectReferenceValue = figures[i].root;
                e.FindPropertyRelative("value").objectReferenceValue = figures[i].value;
                e.FindPropertyRelative("label").objectReferenceValue = figures[i].label;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Hunter Sense for an ad (M5) ----------

        /// <summary>The badge over the Sense button (a part of it, so it is mirrored and sized with it), and the card that asks.</summary>
        static void SenseOffer(RectTransform root, RectTransform safe)
        {
            var badge = Round(Part(safe, "HunterSense"), "AdBadge", TopMiddle, new Vector2(0f, 50f), 96f, UiPalette.Slate, Kit.Icon("Watch"), null, 0.66f, 112f);
            Object.DestroyImmediate(badge.wait.gameObject);
            var badgeButton = Tap(badge);
            badge.root.gameObject.SetActive(false);

            var holder = Kit.Stretch(Kit.Rect("SenseOffer", root));
            var card = CardOn(holder, "Screen", new Vector2(960f, 480f), 0.5f, out var screen, out var title);
            Kit.Image(Kit.Place(Kit.Rect("Icon", card), TopLeft, new Vector2(56f, -132f), new Vector2(150f, 150f), TopLeft), Kit.Icon("Sense"), Color.white);
            var body = Words(card, "Body", Kit.Font.Body, 34f, Ink, TextAlignmentOptions.MidlineLeft, 126f, 164f, 236f, 56f);
            FitLines(body, 24f);
            var no = Foot(card, "NotNow", UiStrings.AdNotNow.english, new Vector2(-218f, 94f), new Vector2(400f, 108f), false);
            var watch = FarmSceneBuilder.AdOffer(card, "Watch", 'M', BottomMiddle, new Vector2(218f, 40f), new Vector2(400f, 108f));
            screen.SetActive(false);
            Kit.SetRefs(holder.gameObject.AddComponent<SenseOfferView>(), ("badge", badgeButton), ("card", screen), ("watch", watch),
                        ("notNow", no), ("title", title), ("body", body), ("notNowLabel", LabelOf(no)));
        }
    }
}
