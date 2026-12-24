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
    /// The trail camera on the farm screen (M4): the Camera button over the Rewards button, with a red dot while
    /// photos are ready, and its panel: the night's three photos with their time stamps and Collect, or where the
    /// camera is and when its photos come, and the album.
    /// </summary>
    public static partial class FarmSceneBuilder
    {
        const string TrailCamConfigPath = "Assets/_Game/Data/Economy/Resources/" + TrailCamConfig.ResourceName + ".asset";

        /// <summary>Creates the trail camera's values once (tuned values in the asset are kept).</summary>
        static void EnsureTrailCamConfig(StringBuilder log)
        {
            if (AssetDatabase.LoadAssetAtPath<TrailCamConfig>(TrailCamConfigPath)) return;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<TrailCamConfig>(), TrailCamConfigPath);
            AssetDatabase.SaveAssets();
            log.Append("trail camera config created; ");
        }

        struct CameraButtonRefs { public Button button; public TMP_Text label; public GameObject badge; }

        /// <summary>Over the Rewards button: "Camera" with the trail camera, and a red dot while its photos wait.</summary>
        static RectTransform CameraButton(RectTransform safe, out CameraButtonRefs refs)
        {
            var b = Kit.Button(safe, "CameraButton", "Camera", 'M', UiPalette.Forest, Parchment, Kit.Style.Outlined, "TrailCam");
            var r = (RectTransform)b.transform;
            Kit.Place(r, Vector2.zero, new Vector2(40f, 606f), new Vector2(340f, 104f), Vector2.zero);
            var badge = Kit.Place(Kit.Rect("Badge", r), Vector2.one, new Vector2(10f, 10f), new Vector2(44f, 44f), Vector2.one);
            Kit.Image(badge, Kit.Sprite("S_Circle"), UiPalette.Ink);
            var inner = Kit.Place(Kit.Rect("Fill", badge), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f), new Vector2(0.5f, 0.5f));
            Kit.Image(inner, Kit.Sprite("S_Circle"), UiPalette.Alert);
            badge.gameObject.SetActive(false);
            refs = new CameraButtonRefs { button = b, label = Child<TMP_Text>(r, "Label"), badge = badge.gameObject };
            return r;
        }

        static TrailCamPanel TrailCamPanelUi(RectTransform root)
        {
            var p = Instance("Kit_Panel", root, "TrailCamPanel");
            Kit.Stretch(p);
            var card = (RectTransform)p.Find("Card");
            card.sizeDelta = new Vector2(1600f, 900f);
            var body = (RectTransform)card.Find("Body");   // 1504 x 736
            var title = Child<TMP_Text>(card, "Header/Title");

            // ---- the camera: status, the night's photos, Collect ----
            var roll = Kit.Stretch(Kit.Rect("Roll", body));
            var status = Kit.TextChild(roll, "Status", "The camera at \"The goat pen\" caught something last night.", Kit.Font.BodyBold, 36f, Ink, TextAlignmentOptions.Center);
            Kit.Place(status.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(1440f, 100f), new Vector2(0.5f, 1f));
            status.enableAutoSizing = true; status.fontSizeMin = 26f; status.fontSizeMax = 36f;

            var waiting = Kit.Place(Kit.Rect("Waiting", roll), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(340f, 340f), new Vector2(0.5f, 0.5f));
            Kit.Image(waiting, Kit.Icon("TrailCam"), Color.white);

            const float pw = 480f, ph = 270f, gap = 32f;
            var rollSlots = new TrailCamPanel.PhotoSlot[3];
            for (int i = 0; i < rollSlots.Length; i++)
                rollSlots[i] = PhotoSlotUi(roll, "Photo" + i, new Vector2(-(pw + gap) + i * (pw + gap), -150f), new Vector2(pw, ph));

            var album = Kit.Button(roll, "AlbumButton", "Album", 'M', UiPalette.Forest, Parchment, Kit.Style.Outlined, "Badge");
            Kit.Place((RectTransform)album.transform, Vector2.zero, new Vector2(0f, 0f), new Vector2(340f, 104f), Vector2.zero);
            var collect = Kit.Button(roll, "Collect", "Collect  +60 coins  +45 XP", 'L', UiPalette.Amber, Ink);
            Kit.Place((RectTransform)collect.transform, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(620f, 120f), new Vector2(0.5f, 0f));
            var collectLabel = Child<TMP_Text>(collect.transform, "Label");
            collectLabel.enableAutoSizing = true; collectLabel.fontSizeMin = 28f; collectLabel.fontSizeMax = 44f;
            var now = AdOffer(roll, "NowOffer", 'L', new Vector2(0.5f, 0f), Vector2.zero, new Vector2(620f, 120f));   // M5: in its place while the photos are to come

            // ---- the album: six photos a page ----
            var albumView = Kit.Stretch(Kit.Rect("Album", body));
            const float aw = 400f, ah = 225f, agap = 52f, rowH = ah + 76f;
            var albumSlots = new TrailCamPanel.PhotoSlot[6];
            for (int i = 0; i < albumSlots.Length; i++)
            {
                int col = i % 3, row = i / 3;
                albumSlots[i] = PhotoSlotUi(albumView, "Photo" + i, new Vector2(-(aw + agap) + col * (aw + agap), -4f - row * rowH), new Vector2(aw, ah));
            }
            var empty = Kit.TextChild(albumView, "Empty", "No photos yet.", Kit.Font.Body, 34f, UiPalette.Slate, TextAlignmentOptions.Center);
            Kit.Place(empty.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1200f, 80f), new Vector2(0.5f, 0.5f));
            var back = Kit.Button(albumView, "Back", "Back", 'M', UiPalette.Forest, Parchment, Kit.Style.Outlined);
            Kit.Place((RectTransform)back.transform, Vector2.zero, Vector2.zero, new Vector2(340f, 104f), Vector2.zero);
            var prev = Kit.RoundButton(albumView, "Prev", Kit.Sprite("S_Arrow"), UiPalette.Leather, Parchment, 96f, 0.5f);
            Kit.Place((RectTransform)prev.transform, new Vector2(0.5f, 0f), new Vector2(-170f, 4f), new Vector2(96f, 96f), new Vector2(0.5f, 0f));
            prev.transform.Find("Icon").localRotation = Quaternion.Euler(0f, 0f, 180f);
            var next = Kit.RoundButton(albumView, "Next", Kit.Sprite("S_Arrow"), UiPalette.Leather, Parchment, 96f, 0.5f);
            Kit.Place((RectTransform)next.transform, new Vector2(0.5f, 0f), new Vector2(170f, 4f), new Vector2(96f, 96f), new Vector2(0.5f, 0f));
            var page = Kit.TextChild(albumView, "Page", "1 of 2", Kit.Font.BodyBold, 34f, Ink, TextAlignmentOptions.Center);
            Kit.Place(page.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(220f, 56f), new Vector2(0.5f, 0f));
            albumView.gameObject.SetActive(false);

            // the panel's own message strip, just under the card (the farm's toast is behind the panel)
            var tr = Kit.Place(Kit.Rect("Toast", card), new Vector2(0.5f, 0f), new Vector2(0f, -14f), new Vector2(900f, 68f), new Vector2(0.5f, 1f));
            Kit.Image(tr, Kit.Sprite("S_Pill"), Color.white, Image.Type.Sliced);
            tr.gameObject.AddComponent<CanvasGroup>();
            var tt = Kit.TextChild(tr, "Text", "", Kit.Font.BodyBold, 32f, Parchment, TextAlignmentOptions.Center);
            Kit.Stretch(tt.rectTransform, 30f, 0f, 30f, 0f);
            tt.enableAutoSizing = true; tt.fontSizeMin = 22f; tt.fontSizeMax = 32f;
            var toast = tr.gameObject.AddComponent<FarmToast>();
            Kit.SetRefs(toast, ("text", tt));

            var comp = p.gameObject.AddComponent<TrailCamPanel>();
            Kit.SetRefs(comp, ("panel", p.GetComponent<KitPanel>()), ("title", title),
                ("rollView", roll.gameObject), ("status", status), ("waitingArt", waiting.gameObject),
                ("collectButton", collect), ("collectLabel", collectLabel), ("nowOffer", now),
                ("albumButton", album), ("albumLabel", Child<TMP_Text>(album.transform, "Label")),
                ("albumView", albumView.gameObject), ("albumEmpty", empty),
                ("prevButton", prev), ("nextButton", next), ("backButton", back),
                ("pageText", page), ("backLabel", Child<TMP_Text>(back.transform, "Label")), ("toast", toast));
            var so = new SerializedObject(comp);
            void Slots(string name, TrailCamPanel.PhotoSlot[] slots)
            {
                var sp = so.FindProperty(name); sp.arraySize = slots.Length;
                for (int i = 0; i < slots.Length; i++)
                {
                    var e = sp.GetArrayElementAtIndex(i);
                    e.FindPropertyRelative("root").objectReferenceValue = slots[i].root;
                    e.FindPropertyRelative("photo").objectReferenceValue = slots[i].photo;
                    e.FindPropertyRelative("stamp").objectReferenceValue = slots[i].stamp;
                    e.FindPropertyRelative("caption").objectReferenceValue = slots[i].caption;
                }
            }
            Slots("rollSlots", rollSlots);
            Slots("albumSlots", albumSlots);
            so.ApplyModifiedPropertiesWithoutUndo();
            p.gameObject.SetActive(false);
            return comp;
        }

        /// <summary>
        /// A photo in a dark frame, the camera's strip along its foot with the time stamp on the right, and who came
        /// by written under it.
        /// </summary>
        static TrailCamPanel.PhotoSlot PhotoSlotUi(RectTransform parent, string name, Vector2 topCentre, Vector2 size)
        {
            var r = Kit.Place(Kit.Rect(name, parent), new Vector2(0.5f, 1f), topCentre, new Vector2(size.x, size.y + 62f), new Vector2(0.5f, 1f));
            var frame = Kit.Place(Kit.Rect("Frame", r), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x + 12f, size.y + 12f), new Vector2(0.5f, 1f));
            Kit.Image(frame, null, Ink).preserveAspect = false;
            var photoRect = Kit.Place(Kit.Rect("Photo", frame), new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f));
            var photo = photoRect.gameObject.AddComponent<RawImage>();
            photo.color = new Color(0.1f, 0.1f, 0.1f, 1f);
            photo.raycastTarget = false;
            var strip = Kit.Place(Kit.Rect("Strip", photoRect), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(size.x, size.y * 0.13f), new Vector2(0.5f, 0f));
            Kit.Image(strip, null, new Color(0f, 0f, 0f, 0.72f)).preserveAspect = false;
            var stamp = Kit.TextChild(strip, "Stamp", "02:14", Kit.Font.BodyBold, size.y * 0.09f, new Color(0.92f, 0.92f, 0.88f, 1f), TextAlignmentOptions.MidlineRight);
            Kit.Stretch(stamp.rectTransform, 12f, 0f, 14f, 0f);
            stamp.characterSpacing = 4f;
            var caption = Kit.TextChild(r, "Caption", "Wolf", Kit.Font.TitleSemi, 34f, UiPalette.Forest, TextAlignmentOptions.Center);
            Kit.Place(caption.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(size.x, 50f), new Vector2(0.5f, 0f));
            return new TrailCamPanel.PhotoSlot { root = r.gameObject, photo = photo, stamp = stamp, caption = caption };
        }
    }
}
