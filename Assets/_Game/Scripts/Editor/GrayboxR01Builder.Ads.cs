using Game.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>The hunt screen's offers of a reward for an ad (Phase 2 plan, M5): slate, with the little screen, as on the farm.</summary>
    public static partial class GrayboxR01Builder
    {
        static readonly Color AdSlate = new Color32(0x5F, 0x7C, 0x8A, 0xFF);

        static Image WatchIcon(Transform parent, Vector2 anchor, Vector2 position, float size)
        {
            var r = NewRect("Icon", parent);
            Anchor(r, anchor, position, new Vector2(size, size));
            var image = r.gameObject.AddComponent<Image>();
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Art/UI/Icons/I_Watch.png");
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>The button in its holder; it stays hidden until its screen has a reward to offer.</summary>
        static AdOfferButton AdOffer(Transform parent, string name, Font font, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var holder = NewRect(name, parent);
            Anchor(holder, anchor, position, size);
            var r = NewRect("Button", holder);
            Stretch(r);
            var back = r.gameObject.AddComponent<Image>();
            back.color = AdSlate;
            var button = r.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            float icon = size.y * 0.66f;
            WatchIcon(r, new Vector2(0f, 0.5f), new Vector2(icon * 0.5f + 16f, 0f), icon);
            var label = NewText("Label", r, font, "", 34, Color.white, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 20; label.resizeTextMaxSize = 34;
            Fill(label.rectTransform, new Vector2(icon + 28f, 4f), new Vector2(-14f, -4f));
            var offer = holder.gameObject.AddComponent<AdOfferButton>();
            SetRefs(offer, ("button", button), ("plainLabel", label));
            r.gameObject.SetActive(false);
            return offer;
        }

        /// <summary>Hunter Sense without its wait: the badge over the Sense button (a part of it, so it is mirrored and
        /// sized with it), and the card that asks.</summary>
        static void AddSenseOffer(RectTransform root, RectTransform safe, Font font, Sprite knob, Color parchment, Color forest)
        {
            Color ink = new Color32(0x24, 0x2A, 0x22, 0xFF);
            var badge = NewRect("AdBadge", safe.Find("HunterSense"));
            Anchor(badge, new Vector2(0.5f, 1f), new Vector2(0f, 52f), new Vector2(96f, 96f));
            var badgeBack = badge.gameObject.AddComponent<Image>();
            badgeBack.sprite = knob; badgeBack.color = AdSlate;
            var badgeButton = badge.gameObject.AddComponent<Button>();
            badgeButton.targetGraphic = badgeBack;
            WatchIcon(badge, new Vector2(0.5f, 0.5f), Vector2.zero, 62f);
            badge.gameObject.SetActive(false);

            var holder = NewRect("SenseOffer", root);
            Stretch(holder);
            var screen = NewRect("Screen", holder);
            Stretch(screen);
            screen.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);   // catches touches
            var card = NewRect("Card", screen);
            Anchor(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 420f));
            card.gameObject.AddComponent<Image>().color = new Color(parchment.r, parchment.g, parchment.b, 0.97f);
            var band = NewRect("Band", card);
            band.anchorMin = new Vector2(0f, 1f); band.anchorMax = Vector2.one; band.pivot = new Vector2(0.5f, 1f);
            band.anchoredPosition = Vector2.zero; band.sizeDelta = new Vector2(0f, 14f);
            band.gameObject.AddComponent<Image>().color = forest;
            var title = NewText("Title", card, font, "", 46, ink, TextAnchor.MiddleCenter);
            title.fontStyle = FontStyle.Bold;
            Fill(title.rectTransform, new Vector2(40f, 310f), new Vector2(-40f, -34f));
            var body = NewText("Body", card, font, "", 34, ink, TextAnchor.UpperCenter);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            Fill(body.rectTransform, new Vector2(60f, 160f), new Vector2(-60f, -122f));
            var watch = AdOffer(card, "Watch", font, new Vector2(0.5f, 0f), new Vector2(210f, 80f), new Vector2(380f, 96f));
            var no = NewRect("NotNow", card);
            Anchor(no, new Vector2(0.5f, 0f), new Vector2(-210f, 80f), new Vector2(380f, 96f));
            var noBack = no.gameObject.AddComponent<Image>();
            noBack.color = new Color(parchment.r * 0.82f, parchment.g * 0.78f, parchment.b * 0.7f);
            var noButton = no.gameObject.AddComponent<Button>();
            noButton.targetGraphic = noBack;
            var noText = NewText("Label", no, font, "", 40, ink, TextAnchor.MiddleCenter);
            noText.fontStyle = FontStyle.Bold;
            Stretch(noText.rectTransform);
            screen.gameObject.SetActive(false);

            SetRefs(holder.gameObject.AddComponent<SenseOfferView>(), ("badge", badgeButton), ("card", screen.gameObject), ("watch", watch),
                    ("notNow", noButton), ("title", title), ("body", body), ("notNowLabel", noText));
        }
    }
}
