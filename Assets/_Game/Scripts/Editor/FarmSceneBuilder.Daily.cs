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
    /// The daily missions and chest on the farm screen (Phase 2 plan, M4): the Daily button over the income card,
    /// with a badge for what is waiting, and the daily panel (the chest on the left, the day's three missions on
    /// the right, the all-three bonus and the time to the next day underneath).
    /// </summary>
    public static partial class FarmSceneBuilder
    {
        const string DailyConfigPath = "Assets/_Game/Data/Economy/Resources/" + DailyConfig.ResourceName + ".asset";

        /// <summary>Creates the daily loop's values once (tuned values in the asset are kept).</summary>
        static void EnsureDailyConfig(StringBuilder log)
        {
            if (AssetDatabase.LoadAssetAtPath<DailyConfig>(DailyConfigPath)) return;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<DailyConfig>(), DailyConfigPath);
            AssetDatabase.SaveAssets();
            log.Append("daily config created; ");
        }

        struct DailyButtonRefs { public Button button; public TMP_Text label, count; public GameObject badge; }

        /// <summary>Over the income card: "Daily" with the notebook, and a red badge with the number waiting.</summary>
        static RectTransform DailyButton(RectTransform safe, out DailyButtonRefs refs)
        {
            var b = Kit.Button(safe, "DailyButton", "Daily", 'M', UiPalette.Forest, Parchment, Kit.Style.Outlined, "Missions");
            var r = (RectTransform)b.transform;
            Kit.Place(r, Vector2.zero, new Vector2(40f, 366f), new Vector2(340f, 104f), Vector2.zero);
            var badge = NumberBadge(r, out var count);
            refs = new DailyButtonRefs { button = b, label = Child<TMP_Text>(r, "Label"), count = count, badge = badge };
            return r;
        }

        /// <summary>A red badge over a button's corner, with a number.</summary>
        static GameObject NumberBadge(RectTransform button, out TMP_Text count)
        {
            var badge = Kit.Place(Kit.Rect("Badge", button), Vector2.one, new Vector2(14f, 14f), new Vector2(58f, 58f), Vector2.one);
            Kit.Image(badge, Kit.Sprite("S_Circle"), UiPalette.Ink);
            var inner = Kit.Place(Kit.Rect("Fill", badge), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50f, 50f), new Vector2(0.5f, 0.5f));
            Kit.Image(inner, Kit.Sprite("S_Circle"), UiPalette.Alert);
            count = Kit.TextChild(badge, "Count", "1", Kit.Font.BodyBold, 32f, Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(count.rectTransform);
            badge.gameObject.SetActive(false);
            return badge.gameObject;
        }

        static DailyPanel DailyPanelUi(RectTransform root, StringBuilder log)
        {
            var p = Instance("Kit_Panel", root, "DailyPanel");
            Kit.Stretch(p);
            var card = (RectTransform)p.Find("Card");
            card.sizeDelta = new Vector2(1600f, 900f);
            var body = (RectTransform)card.Find("Body");
            var title = Child<TMP_Text>(card, "Header/Title");
            Color faint = new Color(Ink.r, Ink.g, Ink.b, 0.07f);

            // ---- the chest, on the left ----
            var chest = Kit.Rect("Chest", body);
            chest.anchorMin = Vector2.zero; chest.anchorMax = new Vector2(0f, 1f); chest.pivot = new Vector2(0f, 0.5f);
            chest.offsetMin = Vector2.zero; chest.offsetMax = new Vector2(440f, 0f);
            Kit.Image(chest, null, faint).preserveAspect = false;
            var chestTitle = Kit.TextChild(chest, "Title", "Daily chest", Kit.Font.TitleSemi, 40f, UiPalette.Forest, TextAlignmentOptions.Center);
            Kit.Place(chestTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(420f, 56f), new Vector2(0.5f, 1f));
            var picture = Kit.Place(Kit.Rect("Picture", chest), new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(300f, 300f), new Vector2(0.5f, 1f));
            var picPivot = Kit.Place(Kit.Rect("Art", picture), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 300f), new Vector2(0.5f, 0.5f));
            var chestImage = Kit.Image(picPivot, Kit.Icon("Chest"), Color.white);
            var note = Kit.TextChild(chest, "Note", "A free chest, every day.", Kit.Font.Body, 30f, UiPalette.Slate, TextAlignmentOptions.Top);
            Kit.Place(note.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -402f), new Vector2(400f, 96f), new Vector2(0.5f, 1f));
            var open = Kit.Button(chest, "Open", "Open", 'M', UiPalette.Amber, Ink);
            Kit.Place((RectTransform)open.transform, new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(340f, 104f), new Vector2(0.5f, 0f));
            var another = AdOffer(chest, "AnotherOffer", 'M', new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(340f, 104f));   // M5, once it is open

            // ---- the missions, on the right ----
            var list = Kit.Rect("Missions", body);
            list.anchorMin = Vector2.zero; list.anchorMax = Vector2.one;
            list.offsetMin = new Vector2(480f, 0f); list.offsetMax = Vector2.zero;
            var rows = new MissionRow[DailyRules.PerDay];
            for (int i = 0; i < rows.Length; i++) rows[i] = MissionRowUi(list, i, faint);

            // the all-three bonus
            var bonusIcon = Kit.Place(Kit.Rect("BonusIcon", list), new Vector2(0f, 0f), new Vector2(8f, 92f), new Vector2(60f, 60f), new Vector2(0f, 0f));
            Kit.Image(bonusIcon, Kit.Icon("Gem"), Color.white);
            var bonusText = Kit.TextChild(list, "Bonus", "Finish all three: +5 gems", Kit.Font.BodyBold, 34f, UiPalette.Forest, TextAlignmentOptions.MidlineLeft);
            Kit.Place(bonusText.rectTransform, new Vector2(0f, 0f), new Vector2(84f, 92f), new Vector2(640f, 60f), new Vector2(0f, 0f));
            FitOneLine(bonusText, 24f);
            var bonus = Kit.Button(list, "TakeBonus", "Take", 'S', UiPalette.Amber, Ink);
            Kit.Place((RectTransform)bonus.transform, new Vector2(1f, 0f), new Vector2(-12f, 80f), new Vector2(220f, 84f), new Vector2(1f, 0f));
            bonus.gameObject.SetActive(false);
            var newIn = Kit.TextChild(list, "NewIn", "New missions in 5 h", Kit.Font.Body, 28f, UiPalette.Slate, TextAlignmentOptions.MidlineLeft);
            Kit.Place(newIn.rectTransform, new Vector2(0f, 0f), new Vector2(10f, 14f), new Vector2(700f, 50f), new Vector2(0f, 0f));

            // the panel's own message strip, just under the card (the farm's toast is behind the panel)
            var tr = Kit.Place(Kit.Rect("Toast", card), new Vector2(0.5f, 0f), new Vector2(0f, -14f), new Vector2(900f, 68f), new Vector2(0.5f, 1f));
            Kit.Image(tr, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            tr.gameObject.AddComponent<CanvasGroup>();
            var tt = Kit.TextChild(tr, "Text", "", Kit.Font.BodyBold, 32f, Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(tt.rectTransform, 30f, 0f, 30f, 0f);
            tt.enableAutoSizing = true; tt.fontSizeMin = 22f; tt.fontSizeMax = 32f;
            var toast = tr.gameObject.AddComponent<FarmToast>();
            Kit.SetRefs(toast, ("text", tt));

            var comp = p.gameObject.AddComponent<DailyPanel>();
            Kit.SetRefs(comp, ("panel", p.GetComponent<KitPanel>()), ("title", title),
                ("chestTitle", chestTitle), ("chestNote", note), ("chestPicture", picPivot), ("chestImage", chestImage),
                ("chestClosed", Kit.Icon("Chest")), ("chestOpen", Kit.Icon("ChestOpen")),
                ("chestButton", open), ("chestLabel", Child<TMP_Text>(open.transform, "Label")), ("anotherOffer", another),
                ("woodIcon", Kit.Icon("Wood")), ("ironIcon", Kit.Icon("Iron")), ("leatherIcon", Kit.Icon("Leather")),
                ("bonusText", bonusText), ("bonusButton", bonus), ("bonusLabel", Child<TMP_Text>(bonus.transform, "Label")),
                ("newIn", newIn), ("toast", toast), ("takeCue", GrayboxR01Builder.EnsureToolSounds(log).collect));
            var so = new SerializedObject(comp);
            var rp = so.FindProperty("rows"); rp.arraySize = rows.Length;
            for (int i = 0; i < rows.Length; i++) rp.GetArrayElementAtIndex(i).objectReferenceValue = rows[i];
            // an icon per MissionKind, in its order
            string[] kindIcons = { "Wolf", "Badge", "Track", "Scope", "GoatPen", "Income" };
            var kp = so.FindProperty("kindIcons"); kp.arraySize = kindIcons.Length;
            for (int i = 0; i < kindIcons.Length; i++) kp.GetArrayElementAtIndex(i).objectReferenceValue = Kit.Icon(kindIcons[i]);
            so.ApplyModifiedPropertiesWithoutUndo();
            p.gameObject.SetActive(false);
            return comp;
        }

        /// <summary>
        /// A mission: its icon, what it asks, a bar with "3 / 8", the coins, material and pass points it pays at the top
        /// right, and Claim (or a tick once paid) at the bottom right.
        /// </summary>
        static MissionRow MissionRowUi(RectTransform list, int i, Color faint)
        {
            const float h = 176f, gap = 14f;
            var r = Kit.Rect("Mission" + i, list);
            r.anchorMin = new Vector2(0f, 1f); r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 1f);
            r.offsetMin = new Vector2(0f, -(h + gap) * i - h); r.offsetMax = new Vector2(0f, -(h + gap) * i);
            Kit.Image(r, null, faint).preserveAspect = false;
            var group = r.gameObject.AddComponent<CanvasGroup>();

            var icon = Kit.Place(Kit.Rect("Icon", r), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(116f, 116f), new Vector2(0f, 0.5f));
            var iconImage = Kit.Image(icon, Kit.Icon("Wolf"), Color.white);
            var text = Kit.TextChild(r, "Text", "Win 3 hunts", Kit.Font.BodyBold, 36f, Ink, TextAlignmentOptions.MidlineLeft);
            Kit.Place(text.rectTransform, new Vector2(0f, 1f), new Vector2(158f, -22f), new Vector2(560f, 60f), new Vector2(0f, 1f));
            FitOneLine(text, 24f);
            var bar = Kit.Bar(r, "Bar", new Vector2(440f, 30f), UiPalette.Forest, 0.3f);
            Kit.Place(bar, new Vector2(0f, 0f), new Vector2(158f, 40f), new Vector2(440f, 30f), new Vector2(0f, 0f));
            var progress = Kit.TextChild(r, "Progress", "1 / 3", Kit.Font.BodyBold, 30f, UiPalette.Slate, TextAlignmentOptions.MidlineLeft);
            Kit.Place(progress.rectTransform, new Vector2(0f, 0f), new Vector2(616f, 30f), new Vector2(150f, 50f), new Vector2(0f, 0f));

            // the reward, top right: coins, then a material, then points for the hunter pass
            var reward = Kit.Place(Kit.Rect("Reward", r), Vector2.one, new Vector2(-18f, -18f), new Vector2(300f, 60f), Vector2.one);
            var hl = reward.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8f; hl.childAlignment = TextAnchor.MiddleRight;
            hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            TMP_Text Amount(Transform parent, string name)
            {
                var t = Kit.TextChild(parent, name, "0", Kit.Font.BodyBold, 32f, Ink, TextAlignmentOptions.MidlineLeft);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                return t;
            }
            Image IconIn(Transform parent, string name, string sprite)
            {
                var ic = Kit.Rect(name, parent);
                var img = Kit.Image(ic, Kit.Icon(sprite), Color.white);
                var le = ic.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = le.preferredHeight = 46f;
                return img;
            }
            RectTransform Extra(string name, string sprite, out Image extraIcon, out TMP_Text amount)
            {
                var g = Kit.Rect(name, reward);
                var l = g.gameObject.AddComponent<HorizontalLayoutGroup>();
                l.spacing = 5f; l.childAlignment = TextAnchor.MiddleLeft; l.padding = new RectOffset(8, 0, 0, 0);
                l.childControlWidth = true; l.childControlHeight = true; l.childForceExpandWidth = false; l.childForceExpandHeight = false;
                extraIcon = IconIn(g, "Icon", sprite);
                amount = Amount(g, "Amount");
                return g;
            }
            IconIn(reward, "CoinIcon", "Coin");
            var coins = Amount(reward, "Coins");
            var mat = Extra("Material", "Wood", out var matIcon, out var matAmount);
            var pts = Extra("PassPoints", "PassPoint", out _, out var ptsAmount);

            // Claim, or the tick once paid, bottom right
            var claim = Kit.Button(r, "Claim", "Claim", 'S', UiPalette.Amber, Ink);
            Kit.Place((RectTransform)claim.transform, new Vector2(1f, 0f), new Vector2(-18f, 14f), new Vector2(220f, 84f), new Vector2(1f, 0f));
            var done = Kit.Place(Kit.Rect("Done", r), new Vector2(1f, 0f), new Vector2(-80f, 16f), new Vector2(80f, 80f), new Vector2(1f, 0f));
            Kit.Image(done, Kit.Sprite("S_Circle"), UiPalette.Forest);
            var tick = Kit.Place(Kit.Rect("Tick", done), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52f, 52f), new Vector2(0.5f, 0.5f));
            Kit.Image(tick, Kit.Sprite("S_Check"), Parchment);
            done.gameObject.SetActive(false);

            var row = r.gameObject.AddComponent<MissionRow>();
            Kit.SetRefs(row, ("icon", iconImage), ("text", text), ("barFill", bar.Find("Fill")), ("progress", progress),
                ("coins", coins), ("materialGroup", mat.gameObject), ("materialIcon", matIcon), ("materialAmount", matAmount),
                ("pointsGroup", pts.gameObject), ("pointsAmount", ptsAmount),
                ("claimButton", claim), ("claimLabel", Child<TMP_Text>(claim.transform, "Label")), ("doneMark", done.gameObject), ("group", group));
            return row;
        }
    }
}
