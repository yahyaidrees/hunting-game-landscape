using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Analytics;
using Game.Economy;
using Game.Hunt;
using Game.Save;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// The hunt board (Phase 2 plan, M3; plan section 12): the region's map with a pin for each story hunt, and a
    /// card for the chosen one: the suspect, what happened, the reward, its three optional goals with the stars
    /// already earned, and Hunt. Story hunts open one after the other; a won hunt can be played again for the
    /// stars still missing. Daily hunts and the other pin types join the same map later (M4).
    /// </summary>
    public sealed class HuntBoardPanel : MonoBehaviour
    {
        [SerializeField] KitPanel panel;
        [Tooltip("Shrunk to fit screens narrower than 16:9 (tablets).")]
        [SerializeField] RectTransform card;
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text farmLabel;
        [SerializeField] TMP_Text region;
        [SerializeField] RectTransform map;
        [SerializeField] HuntPin pinTemplate;

        [Header("The chosen hunt")]
        [SerializeField] TMP_Text huntTitle;
        [SerializeField] Image suspectIcon;
        [SerializeField] TMP_Text suspect;
        [SerializeField] TMP_Text summary;
        [SerializeField] TMP_Text reward;
        [SerializeField] TMP_Text goalsTitle;
        [SerializeField] Image[] goalStars;
        [SerializeField] TMP_Text[] goalTexts;
        [SerializeField] Button huntButton;
        [SerializeField] TMP_Text huntLabel;
        [SerializeField] TMP_Text lockedNote;

        /// <summary>The player chose to hunt this one.</summary>
        public event Action<HuntCatalog.Entry> Hunt;

        HuntCatalog catalog;
        readonly List<HuntPin> pins = new List<HuntPin>();
        int selected = -1;

        public bool IsOpen => panel && panel.IsOpen;

        void Awake()
        {
            huntButton.onClick.AddListener(Go);
            pinTemplate.gameObject.SetActive(false);
        }

        public void Open(HuntCatalog story)
        {
            catalog = story;
            title.text = UiStrings.BoardTitle.Text;
            goalsTitle.text = UiStrings.BoardGoals.Text;
            if (farmLabel) farmLabel.text = UiStrings.BoardFarm.Text;
            if (card && card.parent is RectTransform screen)
            {
                float room = screen.rect.width - 60f;
                float s = card.sizeDelta.x > 0f && room > 0f ? Mathf.Min(1f, room / card.sizeDelta.x) : 1f;
                card.localScale = new Vector3(s, s, 1f);
            }
            var save = SaveGame.Data;
            var entries = catalog ? catalog.story : Array.Empty<HuntCatalog.Entry>();
            while (pins.Count < entries.Length)
            {
                var p = Instantiate(pinTemplate, map);
                p.gameObject.SetActive(true);
                p.Tapped += pin => Select(pin.Index, true);
                pins.Add(p);
            }
            int starsEarned = 0, first = -1;
            for (int i = 0; i < pins.Count; i++)
            {
                bool used = i < entries.Length && entries[i].hunt;
                pins[i].gameObject.SetActive(used);
                if (!used) continue;
                var h = entries[i].hunt;
                var state = StateOf(entries, i, save);
                int mask = save.StarsMask(h.huntId);
                starsEarned += HuntGoals.Count(mask);
                pins[i].Bind(i, h.predatorIcon, state, mask);
                var r = (RectTransform)pins[i].transform;
                r.anchorMin = r.anchorMax = h.boardPin;
                r.anchoredPosition = Vector2.zero;
                if (first < 0 && state == HuntPin.State.Open) first = i;
            }
            region.text = UiStrings.BoardRegionMeadow.Text + "   ·   " +
                          UiStrings.BoardStars.Format(starsEarned, entries.Length * HuntGoals.Max) + NextRegionNote();
            Select(first >= 0 ? first : Mathf.Max(0, entries.Length - 1), false);
            panel.Open();
            AnalyticsEvents.Log("board_open", ("stars", starsEarned), ("next", first >= 0 ? entries[first].hunt.huntId : ""));
        }

        public void Close() => panel.Close();

        /// <summary>The next region and the farm level that opens it (M3: Region 2 is shown as coming next, decision 2).</summary>
        static string NextRegionNote()
        {
            int farmLevel = Game.Farm.Farm.FarmLevel;
            if (!Game.Economy.Progression.NextUnlock(Game.Economy.UnlockTrack.Farm, 1, out var next)) return "";
            string note = farmLevel >= next.level ? UiStrings.RegionComingSoon.Format(next.title) : UiStrings.RegionLocked.Format(next.title, next.level);
            return "   ·   " + note;
        }

        static HuntPin.State StateOf(HuntCatalog.Entry[] entries, int i, SaveData save)
        {
            if (save.IsHuntDone(entries[i].hunt.huntId)) return HuntPin.State.Done;
            bool previousWon = i == 0 || !entries[i - 1].hunt || save.IsHuntDone(entries[i - 1].hunt.huntId);
            return previousWon ? HuntPin.State.Open : HuntPin.State.Locked;
        }

        void Select(int index, bool tapped)
        {
            if (!catalog || index < 0 || index >= catalog.story.Length || !catalog.story[index].hunt) return;
            selected = index;
            for (int i = 0; i < pins.Count; i++) pins[i].Select(i == index);
            var save = SaveGame.Data;
            var h = catalog.story[index].hunt;
            var state = StateOf(catalog.story, index, save);
            int mask = save.StarsMask(h.huntId);

            huntTitle.text = h.title;
            if (h.predatorIcon) suspectIcon.sprite = h.predatorIcon;
            suspect.text = UiStrings.BoardSuspect.Format(h.predator);
            summary.text = h.summary;
            int best = EconomyValues.HuntReward(true, HuntGoals.Max).coins;
            reward.text = UiStrings.BoardReward.Format(best.ToString("N0", CultureInfo.CurrentCulture));
            for (int i = 0; i < goalTexts.Length; i++)
            {
                bool has = h.goals != null && i < h.goals.Length;
                goalTexts[i].gameObject.SetActive(has);
                goalStars[i].gameObject.SetActive(has);
                if (!has) continue;
                goalTexts[i].text = UiStrings.Goal(h.goals[i]);
                goalStars[i].color = HuntGoals.Has(mask, i) ? UiPalette.Amber : new Color(UiPalette.Ink.r, UiPalette.Ink.g, UiPalette.Ink.b, 0.3f);
            }
            bool locked = state == HuntPin.State.Locked;
            huntButton.gameObject.SetActive(!locked);
            huntLabel.text = state == HuntPin.State.Done ? UiStrings.BoardHuntAgain.Text : UiStrings.BoardHunt.Text;
            lockedNote.gameObject.SetActive(locked);
            if (locked) lockedNote.text = UiStrings.BoardLocked.Format(catalog.story[index - 1].hunt.title);
            if (tapped) AnalyticsEvents.Log("board_pin", ("hunt", h.huntId), ("state", state), ("stars", HuntGoals.Count(mask)));
        }

        void Go()
        {
            if (!catalog || selected < 0) return;
            var e = catalog.story[selected];
            if (!e.hunt || StateOf(catalog.story, selected, SaveGame.Data) == HuntPin.State.Locked) return;
            Hunt?.Invoke(e);
        }
    }
}
