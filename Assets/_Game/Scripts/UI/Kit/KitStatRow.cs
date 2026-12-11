using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Kit
{
    /// <summary>A stat line in a panel: icon, label, the value now, and (after an arrow, in green) the value next.</summary>
    public sealed class KitStatRow : MonoBehaviour
    {
        [SerializeField] Image icon;
        [SerializeField] TMP_Text label;
        [SerializeField] TMP_Text value;
        [SerializeField] GameObject arrow;
        [SerializeField] TMP_Text next;

        /// <summary>With no <paramref name="nextValue"/>, the value stands alone at the right (top level, build time).</summary>
        public void Set(Sprite iconSprite, string labelText, string nowValue, string nextValue)
        {
            if (icon && iconSprite) icon.sprite = iconSprite;
            if (label) label.text = labelText;
            bool change = !string.IsNullOrEmpty(nextValue) && !string.IsNullOrEmpty(nowValue);
            if (value) { value.text = change ? nowValue : ""; }
            if (arrow) arrow.SetActive(change);
            if (next) next.text = change ? nextValue : (string.IsNullOrEmpty(nextValue) ? nowValue : nextValue);
        }
    }
}
