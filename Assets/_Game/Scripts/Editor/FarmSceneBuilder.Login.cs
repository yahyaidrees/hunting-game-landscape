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
    /// The login ladder on the farm screen (Phase 2 plan, M4): the Rewards button over the Daily button, with a dot
    /// while today's reward waits, and the panel: days 1 to 6 in a row, the big day 7 card (the rifle in the first
    /// week), and Take or the time to the next reward underneath.
    /// </summary>
    public static partial class FarmSceneBuilder
    {
        const string LoginConfigPath = "Assets/_Game/Data/Economy/Resources/" + LoginConfig.ResourceName + ".asset";

        /// <summary>Creates the ladder's values once (tuned values in the asset are kept).</summary>
        static void EnsureLoginConfig(StringBuilder log)
        {
            if (AssetDatabase.LoadAssetAtPath<LoginConfig>(LoginConfigPath)) return;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<LoginConfig>(), LoginConfigPath);
            AssetDatabase.SaveAssets();
            log.Append("login config created; ");
        }

        struct LoginButtonRefs { public Button button; public TMP_Text label; public GameObject badge; }

        /// <summary>Over the Daily button: "Rewards" with the calendar, and a red dot while today's reward waits.</summary>
        static RectTransform LoginButton(RectTransform safe, out LoginButtonRefs refs)
        {
            var b = Kit.Button(safe, "LoginButton", "Rewards", 'M', UiPalette.Forest, Parchment, Kit.Style.Outlined, "Calendar");
            var r = (RectTransform)b.transform;
            Kit.Place(r, Vector2.zero, new Vector2(40f, 486f), new Vector2(340f, 104f), Vector2.zero);
            var badge = Kit.Place(Kit.Rect("Badge", r), Vector2.one, new Vector2(10f, 10f), new Vector2(44f, 44f), Vector2.one);
            Kit.Image(badge, Kit.Sprite("S_Circle"), UiPalette.Ink);
            var inner = Kit.Place(Kit.Rect("Fill", badge), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f), new Vector2(0.5f, 0.5f));
            Kit.Image(inner, Kit.Sprite("S_Circle"), UiPalette.Alert);
            badge.gameObject.SetActive(false);
            refs = new LoginButtonRefs { button = b, label = Child<TMP_Text>(r, "Label"), badge = badge.gameObject };
            return r;
        }

        static LoginPanel LoginPanelUi(RectTransform root, StringBuilder log)
        {
            var p = Instance("Kit_Panel", root, "LoginPanel");
            Kit.Stretch(p);
            var card = (RectTransform)p.Find("Card");
            card.sizeDelta = new Vector2(1600f, 900f);
            var body = (RectTransform)card.Find("Body");
            var title = Child<TMP_Text>(card, "Header/Title");

            var intro = Kit.TextChild(body, "Intro", "A gift for every day you visit.", Kit.Font.Body, 32f, UiPalette.Slate, TextAlignmentOptions.Center);
            Kit.Place(intro.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(1400f, 52f), new Vector2(0.5f, 1f));
            FitOneLine(intro, 24f);

            // days 1 to 6 in a row, then the big day 7 filling the rest
            const float w = 182f, step = 196f, h = 480f, y = -78f;
            var days = new LoginDayCard[LoginConfig.Days];
            for (int i = 0; i < 6; i++)
                days[i] = DayCard(body, i, new Vector2(i * step, y), new Vector2(w, h), false, out _);
            days[6] = DayCard(body, 6, new Vector2(6 * step + 12f, y), new Vector2(-(6 * step + 12f), h), true, out var bigTitle);

            var take = Kit.Button(body, "Take", "Take", 'M', UiPalette.Amber, Ink);
            Kit.Place((RectTransform)take.transform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(360f, 104f), new Vector2(0.5f, 0f));
            var next = Kit.TextChild(body, "Next", "Next reward in 5 h", Kit.Font.BodyBold, 34f, UiPalette.Forest, TextAlignmentOptions.Center);
            Kit.Place(next.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(900f, 64f), new Vector2(0.5f, 0f));

            // the panel's own message strip, just under the card (the farm's toast is behind the panel)
            var tr = Kit.Place(Kit.Rect("Toast", card), new Vector2(0.5f, 0f), new Vector2(0f, -14f), new Vector2(900f, 68f), new Vector2(0.5f, 1f));
            Kit.Image(tr, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            tr.gameObject.AddComponent<CanvasGroup>();
            var tt = Kit.TextChild(tr, "Text", "", Kit.Font.BodyBold, 32f, Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(tt.rectTransform, 30f, 0f, 30f, 0f);
            tt.enableAutoSizing = true; tt.fontSizeMin = 22f; tt.fontSizeMax = 32f;
            var toast = tr.gameObject.AddComponent<FarmToast>();
            Kit.SetRefs(toast, ("text", tt));

            var comp = p.gameObject.AddComponent<LoginPanel>();
            Kit.SetRefs(comp, ("panel", p.GetComponent<KitPanel>()), ("title", title), ("intro", intro), ("bigTitle", bigTitle),
                ("takeButton", take), ("takeLabel", Child<TMP_Text>(take.transform, "Label")), ("next", next), ("toast", toast), ("takeCue", GrayboxR01Builder.EnsureToolSounds(log).collect),
                ("coinIcon", Kit.Icon("Coin")), ("gemIcon", Kit.Icon("Gem")),
                ("woodIcon", Kit.Icon("Wood")), ("ironIcon", Kit.Icon("Iron")), ("leatherIcon", Kit.Icon("Leather")));
            var so = new SerializedObject(comp);
            var dp = so.FindProperty("days"); dp.arraySize = days.Length;
            for (int i = 0; i < days.Length; i++) dp.GetArrayElementAtIndex(i).objectReferenceValue = days[i];
            var ip = so.FindProperty("itemIds"); ip.arraySize = 1; ip.GetArrayElementAtIndex(0).stringValue = LoginRules.RifleId;
            var pp = so.FindProperty("itemPictures"); pp.arraySize = 1; pp.GetArrayElementAtIndex(0).objectReferenceValue = Kit.Icon("Rifle");
            so.ApplyModifiedPropertiesWithoutUndo();
            p.gameObject.SetActive(false);
            return comp;
        }

        /// <summary>
        /// A day: "Day 3" at the top, the reward's picture, its amounts, a tick once taken, an amber frame on today's.
        /// The big card (day 7) has the reward's name under "Day 7" and a wide picture for the rifle. A negative
        /// width means "to the right edge, less that much".
        /// </summary>
        static LoginDayCard DayCard(RectTransform body, int i, Vector2 pos, Vector2 size, bool big, out TMP_Text bigTitle)
        {
            var r = Kit.Rect("Day" + (i + 1), body);
            r.anchorMin = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 1f);
            if (size.x < 0f) { r.anchorMax = Vector2.one; r.offsetMin = new Vector2(pos.x, pos.y - size.y); r.offsetMax = new Vector2(0f, pos.y); }
            else { r.anchorMax = new Vector2(0f, 1f); r.anchoredPosition = pos; r.sizeDelta = size; }
            var group = r.gameObject.AddComponent<CanvasGroup>();
            var back = Kit.Image(r, null, new Color(Ink.r, Ink.g, Ink.b, 0.07f));
            back.preserveAspect = false;

            // today's frame: four amber bars just inside the edge
            var glow = Kit.Stretch(Kit.Rect("Glow", r));
            const float t = 6f;
            void Bar(string name, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
            {
                var b = Kit.Rect(name, glow);
                b.anchorMin = min; b.anchorMax = max; b.offsetMin = offMin; b.offsetMax = offMax;
                Kit.Image(b, null, UiPalette.Amber).preserveAspect = false;
            }
            Bar("Top", new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -t), Vector2.zero);
            Bar("Bottom", Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, t));
            Bar("Left", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(t, 0f));
            Bar("Right", new Vector2(1f, 0f), Vector2.one, new Vector2(-t, 0f), Vector2.zero);
            glow.gameObject.SetActive(false);

            var day = Kit.TextChild(r, "Day", "Day " + (i + 1), Kit.Font.TitleSemi, big ? 40f : 34f, UiPalette.Forest, TextAlignmentOptions.Center);
            Kit.Place(day.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(big ? 300f : 170f, 52f), new Vector2(0.5f, 1f));

            bigTitle = null;
            Vector2 picSize = big ? new Vector2(300f, 200f) : new Vector2(130f, 130f);
            float picY = big ? -128f : -96f;
            if (big)
            {
                bigTitle = Kit.TextChild(r, "Title", "Bolt-action rifle", Kit.Font.BodyBold, 32f, Ink, TextAlignmentOptions.Center);
                Kit.Place(bigTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(300f, 48f), new Vector2(0.5f, 1f));
                FitOneLine(bigTitle, 22f);
            }
            var pic = Kit.Place(Kit.Rect("Picture", r), new Vector2(0.5f, 1f), new Vector2(0f, picY), picSize, new Vector2(0.5f, 1f));
            var picture = Kit.Image(pic, Kit.Icon("Coin"), Color.white);
            picture.preserveAspect = true;

            var amount = Kit.TextChild(r, "Amount", "100 coins", Kit.Font.BodyBold, 30f, Ink, TextAlignmentOptions.Top);
            float amountY = big ? -344f : -246f;
            Kit.Place(amount.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, amountY), new Vector2(big ? 300f : 172f, 120f), new Vector2(0.5f, 1f));
            amount.enableAutoSizing = true; amount.fontSizeMin = 20f; amount.fontSizeMax = 30f;

            var tick = Kit.Place(Kit.Rect("Tick", r), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(72f, 72f), new Vector2(0.5f, 0f));
            Kit.Image(tick, Kit.Sprite("S_Circle"), UiPalette.Forest);
            var mark = Kit.Place(Kit.Rect("Mark", tick), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f), new Vector2(0.5f, 0.5f));
            Kit.Image(mark, Kit.Sprite("S_Check"), Parchment);
            tick.gameObject.SetActive(false);

            var c = r.gameObject.AddComponent<LoginDayCard>();
            Kit.SetRefs(c, ("day", day), ("picture", picture), ("amount", amount), ("tick", tick.gameObject),
                ("glow", glow.gameObject), ("back", back), ("group", group));
            return c;
        }
    }
}
