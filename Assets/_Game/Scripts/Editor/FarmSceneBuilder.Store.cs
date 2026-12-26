using System.Linq;
using System.Text;
using Game.Editor.UiKit;
using Game.Store;
using Game.UI.Farm;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// The store on the farm screen (Phase 2 plan, M5): the Store button under the materials row, the starter pack's
    /// tag with its time left, the store panel (tabs along the top, a page of cards each) and the thank-you panel.
    /// </summary>
    public static partial class FarmSceneBuilder
    {
        const string StoreConfigPath = "Assets/_Game/Data/Economy/Resources/" + StoreConfig.ResourceName + ".asset";

        /// <summary>Creates the store's values once. Tuned values in the asset are kept; products the game has got since
        /// then are added to it.</summary>
        static void EnsureStoreConfig(StringBuilder log)
        {
            var c = AssetDatabase.LoadAssetAtPath<StoreConfig>(StoreConfigPath);
            if (!c)
            {
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<StoreConfig>(), StoreConfigPath);
                AssetDatabase.SaveAssets();
                log.Append("store config created; ");
                return;
            }
            var missing = StoreConfig.DefaultProducts().Where(p => !c.TryProduct(p.id, out _)).ToArray();
            if (missing.Length == 0) return;
            c.products = c.products.Concat(missing).ToArray();
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            log.Append("added to the store config: ").Append(string.Join(", ", missing.Select(p => p.id))).Append("; ");
        }

        struct StoreButtonRefs { public Button button, starter; public TMP_Text label, starterTitle, starterTime; public GameObject starterDot; }

        /// <summary>Top right, under the materials: "Store" with the stall, and under it the starter pack while it is on offer.</summary>
        static void StoreButtons(RectTransform safe, out StoreButtonRefs refs)
        {
            var b = Kit.Button(safe, "StoreButton", "Store", 'S', UiPalette.Forest, Parchment, Kit.Style.Outlined, "Store");
            var r = (RectTransform)b.transform;
            Kit.Place(r, Vector2.one, new Vector2(-40f, -188f), new Vector2(250f, 104f), Vector2.one);
            var icon = (RectTransform)r.Find("Icon");
            Kit.Place(icon, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(84f, 84f), new Vector2(0f, 0.5f));
            var label = Child<TMP_Text>(r, "Label");
            label.fontSize = 42f;
            Kit.Stretch(label.rectTransform, 104f, 6f, 16f, 6f);
            FitOneLine(label, 26f);

            var s = Kit.Button(safe, "StarterTag", "", 'M', UiPalette.Leather, Parchment, Kit.Style.Outlined, "StarterPack");
            var sr = (RectTransform)s.transform;
            Kit.Place(sr, Vector2.one, new Vector2(-40f, -424f), new Vector2(380f, 112f), Vector2.one);   // under the guns
            Object.DestroyImmediate(sr.Find("Label").gameObject);
            Kit.Place((RectTransform)sr.Find("Icon"), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(92f, 92f), new Vector2(0f, 0.5f));
            var title = Kit.TextChild(sr, "Title", "Starter pack", Kit.Font.TitleSemi, 34f, Parchment, TextAlignmentOptions.BottomLeft, Kit.Style.Outlined);
            Kit.Stretch(title.rectTransform, 118f, 54f, 16f, 12f);
            FitOneLine(title, 22f);
            var time = Kit.TextChild(sr, "Time", "Ends in 47 h 59 min", Kit.Font.BodyBold, 26f, Parchment, TextAlignmentOptions.TopLeft, Kit.Style.Outlined);
            Kit.Stretch(time.rectTransform, 118f, 14f, 16f, 60f);
            FitOneLine(time, 18f);
            var dot = Kit.Place(Kit.Rect("Badge", sr), Vector2.one, new Vector2(10f, 10f), new Vector2(44f, 44f), Vector2.one);
            Kit.Image(dot, Kit.Sprite("S_Circle"), UiPalette.Ink);
            var inner = Kit.Place(Kit.Rect("Fill", dot), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f), new Vector2(0.5f, 0.5f));
            Kit.Image(inner, Kit.Sprite("S_Circle"), UiPalette.Alert);
            dot.gameObject.SetActive(false);
            sr.gameObject.SetActive(false);

            refs = new StoreButtonRefs { button = b, label = label, starter = s, starterTitle = title, starterTime = time, starterDot = dot.gameObject };
        }

        /// <summary>A picture per product, good and item id.</summary>
        static readonly (string id, string icon)[] goodsPictures =
        {
            (StoreConfig.Starter, "StarterPack"), (StoreConfig.NoAds, "NoAds"), (StoreConfig.OldRemoveAds, "NoAds"), (StoreConfig.OldUnlockAll, "Rifle"),
            (StoreConfig.HunterPass, "Pass"), ("pass_steps", "PassPoint"),
            ("gems_1", "Gems1"), ("gems_2", "Gems2"), ("gems_3", "Gems3"), ("gems_4", "Gems4"), ("gems_5", "Gems5"),
            ("coins_1", "Coins1"), ("coins_2", "Coins2"), ("coins_3", "Coins3"),
            ("wind_checker", "WindChecker"), ("predator_call", "PredatorCall"), ("cage_trap", "CageTrap"), ("scope_6x", "Scope"), ("weapon_bolt_rifle", "Rifle"),
            ("wood_5", "Wood"), ("iron_5", "Iron"), ("leather_5", "Leather"), ("builders_load", "BuildersLoad"),
        };

        /// <summary>The pictures the store and the hunter pass show goods with (<see cref="GoodsPictures"/>).</summary>
        static void FillPictures(SerializedProperty p)
        {
            var ids = p.FindPropertyRelative("ids"); ids.arraySize = goodsPictures.Length;
            for (int i = 0; i < goodsPictures.Length; i++) ids.GetArrayElementAtIndex(i).stringValue = goodsPictures[i].id;
            SetArray(p.FindPropertyRelative("pictures"), goodsPictures.Select(g => Kit.Icon(g.icon)).ToArray());
            foreach (var (field, icon) in new[] { ("coin", "Coin"), ("gem", "Gem"), ("wood", "Wood"), ("iron", "Iron"), ("leather", "Leather") })
                p.FindPropertyRelative(field).objectReferenceValue = Kit.Icon(icon);
        }

        /// <summary>A panel's own message strip, just under its card (the farm's strip is behind the panel).</summary>
        static FarmToast PanelToast(RectTransform card, float width)
        {
            var r = Kit.Place(Kit.Rect("Toast", card), new Vector2(0.5f, 0f), new Vector2(0f, -14f), new Vector2(width, 68f), new Vector2(0.5f, 1f));
            Kit.Image(r, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            r.gameObject.AddComponent<CanvasGroup>();
            var t = Kit.TextChild(r, "Text", "", Kit.Font.BodyBold, 32f, Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(t.rectTransform, 30f, 0f, 30f, 0f);
            t.enableAutoSizing = true; t.fontSizeMin = 22f; t.fontSizeMax = 32f;
            var toast = r.gameObject.AddComponent<FarmToast>();
            Kit.SetRefs(toast, ("text", t));
            return toast;
        }

        static StorePanel StorePanelUi(RectTransform root, StringBuilder log)
        {
            var sounds = GrayboxR01Builder.EnsureToolSounds(log);
            var p = Instance("Kit_Panel", root, "StorePanel");
            Kit.Stretch(p);
            var card = (RectTransform)p.Find("Card");
            card.sizeDelta = new Vector2(1720f, 900f);
            var header = (RectTransform)card.Find("Header");
            var body = (RectTransform)card.Find("Body");
            var title = Child<TMP_Text>(card, "Header/Title");

            // the balances in the header, so the player sees what a price means; the pluses go to their tabs
            var gems = Instance("Kit_CurrencyCounter", header, "Gems");
            Kit.Place(gems, new Vector2(1f, 0.5f), new Vector2(-112f, 0f), new Vector2(250f, 72f), new Vector2(1f, 0.5f));
            Child<Image>(gems, "Icon").sprite = Kit.Icon("Gem");
            var cso = new SerializedObject(gems.GetComponent<CurrencyCounter>());
            cso.FindProperty("currency").enumValueIndex = (int)Game.Save.Currency.Gems;
            cso.ApplyModifiedPropertiesWithoutUndo();
            var coins = Instance("Kit_CurrencyCounter", header, "Coins");
            Kit.Place(coins, new Vector2(1f, 0.5f), new Vector2(-400f, 0f), new Vector2(290f, 72f), new Vector2(1f, 0.5f));

            // ---- the tabs ----
            const float foot = 62f, bodyW = 1624f, pageH = 550f;
            var tabs = new[] { StoreTab.Offers, StoreTab.Gems, StoreTab.Coins, StoreTab.Gear, StoreTab.Farm, StoreTab.Pass };
            var (buttons, roots) = Tabs(body, bodyW, foot, ("Offers", "StarterPack"), ("Gems", "Gem"), ("Coins", "Coin"), ("Gear", "Scope"), ("Farm", "BuildersLoad"), ("Pass", "Pass"));

            // ---- the pages ----
            const float gap = 16f;
            StoreCard[] Row(RectTransform page, int n, CardLook look)
            {
                float w = (bodyW - gap * (n - 1)) / n;
                var cards = new StoreCard[n];
                for (int i = 0; i < n; i++) cards[i] = StoreCardUi(page, "Card" + (i + 1), i * (w + gap), new Vector2(w, pageH), look);
                return cards;
            }
            const float mainW = 1040f;
            var main = StoreOfferUi(roots[0], new Vector2(mainW, pageH));
            var besideOffer = new CardLook { picture = 240f, description = 130f, titleSize = 40f, descriptionSize = 28f };
            var noAds = StoreCardUi(roots[0], "NoAds", mainW + gap, new Vector2(bodyW - mainW - gap, pageH), besideOffer);
            var gemCards = Row(roots[1], 5, new CardLook { picture = 236f, amount = 60f, amountSize = 46f, titleSize = 32f });
            var coinCards = Row(roots[2], 3, new CardLook { picture = 270f, amount = 60f, amountSize = 48f, titleSize = 38f });
            var gearCards = Row(roots[3], 4, new CardLook { picture = 160f, amount = 38f, amountSize = 30f, description = 128f, stock = true, titleSize = 38f, descriptionSize = 25f });
            var farmCards = Row(roots[4], 4, new CardLook { picture = 196f, amount = 144f, amountSize = 38f, titleSize = 38f });
            var pass = StoreOfferUi(roots[5], new Vector2(mainW, pageH));
            var passSteps = StoreCardUi(roots[5], "Steps", mainW + gap, new Vector2(bodyW - mainW - gap, pageH), besideOffer);

            // ---- under the cards ----
            var note = Kit.TextChild(body, "Note", "", Kit.Font.Body, 28f, UiPalette.Slate, TextAlignmentOptions.MidlineLeft);
            Kit.Place(note.rectTransform, Vector2.zero, new Vector2(6f, -20f), new Vector2(1200f, 64f), Vector2.zero);
            FitOneLine(note, 20f);
            var noteButton = Kit.Button(body, "NoteButton", "Restore purchases", 'S', UiPalette.Leather, Parchment, Kit.Style.Outlined);
            Kit.Place((RectTransform)noteButton.transform, new Vector2(1f, 0f), new Vector2(0f, -20f), new Vector2(330f, 68f), new Vector2(1f, 0f));
            var noteLabel = Child<TMP_Text>(noteButton.transform, "Label");
            noteLabel.fontSize = 28f;
            FitOneLine(noteLabel, 20f);

            var comp = p.gameObject.AddComponent<StorePanel>();
            Kit.SetRefs(comp, ("panel", p.GetComponent<KitPanel>()), ("title", title), ("mainOffer", main), ("noAds", noAds),
                ("passOffer", pass), ("passSteps", passSteps),
                ("note", note), ("noteButton", noteButton), ("noteButtonLabel", noteLabel),
                ("coinsPlus", Child<Button>(coins, "Plus")), ("gemsPlus", Child<Button>(gems, "Plus")), ("toast", PanelToast(card, 1100f)),
                ("thanks", StoreThanksUi(root)), ("buyCue", sounds.purchase));
            var so = new SerializedObject(comp);
            var pp = so.FindProperty("pages"); pp.arraySize = tabs.Length;
            var pageCards = new[] { new[] { main, noAds }, gemCards, coinCards, gearCards, farmCards, new[] { pass, passSteps } };
            for (int i = 0; i < tabs.Length; i++)
            {
                var e = pp.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("tab").enumValueIndex = (int)tabs[i];
                e.FindPropertyRelative("button").objectReferenceValue = buttons[i];
                e.FindPropertyRelative("back").objectReferenceValue = buttons[i].image;
                e.FindPropertyRelative("label").objectReferenceValue = Child<TMP_Text>(buttons[i].transform, "Label");
                e.FindPropertyRelative("root").objectReferenceValue = roots[i].gameObject;
                SetArray(e.FindPropertyRelative("cards"), pageCards[i]);
            }
            FillPictures(so.FindProperty("pictures"));
            so.ApplyModifiedPropertiesWithoutUndo();
            p.gameObject.SetActive(false);
            return comp;
        }

        static void SetArray<T>(SerializedProperty list, T[] values) where T : Object
        {
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        /// <summary>What a card has besides its title, picture and button, and how much room each part gets.</summary>
        struct CardLook
        {
            public float picture, amount, amountSize, description, descriptionSize, titleSize;
            public bool stock;
        }

        /// <summary>
        /// A store card, top to bottom: the tag over its edge, the title, the picture, the amount, what it does, how
        /// many the player has, and the price button (or why there is none).
        /// </summary>
        static StoreCard StoreCardUi(RectTransform page, string name, float x, Vector2 size, CardLook look)
        {
            var r = Kit.Place(Kit.Rect(name, page), new Vector2(0f, 1f), new Vector2(x, 0f), size, new Vector2(0f, 1f));
            Kit.Image(r, null, new Color(Ink.r, Ink.g, Ink.b, 0.07f)).preserveAspect = false;
            var frame = Frame(r, UiPalette.Amber, 6f);
            float inner = size.x - 32f, y = -26f;

            RectTransform Next(string child, float height, float width)
            {
                var c = Kit.Place(Kit.Rect(child, r), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(width, height), new Vector2(0.5f, 1f));
                y -= height + 6f;
                return c;
            }
            var title = Kit.Text(Next("Title", 50f, inner), "Title", Kit.Font.TitleSemi, look.titleSize, UiPalette.Forest, TextAlignmentOptions.Center);
            FitOneLine(title, 22f);
            var picture = Kit.Image(Next("Picture", look.picture, look.picture), Kit.Icon("Gem"), Color.white);
            TMP_Text amount = null, description = null, stock = null;
            if (look.amount > 0f)
            {
                amount = Kit.Text(Next("Amount", look.amount, inner), "", Kit.Font.BodyBold, look.amountSize, Ink, TextAlignmentOptions.Center);
                amount.enableAutoSizing = true; amount.fontSizeMin = 22f; amount.fontSizeMax = look.amountSize;
            }
            if (look.description > 0f)
            {
                description = Kit.Text(Next("Description", look.description, inner - 8f), "", Kit.Font.Body, look.descriptionSize, Ink, TextAlignmentOptions.Top);
                description.enableAutoSizing = true; description.fontSizeMin = 18f; description.fontSizeMax = look.descriptionSize;
            }
            if (look.stock)
            {
                stock = Kit.TextChild(r, "Stock", "You have 3", Kit.Font.BodyBold, 26f, UiPalette.Forest, TextAlignmentOptions.Center);
                Kit.Place(stock.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 112f), new Vector2(inner, 34f), new Vector2(0.5f, 0f));
                FitOneLine(stock, 18f);
            }

            var (tag, tagBack, tagText) = Tag(r, new Vector2(0.5f, 1f), Vector2.zero, Mathf.Min(inner, 270f));
            var (button, price, gem, state) = PriceButton(r, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(Mathf.Min(inner, 330f), 88f), 38f);
            var c2 = r.gameObject.AddComponent<StoreCard>();
            Kit.SetRefs(c2, ("title", title), ("picture", picture), ("amount", amount), ("description", description), ("stock", stock),
                ("tagGroup", tag), ("tagBack", tagBack), ("tagText", tagText), ("frame", frame), ("button", button), ("price", price), ("gem", gem),
                ("state", state));
            return c2;
        }

        /// <summary>The wide card on the Offers page: a large picture on the left; the title, the time left, a line for
        /// each thing in it and the price on the right.</summary>
        static StoreCard StoreOfferUi(RectTransform page, Vector2 size)
        {
            var r = Kit.Place(Kit.Rect("MainOffer", page), new Vector2(0f, 1f), Vector2.zero, size, new Vector2(0f, 1f));
            Kit.Image(r, null, new Color(UiPalette.Amber.r, UiPalette.Amber.g, UiPalette.Amber.b, 0.14f)).preserveAspect = false;
            var frame = Frame(r, UiPalette.Amber, 6f);
            const float left = 520f;
            float right = size.x - left - 34f;
            var picture = Kit.Image(Kit.Place(Kit.Rect("Picture", r), new Vector2(0f, 0.5f), new Vector2(34f, -6f), new Vector2(452f, 452f), new Vector2(0f, 0.5f)),
                                    Kit.Icon("StarterPack"), Color.white);
            var title = Kit.TextChild(r, "Title", "Starter pack", Kit.Font.Title, 56f, UiPalette.Forest, TextAlignmentOptions.MidlineLeft);
            Kit.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(left, -28f), new Vector2(right, 70f), new Vector2(0f, 1f));
            FitOneLine(title, 32f);

            var time = Kit.Place(Kit.Rect("TimeLeft", r), new Vector2(0f, 1f), new Vector2(left, -102f), new Vector2(right, 52f), new Vector2(0f, 1f));
            Kit.Image(Kit.Place(Kit.Rect("Clock", time), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(48f, 48f), new Vector2(0f, 0.5f)), Kit.Icon("Timer"), Color.white);
            var timeText = Kit.TextChild(time, "Text", "Ends in 47 h 59 min", Kit.Font.BodyBold, 32f, Ink, TextAlignmentOptions.MidlineLeft);
            Kit.Stretch(timeText.rectTransform, 60f);
            FitOneLine(timeText, 22f);

            var lines = OfferLines(r, new Vector2(left, -160f), right, 4, 61f, 38f, 4f);
            var (tag, tagBack, tagText) = Tag(r, new Vector2(0f, 1f), new Vector2(120f, 0f), 270f);
            var (button, price, gem, state) = PriceButton(r, new Vector2(0f, 0f), new Vector2(left, 22f), new Vector2(right, 104f), 52f);
            var c = r.gameObject.AddComponent<StoreCard>();
            Kit.SetRefs(c, ("title", title), ("picture", picture), ("tagGroup", tag), ("tagBack", tagBack), ("tagText", tagText), ("frame", frame),
                ("timeGroup", time.gameObject), ("timeLeft", timeText), ("button", button), ("price", price), ("gem", gem), ("state", state));
            var so = new SerializedObject(c);
            SetArray(so.FindProperty("lineRows"), lines.rows);
            SetArray(so.FindProperty("lineIcons"), lines.icons);
            SetArray(so.FindProperty("lineTexts"), lines.texts);
            so.ApplyModifiedPropertiesWithoutUndo();
            return c;
        }

        /// <summary>Lines of a picture and a text, one under the other.</summary>
        static (GameObject[] rows, Image[] icons, TMP_Text[] texts) OfferLines(RectTransform parent, Vector2 at, float width, int n, float height, float fontSize, float gap = 6f)
        {
            var rows = new GameObject[n]; var icons = new Image[n]; var texts = new TMP_Text[n];
            for (int i = 0; i < n; i++)
            {
                var row = Kit.Place(Kit.Rect("Line" + (i + 1), parent), new Vector2(0f, 1f), at + new Vector2(0f, -i * (height + gap)), new Vector2(width, height), new Vector2(0f, 1f));
                icons[i] = Kit.Image(Kit.Place(Kit.Rect("Icon", row), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(height, height), new Vector2(0f, 0.5f)), Kit.Icon("Gem"), Color.white);
                texts[i] = Kit.TextChild(row, "Text", "250 gems", Kit.Font.BodyBold, fontSize, Ink, TextAlignmentOptions.MidlineLeft);
                Kit.Stretch(texts[i].rectTransform, height + 18f);
                // several things on one line ("8 wood, 3 iron, 5 leather") may take two
                texts[i].enableAutoSizing = true; texts[i].fontSizeMin = 20f; texts[i].fontSizeMax = fontSize;
                rows[i] = row.gameObject;
            }
            return (rows, icons, texts);
        }

        /// <summary>A pill over a card's top edge: "Best value".</summary>
        static (GameObject go, Image back, TMP_Text text) Tag(RectTransform card, Vector2 anchor, Vector2 at, float width)
        {
            var r = Kit.Place(Kit.Rect("Tag", card), anchor, at, new Vector2(width, 46f), new Vector2(anchor.x, 0.5f));
            var rim = Kit.Image(r, Kit.Sprite("S_BarFill"), UiPalette.Ink, Image.Type.Sliced);
            rim.pixelsPerUnitMultiplier = 0.6f;
            var fill = Kit.Stretch(Kit.Rect("Fill", r), 3f, 3f, 3f, 3f);
            var back = Kit.Image(fill, Kit.Sprite("S_BarFill"), UiPalette.Amber, Image.Type.Sliced);
            back.pixelsPerUnitMultiplier = 0.6f;
            var t = Kit.TextChild(r, "Text", "Best value", Kit.Font.BodyBold, 27f, Ink, TextAlignmentOptions.Center);
            Kit.Stretch(t.rectTransform, 14f, 0f, 14f, 0f);
            FitOneLine(t, 18f);
            r.gameObject.SetActive(false);
            return (r.gameObject, back, t);
        }

        /// <summary>The price on a leather button (with a gem beside it for prices in gems), and the text that takes its
        /// place when there is nothing to buy.</summary>
        static (Button button, TMP_Text price, GameObject gem, TMP_Text state) PriceButton(RectTransform card, Vector2 anchor, Vector2 at, Vector2 size, float fontSize)
        {
            var b = Kit.Button(card, "Buy", "$0.99", size.y > 100f ? 'L' : 'S', UiPalette.Forest, Parchment, Kit.Style.Plain, "Gem");
            var r = (RectTransform)b.transform;
            Kit.Place(r, anchor, at, size, anchor);
            var gem = (RectTransform)r.Find("Icon");
            Kit.Place(gem, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(58f, 58f), new Vector2(0f, 0.5f));
            var price = Child<TMP_Text>(r, "Label");
            price.font = Kit.FontAsset(Kit.Font.BodyBold);
            price.fontSharedMaterial = Kit.FontAsset(Kit.Font.BodyBold).material;
            price.fontSize = fontSize;
            FitOneLine(price, 22f);
            var state = Kit.TextChild(card, "State", "Yours", Kit.Font.BodyBold, 32f, UiPalette.Forest, TextAlignmentOptions.Center);
            Kit.Place(state.rectTransform, anchor, at, size, anchor);
            state.enableAutoSizing = true; state.fontSizeMin = 20f; state.fontSizeMax = 32f;
            state.gameObject.SetActive(false);
            return (b, price, gem.gameObject, state);
        }

        /// <summary>Four bars just inside a card's edge.</summary>
        static GameObject Frame(RectTransform card, Color color, float t)
        {
            var frame = Kit.Stretch(Kit.Rect("Frame", card));
            void Bar(string name, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
            {
                var b = Kit.Rect(name, frame);
                b.anchorMin = min; b.anchorMax = max; b.offsetMin = offMin; b.offsetMax = offMax;
                Kit.Image(b, null, color).preserveAspect = false;
            }
            Bar("Top", new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -t), Vector2.zero);
            Bar("Bottom", Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, t));
            Bar("Left", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(t, 0f));
            Bar("Right", new Vector2(1f, 0f), Vector2.one, new Vector2(-t, 0f), Vector2.zero);
            frame.gameObject.SetActive(false);
            return frame.gameObject;
        }

        static StoreThanks StoreThanksUi(RectTransform root)
        {
            var p = Instance("Kit_Panel", root, "StoreThanks");
            Kit.Stretch(p);
            var card = (RectTransform)p.Find("Card");
            card.sizeDelta = new Vector2(1060f, 700f);
            var body = (RectTransform)card.Find("Body");
            var picture = Kit.Image(Kit.Place(Kit.Rect("Picture", body), new Vector2(0f, 1f), new Vector2(0f, -10f), new Vector2(360f, 360f), new Vector2(0f, 1f)),
                                    Kit.Icon("StarterPack"), Color.white);
            var text = Kit.TextChild(body, "Text", "This is yours now:", Kit.Font.Body, 34f, UiPalette.Slate, TextAlignmentOptions.MidlineLeft);
            Kit.Place(text.rectTransform, new Vector2(0f, 1f), new Vector2(410f, -8f), new Vector2(550f, 56f), new Vector2(0f, 1f));
            FitOneLine(text, 24f);
            var lines = OfferLines(body, new Vector2(410f, -80f), 550f, 4, 72f, 42f);
            var ok = Instance("Kit_ButtonMain", body, "Ok");
            Kit.Place(ok, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(460f, 120f), new Vector2(0.5f, 0f));
            var c = p.gameObject.AddComponent<StoreThanks>();
            Kit.SetRefs(c, ("panel", p.GetComponent<KitPanel>()), ("title", Child<TMP_Text>(card, "Header/Title")), ("body", text), ("picture", picture),
                ("ok", ok.GetComponent<Button>()), ("okLabel", Child<TMP_Text>(ok, "Label")));
            var so = new SerializedObject(c);
            SetArray(so.FindProperty("rows"), lines.rows);
            SetArray(so.FindProperty("icons"), lines.icons);
            SetArray(so.FindProperty("lines"), lines.texts);
            so.ApplyModifiedPropertiesWithoutUndo();
            p.gameObject.SetActive(false);
            return c;
        }
    }
}
