using Game.Economy;
using Game.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Kit
{
    /// <summary>
    /// A wallet counter for the top bar (plan section 12: currencies top right): icon, balance, and a plus button
    /// that will open the store. The number counts up or down to a new balance (rewards count up).
    /// </summary>
    public sealed class CurrencyCounter : MonoBehaviour
    {
        [SerializeField] Currency currency = Currency.Coins;
        [SerializeField] TMP_Text amount;
        [Tooltip("Opens the store (M5); hidden until there is one.")]
        [SerializeField] Button plus;
        [SerializeField] float countSeconds = 0.6f;

        float shown, from, to, started = -1f;

        public Currency Currency => currency;

        void OnEnable()
        {
            Wallet.Changed += OnChanged;
            if (!Application.isPlaying) return;   // the editor never opens the save by itself
            shown = to = Wallet.Get(currency);
            Show(shown);
        }

        void OnDisable() => Wallet.Changed -= OnChanged;

        void OnChanged(Currency c, int balance)
        {
            if (c != currency) return;
            from = shown; to = balance; started = Time.unscaledTime;
        }

        void Update()
        {
            if (started < 0f) return;
            float t = Mathf.Clamp01((Time.unscaledTime - started) / countSeconds);
            shown = Mathf.Lerp(from, to, 1f - (1f - t) * (1f - t));
            Show(shown);
            if (t >= 1f) started = -1f;
        }

        /// <summary>Shows a value without the wallet (the kit preview).</summary>
        public void SetPreview(int value) { shown = to = value; started = -1f; Show(value); }

        void Show(float v)
        {
            if (amount) amount.text = Format(Mathf.RoundToInt(v));
        }

        /// <summary>12,345 · 123.4K · 12.3M: short enough for the top bar.</summary>
        public static string Format(int v)
        {
            if (v < 100000) return v.ToString("N0");
            if (v < 10000000) return (v / 1000f).ToString("0.#") + "K";
            return (v / 1000000f).ToString("0.#") + "M";
        }
    }
}
