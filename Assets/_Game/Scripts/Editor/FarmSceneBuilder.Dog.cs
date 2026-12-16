using System.Text;
using Game.Animals;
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
    /// The hunting dog on the farm screen (Phase 2 plan, M4; decision 3): the kennel (Meshy) south of the house, facing
    /// the farm camera, with the dog resting in its doorway once it has come; the yard it wanders between the kennel and
    /// the house; where it comes in from on its first day (the valley path); where it barks from during a raid (the
    /// paddock's near side). A tap on the dog or the kennel goes to <see cref="FarmDog"/>. The dog panel: its arrival
    /// and naming, then what it does on hunts and Rename.
    /// </summary>
    public static partial class FarmSceneBuilder
    {
        /// <summary>The kennel's place (world x, z) and the way its doorway faces (yaw; the farm camera looks from the south).</summary>
        static readonly Vector2 KennelAt = new Vector2(24.2f, 8.2f);
        const float KennelYaw = 196f;
        /// <summary>Where the dog first walks in from: the valley path east of the house.</summary>
        static readonly Vector2 DogArrivalAt = new Vector2(40f, 7f);

        static FarmDog PlaceDog(Scene scene, StringBuilder log)
        {
            var kennelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MeshyPropBuilder.KennelPrefab);
            if (!kennelPrefab) kennelPrefab = MeshyPropBuilder.Kennel();
            var dogLog = new StringBuilder();
            var dogPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrayboxR01Builder.DogPrefabPath);
            if (!dogPrefab) dogPrefab = GrayboxR01Builder.EnsureDog(dogLog);
            var sounds = GrayboxR01Builder.EnsureDogSounds(dogLog);

            var root = new GameObject("FarmDog");
            SceneManager.MoveGameObjectToScene(root, scene);
            var at = new Vector3(KennelAt.x, 0f, KennelAt.y);
            at.y = GroundAt(at);
            var rot = Quaternion.Euler(0f, KennelYaw, 0f);
            root.transform.SetPositionAndRotation(at, rot);

            var kennel = (GameObject)PrefabUtility.InstantiatePrefab(kennelPrefab, scene);
            kennel.transform.SetParent(root.transform, false);
            var kb = RendererBounds(kennel.transform);
            var tap = kennel.AddComponent<BoxCollider>();   // a tap on the kennel (a trigger: nothing walks into it)
            tap.isTrigger = true;
            tap.center = kennel.transform.InverseTransformPoint(kb.center);
            tap.size = new Vector3(1.6f, 1.6f, 1.6f);

            Transform Spot(string name, Vector3 position, Vector3 forward)
            {
                var t = new GameObject(name).transform;
                t.SetParent(root.transform, true);
                position.y = GroundAt(position);
                forward.y = 0f;
                t.SetPositionAndRotation(position, Quaternion.LookRotation(forward.normalized, Vector3.up));
                return t;
            }
            Vector3 door = rot * Vector3.forward;
            var rest = Spot("RestSpot", at + door * 0.95f, door);
            var arrival = Spot("ArrivalSpot", new Vector3(DogArrivalAt.x, 0f, DogArrivalAt.y), at - new Vector3(DogArrivalAt.x, 0f, DogArrivalAt.y));
            // during a raid it barks from the paddock's near side, facing out past it
            var paddock = Find<Transform>(scene, "[Graybox]/Farm/Farm_Paddock");
            Vector3 guardAt = at + door * 6f, guardFace = door;
            if (paddock)
            {
                var pb = RendererBounds(paddock);
                Vector3 toKennel = at - pb.center; toKennel.y = 0f;
                guardAt = pb.center + toKennel.normalized * (Mathf.Max(pb.extents.x, pb.extents.z) + 1.5f);
                guardFace = -toKennel;
            }
            var guard = Spot("GuardSpot", guardAt, guardFace);

            var dog = (GameObject)PrefabUtility.InstantiatePrefab(dogPrefab, scene);
            dog.transform.SetParent(root.transform, false);
            dog.transform.SetPositionAndRotation(rest.position, rest.rotation);
            var hit = dog.AddComponent<CapsuleCollider>();   // what a tap hits
            hit.isTrigger = true;
            hit.direction = 2; hit.center = new Vector3(0f, 0.45f, 0f); hit.radius = 0.45f; hit.height = 1.6f;

            var fd = root.AddComponent<FarmDog>();
            Kit.SetRefs(fd, ("motor", dog.GetComponent<DogMotor>()), ("restSpot", rest), ("arrivalSpot", arrival), ("guardSpot", guard),
                        ("happy", sounds.happy), ("alert", sounds.alert));
            var so = new SerializedObject(fd);
            // the yard: in front of the kennel toward the camera, clear of the house and the hay
            so.FindProperty("areaCentre").vector3Value = at + door * 4f + rot * new Vector3(-1.5f, 0f, 0f);
            so.FindProperty("areaHalf").vector2Value = new Vector2(4.5f, 3f);
            so.FindProperty("areaYaw").floatValue = KennelYaw;
            so.ApplyModifiedPropertiesWithoutUndo();
            log.Append("kennel and the farm dog; ");
            if (dogLog.ToString().Contains("WARNING")) log.Append(dogLog);
            return fd;
        }

        static DogPanel DogPanelUi(RectTransform root)
        {
            var p = Instance("Kit_Panel", root, "DogPanel");
            Kit.Stretch(p);
            var card = (RectTransform)p.Find("Card");
            card.sizeDelta = new Vector2(1400f, 800f);
            var body = (RectTransform)card.Find("Body");
            var title = Child<TMP_Text>(card, "Header/Title");

            var pic = Kit.Place(Kit.Rect("Picture", body), new Vector2(0f, 1f), new Vector2(0f, -10f), new Vector2(330f, 330f), new Vector2(0f, 1f));
            var picture = Kit.Image(pic, Kit.Icon("Dog"), Color.white);
            picture.preserveAspect = true;
            var signs = Kit.TextChild(body, "Signs", "Signs found: 0", Kit.Font.BodyBold, 32f, UiPalette.Forest, TextAlignmentOptions.Center);
            Kit.Place(signs.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -350f), new Vector2(330f, 50f), new Vector2(0f, 1f));

            var text = Kit.TextChild(body, "Text", "", Kit.Font.Body, 32f, Ink, TextAlignmentOptions.TopLeft);
            text.rectTransform.anchorMin = new Vector2(0f, 0f); text.rectTransform.anchorMax = new Vector2(1f, 1f);
            text.rectTransform.offsetMin = new Vector2(370f, 250f); text.rectTransform.offsetMax = new Vector2(-10f, -10f);
            text.enableAutoSizing = true; text.fontSizeMin = 24f; text.fontSizeMax = 32f;

            // the name: a field over the buttons, with "Another name" beside it
            var field = Kit.Place(Kit.Rect("Name", body), Vector2.zero, new Vector2(370f, 150f), new Vector2(520f, 86f), Vector2.zero);
            Kit.Image(field, Kit.Sprite("S_BarBack"), new Color(1f, 0.98f, 0.93f), Image.Type.Sliced, true);
            var area = Kit.Stretch(Kit.Rect("Text Area", field), 24f, 6f, 24f, 6f);
            area.gameObject.AddComponent<RectMask2D>();
            var placeholder = Kit.TextChild(area, "Placeholder", "Dog's name", Kit.Font.Body, 38f, new Color(Ink.r, Ink.g, Ink.b, 0.4f), TextAlignmentOptions.MidlineLeft);
            Kit.Stretch(placeholder.rectTransform);
            placeholder.fontStyle = FontStyles.Italic;
            var typed = Kit.TextChild(area, "Text", "", Kit.Font.BodyBold, 40f, Ink, TextAlignmentOptions.MidlineLeft);
            Kit.Stretch(typed.rectTransform);
            typed.textWrappingMode = TextWrappingModes.NoWrap;
            var input = field.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area; input.textComponent = typed; input.placeholder = placeholder;
            input.targetGraphic = field.GetComponent<Image>();
            input.fontAsset = typed.font; input.pointSize = 40f;
            input.contentType = TMP_InputField.ContentType.Name;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = Game.Economy.DogRules.MaxNameLength;
            input.caretColor = Ink; input.customCaretColor = true; input.caretWidth = 3;
            input.selectionColor = new Color(UiPalette.Amber.r, UiPalette.Amber.g, UiPalette.Amber.b, 0.45f);

            var another = Kit.Button(body, "Another", "Another name", 'S', UiPalette.Forest, Parchment, Kit.Style.Outlined);
            Kit.Place((RectTransform)another.transform, Vector2.zero, new Vector2(910f, 150f), new Vector2(380f, 86f), Vector2.zero);

            var main = Instance("Kit_ButtonMain", body, "Main");
            Kit.Place(main, new Vector2(1f, 0f), new Vector2(0f, 14f), new Vector2(520f, 120f), new Vector2(1f, 0f));
            var mainLabel = Child<TMP_Text>(main, "Label");
            FitOneLine(mainLabel, 28f);
            var rename = Kit.Button(body, "Rename", "Rename", 'M', UiPalette.Forest, Parchment, Kit.Style.Outlined);
            Kit.Place((RectTransform)rename.transform, Vector2.zero, new Vector2(370f, 22f), new Vector2(320f, 104f), Vector2.zero);

            var comp = p.gameObject.AddComponent<DogPanel>();
            Kit.SetRefs(comp, ("panel", p.GetComponent<KitPanel>()), ("title", title), ("body", text), ("signs", signs),
                ("nameField", input), ("namePlaceholder", placeholder),
                ("anotherButton", another), ("anotherLabel", Child<TMP_Text>(another.transform, "Label")),
                ("mainButton", main.GetComponent<Button>()), ("mainLabel", mainLabel),
                ("renameButton", rename), ("renameLabel", Child<TMP_Text>(rename.transform, "Label")));
            p.gameObject.SetActive(false);
            return comp;
        }
    }
}
