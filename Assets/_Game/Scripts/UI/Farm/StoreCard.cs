using System;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>What a store card shows. Empty texts hide their part of the card.</summary>
    public struct StoreCardView
    {
        public string id, title;
        public Sprite picture;
        /// <summary>The large line: "80 gems".</summary>
        public string amount;
        public string description;
        /// <summary>"You have 3".</summary>
        public string stock;
        /// <summary>The tag on the card's top edge: "Best value", "+15% extra".</summary>
        public string tag;
        /// <summary>The one to look at: an amber frame, tag and button.</summary>
        public bool highlight;
        /// <summary>The time an offer still runs: "Ends in 47 h".</summary>
        public string timeLeft;
        /// <summary>The contents, a picture and a line each (the wide offer card).</summary>
        public Sprite[] linePictures;
        public string[] lines;
        /// <summary>On the button: a price in money, or in gems (with the gem beside it).</summary>
        public string price;
        /// <summary>The price without its money sign, for a sign our font does not have: "INR 85.00".</summary>
        public string plainPrice;
        public bool priceInGems;
        /// <summary>The second tap is being waited for.</summary>
        public bool confirming;
        public bool canPress;
        /// <summary>Instead of the button: "Yours", "Hunter level 3".</summary>
        public string state;
        public bool faded;
    }

    /// <summary>
    /// A card in the store (Phase 2 plan, M5; plan section 12: each offer card shows its contents, price and time
    /// left): used for the packs of gems and coins, the gear, the materials, and wide for the starter pack.
    /// </summary>
    public sealed class StoreCard : MonoBehaviour
    {
        [SerializeField] TMP_Text title;
        [SerializeField] Image picture;
        [SerializeField] TMP_Text amount;
        [SerializeField] TMP_Text description;
        [SerializeField] TMP_Text stock;
        [SerializeField] GameObject tagGroup;
        [SerializeField] Image tagBack;
        [SerializeField] TMP_Text tagText;
        [SerializeField] GameObject frame;
        [SerializeField] GameObject timeGroup;
        [SerializeField] TMP_Text timeLeft;
        [SerializeField] GameObject[] lineRows = Array.Empty<GameObject>();
        [SerializeField] Image[] lineIcons = Array.Empty<Image>();
        [SerializeField] TMP_Text[] lineTexts = Array.Empty<TMP_Text>();
        [SerializeField] Button button;
        [SerializeField] TMP_Text price;
        [SerializeField] GameObject gem;
        [SerializeField] TMP_Text state;

        /// <summary>The label's left edge, with and without the gem beside it.</summary>
        [SerializeField] float labelLeftWithGem = 84f, labelLeft = 16f;

        public string Id { get; private set; }
        public Button Button => button;
        public event Action<StoreCard> Pressed;

        void Awake() => button.onClick.AddListener(() => Pressed?.Invoke(this));

        public void Show(StoreCardView v)
        {
            Id = v.id;
            title.text = v.title;
            picture.sprite = v.picture;
            picture.enabled = v.picture;
            Text(amount, v.amount);
            Text(description, v.description);
            Text(stock, v.stock);
            if (tagGroup) tagGroup.SetActive(!string.IsNullOrEmpty(v.tag));
            if (tagText) { tagText.text = v.tag ?? ""; tagText.color = v.highlight ? UiPalette.Ink : UiPalette.Parchment; }
            if (tagBack) tagBack.color = v.highlight ? UiPalette.Amber : UiPalette.Forest;
            if (frame) frame.SetActive(v.highlight);
            if (timeGroup) timeGroup.SetActive(!string.IsNullOrEmpty(v.timeLeft));
            if (timeLeft) timeLeft.text = v.timeLeft ?? "";
            for (int i = 0; i < lineRows.Length; i++)
            {
                bool has = v.lines != null && i < v.lines.Length;
                lineRows[i].SetActive(has);
                if (!has) continue;
                lineTexts[i].text = v.lines[i];
                lineIcons[i].sprite = v.linePictures != null && i < v.linePictures.Length ? v.linePictures[i] : null;
                lineIcons[i].enabled = lineIcons[i].sprite;
            }

            bool sold = string.IsNullOrEmpty(v.state);
            button.gameObject.SetActive(sold);
            state.gameObject.SetActive(!sold);
            state.text = v.state ?? "";
            button.interactable = v.canPress;
            bool amber = v.highlight || v.confirming;
            button.image.color = UiPalette.TintFor(amber ? UiPalette.Amber : UiPalette.Forest);
            price.text = MoneyLabel.Fit(v.price, v.plainPrice, price.font) ?? "";
            price.color = amber ? UiPalette.Ink : UiPalette.Parchment;
            if (gem) gem.SetActive(v.priceInGems);
            var r = price.rectTransform;
            r.offsetMin = new Vector2(v.priceInGems ? labelLeftWithGem : labelLeft, r.offsetMin.y);
            // what cannot be had yet is pale; the reason on it stays easy to read
            float strength = v.faded ? 0.5f : 1f;
            foreach (var g in new Graphic[] { title, picture, amount, description, stock }) Strength(g, strength);
        }

        static void Strength(Graphic g, float a)
        {
            if (!g) return;
            var c = g.color;
            c.a = a;
            g.color = c;
        }

        static void Text(TMP_Text t, string s)
        {
            if (!t) return;
            t.gameObject.SetActive(!string.IsNullOrEmpty(s));
            t.text = s ?? "";
        }
    }
}
