using System.Text;
using Game.Ads;
using Game.Editor.UiKit;
using Game.UI;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The farm's offers of a reward for an ad (Phase 2 plan, M5). Every one of them is the same slate button with the
    /// little screen on it, and nothing else on the farm is, so a player can tell at a glance what an ad is.
    /// </summary>
    public static partial class FarmSceneBuilder
    {
        const string AdsConfigPath = "Assets/_Game/Data/Economy/Resources/" + AdsConfig.ResourceName + ".asset";

        /// <summary>Creates the ads' values once (tuned values in the asset are kept).</summary>
        static void EnsureAdsConfig(StringBuilder log)
        {
            if (AssetDatabase.LoadAssetAtPath<AdsConfig>(AdsConfigPath)) return;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<AdsConfig>(), AdsConfigPath);
            AssetDatabase.SaveAssets();
            log.Append("ads config created; ");
        }

        /// <summary>The button in its holder; it stays hidden until its screen has a reward to offer.</summary>
        internal static AdOfferButton AdOffer(Transform parent, string name, char kind, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var holder = Kit.Place(Kit.Rect(name, parent), anchor, pos, size, anchor);
            var button = Kit.Button(holder, "Button", "", kind, UiPalette.Slate, Parchment, Kit.Style.Outlined, "Watch");
            Kit.Stretch((RectTransform)button.transform);
            // mostly figures ("×2", "30 min faster"): in the body's bold, like the gem buttons, not the titles' old-style ones
            var label = Child<TMP_Text>(button.transform, "Label");
            label.font = Kit.FontAsset(Kit.Font.BodyBold);
            label.fontSharedMaterial = Kit.OutlinedMaterial(Kit.Font.BodyBold);
            label.fontSize = kind == 'M' ? 40f : 46f;
            FitOneLine(label, 20f);
            var offer = holder.gameObject.AddComponent<AdOfferButton>();
            Kit.SetRefs(offer, ("button", button), ("label", label));
            button.gameObject.SetActive(false);
            return offer;
        }
    }
}
