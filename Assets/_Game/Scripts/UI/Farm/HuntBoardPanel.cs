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
    /// stars still missing. The daily hunt (M4) has its own leather pin, out toward where today's prowler lies.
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
        HuntPin dailyPin;
        HuntDefinition dailyHunt;   // today's, its words filled in (a copy, destroyed with the next)

        /// <summary>The daily hunt's pin's index (the story's are 0..n-1).</summary>
        const int DailyIndex = 1000;

        public bool IsOpen => panel && panel.IsOpen;

        Vector2 notePosition, noteSize;
        float noteFontSize;
        TextAlignmentOptions noteAlignment;
        bool noteKept;

        // the locked note as the builder left it, read once before anything moves it (Open fills the card
        // before this object's Awake runs, so Awake is too late)
        void KeepNote()
        {
            if (noteKept) return;
            noteKept = true;
            notePosition = lockedNote.rectTransform.anchoredPosition;
            noteSize = lockedNote.rectTransform.sizeDelta;
            noteFontSize = lockedNote.fontSize;
            noteAlignment = lockedNote.alignment;
        }

        void Awake()
        {
            KeepNote();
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
            bool dailyWaiting = BindDaily();
            region.text = UiStrings.BoardRegionMeadow.Text + "   ·   " +
                          UiStrings.BoardStars.Format(starsEarned, entries.Length * HuntGoals.Max) + NextRegionNote();
            Select(first >= 0 ? first : dailyWaiting ? DailyIndex : Mathf.Max(0, entries.Length - 1), false);
            panel.Open();
            AnalyticsEvents.Log("board_open", ("stars", starsEarned), ("next", first >= 0 ? entries[first].hunt.huntId : ""));
        }

        public void Close() => panel.Close();

        void OnDestroy() { if (dailyHunt) Destroy(dailyHunt); }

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

        // ---------- the daily hunt (M4) ----------

        /// <summary>Shows the daily pin; true when today's hunt is open and not won yet.</summary>
        bool BindDaily()
        {
            var c = DailyHunt.Config;
            if (!c || !c.hunt || c.pens.Length == 0)
            {
                if (dailyPin) dailyPin.gameObject.SetActive(false);
                return false;
            }
            if (!dailyPin)
            {
                dailyPin = Instantiate(pinTemplate, map);
                dailyPin.name = "DailyPin";
                dailyPin.Tapped += _ => Select(DailyIndex, true);
            }
            dailyPin.gameObject.SetActive(true);
            DailyHuntPlan plan = default;
            bool open = DailyHunt.Opens && DailyHunt.Today(out plan);
            var state = !open ? HuntPin.State.Locked : DailyHunt.WonToday ? HuntPin.State.Done : HuntPin.State.Open;
            Sprite icon = open ? DailyHunt.SpeciesOf(plan).icon : c.species.Length > 0 ? c.species[0].icon : null;
            dailyPin.Bind(DailyIndex, icon, state, 0, UiStrings.DailyPin.Text);
            // today's route's pin; locked, the first pen's first route
            Vector2 at = new Vector2(0.5f, 0.5f);
            if (open) at = DailyHunt.PenOf(plan).routes[plan.route].boardPin;
            else if (c.pens[0].routes.Count > 0) at = c.pens[0].routes[0].boardPin;
            var r = (RectTransform)dailyPin.transform;
            r.anchorMin = r.anchorMax = at;
            r.anchoredPosition = Vector2.zero;
            return state == HuntPin.State.Open;
        }

        void SelectDaily(bool tapped)
        {
            var c = DailyHunt.Config;
            selected = DailyIndex;
            for (int i = 0; i < pins.Count; i++) pins[i].Select(false);
            dailyPin.Select(true);
            DailyHuntPlan plan = default;
            bool open = DailyHunt.Opens && DailyHunt.Today(out plan);
            if (dailyHunt) Destroy(dailyHunt);
            dailyHunt = open ? DailyHunt.MakeHunt(plan) : null;
            var h = dailyHunt ? dailyHunt : c.hunt;
            bool won = open && DailyHunt.WonToday;
            // the next win's streak day; once today's is won, the day it paid
            int day = won ? (DailyHunt.StreakDay + DailyHuntRules.StreakDays - 2) % DailyHuntRules.StreakDays + 1 : DailyHunt.StreakDay;

            NoteInPlace();
            huntTitle.text = open ? h.title : UiStrings.DailyPin.Text;
            var icon = open ? DailyHunt.SpeciesOf(plan).icon : null;
            if (icon) suspectIcon.sprite = icon;
            suspect.text = UiStrings.BoardSuspect.Format(open ? h.predator : "?");
            summary.text = open ? h.summary : "";
            int best = DailyHuntRules.WithStreak(EconomyValues.HuntReward(true, HuntGoals.Max).coins, DailyHuntRules.StreakPercent(c, day));
            reward.text = UiStrings.DailyReward.Format(best.ToString("N0", CultureInfo.CurrentCulture), DailyHuntRules.Gems(c, day));
            for (int i = 0; i < goalTexts.Length; i++)
            {
                bool has = open && h.goals != null && i < h.goals.Length;
                goalTexts[i].gameObject.SetActive(has);
                goalStars[i].gameObject.SetActive(has);
                if (!has) continue;
                goalTexts[i].text = UiStrings.Goal(h.goals[i]);
                goalStars[i].color = new Color(UiPalette.Ink.r, UiPalette.Ink.g, UiPalette.Ink.b, 0.3f);
            }
            huntButton.gameObject.SetActive(open && !won);
            huntLabel.text = UiStrings.BoardHunt.Text;
            lockedNote.gameObject.SetActive(true);
            // over the Hunt button when it shows (the streak), in its place when it does not
            float buttonHeight = ((RectTransform)huntButton.transform).sizeDelta.y;
            lockedNote.rectTransform.anchoredPosition = open && !won ? new Vector2(notePosition.x, buttonHeight + 8f) : notePosition;
            if (!open)
            {
                string after = c.opensAfterHunt;
                foreach (var e in catalog ? catalog.story : Array.Empty<HuntCatalog.Entry>())
                    if (e.hunt && e.hunt.huntId == c.opensAfterHunt) after = e.hunt.title;
                lockedNote.text = UiStrings.DailyLocked.Format(after);
            }
            else if (won) lockedNote.text = UiStrings.DailyDone.Format(UiStrings.Duration(Daily.SecondsToNewDay));
            else lockedNote.text = day >= DailyHuntRules.StreakDays
                ? UiStrings.DailyStreakWeek.Format(DailyHuntRules.StreakPercent(c, day), Mathf.Max(0, c.weekGems))
                : DailyHuntRules.StreakPercent(c, day) <= 0 ? UiStrings.DailyStreakStart.Text
                : UiStrings.DailyStreak.Format(day, DailyHuntRules.StreakPercent(c, day));
            if (tapped) AnalyticsEvents.Log("board_pin", ("hunt", c.hunt.huntId), ("state", !open ? "Locked" : won ? "Done" : "Open"), ("streak_day", day));
        }

        void Select(int index, bool tapped)
        {
            if (index == DailyIndex) { if (dailyPin) SelectDaily(tapped); return; }
            if (dailyPin) dailyPin.Select(false);
            NoteInPlace();
            waitingShown = null;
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
            if (state == HuntPin.State.Open && HuntSurveys.Waiting(h)) ShowWaiting(h, false);
            if (tapped) AnalyticsEvents.Log("board_pin", ("hunt", h.huntId), ("state", state), ("stars", HuntGoals.Count(mask)));
        }

        // ---------- a trap and survey hunt waiting (M4, hunt 6) ----------

        // The trap and the camera are out: when the hunt opens, over a button that opens it now for gems.
        void ShowWaiting(HuntDefinition h, bool short_)
        {
            long left = HuntSurveys.SecondsLeft(h);
            huntButton.gameObject.SetActive(true);
            huntLabel.text = UiStrings.SurveyRush.Format(HuntSurveys.RushGems(h));
            KeepNote();
            lockedNote.gameObject.SetActive(true);
            // beside the button, in the space left of it: over it, a long note would run into the goals
            var button = ((RectTransform)huntButton.transform).sizeDelta;
            var area = ((RectTransform)lockedNote.rectTransform.parent).rect;
            lockedNote.rectTransform.anchoredPosition = new Vector2(-button.x - 24f, 0f);
            lockedNote.rectTransform.sizeDelta = new Vector2(Mathf.Max(200f, area.width - button.x - 24f), button.y);
            lockedNote.fontSize = Mathf.Min(noteFontSize, 27f);
            lockedNote.alignment = TextAlignmentOptions.MidlineLeft;
            lockedNote.text = (short_ ? UiStrings.SurveyShort : UiStrings.SurveyWaiting).Format(UiStrings.Duration(left).Replace(' ', '\u00A0'));   // the time on one line
            waitingShown = h;
            shortShown = short_;
        }

        // the locked note back where the builder put it (the waiting note moves and narrows it)
        void NoteInPlace()
        {
            KeepNote();
            var r = lockedNote.rectTransform;
            r.anchoredPosition = notePosition; r.sizeDelta = noteSize;
            lockedNote.fontSize = noteFontSize; lockedNote.alignment = noteAlignment;
        }

        HuntDefinition waitingShown;
        bool shortShown;
        float nextTick;

        // the countdown runs while the board is open; at the end the card shows Hunt
        void Update()
        {
            if (!waitingShown || !IsOpen || Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            if (selected < 0 || selected >= catalog.story.Length || catalog.story[selected].hunt != waitingShown) { waitingShown = null; return; }
            if (HuntSurveys.Waiting(waitingShown)) ShowWaiting(waitingShown, shortShown);
            else { waitingShown = null; Select(selected, false); }
        }

        void Go()
        {
            if (selected == DailyIndex)
            {
                var c = DailyHunt.Config;
                if (!DailyHunt.Opens || DailyHunt.WonToday || !DailyHunt.Today(out _)) return;
                Hunt?.Invoke(new HuntCatalog.Entry { hunt = c.hunt, scene = c.scene });
                return;
            }
            if (!catalog || selected < 0) return;
            var e = catalog.story[selected];
            if (!e.hunt || StateOf(catalog.story, selected, SaveGame.Data) == HuntPin.State.Locked) return;
            // the trap and the camera still out: open it now for gems, or say the gems are short
            if (HuntSurveys.Waiting(e.hunt))
            {
                if (!HuntSurveys.Rush(e.hunt)) { ShowWaiting(e.hunt, true); return; }
                waitingShown = null;
            }
            Hunt?.Invoke(e);
        }
    }
}
