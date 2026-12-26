using Game.Editor.UiKit;
using Game.Hunt;
using Game.UI;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>What the hunt screen tells: the task, the wind, alarm calls, messages, the mentor's words, the guide's marker,
    /// a sign's card, the map, the tutorial's hand, and the picture through the scope.</summary>
    internal static partial class HuntHudBuilder
    {
        // ---------- through the scope ----------

        /// <summary>The scope's dark surround (a quarter of it, four times), a fine cross with posts, and the breath that is
        /// left. Lines are drawn as pictures of their own, so they stay sharp on every screen.</summary>
        static void ScopePicture(RectTransform root)
        {
            const float half = 540f;   // half the screen's height: the round view fills it
            var scope = Kit.Stretch(Kit.Rect("ScopeOverlay", root));
            var group = Group(scope, false, 0f);
            for (int i = 0; i < 4; i++)
            {
                var q = Kit.Place(Kit.Rect("Tube" + i, scope), Middle, Vector2.zero, Vector2.one * half, BottomLeft);
                q.localRotation = Quaternion.Euler(0f, 0f, i * 90f);
                Kit.Image(q, Kit.Sprite("S_ScopeQuarter"), Color.white);
            }
            void Side(string name, Vector2 from, Vector2 to, Vector2 inner)
            {
                var r = Kit.Rect(name, scope);
                r.anchorMin = from; r.anchorMax = to;
                r.offsetMin = new Vector2(Mathf.Max(0f, inner.x), 0f); r.offsetMax = new Vector2(Mathf.Min(0f, inner.x), 0f);
                Plain(r, Color.black);
            }
            Side("Left", Vector2.zero, TopMiddle, new Vector2(1f - half, 0f));
            Side("Right", BottomMiddle, Vector2.one, new Vector2(half - 1f, 0f));

            var line = new Color(0.03f, 0.03f, 0.025f, 0.94f);
            void Line(string name, Vector2 at, Vector2 size) => Plain(Kit.Place(Kit.Rect(name, scope), Middle, at, size, Middle), line);
            const float fine = 196f, rim = 512f;   // the thin cross ends and the posts begin; the posts end at the tube
            Line("CrossH", Vector2.zero, new Vector2(fine * 2f, 2.4f));
            Line("CrossV", Vector2.zero, new Vector2(2.4f, fine * 2f));
            foreach (var d in new[] { Vector2.left, Vector2.right, Vector2.down, Vector2.up })
                Line("Post", d * (fine + rim) * 0.5f, new Vector2(d.x != 0f ? rim - fine : 9f, d.x != 0f ? 9f : rim - fine));
            foreach (float at in new[] { -147f, -98f, -49f, 49f, 98f, 147f })   // marks to hold over or beside
            {
                Line("Mark", new Vector2(at, 0f), new Vector2(2.4f, 13f));
                Line("Mark", new Vector2(0f, at), new Vector2(13f, 2.4f));
            }

            var breath = Kit.Bar(scope, "BreathBar", new Vector2(330f, 28f), Parchment, 1f);
            Kit.Place(breath, BottomMiddle, new Vector2(0f, 150f), new Vector2(330f, 28f), Middle);
            var fill = (RectTransform)breath.Find("Fill");
            Kit.SetRefs(scope.gameObject.AddComponent<ScopeOverlayView>(), ("group", group), ("breathFill", fill),
                        ("breathFillGraphic", fill.GetComponent<Image>()), ("breathBar", breath.gameObject));
        }

        static Image Plain(RectTransform r, Color color, bool raycast = false)
        {
            var image = Kit.Image(r, null, color, Image.Type.Simple, raycast);
            image.preserveAspect = false;
            return image;
        }

        /// <summary>The red edge of the screen when an animal reaches the hunter.</summary>
        static Image DamageEdge(RectTransform root)
        {
            var image = Kit.Image(Kit.Stretch(Kit.Rect("DamageFlash", root)), Kit.Sprite("S_Vignette"),
                                  new Color(UiPalette.Alert.r, UiPalette.Alert.g, UiPalette.Alert.b, 0f));
            image.preserveAspect = false;
            image.enabled = false;
            return image;
        }

        // ---------- along the top ----------

        /// <summary>The task: a slip from the hunter's journal.</summary>
        static void TaskSlip(RectTransform safe)
        {
            var holder = Kit.Place(Kit.Rect("Objective", safe), TopLeft, new Vector2(272f, -78f), new Vector2(500f, 116f), Middle);
            var slip = Kit.Stretch(Kit.Rect("Slip", holder));
            Kit.Image(Kit.Stretch(Kit.Rect("Shadow", slip), -20f, -28f, -20f, -14f), Kit.Sprite("S_Shadow"), new Color(1f, 1f, 1f, 0.8f), Image.Type.Sliced);
            Kit.Image(Kit.Stretch(Kit.Rect("Paper", slip)), Kit.Sprite("S_Panel"), new Color(1f, 1f, 1f, 0.96f), Image.Type.Tiled);
            Kit.Image(Kit.Place(Kit.Rect("Icon", slip), LeftMiddle, new Vector2(16f, 0f), new Vector2(76f, 76f), LeftMiddle), Kit.Icon("Track"), Color.white);
            var title = Kit.TextChild(slip, "Title", "", Kit.Font.Title, 34f, Ink, TextAlignmentOptions.BottomLeft);
            FromTop(title.rectTransform, 10f, 42f, 104f, 20f);
            FarmSceneBuilder.FitOneLine(title, 22f);
            var progress = Kit.TextChild(slip, "Progress", "", Kit.Font.Body, 25f, FarmSceneBuilder.SoftInk, TextAlignmentOptions.TopLeft);
            Kit.Stretch(progress.rectTransform, 104f, 8f, 20f, 53f);
            progress.lineSpacing = -12f;
            FitLines(progress, 18f);
            Kit.SetRefs(holder.gameObject.AddComponent<ObjectivePanelView>(), ("title", title), ("progress", progress), ("slip", slip));
        }

        static void WindPill(RectTransform safe)
        {
            var pill = Kit.Place(Kit.Rect("Wind", safe), TopMiddle, new Vector2(0f, -58f), new Vector2(372f, 76f), Middle);
            Kit.Image(pill, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            var needle = Kit.Place(Kit.Rect("Arrow", pill), LeftMiddle, new Vector2(46f, 0f), new Vector2(56f, 56f), Middle);
            var graphic = Kit.Image(needle, Kit.Sprite("S_Needle"), UiPalette.Amber);
            var label = Kit.TextChild(pill, "Label", "", Kit.Font.BodyBold, 31f, Parchment, TextAlignmentOptions.MidlineLeft);
            Kit.Stretch(label.rectTransform, 88f, 0f, 24f, 2f);
            FarmSceneBuilder.FitOneLine(label, 20f);
            Kit.SetRefs(pill.gameObject.AddComponent<WindIndicatorView>(), ("arrow", needle), ("label", label), ("arrowGraphic", graphic));
        }

        /// <summary>Under the wind: a bird that slides to the alarm's side, points at it, pulses and fades.</summary>
        static void AlarmStrip(RectTransform safe)
        {
            const float wide = 640f;
            var holder = Kit.Place(Kit.Rect("AlarmIndicator", safe), TopMiddle, new Vector2(0f, -132f), new Vector2(wide, 50f), Middle);
            var strip = Fitted(holder, "Strip", Middle, Vector2.zero, new Vector2(wide, 50f), 540f, safe);
            var group = Group(strip, false, 0f);
            // a faint line with a tick for "straight ahead", so the bird's place reads as left or right of it
            Plain(Kit.Place(Kit.Rect("Line", strip), Middle, Vector2.zero, new Vector2(wide, 4f), Middle), new Color(Ink.r, Ink.g, Ink.b, 0.5f));
            Plain(Kit.Place(Kit.Rect("Ahead", strip), Middle, Vector2.zero, new Vector2(4f, 24f), Middle), new Color(Parchment.r, Parchment.g, Parchment.b, 0.8f));

            var marker = Kit.Place(Kit.Rect("Marker", strip), Middle, Vector2.zero, new Vector2(56f, 56f), Middle);
            var ring = Kit.Place(Kit.Rect("Ring", marker), Middle, Vector2.zero, new Vector2(56f, 56f), Middle);
            Kit.Image(ring, Kit.Sprite("S_Ring"), UiPalette.Amber);
            var arrow = Kit.Place(Kit.Rect("Arrow", marker), Middle, Vector2.zero, new Vector2(10f, 10f), Middle);
            Kit.Image(Kit.Place(Kit.Rect("Tip", arrow), Middle, new Vector2(0f, 40f), new Vector2(30f, 30f), Middle), Kit.Sprite("S_Needle"), UiPalette.Amber);
            Kit.Image(Kit.Stretch(Kit.Rect("Disc", marker)), Kit.Sprite("S_Disc"), Ink);
            Kit.Image(Kit.Stretch(Kit.Rect("Face", marker), 4f, 4f, 4f, 4f), Kit.Sprite("S_Disc"), UiPalette.Amber);
            Kit.Image(Kit.Stretch(Kit.Rect("Bird", marker), 8f, 8f, 8f, 8f), Kit.Icon("Bird"), Color.white);
            var label = Kit.TextChild(marker, "Label", "", Kit.Font.BodyBold, 28f, Parchment, TextAlignmentOptions.MidlineLeft, Kit.Style.Outlined);
            Kit.Place(label.rectTransform, new Vector2(1f, 0.5f), new Vector2(12f, 0f), new Vector2(330f, 40f), LeftMiddle);
            var view = strip.gameObject.AddComponent<AlarmIndicatorView>();
            Kit.SetRefs(view, ("group", group), ("marker", marker), ("arrow", arrow), ("ring", ring), ("label", label));
            var so = new SerializedObject(view);
            so.FindProperty("halfWidth").floatValue = wide * 0.5f - 28f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        const float MessageAt = -190f, MostMessage = 1240f;

        /// <summary>What just happened, on a dark tag as wide as its words.</summary>
        static void MessageTag(RectTransform safe, Image hurt)
        {
            var holder = Kit.Place(Kit.Rect("HuntMessage", safe), TopMiddle, new Vector2(0f, MessageAt), new Vector2(MostMessage, 66f), Middle);
            var fit = Fitted(holder, "Fit", Middle, Vector2.zero, new Vector2(MostMessage, 66f), 40f, safe);
            var group = Group(fit, false, 0f);
            var tag = Kit.Place(Kit.Rect("Tag", fit), Middle, Vector2.zero, new Vector2(600f, 66f), Middle);
            Kit.Image(tag, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            var label = Kit.TextChild(tag, "Label", "", Kit.Font.BodyBold, 32f, Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(label.rectTransform, 36f, 0f, 36f, 2f);
            FarmSceneBuilder.FitOneLine(label, 20f);
            var view = holder.gameObject.AddComponent<HuntMessageView>();
            Kit.SetRefs(view, ("group", group), ("label", label), ("backing", tag), ("damageFlash", hurt));
            var so = new SerializedObject(view);
            so.FindProperty("maxWidth").floatValue = MostMessage;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The ranger's or the farmer's words with their portrait, under the messages.</summary>
        static void MentorBox(RectTransform safe)
        {
            var size = new Vector2(1180f, 138f);
            var holder = Kit.Place(Kit.Rect("Mentor", safe), TopMiddle, new Vector2(0f, -302f), size, Middle);
            var box = Fitted(holder, "Box", Middle, Vector2.zero, size, 180f, safe);
            var group = Group(box, false, 0f);
            Kit.Image(Kit.Stretch(Kit.Rect("Back", box)), Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            var (frame, picture) = Portrait(box, LeftMiddle, new Vector2(12f, 0f), 114f);
            frame.gameObject.SetActive(false);
            var who = Kit.TextChild(box, "Speaker", "", Kit.Font.TitleSemi, 30f, UiPalette.Amber, TextAlignmentOptions.TopLeft);
            FromTop(who.rectTransform, 9f, 36f, 32f, 32f);
            var said = Kit.TextChild(box, "Line", "", Kit.Font.Body, 32f, Parchment, TextAlignmentOptions.TopLeft);
            Kit.Stretch(said.rectTransform, 32f, 8f, 32f, 46f);
            said.lineSpacing = -8f;
            FitLines(said, 22f);
            var view = holder.gameObject.AddComponent<MentorView>();
            Kit.SetRefs(view, ("group", group), ("speaker", who), ("line", said), ("portrait", picture), ("portraitFrame", frame.gameObject));
            var so = new SerializedObject(view);
            SetArray(so.FindProperty("textBlocks"), who.rectTransform, said.rectTransform);
            so.FindProperty("portraitWidth").floatValue = 114f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A square portrait under its brass and leather frame.</summary>
        internal static (RectTransform frame, Image picture) Portrait(Transform parent, Vector2 anchor, Vector2 at, float size)
        {
            var frame = Kit.Place(Kit.Rect("Portrait", parent), anchor, at, Vector2.one * size, anchor);
            Plain(Kit.Stretch(Kit.Rect("Back", frame), 5f, 5f, 5f, 5f), UiPalette.Forest);
            var picture = Kit.Image(Kit.Stretch(Kit.Rect("Picture", frame), 5f, 5f, 5f, 5f), null, Color.white);
            Kit.Image(Kit.Stretch(Kit.Rect("Frame", frame)), Kit.Sprite("S_Frame"), Color.white, Image.Type.Sliced);
            return (frame, picture);
        }

        // ---------- the guide's marker ----------

        /// <summary>A diamond over the next sign or the animal with its distance; for a target off the screen, a needle that
        /// points the way.</summary>
        static void GuideMarker(RectTransform safe)
        {
            var area = Kit.Stretch(Kit.Rect("GuideMarker", safe));
            var group = Group(area, false);
            var marker = Kit.Place(Kit.Rect("Marker", area), Middle, Vector2.zero, new Vector2(10f, 10f), Middle);
            var arrow = Kit.Place(Kit.Rect("ArrowPivot", marker), Middle, Vector2.zero, new Vector2(10f, 10f), Middle);
            var tip = Kit.Image(Kit.Place(Kit.Rect("Arrow", arrow), Middle, new Vector2(0f, 48f), new Vector2(46f, 46f), Middle), Kit.Sprite("S_Needle"), UiPalette.Amber);
            var diamond = Kit.Image(Kit.Place(Kit.Rect("Diamond", marker), Middle, Vector2.zero, new Vector2(46f, 46f), Middle), Kit.Sprite("S_Diamond"), UiPalette.Amber);
            var label = Kit.TextChild(marker, "Label", "", Kit.Font.BodyBold, 31f, Color.white, TextAlignmentOptions.Top, Kit.Style.Outlined);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            Kit.Place(label.rectTransform, Middle, new Vector2(0f, -30f), new Vector2(320f, 44f), TopMiddle);
            Kit.SetRefs(area.gameObject.AddComponent<GuideMarkerView>(), ("group", group), ("marker", marker), ("diamond", diamond),
                        ("arrow", arrow), ("arrowImage", tip), ("label", label));
        }

        // ---------- a sign's card, the map ----------

        /// <summary>A round close button on a sheet's corner.</summary>
        static Button CloseButton(RectTransform sheet, float size)
        {
            var close = Kit.RoundButton(sheet, "Close", Kit.Sprite("S_Cross"), UiPalette.Leather, Parchment, size, 0.5f);
            Kit.Place((RectTransform)close.transform, Vector2.one, new Vector2(size * 0.26f, size * 0.26f), Vector2.one * size, Vector2.one);
            close.image.raycastPadding = Vector4.one * -Mathf.Max(0f, (LeastTouch - size) * 0.5f);
            return close;
        }

        static void ClueCard(RectTransform safe)
        {
            var size = new Vector2(900f, 268f);
            var holder = Kit.Place(Kit.Rect("ClueCard", safe), BottomMiddle, new Vector2(0f, 330f), size, Middle);
            var fit = Fitted(holder, "Fit", Middle, Vector2.zero, size, 420f, safe);
            var card = FarmSceneBuilder.Card(fit, "Panel", BottomMiddle, Vector2.zero, size);   // it grows upwards with its words
            Group(card, true);
            card.gameObject.AddComponent<HudPopIn>();
            Kit.Image(Kit.Place(Kit.Rect("Icon", card), TopLeft, new Vector2(20f, -16f), new Vector2(82f, 82f), TopLeft), Kit.Icon("Inspect"), Color.white);
            var title = Kit.TextChild(card, "Title", "", Kit.Font.Title, 38f, Ink, TextAlignmentOptions.BottomLeft);
            FromTop(title.rectTransform, 12f, 48f, 118f, 70f);
            FarmSceneBuilder.FitOneLine(title, 24f);
            var fresh = Kit.TextChild(card, "Freshness", "", Kit.Font.BodyBold, 27f, UiPalette.Forest, TextAlignmentOptions.TopLeft);
            FromTop(fresh.rectTransform, 62f, 36f, 118f, 70f);
            FarmSceneBuilder.FitOneLine(fresh, 18f);
            Divider(card, 104f, 28f);
            var body = Kit.TextChild(card, "Body", "", Kit.Font.Body, 29f, Ink, TextAlignmentOptions.TopLeft);
            Kit.Stretch(body.rectTransform, 32f, 18f, 32f, 120f);
            FitLines(body, 20f);
            var close = CloseButton(card, 84f);
            card.gameObject.SetActive(false);
            Kit.SetRefs(holder.gameObject.AddComponent<ClueCardView>(), ("panel", card), ("title", title), ("freshness", fresh),
                        ("body", body), ("closeButton", close));
        }

        static void MapPanel(RectTransform safe, Button open)
        {
            var size = new Vector2(780f, 868f);
            var holder = Kit.Place(Kit.Rect("MapPanel", safe), Middle, Vector2.zero, size, Middle);
            var sheet = FarmSceneBuilder.Card(holder, "Sheet", Middle, Vector2.zero, size);
            Group(sheet, true);
            sheet.gameObject.AddComponent<HudPopIn>();
            var title = Kit.TextChild(sheet, "Title", UiStrings.MapTitle.english, Kit.Font.Title, 42f, Ink, TextAlignmentOptions.Center);
            FromTop(title.rectTransform, 14f, 56f, 90f, 90f);
            FarmSceneBuilder.FitOneLine(title, 26f);

            const float map = 704f;
            var frame = Kit.Place(Kit.Rect("Frame", sheet), TopMiddle, new Vector2(0f, -78f), Vector2.one * (map + 8f), TopMiddle);
            Plain(frame, new Color(Ink.r, Ink.g, Ink.b, 0.75f));
            var ground = Kit.Place(Kit.Rect("Ground", frame), Middle, Vector2.zero, Vector2.one * map, Middle);
            Plain(Kit.Stretch(Kit.Rect("Blank", ground)), Color.Lerp(Parchment, UiPalette.Forest, 0.18f));   // a scene without a painted map
            var paper = Kit.Stretch(Kit.Rect("Paper", ground)).gameObject.AddComponent<RawImage>();
            paper.raycastTarget = false;
            var ink = Kit.Stretch(Kit.Rect("Ink", ground)).gameObject.AddComponent<TrailMapGraphic>();
            ink.raycastTarget = false;
            var hunter = Kit.Place(Kit.Rect("Hunter", ground), Middle, Vector2.zero, new Vector2(56f, 56f), Middle);
            Kit.Image(hunter, Kit.Sprite("S_Needle"), UiPalette.Alert);

            // under the map, what its marks mean (first playtest: testers did not know)
            var legend = Kit.Rect("Legend", sheet);
            legend.anchorMin = Vector2.zero; legend.anchorMax = new Vector2(1f, 0f); legend.pivot = BottomMiddle;
            legend.offsetMin = new Vector2(40f, 16f); legend.offsetMax = new Vector2(-40f, 64f);
            TMP_Text Key(string name, float x, Str words)
            {
                var t = Kit.TextChild(legend, name, words.english, Kit.Font.BodyBold, 27f, Ink, TextAlignmentOptions.MidlineLeft);
                Kit.Place(t.rectTransform, LeftMiddle, new Vector2(x + 58f, 0f), new Vector2(170f, 44f), LeftMiddle);
                FarmSceneBuilder.FitOneLine(t, 18f);
                return t;
            }
            RectTransform Mark(string name, float x, Vector2 mark) => Kit.Place(Kit.Rect(name, legend), LeftMiddle, new Vector2(x + 26f, 0f), mark, Middle);
            Kit.Image(Mark("YouMark", 0f, new Vector2(44f, 44f)), Kit.Sprite("S_Needle"), UiPalette.Alert);
            var you = Key("You", 0f, UiStrings.MapYou);
            Kit.Image(Mark("SignEdge", 236f, new Vector2(28f, 28f)), Kit.Sprite("S_Disc"), Ink);
            Kit.Image(Mark("SignMark", 236f, new Vector2(19f, 19f)), Kit.Sprite("S_Disc"), UiPalette.Amber);
            var sign = Key("Sign", 236f, UiStrings.MapSign);
            foreach (float x in new[] { -15f, 15f }) Plain(Mark("TrailMark", 474f + x, new Vector2(20f, 7f)), new Color32(0xB4, 0x32, 0x1E, 0xFF));
            var trail = Key("Trail", 474f, UiStrings.MapTrail);
            var close = CloseButton(sheet, 96f);
            sheet.gameObject.SetActive(false);

            Kit.SetRefs(holder.gameObject.AddComponent<MapPanelView>(), ("toggleButton", open), ("closeButton", close), ("panel", sheet.gameObject),
                ("map", ink), ("paper", paper), ("hunter", hunter), ("catalog", AssetDatabase.LoadAssetAtPath<HuntCatalog>(CatalogPath)),
                ("title", title), ("you", you), ("sign", sign), ("trail", trail));
        }

        // ---------- the tutorial's coach ----------

        /// <summary>One instruction at a time across the top (where the messages appear: they take turns), a hand that taps
        /// the control it is about with a ring round it, a second hand that swipes, and "Skip tips".</summary>
        static void Coach(RectTransform safe)
        {
            const float most = 1300f, high = 72f;
            var coach = Kit.Stretch(Kit.Rect("Coach", safe));
            var holder = Fitted(coach, "Banner", TopMiddle, new Vector2(0f, MessageAt), new Vector2(most, high), 40f, safe);
            var group = Group(holder, true);
            var strip = Kit.Place(Kit.Rect("Strip", holder), Middle, Vector2.zero, new Vector2(900f, high), Middle);
            Kit.Image(strip, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            Kit.Image(Kit.Place(Kit.Rect("Icon", strip), LeftMiddle, new Vector2(20f, 0f), new Vector2(54f, 54f), LeftMiddle), Kit.Icon("Hand"), Color.white);
            var text = Kit.TextChild(strip, "Text", "", Kit.Font.BodyBold, 34f, Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(text.rectTransform, 82f, 0f, 190f, 2f);
            FarmSceneBuilder.FitOneLine(text, 22f);
            var skip = Kit.Button(strip, "Skip", UiStrings.CoachSkip.english, 'S', UiPalette.Leather, Parchment, Kit.Style.Outlined);
            Kit.Place((RectTransform)skip.transform, new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(164f, 56f), new Vector2(1f, 0.5f));
            skip.image.raycastPadding = new Vector4(-20f, -34f, -20f, -34f);
            var skipLabel = FarmSceneBuilder.Child<TMP_Text>(skip.transform, "Label");
            skipLabel.fontSize = 28f;
            Kit.Stretch(skipLabel.rectTransform, 10f, 2f, 10f, 4f);
            FarmSceneBuilder.FitOneLine(skipLabel, 18f);

            var ring = Kit.Place(Kit.Rect("Ring", coach), Middle, Vector2.zero, new Vector2(160f, 160f), Middle);
            var ringImage = Kit.Image(ring, Kit.Sprite("S_RingThin"), UiPalette.Amber);
            RectTransform Hand(string name)
            {
                var r = Kit.Place(Kit.Rect(name, coach), Middle, Vector2.zero, new Vector2(150f, 150f), new Vector2(0.43f, 0.97f));   // the tip of the finger
                Kit.Image(r, Kit.Icon("Hand"), Color.white);
                return r;
            }
            var pointer = Hand("Pointer");
            var swipe = Hand("Swipe");

            Kit.SetRefs(coach.gameObject.AddComponent<TutorialCoachView>(), ("banner", group), ("strip", strip), ("bannerText", text), ("skipButton", skip),
                ("skipLabel", skipLabel), ("area", safe), ("pointer", pointer), ("ring", ring), ("ringGraphic", ringImage), ("swipe", swipe),
                ("moveStick", Part(safe, "MoveStick")), ("lookArea", Part(safe, "LookArea")), ("mapButton", Part(safe, "MapButton")),
                ("crouchButton", Part(safe, "CrouchButton")), ("scopeButton", Part(safe, "ScopeButton")), ("fireButton", Part(safe, "FireButton")),
                ("windCheckerButton", Part(safe, "WindChecker/Button")), ("callButton", Part(safe, "PredatorCall/Button")),
                ("map", safe.GetComponentInChildren<MapPanelView>(true)));
        }

        /// <summary>The developer's readout (off unless switched on in Game/Debug).</summary>
        static void Readout(RectTransform safe)
        {
            var text = Kit.TextChild(safe, "DevOverlay", "", Kit.Font.Body, 24f, Color.white, TextAlignmentOptions.TopLeft, Kit.Style.Outlined);
            Kit.Place(text.rectTransform, TopLeft, new Vector2(30f, -150f), new Vector2(560f, 240f), TopLeft);
            Kit.SetRefs(text.gameObject.AddComponent<DevOverlay>(), ("text", text));
        }
    }
}
