using System;
using System.Globalization;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>A step on the hunter pass: everyone's reward above, the step's number on the rail, premium's reward below.</summary>
    public sealed class PassStepColumn : MonoBehaviour
    {
        [SerializeField] PassRewardTile free, premium;
        [SerializeField] TMP_Text number;
        [SerializeField] Image circle;
        [Tooltip("The rail from this step to the next, and how much of it is done.")]
        [SerializeField] GameObject rail;
        [SerializeField] RectTransform railFill;

        public PassRewardTile Free => free;
        public PassRewardTile Premium => premium;
        public int Step { get; private set; }
        /// <summary>A reward was tapped: the step, and whether it is premium's.</summary>
        public event Action<int, bool> Tapped;

        void Awake()
        {
            free.Button.onClick.AddListener(() => Tapped?.Invoke(Step, false));
            premium.Button.onClick.AddListener(() => Tapped?.Invoke(Step, true));
        }

        /// <param name="step">Counted from 0.</param>
        /// <param name="toNext">How far the points have come from here to the next step (0..1).</param>
        public void Show(int step, bool reached, float toNext, bool last)
        {
            Step = step;
            number.text = (step + 1).ToString(CultureInfo.CurrentCulture);
            number.color = reached ? UiPalette.Ink : UiPalette.Parchment;
            circle.color = reached ? UiPalette.Amber : UiPalette.Leather;
            rail.SetActive(!last);
            railFill.gameObject.SetActive(toNext > 0f);
            railFill.anchorMax = new Vector2(Mathf.Clamp01(toNext), 1f);
        }
    }
}
