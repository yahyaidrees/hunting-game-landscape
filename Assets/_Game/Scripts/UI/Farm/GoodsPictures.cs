using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Economy;
using Game.Save;
using UnityEngine;

namespace Game.UI.Farm
{
    /// <summary>
    /// Goods in pictures and words, for the store and the hunter pass: a line for each thing ("5 wood"), several goods
    /// added up, or one reward on a small tile.
    /// </summary>
    [Serializable]
    public sealed class GoodsPictures
    {
        [Tooltip("A picture per product, good, item or tool id, in the same order as pictures.")]
        [SerializeField] string[] ids = Array.Empty<string>();
        [SerializeField] Sprite[] pictures = Array.Empty<Sprite>();
        [SerializeField] Sprite coin, gem, wood, iron, leather;

        /// <summary>The picture for an id (null: none).</summary>
        public Sprite Of(string id)
        {
            int i = Array.IndexOf(ids, id);
            return i >= 0 && i < pictures.Length ? pictures[i] : null;
        }

        public static string N(int n) => n.ToString("N0", CultureInfo.CurrentCulture);

        /// <summary>"You got 300 coins", "You got 5 wood, 5 iron, 5 leather".</summary>
        public static string Got(string[] lines) => UiStrings.DailyGot.Format(string.Join(", ", lines));

        static string ItemName(string id, string title) => !string.IsNullOrEmpty(title) ? title : Workshop.TryRecipe(id, out var r) ? r.title : id;
        static string ToolName(string id, int uses) => $"{ItemName(id, null)} ×{uses}";
        static string Material(int n, Currency c) => UiStrings.DailyAmountMaterial.Format(N(n), UiStrings.Currency(c).Text);

        /// <summary>What goods hold, a line each, the best first.</summary>
        public string[] Lines(Goods g, out Sprite[] icons)
        {
            var text = new List<string>();
            var pics = new List<Sprite>();
            void Line(string s, Sprite icon) { text.Add(s); pics.Add(icon); }
            if (g.HasItem) Line(ItemName(g.itemId, g.itemTitle), Of(g.itemId));
            if (g.moreItems != null) foreach (var id in g.moreItems) Line(ItemName(id, null), Of(id));
            if (g.HasTool) Line(ToolName(g.toolId, g.toolUses), Of(g.toolId));
            if (g.gems > 0) Line(UiStrings.DailyAmountGems.Format(N(g.gems)), gem);
            if (g.coins > 0) Line(UiStrings.DailyAmountCoins.Format(N(g.coins)), coin);
            if (g.wood > 0) Line(Material(g.wood, Currency.Wood), wood);
            if (g.iron > 0) Line(Material(g.iron, Currency.Iron), iron);
            if (g.leather > 0) Line(Material(g.leather, Currency.Leather), leather);
            if (g.noAds) Line(UiStrings.StoreNoAdsLine.Text, Of(Store.StoreConfig.NoAds));
            if (g.pass) Line(UiStrings.PassPremiumLine.Text, Of(Store.StoreConfig.HunterPass));
            icons = pics.ToArray();
            return text.ToArray();
        }

        /// <summary>Several goods added up, in at most four lines: gems, coins, the materials, the gear.</summary>
        public string[] Sum(IEnumerable<Goods> all, out Sprite[] icons)
        {
            int gems = 0, coins = 0, woods = 0, irons = 0, leathers = 0;
            var items = new List<string>();
            var tools = new List<(string id, int uses)>();
            Sprite gearIcon = null;
            foreach (var g in all)
            {
                gems += g.gems; coins += g.coins; woods += g.wood; irons += g.iron; leathers += g.leather;
                if (g.HasItem) { items.Add(ItemName(g.itemId, g.itemTitle)); gearIcon = Of(g.itemId); }
                if (!g.HasTool) continue;
                int i = tools.FindIndex(t => t.id == g.toolId);
                if (i < 0) tools.Add((g.toolId, g.toolUses)); else tools[i] = (g.toolId, tools[i].uses + g.toolUses);
            }
            foreach (var t in tools) { items.Add(ToolName(t.id, t.uses)); if (!gearIcon) gearIcon = Of(t.id); }
            var materials = new List<string>();
            if (woods > 0) materials.Add(Material(woods, Currency.Wood));
            if (irons > 0) materials.Add(Material(irons, Currency.Iron));
            if (leathers > 0) materials.Add(Material(leathers, Currency.Leather));

            var text = new List<string>();
            var pics = new List<Sprite>();
            void Line(string s, Sprite icon) { if (s.Length > 0) { text.Add(s); pics.Add(icon); } }
            Line(gems > 0 ? UiStrings.DailyAmountGems.Format(N(gems)) : "", gem);
            Line(coins > 0 ? UiStrings.DailyAmountCoins.Format(N(coins)) : "", coin);
            Line(string.Join(", ", materials), woods > 0 ? wood : irons > 0 ? iron : leather);
            Line(string.Join(", ", items), gearIcon);
            icons = pics.ToArray();
            return text.ToArray();
        }

        /// <summary>One reward on a small tile. A large amount of gems or coins gets a fuller picture.</summary>
        public string Tile(Goods g, out Sprite picture)
        {
            var lines = Lines(g, out var icons);
            picture = icons.Length > 0 ? icons[0] : null;
            if (!g.HasItem && !g.HasTool)
            {
                if (g.gems >= 40) picture = Of(g.gems >= 100 ? "gems_3" : "gems_1") ?? picture;
                else if (g.gems == 0 && g.coins >= 500) picture = Of(g.coins >= 1000 ? "coins_2" : "coins_1") ?? picture;
            }
            return string.Join("\n", lines);
        }
    }
}
