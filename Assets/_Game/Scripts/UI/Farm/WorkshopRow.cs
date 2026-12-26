using System;
using System.Globalization;
using Game.Economy;
using Game.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// A recipe in the workshop: its picture, name and what it does, the time on the bench, its cost (coins and the
    /// materials it needs, red when short), and Make, or why not (made, the bench busy, the level or hunt it waits for).
    /// </summary>
    public sealed class WorkshopRow : MonoBehaviour
    {
        [SerializeField] Image icon;
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text description;
        [SerializeField] TMP_Text time;
        [SerializeField] TMP_Text stock;
        [SerializeField] GameObject coinsGroup, woodGroup, ironGroup, leatherGroup;
        [SerializeField] TMP_Text coins, wood, iron, leather;
        [SerializeField] Button makeButton;
        [SerializeField] TMP_Text makeLabel;
        [SerializeField] TMP_Text state;
        [SerializeField] CanvasGroup group;

        static readonly Color Short = new Color(0.72f, 0.18f, 0.12f);

        Recipe recipe;
        Color amountColor;
        bool colorKept;

        public string Id => recipe.id;
        public event Action<WorkshopRow> Make;

        void Awake() => makeButton.onClick.AddListener(() => Make?.Invoke(this));

        public void Bind(Recipe r, Sprite picture)
        {
            recipe = r;
            if (!colorKept) { amountColor = coins.color; colorKept = true; }
            if (picture) icon.sprite = picture;
            title.text = r.title;
            description.text = r.description;
            time.text = UiStrings.Duration(r.seconds);
            makeLabel.text = UiStrings.WorkshopMake.Text;
            Cost(coinsGroup, coins, Currency.Coins, r.coins);
            Cost(woodGroup, wood, Currency.Wood, r.wood);
            Cost(ironGroup, iron, Currency.Iron, r.iron);
            Cost(leatherGroup, leather, Currency.Leather, r.leather);
        }

        void Cost(GameObject g, TMP_Text t, Currency c, int amount)
        {
            g.SetActive(amount > 0);
            t.text = amount.ToString("N0", CultureInfo.CurrentCulture);
            t.color = Wallet.CanAfford(c, amount) ? amountColor : Short;
        }

        public void Refresh()
        {
            if (string.IsNullOrEmpty(recipe.id)) return;
            Bind(recipe, null);
            var block = Workshop.CanCraft(recipe);
            bool stockKind = recipe.kind == CraftKind.Stock;
            int have = stockKind ? Workshop.Stock(recipe.id) : 0;
            stock.gameObject.SetActive(stockKind && have > 0);
            stock.text = UiStrings.WorkshopInStock.Format(have);

            string why = block switch
            {
                CraftBlock.Owned => UiStrings.WorkshopMade.Text,
                CraftBlock.Busy => UiStrings.WorkshopBusy.Text,
                CraftBlock.HunterLevel => UiStrings.WorkshopNeedLevel.Format(recipe.hunterLevel),
                CraftBlock.Hunt => string.IsNullOrEmpty(recipe.afterHuntText) ? UiStrings.WorkshopBusy.Text : recipe.afterHuntText,
                _ => "",
            };
            bool canMake = block == CraftBlock.None;
            makeButton.gameObject.SetActive(canMake);
            state.gameObject.SetActive(!canMake);
            state.text = why;
            // made, or waiting for a level or a hunt: shown faded; a busy bench only hides Make
            group.alpha = block == CraftBlock.None || block == CraftBlock.Busy ? 1f : 0.6f;
        }

        /// <summary>The first currency short for this recipe (for the "not enough" message), or false.</summary>
        public bool ShortOf(out Currency c)
        {
            c = Currency.Coins;
            if (!Wallet.CanAfford(Currency.Coins, recipe.coins)) { c = Currency.Coins; return true; }
            if (!Wallet.CanAfford(Currency.Wood, recipe.wood)) { c = Currency.Wood; return true; }
            if (!Wallet.CanAfford(Currency.Iron, recipe.iron)) { c = Currency.Iron; return true; }
            if (!Wallet.CanAfford(Currency.Leather, recipe.leather)) { c = Currency.Leather; return true; }
            return false;
        }
    }
}
