using System.Linq;
using System.Text;
using Game.Editor.UiKit;
using Game.Hunt;
using Game.Player;
using Game.UI;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// The hunt screen (plan section 12; its own look since 2026-12-25, before that it was plain boxes), made from the same
    /// kit as the farm's screens: leather controls under the thumbs, a journal slip with the task, dark pills for what the
    /// hunter notices, and parchment cards. This file has the canvas and the controls; HuntHudBuilder.Readouts the
    /// readouts, .Cards the briefing and the result, .Pause the pause menu.
    /// Every control is a holder, which the player's options place and scale (HudLayout) and the tutorial pulses, with its
    /// picture in a child "Visual" that dips under the thumb (HudPress).
    /// </summary>
    internal static partial class HuntHudBuilder
    {
        public const string PrefabPath = "Assets/_Game/Prefabs/UI/HUD_Hunt.prefab";
        const string CatalogPath = "Assets/_Game/Data/Hunts/HuntCatalog_Story.asset";

        static readonly Vector2 Middle = new Vector2(0.5f, 0.5f), LeftMiddle = new Vector2(0f, 0.5f);
        static readonly Vector2 TopLeft = new Vector2(0f, 1f), TopMiddle = new Vector2(0.5f, 1f), TopRight = Vector2.one;
        static readonly Vector2 BottomLeft = Vector2.zero, BottomMiddle = new Vector2(0.5f, 0f), BottomRight = new Vector2(1f, 0f);

        static Color Ink => UiPalette.Ink;
        static Color Parchment => UiPalette.Parchment;

        /// <summary>The smallest side of anything to tap on the hunt screen (canvas units: about 45 dp on a phone). What looks
        /// smaller takes the touch further out.</summary>
        public const float LeastTouch = 124f;

        /// <summary>The controls that the button size option scales (direct children of the SafeArea).</summary>
        static readonly string[] thumbControls =
            { "MoveStick", "NoiseMeter", "NoiseWord", "FireButton", "ScopeButton", "CrouchButton", "ReloadButton", "BreathButton",
              "Inspect", "HunterSense", "Dog", "PredatorCall", "WindChecker" };

        /// <summary>In the tutorial each control shows from the step that teaches it (move, look, the task, Inspect and the
        /// mentor always do).</summary>
        static readonly (string name, HuntStage from)[] taught =
        {
            ("HunterSense", HuntStage.Track), ("MapButton", HuntStage.Track),
            ("CrouchButton", HuntStage.Stalk), ("NoiseMeter", HuntStage.Stalk), ("NoiseWord", HuntStage.Stalk), ("Wind", HuntStage.Stalk),
            ("AlarmIndicator", HuntStage.Stalk), ("FireButton", HuntStage.Stalk), ("ScopeButton", HuntStage.Stalk),
            ("ReloadButton", HuntStage.Stalk), ("BreathButton", HuntStage.Stalk),
        };

        public static GameObject Build(StringBuilder log)
        {
            var go = new GameObject("HUD_Hunt", typeof(RectTransform)) { layer = 5 };
            try
            {
                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 10;
                var scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 1f;   // plan section 12: scale by height
                go.AddComponent<GraphicRaycaster>();
                var root = (RectTransform)go.transform;

                ScopePicture(root);   // behind the controls, like the red edge
                var hurt = DamageEdge(root);
                var safe = Kit.Stretch(Kit.Rect("SafeArea", root));
                safe.gameObject.AddComponent<SafeAreaFitter>();

                MoveControls(safe);
                ShootingControls(safe);
                SenseControls(safe);
                TaskSlip(safe);
                WindPill(safe);
                AlarmStrip(safe);
                MessageTag(safe, hurt);
                MentorBox(safe);
                GuideMarker(safe);
                ClueCard(safe);
                var pause = CornerButton(safe, "PauseButton", -66f, Kit.Sprite("S_Pause"), Parchment, 0.42f);
                var map = CornerButton(safe, "MapButton", -192f, Kit.Icon("Map"), Color.white, 0.7f);
                MapPanel(safe, map);
                Coach(safe);   // after the controls it points at
                Readout(safe);

                SenseOffer(root, safe);   // M5: Sense without its wait, for an ad
                var gear = HuntFlow(root, out var flow);   // the cards draw over the hunt's parts and hide them
                Kit.SetRefs(flow, ("gunRack", FarmSceneBuilder.GunRackUi(root, false, log)));   // over the briefing, whose gun slip opens it
                // Gate B's questions over the result card (shown only in playtest builds; the card builds itself)
                var survey = Kit.Stretch(Kit.Rect("PlaytestSurvey", root));
                Kit.SetRefs(survey.gameObject.AddComponent<PlaytestSurveyView>(), ("font", Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")));
                PauseMenu(root, pause, gear);   // last: over the cards

                Teach(root, safe);
                Layout(safe);
                CullFadedPanels(root);

                var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
                log.AppendLine("saved " + PrefabPath);
                return prefab;
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ---------- the controls ----------

        /// <summary>A round leather control and its parts.</summary>
        struct Control
        {
            public RectTransform root, visual;
            public Image back, icon, wait;
            public TMP_Text caption, seconds;
        }

        static Color Leather(Color c, float alpha)
        {
            c = UiPalette.TintFor(c);
            c.a = alpha;
            return c;
        }

        /// <param name="touch">How wide it takes a touch; at least as wide as it is.</param>
        /// <param name="ink">For a light button: its word in this colour and inside the rim, under the dark fill of its wait
        /// (parchment letters over the rim cannot be read on amber).</param>
        static Control Round(Transform parent, string name, Vector2 anchor, Vector2 at, float size, Color leather, Sprite icon, string caption,
                             float iconScale = 0.62f, float touch = LeastTouch, Color? iconColor = null, Color? ink = null)
        {
            var c = new Control { root = Kit.Place(Kit.Rect(name, parent), anchor, at, Vector2.one * size, Middle) };
            c.visual = Kit.Stretch(Kit.Rect("Visual", c.root));
            Kit.Image(Kit.Place(Kit.Rect("Shadow", c.visual), Middle, new Vector2(0f, -size * 0.035f), Vector2.one * size * 1.07f, Middle),
                      Kit.Sprite("S_Disc"), new Color(0f, 0f, 0f, 0.28f));
            c.back = Kit.Image(Kit.Stretch(Kit.Rect("Leather", c.visual)), Kit.Sprite(size > 150f ? "S_Btn_RoundL" : "S_Btn_Round"),
                               Leather(leather, 0.94f), Image.Type.Simple, true);
            c.back.raycastPadding = Vector4.one * -Mathf.Max(0f, (touch - size) * 0.5f);
            c.icon = Kit.Image(Kit.Place(Kit.Rect("Icon", c.visual), Middle, new Vector2(0f, caption == null ? 0f : size * 0.05f), Vector2.one * size * iconScale, Middle),
                               icon, iconColor ?? Color.white);
            c.wait = Kit.Image(Kit.Place(Kit.Rect("Wait", c.visual), Middle, Vector2.zero, Vector2.one * size * 0.97f, Middle), Kit.Sprite("S_Disc"), new Color(0.05f, 0.05f, 0.04f, 0.66f));
            Radial(c.wait, 0f);
            if (caption != null)
            {
                float text = Mathf.Clamp(size * 0.19f, 25f, 36f);
                c.caption = Kit.TextChild(c.visual, "Caption", caption, Kit.Font.BodyBold, text, ink ?? Parchment, TextAlignmentOptions.Center,
                                          ink == null ? Kit.Style.Outlined : Kit.Style.Plain);
                if (ink == null) Kit.Place(c.caption.rectTransform, BottomMiddle, new Vector2(0f, text * 0.42f), new Vector2(size + 36f, text * 1.35f), Middle);
                else
                {
                    Kit.Place(c.caption.rectTransform, BottomMiddle, new Vector2(0f, size * 0.17f), new Vector2(size * 0.68f, text * 1.35f), Middle);
                    c.caption.transform.SetSiblingIndex(c.wait.transform.GetSiblingIndex());
                }
                FarmSceneBuilder.FitOneLine(c.caption, 17f);
            }
            c.root.gameObject.AddComponent<HudPress>();
            Kit.SetRefs(c.root.GetComponent<HudPress>(), ("visual", c.visual));
            return c;
        }

        /// <summary>A picture that empties or fills round its middle, from the top.</summary>
        static void Radial(Image image, float fill, Image.Origin360 from = Image.Origin360.Top)
        {
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)from;
            image.fillClockwise = false;
            image.fillAmount = fill;
        }

        static TMP_Text Seconds(ref Control c)
        {
            c.seconds = Kit.TextChild(c.visual, "Seconds", "", Kit.Font.BodyBold, c.root.sizeDelta.x * 0.3f, Parchment, TextAlignmentOptions.Center, Kit.Style.Outlined);
            Kit.Stretch(c.seconds.rectTransform);
            return c.seconds;
        }

        /// <summary>A ring at the control's rim.</summary>
        static Image Rim(Control c, string name, Color color, float scale = 1.1f)
        {
            var r = Kit.Place(Kit.Rect(name, c.visual), Middle, Vector2.zero, Vector2.one * c.root.sizeDelta.x * scale, Middle);
            r.SetSiblingIndex(c.back.transform.GetSiblingIndex() + 1);
            return Kit.Image(r, Kit.Sprite("S_Ring"), color);
        }

        /// <summary>A control that presses a button of the game pad the hunter is steered by.</summary>
        static void Press(Control c, string control) => c.root.gameObject.AddComponent<OnScreenButton>().controlPath = "<Gamepad>/" + control;

        static Button Tap(Control c)
        {
            var b = c.root.gameObject.AddComponent<Button>();
            b.targetGraphic = c.back;
            var colors = b.colors;
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.disabledColor = new Color(0.72f, 0.72f, 0.72f, 0.95f);
            b.colors = colors;
            return b;
        }

        static readonly Vector2 stickAt = new Vector2(250f, 230f);

        static void MoveControls(RectTransform safe)
        {
            // the right half: drag to look (behind the buttons, so it is the first child)
            var look = Kit.Rect("LookArea", safe);
            look.anchorMin = BottomMiddle; look.anchorMax = Vector2.one;
            look.offsetMin = look.offsetMax = Vector2.zero;
            look.gameObject.AddComponent<TouchSurface>();   // catches touches, draws nothing
            look.gameObject.AddComponent<TouchLookArea>();

            const float wide = 270f, held = 124f;
            var stick = Kit.Place(Kit.Rect("MoveStick", safe), BottomLeft, stickAt, Vector2.one * wide, Middle);
            Kit.Image(stick, Kit.Sprite("S_StickBase"), Color.white);
            var knob = Kit.Place(Kit.Rect("Knob", stick), Middle, Vector2.zero, Vector2.one * held, Middle);
            var knobImage = Kit.Image(knob, Kit.Sprite("S_Btn_Round"), Leather(UiPalette.Leather, 0.96f), Image.Type.Simple, true);
            knobImage.raycastPadding = Vector4.one * (held - wide) * 0.5f;   // a thumb anywhere on the base takes hold of it
            var move = knob.gameObject.AddComponent<OnScreenStick>();
            move.controlPath = "<Gamepad>/leftStick";
            move.movementRange = 105f;
            move.behaviour = OnScreenStick.Behaviour.ExactPositionWithStaticOrigin;
            stick.gameObject.AddComponent<MoveLockView>();   // put away while the hunter is held in place (hunts 7 and 8)

            // the noise the hunter makes: a ring round the stick, and its word beside it
            var noise = Kit.Place(Kit.Rect("NoiseMeter", safe), BottomLeft, stickAt, Vector2.one * 304f, Middle);
            Kit.Image(Kit.Stretch(Kit.Rect("Track", noise)), Kit.Sprite("S_Ring"), new Color(Ink.r, Ink.g, Ink.b, 0.42f));
            var ring = Kit.Image(Kit.Stretch(Kit.Rect("Fill", noise)), Kit.Sprite("S_Ring"), UiPalette.Slate);
            Radial(ring, 0f, Image.Origin360.Bottom);
            ring.fillClockwise = true;
            var word = Kit.Place(Kit.Rect("NoiseWord", safe), BottomLeft, new Vector2(499f, 88f), new Vector2(200f, 54f), Middle);
            Kit.Image(word, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            Kit.Image(Kit.Place(Kit.Rect("Icon", word), LeftMiddle, new Vector2(14f, 0f), new Vector2(40f, 40f), LeftMiddle), Kit.Icon("Sound"), Color.white);
            var label = Kit.TextChild(word, "Label", UiStrings.NoiseQuiet.english, Kit.Font.BodyBold, 28f, Parchment, TextAlignmentOptions.MidlineLeft);
            Kit.Stretch(label.rectTransform, 62f, 0f, 18f, 2f);
            FarmSceneBuilder.FitOneLine(label, 18f);
            Kit.SetRefs(noise.gameObject.AddComponent<NoiseMeterView>(), ("ring", ring), ("label", label));
            foreach (var r in new[] { noise, word }) r.gameObject.AddComponent<MoveLockView>();   // held in place, there is no walking to hear
        }

        static void ShootingControls(RectTransform safe)
        {
            var fire = Round(safe, "FireButton", BottomRight, new Vector2(-196f, 240f), 216f, UiPalette.Amber, Kit.Icon("Fire"), UiStrings.HudFire.english, 0.58f, ink: Ink);
            fire.icon.rectTransform.anchoredPosition = new Vector2(0f, 216f * 0.09f);   // above its word
            Press(fire, "rightTrigger");
            Kit.SetRefs(fire.root.gameObject.AddComponent<FireButtonView>(), ("label", fire.caption), ("wait", fire.wait));

            void Switch(string name, Vector2 at, float size, string control, HudStateButton.State state, string off, string on, Str words)
            {
                var c = Round(safe, name, BottomRight, at, size, UiPalette.Leather, Kit.Icon(off), words.english);
                Press(c, control);
                Object.DestroyImmediate(c.wait.gameObject);
                var lit = Rim(c, "Lit", UiPalette.Amber);
                lit.gameObject.SetActive(false);
                var view = c.root.gameObject.AddComponent<HudStateButton>();
                Kit.SetRefs(view, ("lit", lit.gameObject), ("icon", c.icon), ("off", Kit.Icon(off)), ("on", Kit.Icon(on)), ("label", c.caption));
                SetEnum(view, "state", (int)state);
            }
            Switch("ScopeButton", new Vector2(-408f, 160f), 144f, "leftTrigger", HudStateButton.State.Scoped, "Scope", "Scope", UiStrings.HudScope);
            Switch("CrouchButton", new Vector2(-330f, 418f), 132f, "buttonEast", HudStateButton.State.Crouched, "Crouch", "Stand", UiStrings.HudCrouch);

            var reload = Round(safe, "ReloadButton", BottomRight, new Vector2(-570f, 92f), 116f, UiPalette.Leather, Kit.Icon("Reload"), UiStrings.HudReload.english);
            Press(reload, "buttonWest");
            Object.DestroyImmediate(reload.wait.gameObject);
            var fills = Rim(reload, "Fills", UiPalette.Amber);
            Radial(fills, 0f);
            fills.fillClockwise = true;
            var tag = Kit.Place(Kit.Rect("Ammo", reload.root), TopMiddle, new Vector2(0f, 6f), new Vector2(112f, 44f), Middle);
            Kit.Image(tag, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            var count = Kit.TextChild(tag, "Count", "5 / 5", Kit.Font.BodyBold, 28f, Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(count.rectTransform, 8f, 0f, 8f, 1f);
            FarmSceneBuilder.FitOneLine(count, 18f);
            Kit.SetRefs(reload.root.gameObject.AddComponent<AmmoView>(), ("count", count), ("caption", reload.caption), ("ring", fills));

            var breath = Round(safe, "BreathButton", BottomRight, new Vector2(-118f, 466f), 124f, UiPalette.Leather, Kit.Icon("Breath"), UiStrings.HudBreath.english);
            Press(breath, "rightShoulder");
            Object.DestroyImmediate(breath.wait.gameObject);
            var air = Rim(breath, "Air", UiPalette.Amber);
            Radial(air, 1f);
            Kit.SetRefs(breath.root.gameObject.AddComponent<BreathButtonView>(), ("ring", air), ("label", breath.caption));

            // the one main action while tracking: amber, over the thumb controls
            var holder = Kit.Place(Kit.Rect("Inspect", safe), BottomRight, new Vector2(-470f, 552f), new Vector2(280f, 100f), Middle);
            var inspect = Kit.Button(holder, "Button", UiStrings.HudInspect.english, 'M', UiPalette.Amber, Ink, Kit.Style.Plain, "Inspect");
            Kit.Stretch((RectTransform)inspect.transform);
            inspect.image.raycastPadding = new Vector4(0f, 0f, 0f, -14f);
            Kit.Place((RectTransform)inspect.transform.Find("Icon"), LeftMiddle, new Vector2(16f, 0f), new Vector2(76f, 76f), LeftMiddle);
            var word = FarmSceneBuilder.Child<TMP_Text>(inspect.transform, "Label");
            Kit.Stretch(word.rectTransform, 96f, 6f, 20f, 6f);
            FarmSceneBuilder.FitOneLine(word, 22f);
            inspect.gameObject.SetActive(false);
            Kit.SetRefs(holder.gameObject.AddComponent<InspectButtonView>(), ("button", inspect), ("visual", inspect.gameObject), ("label", word));
        }

        /// <summary>Over the stick, at the left edge: Hunter Sense, the dog under it, the workshop's tools beside them. Held to the
        /// same corner as the stick and high enough over it that the largest button size keeps them off the stick: a thumb
        /// that pushes forward must not use up a wind checker.</summary>
        static void SenseControls(RectTransform safe)
        {
            const float upper = 642f, lower = 478f, edge = 112f, beside = 264f;
            var sense = Round(safe, "HunterSense", BottomLeft, new Vector2(edge, upper), 140f, UiPalette.Forest, Kit.Icon("Sense"), UiStrings.HudSense.english);
            Kit.SetRefs(sense.root.gameObject.AddComponent<HunterSenseButtonView>(), ("button", Tap(sense)), ("cooldownFill", sense.wait),
                        ("label", sense.caption), ("seconds", Seconds(ref sense)));

            // the dog (M4): there only while it is on the hunt; under its own name
            var dogHolder = Kit.Place(Kit.Rect("Dog", safe), BottomLeft, new Vector2(edge, lower), Vector2.one * 140f, Middle);
            var dog = Round(dogHolder, "Button", Middle, Vector2.zero, 140f, UiPalette.Forest, Kit.Icon("Dog"), "Sheru");
            var dogGroup = dog.root.gameObject.AddComponent<CanvasGroup>();
            Kit.SetRefs(dogHolder.gameObject.AddComponent<DogButtonView>(), ("visual", dog.root.gameObject), ("button", Tap(dog)), ("cooldownFill", dog.wait),
                        ("label", dog.caption), ("seconds", Seconds(ref dog)), ("group", dogGroup));
            dog.root.gameObject.SetActive(false);

            // the workshop's tools (M4): there only while they can be used and some are left
            void Tool(string name, HuntTools.Tool tool, Vector2 at, string icon, Str words)
            {
                var holder = Kit.Place(Kit.Rect(name, safe), BottomLeft, at, Vector2.one * 124f, Middle);
                var c = Round(holder, "Button", Middle, Vector2.zero, 124f, UiPalette.Forest, Kit.Icon(icon), words.english);
                var tag = Kit.Place(Kit.Rect("Tag", c.root), Vector2.one, new Vector2(-10f, -10f), new Vector2(64f, 42f), Middle);
                Kit.Image(tag, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
                var count = Kit.TextChild(tag, "Count", "×3", Kit.Font.BodyBold, 26f, Parchment, TextAlignmentOptions.Center);
                Kit.Stretch(count.rectTransform, 4f, 0f, 4f, 1f);
                FarmSceneBuilder.FitOneLine(count, 16f);
                var view = holder.gameObject.AddComponent<ToolButtonView>();
                Kit.SetRefs(view, ("visual", c.root.gameObject), ("button", Tap(c)), ("fill", c.wait), ("count", count), ("label", c.caption));
                SetEnum(view, "tool", (int)tool);
                c.root.gameObject.SetActive(false);
            }
            Tool("PredatorCall", HuntTools.Tool.Call, new Vector2(beside, upper), "PredatorCall", UiStrings.HudCall);
            Tool("WindChecker", HuntTools.Tool.WindChecker, new Vector2(beside, lower), "WindChecker", UiStrings.HudWindChecker);
        }

        /// <summary>Pause and the map, in the top right corner.</summary>
        static Button CornerButton(RectTransform safe, string name, float x, Sprite icon, Color color, float iconScale)
        {
            var c = Round(safe, name, TopRight, new Vector2(x, -66f), 104f, UiPalette.Leather, icon, null, iconScale, LeastTouch, color);
            Object.DestroyImmediate(c.wait.gameObject);
            return Tap(c);
        }

        // ---------- the whole screen ----------

        static void Teach(RectTransform root, RectTransform safe)
        {
            var view = root.gameObject.AddComponent<GuidedHudView>();
            var so = new SerializedObject(view);
            var list = so.FindProperty("entries");
            list.arraySize = taught.Length;
            for (int i = 0; i < taught.Length; i++)
            {
                var el = list.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("target").objectReferenceValue = Part(safe, taught[i].name).gameObject;
                el.FindPropertyRelative("from").enumValueIndex = (int)taught[i].from;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Layout(RectTransform safe)
        {
            var so = new SerializedObject(safe.gameObject.AddComponent<HudLayout>());
            SetArray(so.FindProperty("thumbControls"), thumbControls.Select(n => (Object)Part(safe, n)).ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Panels that fade to nothing (the scope, messages, subtitles, the alarm marker) get a nested Canvas that is switched
        /// off while invisible, and every graphic skips fully transparent geometry: on a low-end phone each full-screen layer
        /// costs, drawn or not.
        /// </summary>
        static void CullFadedPanels(RectTransform root)
        {
            foreach (var group in root.GetComponentsInChildren<CanvasGroup>(true))
            {
                if (group.blocksRaycasts) continue;   // only display-only panels (they take no touches)
                if (!group.TryGetComponent<Canvas>(out _)) group.gameObject.AddComponent<Canvas>();
                if (!group.TryGetComponent<HiddenWhenFaded>(out _)) group.gameObject.AddComponent<HiddenWhenFaded>();
            }
            foreach (var cr in root.GetComponentsInChildren<CanvasRenderer>(true)) cr.cullTransparentMesh = true;
        }

        // ---------- small helpers ----------

        static RectTransform Part(RectTransform parent, string path) =>
            (RectTransform)(parent.Find(path) ?? throw new System.Exception($"[hunt hud] {parent.name} has no part '{path}'"));

        static void SetArray(SerializedProperty list, params Object[] values)
        {
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        static void SetEnum(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).enumValueIndex = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static CanvasGroup Group(RectTransform r, bool touchable, float alpha = 1f)
        {
            if (!r.TryGetComponent<CanvasGroup>(out var g)) g = r.gameObject.AddComponent<CanvasGroup>();
            g.alpha = alpha;
            g.blocksRaycasts = g.interactable = touchable;
            return g;
        }

        /// <summary>A wide piece that gets smaller where the screen is too narrow for it.</summary>
        static RectTransform Fitted(Transform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, float sideRoom, RectTransform space)
        {
            var r = Kit.Place(Kit.Rect(name, parent), anchor, at, size, Middle);
            var so = new SerializedObject(r.gameObject.AddComponent<FitBetween>());
            so.FindProperty("space").objectReferenceValue = space;
            so.FindProperty("sideRoom").floatValue = sideRoom;
            so.ApplyModifiedPropertiesWithoutUndo();
            return r;
        }

        /// <summary>A rect across a card, measured from the card's top.</summary>
        static RectTransform FromTop(RectTransform r, float top, float height, float left, float right)
        {
            r.anchorMin = TopLeft; r.anchorMax = Vector2.one; r.pivot = TopMiddle;
            r.offsetMin = new Vector2(left, -top - height);
            r.offsetMax = new Vector2(-right, -top);
            return r;
        }

        static void Divider(RectTransform card, float top, float side)
        {
            var d = FromTop(Kit.Rect("Divider", card), top, 8f, side, side);
            Kit.Image(d, Kit.Sprite("S_Divider"), new Color(Ink.r, Ink.g, Ink.b, 0.5f), Image.Type.Sliced);
        }

        /// <summary>Shrinks to its box over several lines.</summary>
        static void FitLines(TMP_Text t, float least)
        {
            t.enableAutoSizing = true;
            t.fontSizeMax = t.fontSize;
            t.fontSizeMin = least;
        }
    }
}
