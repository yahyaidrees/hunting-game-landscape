using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>One day on the login ladder's panel: "Day 3", the reward's picture and amount, a tick once taken, a glow on today's.</summary>
    public sealed class LoginDayCard : MonoBehaviour
    {
        public enum State { Taken, Today, Later }

        [SerializeField] TMP_Text day;
        [SerializeField] Image picture;
        [SerializeField] TMP_Text amount;
        [SerializeField] GameObject tick;
        [Tooltip("The amber frame on the day that can be taken now.")]
        [SerializeField] GameObject glow;
        [SerializeField] Image back;
        [SerializeField] CanvasGroup group;

        public void Show(string dayText, Sprite sprite, string amountText, State state)
        {
            day.text = dayText;
            picture.sprite = sprite;
            picture.enabled = sprite;
            amount.text = amountText;
            tick.SetActive(state == State.Taken);
            glow.SetActive(state == State.Today);
            group.alpha = state == State.Taken ? 0.55f : 1f;
            back.color = state == State.Today ? new Color(UiPalette.Amber.r, UiPalette.Amber.g, UiPalette.Amber.b, 0.22f)
                                              : new Color(UiPalette.Ink.r, UiPalette.Ink.g, UiPalette.Ink.b, 0.07f);
        }
    }
}
