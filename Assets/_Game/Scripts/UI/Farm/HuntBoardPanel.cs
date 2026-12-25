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
    /// stars still missing. The daily hunt (M4) has its own leather pin, out toward where today's prowler lies. The
    /// region that comes next stands at the map's edge (HuntBoardPanel.NextRegion.cs).
    /// </summary>
    public sealed partial class HuntBoardPanel : MonoBehaviour
    {
        [SerializeField] KitPanel panel;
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

        /// <summary>How far apart two pins' anchors must be, as a share of the map's width and height (a pin with its
        /// stars is about 132 by 190 of the map's 788): the board builder spreads the story pins by it, and the daily
        /// pin steps clear of them.</summary>
        public static readonly Vector2 PinGap = new Vector2(0.16f, 0.24f);

        /// <summary>The same from the farm's marker, whose name is wide; counted from <see cref="FarmCentre"/>.</summary>
        public static readonly Vector2 FarmGap = new Vector2(0.185f, 0.235f);

        /// <summary>The middle of what the farm's marker covers, from the farm's own place: its name hangs under it, and a
        /// pin reaches higher above its place than below it.</summary>
        public static readonly Vector2 FarmCentre = new Vector2(0f, -0.05f);

        /// <summary>The part of the map pins may stand on (0..1), so that none hangs over its edge.</summary>
        public static readonly Rect PinArea = Rect.MinMaxRect(0.095f, 0.1f, 0.905f, 0.85f);

        /// <summary>How far two things on the map are from each other, as a share of the gap they want: from 1 on they do not
        /// touch. The gap is a rounded box, as a round tag over its strip of stars is.</summary>
        public static float Apart(Vector2 a, Vector2 b, Vector2 gap)
        {
            float x = (a.x - b.x) / gap.x, y = (a.y - b.y) / gap.y;
            x *= x; y *= y;
            return Mathf.Sqrt(Mathf.Sqrt(x * x + y * y));
        }

        /// <summary>The daily hunt's pin's index (the story's are 0..n-1).</summary>
        const int DailyIndex = 1000;

        // Test builds (the editor, development builds and the playtest upload, never a store release): a locked hunt's
        // card has a button that marks the hunts before it as won, so any hunt can be played without the ones before.
#if UNITY_EDITOR || DEVELOPMENT_BUILD || GAME_PLAYTEST
        const bool TestBuild = true;
#else
        const bool TestBuild = false;
#endif
        Button testOpenButton;   // made from the Hunt button in Awake, in test builds only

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
            if (clueButton) clueButton.onClick.AddListener(() => ReadClue?.Invoke());
            pinTemplate.gameObject.SetActive(false);
            if (TestBuild) MakeTestOpenButton();
        }

        /// <param name="nextRegion">Opens on the page about the pine forest instead of the next hunt.</param>
        public void Open(HuntCatalog story, bool nextRegion = false)
        {
            catalog = story;
            title.text = UiStrings.BoardTitle.Text;
            goalsTitle.text = UiStrings.BoardGoals.Text;
            if (farmLabel) farmLabel.text = UiStrings.BoardFarm.Text;
            int first = BindPins(out int starsEarned, out bool dailyWaiting);
            var entries = catalog ? catalog.story : Array.Empty<HuntCatalog.Entry>();
            Select(nextRegion && regionPage ? RegionIndex : first >= 0 ? first : dailyWaiting ? DailyIndex : Mathf.Max(0, entries.Length - 1), false);
            panel.Open();
            AnalyticsEvents.Log("board_open", ("stars", starsEarned), ("next", first >= 0 ? entries[first].hunt.huntId : ""));
        }

        /// <summary>Places and colours the pins and fills the region line; returns the first open story hunt (-1: none).</summary>
        int BindPins(out int starsEarned, out bool dailyWaiting)
        {
            var save = SaveGame.Data;
            var entries = catalog ? catalog.story : Array.Empty<HuntCatalog.Entry>();
            while (pins.Count < entries.Length)
            {
                var p = Instantiate(pinTemplate, map);
                p.gameObject.SetActive(true);
                p.Tapped += pin => Select(pin.Index, true);
                pins.Add(p);
            }
            starsEarned = 0;
            int first = -1;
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
            BindRegion();   // before the daily pin, which steps clear of it
            dailyWaiting = BindDaily();
            region.text = UiStrings.BoardRegionMeadow.Text + "   ·   " + UiStrings.BoardStars.Format(starsEarned, entries.Length * HuntGoals.Max);
            return first;
        }

        public void Close() => panel.Close();

        void OnDestroy() { if (dailyHunt) Destroy(dailyHunt); }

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
            // it can end under a story pin, the farm's marker or the next region's (the routes ring the farm, like the
            // story's trails): beside them then
            taken.Clear();
            foreach (var p in pins) if (p.gameObject.activeSelf) taken.Add((((RectTransform)p.transform).anchorMin, PinGap));
            if (regionPin) taken.Add((RegionAt, PinGap));
            if (catalog) taken.Add((catalog.farmPin + FarmCentre, FarmGap));
            at = FreePlace(at, taken);
            var r = (RectTransform)dailyPin.transform;
            r.anchorMin = r.anchorMax = at;
            r.anchoredPosition = Vector2.zero;
            return state == HuntPin.State.Open;
        }

        readonly List<(Vector2 at, Vector2 gap)> taken = new List<(Vector2 at, Vector2 gap)>();

        /// <summary>The place nearest to <paramref name="at"/> where a pin covers none of the others, each of which wants a
        /// gap of its own. On a map without such a place, the one with the most room.</summary>
        public static Vector2 FreePlace(Vector2 at, IReadOnlyList<(Vector2 at, Vector2 gap)> taken)
        {
            // how far the closest of them is, as a share of the gap it wants
            float Room(Vector2 p)
            {
                float room = float.MaxValue;
                foreach (var t in taken) room = Mathf.Min(room, Apart(p, t.at, t.gap));
                return room;
            }
            float most = Room(at);
            if (most >= 1f) return at;
            const float Step = 0.02f;
            Vector2 roomiest = at, nearest = at;
            float least = float.MaxValue;
            for (int iy = 0; PinArea.yMin + iy * Step <= PinArea.yMax + 1e-4f; iy++)
            for (int ix = 0; PinArea.xMin + ix * Step <= PinArea.xMax + 1e-4f; ix++)
            {
                var p = new Vector2(PinArea.xMin + ix * Step, PinArea.yMin + iy * Step);
                float room = Room(p);
                if (room > most) { most = room; roomiest = p; }
                float far = (p - at).sqrMagnitude;
                if (room >= 1f && far < least) { least = far; nearest = p; }
            }
            return least < float.MaxValue ? nearest : roomiest;
        }

        void SelectDaily(bool tapped)
        {
            var c = DailyHunt.Config;
            selected = DailyIndex;
            if (testOpenButton) testOpenButton.gameObject.SetActive(false);
            for (int i = 0; i < pins.Count; i++) pins[i].Select(false);
            dailyPin.Select(true);
            ShowPage(false);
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
            suspect.text = UiStrings.BoardSuspect.Format(open ? UiStrings.Species(h.predator) : "?");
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
            lockedNote.rectTransform.anchoredPosition = open && !won ? new Vector2(notePosition.x, buttonHeight - 8f) : notePosition;   // its box is taller than its line: clear of the third goal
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
            if (index == RegionIndex) { SelectRegion(tapped); return; }
            if (dailyPin) dailyPin.Select(false);
            NoteInPlace();
            waitingShown = null;
            if (!catalog || index < 0 || index >= catalog.story.Length || !catalog.story[index].hunt) return;
            selected = index;
            ShowPage(false);
            for (int i = 0; i < pins.Count; i++) pins[i].Select(i == index);
            var save = SaveGame.Data;
            var h = catalog.story[index].hunt;
            var state = StateOf(catalog.story, index, save);
            int mask = save.StarsMask(h.huntId);

            huntTitle.text = h.title;
            if (h.predatorIcon) suspectIcon.sprite = h.predatorIcon;
            suspect.text = UiStrings.BoardSuspect.Format(UiStrings.Species(h.predator));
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
            if (testOpenButton) testOpenButton.gameObject.SetActive(locked);
            if (locked && testOpenButton) NoteBesideButton();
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
            lockedNote.gameObject.SetActive(true);
            NoteBesideButton();
            lockedNote.text = (short_ ? UiStrings.SurveyShort : UiStrings.SurveyWaiting).Format(UiStrings.Duration(left).Replace(' ', '\u00A0'));   // the time on one line
            waitingShown = h;
            shortShown = short_;
        }

        // beside the button, in the space left of it: over it, a long note would run into the goals
        void NoteBesideButton()
        {
            KeepNote();
            var button = ((RectTransform)huntButton.transform).sizeDelta;
            var area = ((RectTransform)lockedNote.rectTransform.parent).rect;
            lockedNote.rectTransform.anchoredPosition = new Vector2(-button.x - 24f, 0f);
            lockedNote.rectTransform.sizeDelta = new Vector2(Mathf.Max(200f, area.width - button.x - 24f), button.y);
            lockedNote.fontSize = Mathf.Min(noteFontSize, 27f);
            lockedNote.alignment = TextAlignmentOptions.MidlineLeft;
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

        // ---------- test builds: open a locked hunt ----------

        void MakeTestOpenButton()
        {
            testOpenButton = Instantiate(huntButton, huntButton.transform.parent);
            testOpenButton.name = "TestOpenButton";
            testOpenButton.onClick = new Button.ButtonClickedEvent();
            testOpenButton.onClick.AddListener(TestOpen);
            // the Hunt button's twin in the same place (the Hunt button hides on a locked hunt), greyed so it is not
            // taken for a real button; the text is for testers only, so it is not in the string table
            var label = testOpenButton.GetComponentInChildren<TMP_Text>(true);
            if (label) label.text = "Test: open it";
            foreach (var image in testOpenButton.GetComponentsInChildren<Image>(true))
                if (image.gameObject == testOpenButton.gameObject) image.color = new Color(0.62f, 0.62f, 0.6f, 1f);
            testOpenButton.gameObject.SetActive(false);
        }

        /// <summary>Test builds: marks the hunts before the chosen one as won (nothing paid) and shows it open.</summary>
        void TestOpen()
        {
            if (!catalog || selected < 0 || selected >= catalog.story.Length || !catalog.story[selected].hunt) return;
            int keep = selected;
            int marked = catalog.OpenUpTo(SaveGame.Data, keep);
            SaveGame.Save();
            AnalyticsEvents.Log("board_test_open", ("hunt", catalog.story[keep].hunt.huntId), ("marked", marked));
            BindPins(out _, out _);
            Select(keep, false);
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
            if (!catalog || selected < 0 || selected >= catalog.story.Length) return;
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
