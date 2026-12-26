using System;
using Game.Hunt;
using Game.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>A gun on the rack's list: its picture, its name and what it is to the player (in hand, yours, its price, the
    /// level that opens it).</summary>
    public sealed class GunRackRow : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] Image back, picture;
        [SerializeField] TMP_Text title, state;
        [Tooltip("Before a price.")]
        [SerializeField] GameObject coin;
        [Tooltip("The frame round the gun that is looked at, and the tick on the one in hand.")]
        [SerializeField] GameObject frame, tick;
        [SerializeField] Color plain = Color.white, chosen = Color.yellow;
        [SerializeField] Color words = Color.black, done = Color.green, shortOf = Color.red;

        public WeaponDefinition Gun { get; private set; }
        public event Action<GunRackRow> Pressed;

        void Awake() => button.onClick.AddListener(() => Pressed?.Invoke(this));

        public void Bind(WeaponDefinition gun, Sprite image)
        {
            Gun = gun;
            name = "Gun_" + gun.name;
            picture.sprite = image;
            title.text = gun.displayName;
        }

        /// <param name="note">What it is to the player, or its price.</param>
        /// <param name="canPay">For one that is for sale: the coins are there.</param>
        public void Show(GunState s, string note, bool canPay, bool looked)
        {
            state.text = note;
            state.color = s == GunState.InHand || s == GunState.Owned ? done : s == GunState.ForSale && !canPay ? shortOf : words;
            coin.SetActive(s == GunState.ForSale);
            var r = state.rectTransform;
            r.offsetMin = new Vector2(((RectTransform)coin.transform).anchoredPosition.x + (s == GunState.ForSale ? ((RectTransform)coin.transform).rect.width + 8f : 0f), r.offsetMin.y);
            // what cannot be had yet stands back
            picture.color = new Color(1f, 1f, 1f, s == GunState.LevelLow || s == GunState.Elsewhere ? 0.55f : 1f);
            back.color = looked ? chosen : plain;
            frame.SetActive(looked);
            tick.SetActive(s == GunState.InHand);
        }
    }
}
