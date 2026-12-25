using System.Text;
using Game.Editor.UiKit;
using Game.UI;
using Game.UI.Kit;
using TMPro;
using Unity.Notifications;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// Phone notifications on the farm (M4; decision 8; owner, 2026-12-16): the card that asks for farm alerts after
    /// the first win ("Yes, tell me" asks the phone next, "Not now" never does), and the Mobile Notifications
    /// project settings: the small icon (a white wolf head made with Codex) and rescheduling after a phone restart.
    /// The same card asks about the cloud save (M6), with its own icon and text.
    /// </summary>
    public static partial class FarmSceneBuilder
    {
        public const string NotifySmallIconPath = "Assets/_Game/Art/UI/Notify/T_NotifySmall.png";

        struct NotifyAskRefs { public TMP_Text title, body, yesLabel, noLabel; public Button yes, no; public Image icon; }

        static KitPanel NotifyAskUi(RectTransform root, out NotifyAskRefs refs)
        {
            var p = Instance("Kit_Panel", root, "NotifyAsk");
            Kit.Stretch(p);
            var card = (RectTransform)p.Find("Card");
            card.sizeDelta = new Vector2(1060f, 640f);
            var body = card.Find("Body");
            var icon = Kit.Image(Kit.Place(Kit.Rect("Icon", body), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(96f, 96f), new Vector2(0.5f, 1f)),
                                 Kit.Icon("Wolf"), Color.white);
            icon.preserveAspect = true;
            var text = Kit.TextChild(body, "Text", "", Kit.Font.Body, 34f, Ink, TextAlignmentOptions.Top);
            Kit.Stretch(text.rectTransform, 30f, 150f, 30f, 112f);
            var no = Instance("Kit_ButtonSecondary", body, "NotNow");
            Kit.Place(no, new Vector2(0.5f, 0f), new Vector2(-250f, 18f), new Vector2(380f, 104f), new Vector2(0.5f, 0f));
            var yes = Instance("Kit_ButtonMain", body, "Yes");
            Kit.Place(yes, new Vector2(0.5f, 0f), new Vector2(220f, 10f), new Vector2(460f, 120f), new Vector2(0.5f, 0f));
            refs = new NotifyAskRefs
            {
                title = Child<TMP_Text>(card, "Header/Title"), body = text,
                yes = yes.GetComponent<Button>(), yesLabel = Child<TMP_Text>(yes, "Label"),
                no = no.GetComponent<Button>(), noLabel = Child<TMP_Text>(no, "Label"), icon = icon,
            };
            p.gameObject.SetActive(false);
            return p.GetComponent<KitPanel>();
        }

        /// <summary>The Mobile Notifications settings the game needs (Project Settings > Mobile Notifications).</summary>
        public static void NotificationSettingsSetup(StringBuilder log)
        {
            var importer = AssetImporter.GetAtPath(NotifySmallIconPath) as TextureImporter;
            if (!importer) { log.Append("notifications: small icon missing; "); return; }
            bool changed = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (!importer.isReadable) { importer.isReadable = true; changed = true; }
            if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }
            if (changed) importer.SaveAndReimport();

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(NotifySmallIconPath);
            NotificationSettings.AndroidSettings.RemoveDrawableResource(PhoneNotifications.SmallIcon);   // it would add a second
            NotificationSettings.AndroidSettings.AddDrawableResource(PhoneNotifications.SmallIcon, icon, NotificationIconType.Small);
            NotificationSettings.AndroidSettings.RescheduleOnDeviceRestart = true;
            NotificationSettings.iOSSettings.RequestAuthorizationOnAppLaunch = false;   // only ever after the farm card
            log.Append($"notifications: small icon '{PhoneNotifications.SmallIcon}' ({icon.width} px), rescheduled after a restart; ");
        }
    }
}
