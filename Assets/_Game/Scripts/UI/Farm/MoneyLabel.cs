using TMPro;

namespace Game.UI.Farm
{
    /// <summary>
    /// A price in the player's money, as Google Play writes it ("€0,99", "₹ 85.00"). Our fonts do not have every
    /// money sign; a price with a sign they lack is written with the currency's letters instead of an empty box.
    /// </summary>
    public static class MoneyLabel
    {
        /// <param name="price">Google Play's own text (null while it is not known).</param>
        /// <param name="plain">The same price in letters and digits only: "INR 85.00".</param>
        public static string Fit(string price, string plain, TMP_FontAsset font)
        {
            if (string.IsNullOrEmpty(price)) return price;
            string text = price.Replace('\u00a0', ' ').Replace('\u202f', ' ');   // spaces that never break: the label is one line anyway
            return string.IsNullOrEmpty(plain) || font.HasCharacters(text, out _, true, true) ? text : plain;
        }
    }
}
