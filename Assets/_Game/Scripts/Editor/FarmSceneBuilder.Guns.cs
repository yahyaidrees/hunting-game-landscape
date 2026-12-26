using System.Text;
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
    /// <summary>
    /// The gun rack (plan section 12, "Armory"; owner, 2026-12-25): the button under the store's on the farm, and the panel
    /// itself, which the hunt's briefing opens too.
    /// </summary>
    public static partial class FarmSceneBuilder
    {
        struct GunsButtonRefs { public Button button; public TMP_Text label; public GameObject badge; }

        /// <summary>Under the store button, as wide as it is.</summary>
        static void GunsButton(RectTransform safe, out GunsButtonRefs refs)
        {
            var b = Kit.Button(safe, "GunsButton", UiStrings.GunsButton.english, 'S', UiPalette.Forest, Parchment, Kit.Style.Outlined, "Guns");
            var r = (RectTransform)b.transform;
            Kit.Place(r, Vector2.one, new Vector2(-40f, -306f), new Vector2(250f, 104f), Vector2.one);
            Kit.Place((RectTransform)r.Find("Icon"), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(88f, 88f), new Vector2(0f, 0.5f));
            var label = Child<TMP_Text>(r, "Label");
            label.fontSize = 42f;
            Kit.Stretch(label.rectTransform, 106f, 6f, 16f, 6f);
            FitOneLine(label, 26f);
            var badge = Kit.Place(Kit.Rect("Badge", r), Vector2.one, new Vector2(10f, 10f), new Vector2(44f, 44f), Vector2.one);
            Kit.Image(badge, Kit.Sprite("S_Circle"), UiPalette.Ink);
            Kit.Image(Kit.Place(Kit.Rect("Fill", badge), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f), new Vector2(0.5f, 0.5f)), Kit.Sprite("S_Circle"), UiPalette.Alert);
            badge.gameObject.SetActive(false);
            refs = new GunsButtonRefs { button = b, label = label, badge = badge.gameObject };
        }

        // the panel's measures: a body of 1624 x 736 under the header, the list on the left, the gun looked at on the right
        const float RackListWidth = 556f, RackRow = 128f, RackPitch = 138f, RackBodyWidth = 1624f, RackBodyHeight = 736f;
        /// <summary>Missing coins, and what a gun does worse than the one in hand (Alert is for raids and warnings).</summary>
        static readonly Color RackRed = new Color(0.72f, 0.18f, 0.12f);

        /// <param name="toStore">On the farm: the plus on the coins leads to the store.</param>
        internal static GunRackView GunRackUi(RectTransform root, bool toStore, StringBuilder log)
        {
            var sounds = GrayboxR01Builder.EnsureToolSounds(log);
            var p = Instance("Kit_Panel", root, "GunRack");
            Kit.Stretch(p);
            var card = (RectTransform)p.Find("Card");
            card.sizeDelta = new Vector2(1720f, 900f);
            var header = (RectTransform)card.Find("Header");
            var body = (RectTransform)card.Find("Body");
            Vector2 topLeft = new Vector2(0f, 1f), middle = new Vector2(0.5f, 0.5f), leftMiddle = new Vector2(0f, 0.5f);

            // the coins in the header, so the player sees what a price means
            var coins = Instance("Kit_CurrencyCounter", header, "Coins");
            Kit.Place(coins, new Vector2(1f, 0.5f), new Vector2(-112f, 0f), new Vector2(290f, 72f), new Vector2(1f, 0.5f));
            var plus = Child<Button>(coins, "Plus");
            if (!toStore)
            {
                plus.gameObject.SetActive(false);
                Child<TMP_Text>(coins, "Amount").rectTransform.offsetMax = new Vector2(-24f, 0f);
            }

            // ---- the list ----
            var viewport = Kit.Place(Kit.Rect("Guns", body), topLeft, Vector2.zero, new Vector2(RackListWidth, RackBodyHeight), topLeft);
            Kit.Image(viewport, null, new Color(1f, 1f, 1f, 0f), Image.Type.Simple, true).preserveAspect = false;   // drags that begin between two rows
            viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 10);
            var content = Kit.Rect("Content", viewport);
            content.anchorMin = topLeft; content.anchorMax = Vector2.one; content.pivot = topLeft;
            content.anchoredPosition = Vector2.zero; content.sizeDelta = new Vector2(0f, 6f * RackPitch);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            var template = GunRow(content);

            // ---- the gun looked at ----
            const float left = RackListWidth + 36f, wide = RackBodyWidth - left;
            RectTransform At(string name, float x, float y, float w, float h) =>
                Kit.Place(Kit.Rect(name, body), topLeft, new Vector2(left + x, -y), new Vector2(w, h), topLeft);

            var wall = At("Wall", 0f, 0f, wide, 232f);
            Kit.Image(wall, null, new Color(UiPalette.Bark.r, UiPalette.Bark.g, UiPalette.Bark.b, 0.16f)).preserveAspect = false;
            var picture = Kit.Image(Kit.Place(Kit.Rect("Picture", wall), middle, Vector2.zero, new Vector2(wide - 60f, 212f), middle), Kit.Icon("Rifle"), Color.white);

            const float factsWide = 400f;
            var gunName = Kit.Text(At("Name", 0f, 242f, wide - factsWide - 16f, 58f), "Hunting rifle", Kit.Font.Title, 48f, UiPalette.Forest, TextAlignmentOptions.MidlineLeft);
            FitOneLine(gunName, 30f);
            var facts = Kit.Text(At("Facts", wide - factsWide, 246f, factsWide, 54f), "4x scope   ·   5 rounds", Kit.Font.BodyBold, 29f, SoftInk, TextAlignmentOptions.MidlineRight);
            FitOneLine(facts, 20f);
            var description = Kit.Text(At("Description", 0f, 300f, wide, 76f), "", Kit.Font.Body, 28f, Ink, TextAlignmentOptions.TopLeft);
            description.enableAutoSizing = true; description.fontSizeMin = 20f; description.fontSizeMax = 28f;

            var bars = new GunStatBar[UiStrings.GunBars.Length];
            const float barsTop = 384f, barStep = 41f;
            for (int i = 0; i < bars.Length; i++) bars[i] = GunBar(At("Bar" + i, 0f, barsTop + i * barStep, wide, barStep), UiStrings.GunBars[i].english);
            var compare = Kit.Text(At("Compare", GunBarLeft, barsTop + bars.Length * barStep, GunBarWidth, 34f), "", Kit.Font.Body, 23f, SoftInk, TextAlignmentOptions.MidlineLeft);
            FitOneLine(compare, 17f);

            // ---- under it: the one thing to do with it, or how to get it ----
            const float foot = 100f;
            var action = Kit.Button(body, "Action", UiStrings.GunTake.english, 'M', UiPalette.Amber, Ink, Kit.Style.Plain, "Coin");
            Kit.Place((RectTransform)action.transform, new Vector2(1f, 0f), new Vector2(0f, -4f), new Vector2(480f, foot), new Vector2(1f, 0f));
            var coin = (RectTransform)action.transform.Find("Icon");
            Kit.Place(coin, leftMiddle, new Vector2(24f, 0f), new Vector2(66f, 66f), leftMiddle);
            var actionLabel = Child<TMP_Text>(action.transform, "Label");
            actionLabel.fontSize = 42f;
            Kit.Stretch(actionLabel.rectTransform, 92f, 6f, 92f, 6f);   // in the middle, with the coin beside it or without
            FitOneLine(actionLabel, 24f);
            var state = Kit.Text(Kit.Place(Kit.Rect("State", body), new Vector2(1f, 0f), new Vector2(0f, -4f), new Vector2(wide, foot), new Vector2(1f, 0f)),
                                 "", Kit.Font.BodyBold, 32f, UiPalette.Forest, TextAlignmentOptions.MidlineRight);
            state.enableAutoSizing = true; state.fontSizeMin = 22f; state.fontSizeMax = 32f;

            var view = p.gameObject.AddComponent<GunRackView>();
            Kit.SetRefs(view, ("catalog", GrayboxR01Builder.EnsureGunCatalog(log)), ("panel", p.GetComponent<KitPanel>()), ("title", Child<TMP_Text>(card, "Header/Title")),
                ("scroll", scroll), ("template", template), ("picture", picture), ("anyGun", Kit.Icon("Rifle")), ("gunName", gunName), ("facts", facts),
                ("description", description), ("compare", compare), ("action", action), ("actionLabel", actionLabel), ("actionBack", action.image),
                ("actionCoin", coin.gameObject), ("state", state), ("coinsPlus", toStore ? plus : null), ("toast", PanelToast(card, 1100f)),
                ("buyCue", sounds.purchase), ("takeCue", sounds.take));
            var so = new SerializedObject(view);
            SetArray(so.FindProperty("bars"), bars);
            so.FindProperty("pitch").floatValue = RackPitch;
            so.FindProperty("takeColor").colorValue = UiPalette.Amber;
            so.FindProperty("takeWords").colorValue = Ink;
            so.FindProperty("buyColor").colorValue = UiPalette.Forest;
            so.FindProperty("buyWords").colorValue = Parchment;
            so.ApplyModifiedPropertiesWithoutUndo();
            p.gameObject.SetActive(false);
            return view;
        }

        /// <summary>A gun on the list: the picture on the left, the name and what it is to the player beside it.</summary>
        static GunRackRow GunRow(RectTransform content)
        {
            Vector2 topLeft = new Vector2(0f, 1f), leftMiddle = new Vector2(0f, 0.5f), rightMiddle = new Vector2(1f, 0.5f), middle = new Vector2(0.5f, 0.5f);
            var r = Kit.Rect("Gun", content);
            r.anchorMin = topLeft; r.anchorMax = Vector2.one; r.pivot = topLeft;
            r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(-6f, RackRow);
            Color plain = new Color(Ink.r, Ink.g, Ink.b, 0.07f);
            var back = Kit.Image(r, null, plain, Image.Type.Simple, true);
            back.preserveAspect = false;
            var button = r.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var picture = Kit.Image(Kit.Place(Kit.Rect("Picture", r), leftMiddle, new Vector2(14f, 0f), new Vector2(208f, 104f), leftMiddle), Kit.Icon("Rifle"), Color.white);
            const float words = 236f;
            var title = Kit.TextChild(r, "Title", "Hunting rifle", Kit.Font.TitleSemi, 33f, Ink, TextAlignmentOptions.BottomLeft);
            title.rectTransform.anchorMin = leftMiddle; title.rectTransform.anchorMax = Vector2.one;
            title.rectTransform.offsetMin = new Vector2(words, 0f); title.rectTransform.offsetMax = new Vector2(-14f, -10f);
            FitOneLine(title, 21f);
            var coin = Kit.Place(Kit.Rect("Coin", r), leftMiddle, new Vector2(words - 2f, -28f), new Vector2(40f, 40f), leftMiddle);
            Kit.Image(coin, Kit.Icon("Coin"), Color.white);
            var state = Kit.TextChild(r, "State", "In your hands", Kit.Font.BodyBold, 27f, Ink, TextAlignmentOptions.MidlineLeft);
            state.rectTransform.anchorMin = Vector2.zero; state.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            state.rectTransform.offsetMin = new Vector2(words, 10f); state.rectTransform.offsetMax = new Vector2(-64f, 0f);
            FitOneLine(state, 19f);
            var tick = Kit.Place(Kit.Rect("Tick", r), rightMiddle, new Vector2(-14f, -26f), new Vector2(46f, 46f), rightMiddle);
            Kit.Image(tick, Kit.Sprite("S_Circle"), UiPalette.Forest);
            Kit.Image(Kit.Place(Kit.Rect("Mark", tick), middle, Vector2.zero, new Vector2(30f, 30f), middle), Kit.Sprite("S_Check"), Parchment);
            var frame = Frame(r, UiPalette.Amber, 5f);

            var row = r.gameObject.AddComponent<GunRackRow>();
            Kit.SetRefs(row, ("button", button), ("back", back), ("picture", picture), ("title", title), ("state", state), ("coin", coin.gameObject),
                ("frame", frame), ("tick", tick.gameObject));
            var so = new SerializedObject(row);
            so.FindProperty("plain").colorValue = plain;
            so.FindProperty("chosen").colorValue = new Color(UiPalette.Amber.r, UiPalette.Amber.g, UiPalette.Amber.b, 0.24f);
            so.FindProperty("words").colorValue = SoftInk;
            so.FindProperty("done").colorValue = UiPalette.Forest;
            so.FindProperty("shortOf").colorValue = RackRed;
            so.ApplyModifiedPropertiesWithoutUndo();
            r.gameObject.SetActive(false);
            return row;
        }

        const float GunBarLeft = 220f, GunBarWidth = 730f;

        /// <summary>The word, the bar with the mark of the gun in hand, and an arrow for better or worse.</summary>
        static GunStatBar GunBar(RectTransform row, string word)
        {
            Vector2 leftMiddle = new Vector2(0f, 0.5f), middle = new Vector2(0.5f, 0.5f);
            const float high = 28f, inset = 3f;
            var label = Kit.TextChild(row, "Label", word, Kit.Font.Body, 29f, Ink, TextAlignmentOptions.MidlineLeft);
            Kit.Place(label.rectTransform, leftMiddle, Vector2.zero, new Vector2(GunBarLeft - 14f, row.sizeDelta.y), leftMiddle);
            FitOneLine(label, 19f);
            var track = Kit.Bar(row, "Track", new Vector2(GunBarWidth, high), UiPalette.Amber, 0.5f);
            Kit.Place(track, leftMiddle, new Vector2(GunBarLeft, 0f), new Vector2(GunBarWidth, high), leftMiddle);
            var fill = (RectTransform)track.Find("Fill");
            // what is won or lost goes on from the fill's end
            var change = Kit.Rect("Change", track);
            change.anchorMin = new Vector2(0.5f, 0f); change.anchorMax = new Vector2(0.7f, 1f);
            change.offsetMin = new Vector2(-inset, inset); change.offsetMax = new Vector2(-inset, -inset);
            var changeImage = Kit.Image(change, null, UiPalette.Forest);
            changeImage.preserveAspect = false;
            var mark = Kit.Rect("Mark", track);
            mark.anchorMin = new Vector2(0.5f, 0f); mark.anchorMax = new Vector2(0.5f, 1f); mark.pivot = middle;
            mark.offsetMin = new Vector2(-6f, -5f); mark.offsetMax = new Vector2(0f, 5f);
            Kit.Image(mark, null, Parchment).preserveAspect = false;
            Kit.Image(Kit.Stretch(Kit.Rect("Line", mark), 1.5f, 1.5f, 1.5f, 1.5f), null, Ink).preserveAspect = false;
            var arrow = Kit.Image(Kit.Place(Kit.Rect("Arrow", row), leftMiddle, new Vector2(GunBarLeft + GunBarWidth + 34f, 0f), new Vector2(34f, 34f), middle), Kit.Sprite("S_Arrow"), UiPalette.Forest);

            var bar = row.gameObject.AddComponent<GunStatBar>();
            Kit.SetRefs(bar, ("label", label), ("fill", fill), ("change", change), ("changeImage", changeImage), ("mark", mark), ("arrow", arrow));
            var so = new SerializedObject(bar);
            so.FindProperty("better").colorValue = UiPalette.Forest;
            so.FindProperty("worse").colorValue = RackRed;
            so.ApplyModifiedPropertiesWithoutUndo();
            return bar;
        }
    }
}
