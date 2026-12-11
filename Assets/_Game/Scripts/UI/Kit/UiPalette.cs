using UnityEngine;

namespace Game.UI.Kit
{
    /// <summary>The field-journal palette (plan section 12, "Style guide"). Screens use these, never their own colours.</summary>
    public static class UiPalette
    {
        /// <summary>Panels and headers.</summary>
        public static readonly Color Forest = Hex(0x2F4A36);
        /// <summary>Frames, wood.</summary>
        public static readonly Color Bark = Hex(0x4A3728);
        /// <summary>Content background.</summary>
        public static readonly Color Parchment = Hex(0xEFE4CC);
        /// <summary>The one main action on each screen.</summary>
        public static readonly Color Amber = Hex(0xE9A23B);
        /// <summary>Raids and warnings only.</summary>
        public static readonly Color Alert = Hex(0xC8452F);
        /// <summary>Secondary information.</summary>
        public static readonly Color Slate = Hex(0x5F7C8A);
        /// <summary>Text and lines on parchment.</summary>
        public static readonly Color Ink = Hex(0x2B2118);
        /// <summary>Secondary buttons: plain leather.</summary>
        public static readonly Color Leather = Hex(0x8A5C38);

        /// <summary>The grey kit buttons' average brightness (tints divide by it).</summary>
        public const float LeatherGrey = 0.92f;

        /// <summary>Rarity: common, uncommon, rare, epic, legendary.</summary>
        public static readonly Color[] Rarity = { Hex(0x9A968C), Hex(0x5E9C4A), Hex(0x3F7FBF), Hex(0x8A5AB8), Hex(0xD9A62E) };

        /// <summary>
        /// The Image colour that turns a grey leather sprite (body about <paramref name="grey"/>) into
        /// <paramref name="target"/>: the kit's buttons are grey and tinted per use.
        /// </summary>
        public static Color TintFor(Color target, float grey = LeatherGrey) =>
            new Color(Mathf.Clamp01(target.r / grey), Mathf.Clamp01(target.g / grey), Mathf.Clamp01(target.b / grey), 1f);

        public static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
    }
}
