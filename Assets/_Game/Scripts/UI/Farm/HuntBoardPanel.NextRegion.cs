using System;
using Game.Core.Analytics;
using Game.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// The region that comes next, on the hunt board (Gate C; decision 2: shown, not built yet): the pine forest as a round
    /// picture in the map's upper left corner, where the ground climbs to the mountain, and a page about it on the card.
    /// Once the track of Three-Toes was found, its drawing hangs there, and the journal's page can be read again.
    /// </summary>
    public sealed partial class HuntBoardPanel
    {
        [Header("The region that comes next")]
        [Tooltip("The card's page about a hunt, and the one about the next region: one of them shows.")]
        [SerializeField] GameObject huntPage, regionPage;
        [Tooltip("The round picture on the map.")]
        [SerializeField] Sprite regionPicture;
        [SerializeField] TMP_Text regionSoon, regionTitle, regionText, clueText, clueButtonLabel;
        [Tooltip("The drawing of the track, there once it was found.")]
        [SerializeField] GameObject clueDrawing;
        [SerializeField] Button clueButton;

        /// <summary>The player wants to read the journal's page about the legend's sign again.</summary>
        public event Action ReadClue;

        /// <summary>The region's pin's index (the story's are 0..n-1).</summary>
        const int RegionIndex = 1001;

        /// <summary>Where it is on the map. The hunts' pins stay clear of it, as of the farm's marker.</summary>
        public static readonly Vector2 RegionAt = new Vector2(0.125f, 0.865f);

        HuntPin regionPin;

        void BindRegion()
        {
            if (!regionPage) return;
            if (!regionPin)
            {
                regionPin = Instantiate(pinTemplate, map);
                regionPin.name = "NextRegion";
                regionPin.gameObject.SetActive(true);
                regionPin.Tapped += _ => Select(RegionIndex, true);
                var r = (RectTransform)regionPin.transform;
                r.anchorMin = r.anchorMax = RegionAt;
                r.anchoredPosition = Vector2.zero;
            }
            regionPin.BindPlace(RegionIndex, regionPicture, UiStrings.BoardForest.Text);
        }

        void ShowPage(bool region)
        {
            if (huntPage) huntPage.SetActive(!region);
            if (regionPage) regionPage.SetActive(region);
            if (regionPin) regionPin.Select(region);
        }

        void SelectRegion(bool tapped)
        {
            selected = RegionIndex;
            waitingShown = null;
            for (int i = 0; i < pins.Count; i++) pins[i].Select(false);
            if (dailyPin) dailyPin.Select(false);
            ShowPage(true);
            bool found = LegendClues.Found(LegendClues.ThreeToesTrack);
            regionSoon.text = UiStrings.BoardForestSoon.Text;
            regionTitle.text = UiStrings.BoardForestTitle.Text;
            regionText.text = UiStrings.BoardForestText.Text;
            clueText.text = found ? UiStrings.BoardForestClue.Format(LegendClues.ThreeToesFound, LegendClues.ThreeToesTotal) : UiStrings.BoardForestNoClue.Text;
            clueDrawing.SetActive(found);
            clueButton.gameObject.SetActive(found);
            clueButtonLabel.text = UiStrings.BoardForestRead.Text;
            // without the drawing and the button the line takes the whole width
            var line = clueText.rectTransform;
            line.offsetMin = new Vector2(found ? 140f : 0f, line.offsetMin.y);
            line.offsetMax = new Vector2(found ? -244f : 0f, line.offsetMax.y);
            if (tapped) AnalyticsEvents.Log("board_region", ("region", "region_r02"), ("clue", found));
        }
    }
}
