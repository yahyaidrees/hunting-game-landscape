using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// One property of a gun as a bar (plan section 12: stat bars that compare): how long it is, a mark where the gun in hand
    /// reaches, and between the two what would be won (green, with an arrow up) or lost (pale, with an arrow down).
    /// </summary>
    public sealed class GunStatBar : MonoBehaviour
    {
        [SerializeField] TMP_Text label;
        [Tooltip("As far as both guns reach; its width is its anchorMax.x.")]
        [SerializeField] RectTransform fill;
        [Tooltip("From there to where the better of the two reaches.")]
        [SerializeField] RectTransform change;
        [SerializeField] Image changeImage;
        [SerializeField] RectTransform mark;
        [SerializeField] Image arrow;
        [SerializeField] Color better = Color.green, worse = Color.red;

        /// <summary>Two guns this close handle the same.</summary>
        const float Same = 0.015f;
        /// <summary>A bar never quite vanishes.</summary>
        const float Least = 0.04f;

        /// <param name="inHand">The gun in hand; less than 0: nothing to compare with.</param>
        public void Show(string words, float value, float inHand)
        {
            label.text = words;
            value = Mathf.Clamp(value, Least, 1f);
            bool compare = inHand >= 0f && Mathf.Abs(value - inHand) > Same;
            inHand = compare ? Mathf.Clamp(inHand, Least, 1f) : value;
            float low = Mathf.Min(value, inHand), high = Mathf.Max(value, inHand);
            fill.anchorMax = new Vector2(low, 1f);
            change.gameObject.SetActive(compare);
            mark.gameObject.SetActive(compare);
            arrow.enabled = compare;
            if (!compare) return;
            change.anchorMin = new Vector2(low, 0f);
            change.anchorMax = new Vector2(high, 1f);
            mark.anchorMin = new Vector2(inHand, 0f);
            mark.anchorMax = new Vector2(inHand, 1f);
            bool up = value > inHand;
            changeImage.color = arrow.color = up ? better : worse;
            if (!up) changeImage.color = new Color(worse.r, worse.g, worse.b, 0.35f);   // it is not there
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, up ? 90f : -90f);   // the picture points right
        }
    }
}
