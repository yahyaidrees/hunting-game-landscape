using System.Text;
using Game.Economy;
using Game.Editor.UiKit;
using Game.Farm;
using Game.UI.Farm;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// The workshop on the farm screen (Phase 2 plan, M4; owner, 2026-12-16): the workshop (Meshy) east of the house
    /// with its open front to the yard, its timber frame for the building day, and the cage trap (made here) by the
    /// paddock's north fence. Tags float over both; the workshop panel has the bench and the recipes.
    /// </summary>
    public static partial class FarmSceneBuilder
    {
        /// <summary>The workshop's place (world x, z) and the way its open front faces (yaw: toward the yard and the camera).</summary>
        static readonly Vector2 WorkshopAt = new Vector2(35.8f, 14.5f);
        const float WorkshopYaw = 225f;
        /// <summary>The cage trap's place, by the paddock's north fence, side on to the camera.</summary>
        static readonly Vector2 TrapAt = new Vector2(29.5f, 1.2f);
        const float TrapYaw = 90f;
        /// <summary>Drawn larger than life on the farm: at true size (under a metre) it is a speck from the farm camera.</summary>
        const float TrapScale = 1.5f;

        const string WorkshopConfigPath = "Assets/_Game/Data/Economy/Resources/" + WorkshopConfig.ResourceName + ".asset";

        /// <summary>Creates the workshop's recipes and values once (tuned values in the asset are kept).</summary>
        static void EnsureWorkshopConfig(StringBuilder log)
        {
            if (AssetDatabase.LoadAssetAtPath<WorkshopConfig>(WorkshopConfigPath)) return;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<WorkshopConfig>(), WorkshopConfigPath);
            AssetDatabase.SaveAssets();
            log.Append("workshop config created; ");
        }

        struct WorkshopParts { public FarmWorkshop workshop; public FarmTrap trap; }

        static WorkshopParts PlaceWorkshop(Scene scene, StringBuilder log)
        {
            var builtPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MeshyPropBuilder.WorkshopPrefab);
            if (!builtPrefab) builtPrefab = MeshyPropBuilder.Workshop();
            var framePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MeshyPropBuilder.WorkshopFramePrefab);
            if (!framePrefab) framePrefab = MeshyPropBuilder.WorkshopFrame();
            var trapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CageTrapBuilder.PrefabPath);
            if (!trapPrefab) trapPrefab = CageTrapBuilder.Build();
            var sounds = GrayboxR01Builder.EnsureToolSounds(log);

            // ---- the workshop ----
            var root = new GameObject("FarmWorkshop");
            SceneManager.MoveGameObjectToScene(root, scene);
            var at = new Vector3(WorkshopAt.x, 0f, WorkshopAt.y);
            at.y = GroundAt(at);
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, WorkshopYaw, 0f));
            var built = (GameObject)PrefabUtility.InstantiatePrefab(builtPrefab, scene);
            built.transform.SetParent(root.transform, false);
            var frame = (GameObject)PrefabUtility.InstantiatePrefab(framePrefab, scene);
            frame.transform.SetParent(root.transform, false);
            var tap = root.AddComponent<BoxCollider>();   // one tap area for the frame and the workshop
            tap.isTrigger = true;
            tap.center = new Vector3(0f, MeshyPropBuilder.WorkshopHeight * 0.5f, 0f);
            tap.size = new Vector3(4.8f, MeshyPropBuilder.WorkshopHeight, 4.8f);
            var marker = new GameObject("MarkerPoint").transform;
            marker.SetParent(root.transform, false);
            marker.localPosition = new Vector3(0f, MeshyPropBuilder.WorkshopHeight * 1.05f + 0.6f, 0f);
            var fw = root.AddComponent<FarmWorkshop>();
            Kit.SetRefs(fw, ("frame", frame), ("built", built), ("markerPoint", marker));
            frame.SetActive(false);
            built.SetActive(false);

            // ---- the cage trap ----
            var trapRoot = new GameObject("FarmTrap");
            SceneManager.MoveGameObjectToScene(trapRoot, scene);
            var tat = new Vector3(TrapAt.x, 0f, TrapAt.y);
            tat.y = GroundAt(tat);
            trapRoot.transform.SetPositionAndRotation(tat, Quaternion.Euler(0f, TrapYaw, 0f));
            var trap = (GameObject)PrefabUtility.InstantiatePrefab(trapPrefab, scene);
            trap.transform.SetParent(trapRoot.transform, false);
            trap.transform.localScale = Vector3.one * TrapScale;
            var tb = RendererBounds(trap.transform);
            var trapTap = trapRoot.AddComponent<BoxCollider>();   // bigger than the trap: it is small from the farm camera
            trapTap.isTrigger = true;
            trapTap.center = trapRoot.transform.InverseTransformPoint(tb.center);
            trapTap.size = new Vector3(2.2f, 1.6f, 2.4f);
            var trapMarker = new GameObject("MarkerPoint").transform;
            trapMarker.SetParent(trapRoot.transform, false);
            trapMarker.position = new Vector3(tb.center.x, tb.max.y + 0.5f, tb.center.z);
            var ft = trapRoot.AddComponent<FarmTrap>();
            Kit.SetRefs(ft, ("model", trap), ("doorOpen", trap.transform.Find("DoorOpen").gameObject),
                        ("doorShut", trap.transform.Find("DoorShut").gameObject), ("setCue", sounds.trapSet), ("markerPoint", trapMarker));
            trap.SetActive(false);

            log.Append("workshop (frame on the building day) and cage trap placed; ");
            return new WorkshopParts { workshop = fw, trap = ft };
        }

        /// <summary>
        /// The firewood pile against the farmhouse (part of the farm's mesh, with its own collider "WoodPile"): a tap
        /// area a little larger than it and the tag's point, so it can be tapped for its wood.
        /// </summary>
        static FarmWoodpile PlaceWoodpile(Scene scene, StringBuilder log)
        {
            Transform pile = null;
            foreach (var c in Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.name == "WoodPile" && c.gameObject.scene == scene) { pile = c.transform; break; }
            if (!pile) { log.Append("WARNING: no WoodPile collider, woodpile not placed; "); return null; }
            var box = pile.GetComponent<BoxCollider>();
            var root = new GameObject("FarmWoodpile");
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.SetPositionAndRotation(pile.TransformPoint(box.center), pile.rotation);
            var tap = root.AddComponent<BoxCollider>();   // a trigger in front of the solid one: easier to hit from the farm camera
            tap.isTrigger = true;
            tap.size = Vector3.Scale(box.size, pile.lossyScale) + new Vector3(0.8f, 0.8f, 1.2f);
            var marker = new GameObject("MarkerPoint").transform;
            marker.SetParent(root.transform, false);
            marker.position = root.transform.position + Vector3.up * 1.4f;
            var wp = root.AddComponent<FarmWoodpile>();
            Kit.SetRefs(wp, ("markerPoint", marker));
            log.Append("woodpile made tappable; ");
            return wp;
        }

        /// <summary>
        /// Under the coin and gem counters: wood, iron and leather with what the player has, so a cost in the
        /// workshop or a building panel can be checked at a glance. Each counts up like the coins.
        /// </summary>
        static RectTransform MaterialsRow(RectTransform topBar)
        {
            var r = Kit.Place(Kit.Rect("Materials", topBar), Vector2.one, new Vector2(-158f, -112f), new Vector2(590f, 54f), Vector2.one);
            Kit.Image(r, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            var hl = r.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(22, 22, 4, 4); hl.spacing = 10f; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = false;
            void Item(Game.Save.Currency c, string icon)
            {
                var item = Kit.Rect(c.ToString(), r);
                var il = item.gameObject.AddComponent<HorizontalLayoutGroup>();
                il.spacing = 8f; il.childAlignment = TextAnchor.MiddleCenter;
                il.childControlWidth = true; il.childControlHeight = true; il.childForceExpandWidth = false; il.childForceExpandHeight = false;
                var ic = Kit.Rect("Icon", item);
                Kit.Image(ic, Kit.Icon(icon), Color.white);
                var le = ic.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = le.preferredHeight = 44f;
                var t = Kit.TextChild(item, "Amount", "0", Kit.Font.BodyBold, 32f, Parchment, TextAlignmentOptions.MidlineLeft, Kit.Style.Outlined);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                var counter = item.gameObject.AddComponent<CurrencyCounter>();
                Kit.SetRefs(counter, ("amount", t));
                var so = new SerializedObject(counter);
                so.FindProperty("currency").enumValueIndex = (int)c;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Item(Game.Save.Currency.Wood, "Wood");
            Item(Game.Save.Currency.Iron, "Iron");
            Item(Game.Save.Currency.Leather, "Leather");
            return r;
        }

        /// <summary>Over the raid alert: "Set the cage trap" with its icon, amber, shown while a raid is on and the trap is not set.</summary>
        static Button RaidTrapHint(RectTransform safe, out TMP_Text label)
        {
            var b = Kit.Button(safe, "RaidTrapHint", "Set the cage trap: halve this loss", 'S', UiPalette.Amber, Ink, Kit.Style.Plain, "CageTrap");
            var r = (RectTransform)b.transform;
            Kit.Place(r, new Vector2(1f, 0f), new Vector2(-40f, 352f), new Vector2(460f, 84f), new Vector2(1f, 0f));
            label = Child<TMP_Text>(r, "Label");
            label.font = Kit.FontAsset(Kit.Font.BodyBold);
            label.fontSize = 27f;
            FitOneLine(label, 18f);
            b.gameObject.SetActive(false);
            return b;
        }

        /// <summary>The tag over the workshop and the trap: an icon, a line, a bar while it runs, an amber dot.</summary>
        static WorldTag WorldTagTemplate(RectTransform layer)
        {
            var r = Kit.Place(Kit.Rect("WorldTagTemplate", layer), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320f, 68f), new Vector2(0.5f, 0f));
            var bg = Kit.Image(r, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced, true);
            var button = r.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            r.gameObject.AddComponent<KitButton>();
            var circle = Kit.Place(Kit.Rect("IconCircle", r), new Vector2(0f, 0.5f), new Vector2(2f, 0f), new Vector2(64f, 64f), new Vector2(0f, 0.5f));
            Kit.Image(circle, Kit.Sprite("S_Circle"), UiPalette.Forest);
            var icon = Kit.Place(Kit.Rect("Icon", circle), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 48f), new Vector2(0.5f, 0.5f));
            var iconImage = Kit.Image(icon, Kit.Icon("Workshop"), Color.white);
            var label = Kit.TextChild(r, "Label", "Workshop", Kit.Font.TitleSemi, 32f, Parchment, TextAlignmentOptions.MidlineLeft, Kit.Style.Outlined);
            Kit.Stretch(label.rectTransform, 78f, 0f, 14f, 0f);
            FitOneLine(label, 20f);
            var progress = Kit.Bar(r, "Progress", new Vector2(300f, 22f), UiPalette.Amber, 0.3f);
            Kit.Place(progress, new Vector2(0.5f, 0f), new Vector2(0f, -8f), new Vector2(300f, 22f), new Vector2(0.5f, 1f));
            progress.gameObject.SetActive(false);
            var dot = Kit.Place(Kit.Rect("Attention", r), Vector2.one, new Vector2(16f, 16f), new Vector2(50f, 50f), Vector2.one);
            Kit.Image(dot, Kit.Sprite("S_Circle"), UiPalette.Amber);
            var mark = Kit.TextChild(dot, "Mark", "!", Kit.Font.BodyBold, 34f, Ink, TextAlignmentOptions.Center);
            Kit.Stretch(mark.rectTransform);
            dot.gameObject.SetActive(false);
            var t = r.gameObject.AddComponent<WorldTag>();
            Kit.SetRefs(t, ("button", button), ("icon", iconImage), ("label", label), ("progress", progress.gameObject),
                        ("progressFill", progress.Find("Fill")), ("attention", dot.gameObject));
            r.gameObject.SetActive(false);
            return t;
        }

        /// <summary>
        /// The workshop panel: the bench along the top (the item, what is happening, the bar and time left, Finish now
        /// or Collect), the four recipes in two rows under it, and the panel's own message strip.
        /// </summary>
        static WorkshopPanel WorkshopPanelUi(RectTransform root, StringBuilder log)
        {
            var sounds = GrayboxR01Builder.EnsureToolSounds(log);
            var p = Instance("Kit_Panel", root, "WorkshopPanel");
            Kit.Stretch(p);
            var card = (RectTransform)p.Find("Card");
            card.sizeDelta = new Vector2(1640f, 920f);
            var body = (RectTransform)card.Find("Body");
            var title = Child<TMP_Text>(card, "Header/Title");
            Color faint = new Color(Ink.r, Ink.g, Ink.b, 0.07f);

            // ---- the bench ----
            const float benchH = 168f;
            var bench = Kit.Rect("Bench", body);
            bench.anchorMin = new Vector2(0f, 1f); bench.anchorMax = Vector2.one; bench.pivot = new Vector2(0.5f, 1f);
            bench.offsetMin = new Vector2(0f, -benchH); bench.offsetMax = Vector2.zero;
            Kit.Image(bench, null, new Color(UiPalette.Amber.r, UiPalette.Amber.g, UiPalette.Amber.b, 0.14f)).preserveAspect = false;
            var benchIconRect = Kit.Place(Kit.Rect("Icon", bench), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(136f, 136f), new Vector2(0f, 0.5f));
            var benchIcon = Kit.Image(benchIconRect, Kit.Icon("Workshop"), Color.white);
            var benchText = Kit.TextChild(bench, "Text", "Make gear from coins and materials.", Kit.Font.BodyBold, 34f, Ink, TextAlignmentOptions.MidlineLeft);
            Kit.Place(benchText.rectTransform, new Vector2(0f, 1f), new Vector2(176f, -14f), new Vector2(900f, 84f), new Vector2(0f, 1f));
            benchText.enableAutoSizing = true; benchText.fontSizeMin = 24f; benchText.fontSizeMax = 34f;
            var prog = Kit.Rect("Progress", bench);
            prog.anchorMin = prog.anchorMax = Vector2.zero; prog.pivot = Vector2.zero;
            prog.anchoredPosition = new Vector2(176f, 18f); prog.sizeDelta = new Vector2(900f, 50f);
            var bar = Kit.Bar(prog, "Bar", new Vector2(640f, 30f), UiPalette.Amber, 0.3f);
            Kit.Place(bar, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(640f, 30f), new Vector2(0f, 0.5f));
            var benchTime = Kit.TextChild(prog, "TimeLeft", "1 h 20 min", Kit.Font.BodyBold, 30f, UiPalette.Slate, TextAlignmentOptions.MidlineLeft);
            Kit.Place(benchTime.rectTransform, new Vector2(0f, 0.5f), new Vector2(660f, 0f), new Vector2(240f, 50f), new Vector2(0f, 0.5f));
            prog.gameObject.SetActive(false);
            var finish = Kit.Button(bench, "Finish", "Finish now  5", 'L', UiPalette.Forest, Parchment, Kit.Style.Outlined, "Gem");
            Kit.Place((RectTransform)finish.transform, new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(460f, 120f), new Vector2(1f, 0.5f));
            var finishLabel = Child<TMP_Text>(finish.transform, "Label");
            finishLabel.font = Kit.FontAsset(Kit.Font.BodyBold);
            finishLabel.fontSharedMaterial = Kit.OutlinedMaterial(Kit.Font.BodyBold);
            finishLabel.fontSize = 38f;
            FitOneLine(finishLabel, 26f);
            finish.gameObject.SetActive(false);
            var cut = AdOffer(bench, "CutOffer", 'M', new Vector2(1f, 0.5f), new Vector2(-492f, 0f), new Vector2(330f, 104f));   // M5: time off for an ad
            var collect = Instance("Kit_ButtonMain", bench, "Collect");
            Kit.Place(collect, new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(460f, 120f), new Vector2(1f, 0.5f));
            collect.gameObject.SetActive(false);

            // ---- the recipes: two by two ----
            var grid = Kit.Rect("Recipes", body);
            grid.anchorMin = Vector2.zero; grid.anchorMax = Vector2.one;
            grid.offsetMin = Vector2.zero; grid.offsetMax = new Vector2(0f, -(benchH + 16f));
            var rows = new WorkshopRow[4];
            for (int i = 0; i < rows.Length; i++) rows[i] = WorkshopRowUi(grid, i, faint);

            // the panel's own message strip, just under the card
            var tr = Kit.Place(Kit.Rect("Toast", card), new Vector2(0.5f, 0f), new Vector2(0f, -14f), new Vector2(1000f, 68f), new Vector2(0.5f, 1f));
            Kit.Image(tr, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            tr.gameObject.AddComponent<CanvasGroup>();
            var tt = Kit.TextChild(tr, "Text", "", Kit.Font.BodyBold, 32f, Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(tt.rectTransform, 30f, 0f, 30f, 0f);
            tt.enableAutoSizing = true; tt.fontSizeMin = 22f; tt.fontSizeMax = 32f;
            var toast = tr.gameObject.AddComponent<FarmToast>();
            Kit.SetRefs(toast, ("text", tt));

            var comp = p.gameObject.AddComponent<WorkshopPanel>();
            Kit.SetRefs(comp, ("panel", p.GetComponent<KitPanel>()), ("title", title),
                ("benchIcon", benchIcon), ("benchText", benchText), ("benchProgress", prog.gameObject), ("benchFill", bar.Find("Fill")),
                ("benchTime", benchTime), ("finishButton", finish), ("finishLabel", finishLabel), ("cutOffer", cut),
                ("collectButton", collect.GetComponent<Button>()), ("collectLabel", Child<TMP_Text>(collect, "Label")),
                ("benchEmpty", Kit.Icon("Workshop")), ("toast", toast), ("craftCue", sounds.craft));
            var so = new SerializedObject(comp);
            var rp = so.FindProperty("rows"); rp.arraySize = rows.Length;
            for (int i = 0; i < rows.Length; i++) rp.GetArrayElementAtIndex(i).objectReferenceValue = rows[i];
            string[] ids = { WorkshopConfig.Scope6x, WorkshopConfig.CageTrap, WorkshopConfig.PredatorCall, WorkshopConfig.WindChecker };
            string[] icons = { "Scope", "CageTrap", "PredatorCall", "WindChecker" };
            var ip = so.FindProperty("recipeIds"); ip.arraySize = ids.Length;
            var sp = so.FindProperty("recipeIcons"); sp.arraySize = ids.Length;
            for (int i = 0; i < ids.Length; i++)
            {
                ip.GetArrayElementAtIndex(i).stringValue = ids[i];
                sp.GetArrayElementAtIndex(i).objectReferenceValue = Kit.Icon(icons[i]);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            p.gameObject.SetActive(false);
            return comp;
        }

        /// <summary>
        /// A recipe card: the picture (with "You have 3" under it for the tools used up), the name and the time at the
        /// top, what it does, the cost at the bottom left and Make (or why not) at the bottom right.
        /// </summary>
        static WorkshopRow WorkshopRowUi(RectTransform grid, int i, Color faint)
        {
            const float gap = 16f;
            int col = i % 2, row = i / 2;
            var r = Kit.Rect("Recipe" + i, grid);
            r.anchorMin = new Vector2(col * 0.5f, row == 0 ? 0.5f : 0f);
            r.anchorMax = new Vector2(col * 0.5f + 0.5f, row == 0 ? 1f : 0.5f);
            r.offsetMin = new Vector2(col == 0 ? 0f : gap * 0.5f, row == 0 ? gap * 0.5f : 0f);
            r.offsetMax = new Vector2(col == 0 ? -gap * 0.5f : 0f, row == 0 ? 0f : -gap * 0.5f);
            Kit.Image(r, null, faint).preserveAspect = false;
            var group = r.gameObject.AddComponent<CanvasGroup>();

            var icon = Kit.Place(Kit.Rect("Icon", r), new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector2(128f, 128f), new Vector2(0f, 1f));
            var iconImage = Kit.Image(icon, Kit.Icon("Scope"), Color.white);
            var stock = Kit.TextChild(r, "Stock", "You have 3", Kit.Font.BodyBold, 24f, UiPalette.Forest, TextAlignmentOptions.Center);
            Kit.Place(stock.rectTransform, new Vector2(0f, 1f), new Vector2(4f, -150f), new Vector2(156f, 34f), new Vector2(0f, 1f));
            FitOneLine(stock, 16f);
            stock.gameObject.SetActive(false);

            var title = Kit.TextChild(r, "Title", "6x scope", Kit.Font.TitleSemi, 38f, Ink, TextAlignmentOptions.MidlineLeft);
            title.rectTransform.anchorMin = new Vector2(0f, 1f); title.rectTransform.anchorMax = Vector2.one; title.rectTransform.pivot = new Vector2(0f, 1f);
            title.rectTransform.offsetMin = new Vector2(168f, -68f); title.rectTransform.offsetMax = new Vector2(-170f, -14f);
            FitOneLine(title, 24f);
            var clock = Kit.Place(Kit.Rect("Clock", r), Vector2.one, new Vector2(-122f, -22f), new Vector2(40f, 40f), Vector2.one);
            Kit.Image(clock, Kit.Icon("Timer"), Color.white);
            var time = Kit.TextChild(r, "Time", "2 h", Kit.Font.BodyBold, 28f, UiPalette.Slate, TextAlignmentOptions.MidlineLeft);
            Kit.Place(time.rectTransform, Vector2.one, new Vector2(-14f, -18f), new Vector2(104f, 48f), Vector2.one);
            FitOneLine(time, 18f);

            var desc = Kit.TextChild(r, "Description", "", Kit.Font.Body, 26f, Ink, TextAlignmentOptions.TopLeft);
            desc.rectTransform.anchorMin = Vector2.zero; desc.rectTransform.anchorMax = Vector2.one;
            desc.rectTransform.offsetMin = new Vector2(168f, 104f); desc.rectTransform.offsetMax = new Vector2(-18f, -74f);
            desc.enableAutoSizing = true; desc.fontSizeMin = 18f; desc.fontSizeMax = 26f;

            // the cost, bottom left
            var cost = Kit.Place(Kit.Rect("Cost", r), Vector2.zero, new Vector2(18f, 18f), new Vector2(480f, 64f), Vector2.zero);
            var hl = cost.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 16f; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            (GameObject, TMP_Text) Price(string sprite)
            {
                var item = Kit.Rect(sprite, cost);
                var il = item.gameObject.AddComponent<HorizontalLayoutGroup>();
                il.spacing = 6f; il.childAlignment = TextAnchor.MiddleLeft;
                il.childControlWidth = true; il.childControlHeight = true; il.childForceExpandWidth = false; il.childForceExpandHeight = false;
                var ic = Kit.Rect("Icon", item);
                Kit.Image(ic, Kit.Icon(sprite), Color.white);
                var le = ic.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = le.preferredHeight = 50f;
                var t = Kit.TextChild(item, "Amount", "0", Kit.Font.BodyBold, 34f, Ink, TextAlignmentOptions.MidlineLeft);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                return (item.gameObject, t);
            }
            var (coinGo, coins) = Price("Coin");
            var (woodGo, wood) = Price("Wood");
            var (ironGo, iron) = Price("Iron");
            var (leatherGo, leather) = Price("Leather");

            // Make, or why not, bottom right
            var make = Kit.Button(r, "Make", "Make", 'S', UiPalette.Amber, Ink);
            Kit.Place((RectTransform)make.transform, new Vector2(1f, 0f), new Vector2(-16f, 14f), new Vector2(220f, 84f), new Vector2(1f, 0f));
            var state = Kit.TextChild(r, "State", "Made", Kit.Font.BodyBold, 28f, UiPalette.Forest, TextAlignmentOptions.MidlineRight);
            Kit.Place(state.rectTransform, new Vector2(1f, 0f), new Vector2(-20f, 18f), new Vector2(300f, 76f), new Vector2(1f, 0f));
            state.enableAutoSizing = true; state.fontSizeMin = 18f; state.fontSizeMax = 28f;
            state.gameObject.SetActive(false);

            var comp = r.gameObject.AddComponent<WorkshopRow>();
            Kit.SetRefs(comp, ("icon", iconImage), ("title", title), ("description", desc), ("time", time), ("stock", stock),
                ("coinsGroup", coinGo), ("woodGroup", woodGo), ("ironGroup", ironGo), ("leatherGroup", leatherGo),
                ("coins", coins), ("wood", wood), ("iron", iron), ("leather", leather),
                ("makeButton", make), ("makeLabel", Child<TMP_Text>(make.transform, "Label")), ("state", state), ("group", group));
            return comp;
        }
    }
}
