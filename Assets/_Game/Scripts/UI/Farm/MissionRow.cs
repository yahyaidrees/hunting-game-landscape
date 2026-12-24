using System;
using System.Globalization;
using Game.Economy;
using Game.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// One of the day's missions on the daily panel (M4): what it asks, a bar with how far along it is, what it pays,
    /// and Claim once it is done (a tick once paid).
    /// </summary>
    public sealed class MissionRow : MonoBehaviour
    {
        [SerializeField] Image icon;
        [SerializeField] TMP_Text text;
        [SerializeField] RectTransform barFill;
        [SerializeField] TMP_Text progress;
        [SerializeField] TMP_Text coins;
        [SerializeField] GameObject materialGroup;
        [SerializeField] Image materialIcon;
        [SerializeField] TMP_Text materialAmount;
        [Tooltip("Points for the hunter pass, while there is one (M5).")]
        [SerializeField] GameObject pointsGroup;
        [SerializeField] TMP_Text pointsAmount;
        [SerializeField] Button claimButton;
        [SerializeField] TMP_Text claimLabel;
        [SerializeField] GameObject doneMark;
        [Tooltip("Dims the row once paid.")]
        [SerializeField] CanvasGroup group;

        public event Action<MissionRow> Claim;
        public int Index { get; private set; }

        void Awake() => claimButton.onClick.AddListener(() => Claim?.Invoke(this));

        public void Show(int index, MissionDef def, MissionData state, Sprite kindIcon, Sprite matIcon, int passPoints)
        {
            Index = index;
            gameObject.SetActive(true);
            icon.sprite = kindIcon;
            icon.enabled = kindIcon;
            text.text = UiStrings.Mission(def);
            int have = Mathf.Min(state.progress, def.target);
            barFill.gameObject.SetActive(have > 0);
            barFill.anchorMax = new Vector2(Mathf.Max(0.04f, have / (float)Mathf.Max(1, def.target)), 1f);
            progress.text = $"{have.ToString("N0", CultureInfo.CurrentCulture)} / {def.target.ToString("N0", CultureInfo.CurrentCulture)}";
            coins.text = def.coins.ToString("N0", CultureInfo.CurrentCulture);
            bool mat = def.materials > 0 && matIcon;
            materialGroup.SetActive(mat);
            if (mat)
            {
                materialIcon.sprite = matIcon;
                materialAmount.text = def.materials.ToString(CultureInfo.CurrentCulture);
            }
            pointsGroup.SetActive(passPoints > 0);
            pointsAmount.text = passPoints.ToString(CultureInfo.CurrentCulture);
            bool complete = state.progress >= def.target;
            claimButton.gameObject.SetActive(complete && !state.claimed);
            claimLabel.text = UiStrings.DailyClaim.Text;
            doneMark.SetActive(state.claimed);
            if (group) group.alpha = state.claimed ? 0.6f : 1f;
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
