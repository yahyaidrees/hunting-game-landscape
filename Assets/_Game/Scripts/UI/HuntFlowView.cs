using Game.Ads;
using Game.Hunt;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The hunt's two full-screen cards: the briefing before it starts (title, story, Start) and the result after
    /// it ends (outcome, stars, the numbers, the reward, Hunt again and Back to the farm). The hunt HUD underneath is
    /// hidden while a card shows.
    /// </summary>
    public sealed class HuntFlowView : MonoBehaviour
    {
        [Header("Briefing")]
        [SerializeField] GameObject briefing;
        [SerializeField] Text briefingTitle;
        [SerializeField] Text briefingBody;
        [Tooltip("The suspect and the wind (M3).")]
        [SerializeField] Text briefingFacts;
        [Tooltip("The three optional goals, a star each, earned ones filled (M3).")]
        [SerializeField] Text briefingGoals;
        [SerializeField] Button startButton;
        [Tooltip("M4: the gun taken on the hunt; shown when the hunter owns more than one. Tapping takes the next.")]
        [SerializeField] Button gunButton;
        [SerializeField] Text gunLabel;
        [Tooltip("Hunt 6, part two: the trail camera's night photo beside the story, with its time under it.")]
        [SerializeField] RawImage briefingPhoto;
        [SerializeField] Text briefingPhotoCaption;

        [Header("Result")]
        [SerializeField] GameObject result;
        [SerializeField] Text resultTitle;
        [SerializeField] Text resultStars;
        [SerializeField] Text resultBody;
        [SerializeField] Text resultStats;
        [Tooltip("Each optional goal, met or not, and the stars new this time (M3).")]
        [SerializeField] Text resultGoals;
        [SerializeField] Text resultCoins;
        [Tooltip("Hunter XP paid and the hunter level, with what a new level opens (M3).")]
        [SerializeField] Text resultLevel;
        [SerializeField] Button againButton;
        [Tooltip("Back to the farm (the home screen).")]
        [FormerlySerializedAs("nextButton")]
        [SerializeField] Button farmButton;

        [Tooltip("After a won hunt: leave the trail camera here (M4). Its label says when the photos come.")]
        [SerializeField] Button cameraButton;
        [Tooltip("A sign of the legend was found after this hunt (Gate C): the camera's counterpart on the card's left edge.")]
        [SerializeField] RectTransform clueTab;
        [Tooltip("M5, in the same place beside the pay: an ad for the pay once more after a win, or for another go after a loss.")]
        [SerializeField] AdOfferButton doubleOffer, retryOffer;

        [Tooltip("Hunt HUD parts hidden while a card shows (sticks, buttons, panels).")]
        [SerializeField] GameObject[] hideWithCards;

        HuntSession session;
        float? farmX;
        Texture2D photo;
        float? bodyRight, coinsRight;
        bool leaving;

        void Awake()
        {
            startButton.onClick.AddListener(() => { if (session) session.BeginHunt(); });
            againButton.onClick.AddListener(() => Leave(() => session.Restart()));
            if (farmButton) farmButton.onClick.AddListener(() => Leave(() => session.ToFarm()));
            doubleOffer.Bind(AdPlacement.DoubleHunt, () => session && session.CanPayAgain, () => UiStrings.AdDoubleHunt.Text,
                             () => { if (session.PayAgain()) ShowPay(); });
            doubleOffer.ShownChanged += MakeRoom;
            retryOffer.Bind(AdPlacement.Retry, () => session && session.RetryFrom != null,
                            () => (session.Mode is WatchPost ? UiStrings.AdRetryWave : UiStrings.AdRetry).Text,
                            () => { leaving = true; session.Retry(); });
            retryOffer.ShownChanged += MakeRoom;
            if (gunButton) gunButton.onClick.AddListener(() => { if (WeaponLoadout.Active) WeaponLoadout.Active.Next(); ShowGun(); });
            SetLabel(againButton, UiStrings.ResultHuntAgain);
            SetLabel(farmButton, UiStrings.ResultToFarm);
            if (cameraButton) cameraButton.onClick.AddListener(LeaveCamera);
            briefing.SetActive(false);
            result.SetActive(false);
        }

        void Update()
        {
            if (session) return;
            session = HuntSession.Active;
            if (!session) return;
            session.StageChanged += Show;
            Show(session.Stage);
        }

        // off the result card, one way or the other: an ad may show first (M5)
        void Leave(System.Action go)
        {
            if (!session || leaving || Ads.Ads.Showing) return;
            leaving = true;
            var r = session.Report;
            Ads.Ads.AtBreak(new HuntBreak { won = session.Won, tutorial = session.Hunt.guided && r.firstWin, rewardWatched = r.doubled }, go);
        }

        // the pay moves to the left of the offer beside it
        void MakeRoom()
        {
            var pay = resultCoins.rectTransform;
            coinsRight ??= pay.offsetMax.x;
            var offer = doubleOffer.Shown ? doubleOffer : retryOffer.Shown ? retryOffer : null;
            float room = offer ? ((RectTransform)offer.transform).rect.width + 24f : 0f;
            pay.offsetMax = new Vector2(coinsRight.Value - room, pay.offsetMax.y);
        }

        void ShowPay()
        {
            var r = session.Report;
            int times = r.doubled ? 2 : 1;
            string pay = r.coins <= 0 ? UiStrings.ResultNoReward.Text
                       : r.materials > 0 ? UiStrings.ResultCoinsAndMaterial.Format(r.coins * times, r.materials * times, UiStrings.Currency(r.material).Text)
                       : UiStrings.ResultCoins.Format(r.coins * times);
            resultCoins.text = r.doubled ? UiStrings.ResultDoubled.Format(pay) : pay;
        }

        // the briefing of a lost hunt taken up again says where it goes on
        string ResumedText(HuntCheckpoint from) => session.Mode is WatchPost post
            ? UiStrings.BriefResumedWave.Format(from.wave + 1, post.Waves) : UiStrings.BriefResumed.Text;

        static void SetLabel(Button b, Str s)
        {
            var t = b ? b.GetComponentInChildren<Text>(true) : null;
            if (t) t.text = s.Text;
        }

        // The photos are taken on the spot: a few frames' work, once.
        void LeaveCamera()
        {
            var shooter = Game.Hunt.TrailCamShooter.Active;
            bool left = shooter && session && shooter.Leave(session);
            var label = cameraButton.GetComponentInChildren<Text>(true);
            if (label) label.text = left ? UiStrings.CamLeft.Format(Mathf.RoundToInt(Game.Economy.TrailCam.Config.hoursToPhotos))
                                         : UiStrings.CamFailed.Text;
            cameraButton.interactable = false;
        }

        void ShowTabs()
        {
            bool clue = clueTab && session.Report.legendClue;
            if (clueTab)
            {
                clueTab.gameObject.SetActive(clue);
                var label = clueTab.GetComponentInChildren<Text>(true);
                if (label) label.text = UiStrings.LegendResult.Text;
            }
            if (!cameraButton) return;
            var shooter = Game.Hunt.TrailCamShooter.Active;
            bool can = shooter && shooter.CanLeave(session);
            cameraButton.gameObject.SetActive(can);
            cameraButton.interactable = can;
            SetLabel(cameraButton, UiStrings.CamLeave);
            FitTabs(clue, can);
        }

        /// <summary>What stays free at each side of the screen beside the result card.</summary>
        const float EdgeRoom = 20f;

        // The tabs hang off the card's sides: the legend's sign on the left, the camera on the right. Where the screen is too
        // narrow for them (4:3) the card moves over to the other side, everything a little smaller if that is not enough.
        void FitTabs(bool left, bool right)
        {
            var card = (RectTransform)cameraButton.transform.parent;
            float room = ((RectTransform)card.parent).rect.width * 0.5f - EdgeRoom;   // from the screen's middle to a side
            float half = card.rect.width * 0.5f;
            float toLeft = half + (left ? Beside(clueTab) : 0f), toRight = half + (right ? Beside((RectTransform)cameraButton.transform) : 0f);
            float scale = Mathf.Min(1f, 2f * room / (toLeft + toRight));
            card.localScale = new Vector3(scale, scale, 1f);
            card.anchoredPosition = new Vector2(Mathf.Clamp(0f, toLeft * scale - room, room - toRight * scale), card.anchoredPosition.y);
        }

        /// <summary>How far a tab reaches beyond the card.</summary>
        static float Beside(RectTransform tab) => Mathf.Abs(tab.anchoredPosition.x) + tab.rect.width;

        void OnDestroy()
        {
            if (session) session.StageChanged -= Show;
            if (photo) Destroy(photo);
        }

        // the camera's photo of the vixen on part two's briefing (hunt 6); the story narrows to make room for it
        void ShowPhoto()
        {
            if (!briefingPhoto) return;
            string file = session.BriefingPhoto;
            if (!photo && !string.IsNullOrEmpty(file)) photo = Game.Economy.TrailCam.LoadPhoto(file);
            bool show = photo;
            briefingPhoto.gameObject.SetActive(show);
            if (show) briefingPhoto.texture = photo;
            if (briefingPhotoCaption) briefingPhotoCaption.text = show ? session.Hunt.photoCaption : "";
            var body = briefingBody.rectTransform;
            bodyRight ??= body.offsetMax.x;
            float room = ((RectTransform)briefingPhoto.transform).rect.width + 36f;
            body.offsetMax = new Vector2(show ? bodyRight.Value - room : bodyRight.Value, body.offsetMax.y);
        }

        /// <summary>One line per goal: a filled star when met, an empty one when not (the result marks new stars).</summary>
        static string GoalLines(HuntDefinition hunt, int met, int fresh, bool result)
        {
            if (hunt.goals == null || hunt.goals.Length == 0) return "";
            var sb = new System.Text.StringBuilder();
            if (!result) sb.Append(UiStrings.BriefGoals.Text).Append('\n');
            for (int i = 0; i < hunt.goals.Length && i < HuntGoals.Max; i++)
            {
                bool on = HuntGoals.Has(met, i);
                sb.Append(on ? "★  " : "☆  ").Append(UiStrings.Goal(hunt.goals[i]));
                if (result && HuntGoals.Has(fresh, i)) sb.Append("   <b>").Append(UiStrings.BoardNew.Text).Append("!</b>");
                if (i < hunt.goals.Length - 1) sb.Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>"+250 hunter XP · Hunter level 2", or on a new level "Hunter level 3!" and what it opens; with the
        /// points for the hunter pass once there is one (M5).</summary>
        static string LevelLine(HuntReport r)
        {
            if (r.xp <= 0) return "";
            string line = UiStrings.ResultXp.Format(r.xp) + "   ·   "
                        + (r.levelAfter > r.levelBefore ? UiStrings.HunterLevelUp : UiStrings.HunterLevel).Format(r.levelAfter);
            if (r.passPoints > 0) line += "   ·   " + UiStrings.ResultPass.Format(r.passPoints);
            if (r.levelAfter <= r.levelBefore) return line;
            var opened = Game.Economy.Progression.UnlocksBetween(Game.Economy.UnlockTrack.Hunter, r.levelBefore, r.levelAfter);
            if (opened.Count > 0) line += "\n" + UiStrings.LevelUnlocked.Format(string.Join(", ", opened.ConvertAll(u => u.title)));
            else if (Game.Economy.Progression.NextUnlock(Game.Economy.UnlockTrack.Hunter, r.levelAfter, out var next))
                line += "\n" + UiStrings.LevelNext.Format(next.title, next.level);   // a level that opens nothing says what the next one brings
            return line;
        }

        // A trap and survey hunt's first visit ended (hunt 6): what was set and when to come back. Nothing is paid
        // and nothing can be played again: only Back to the farm, centred.
        void ShowSet()
        {
            var r = session.Report;
            resultTitle.text = session.ResultTitle;
            resultStars.text = "";
            resultBody.text = session.ResultText;
            int minutes = Mathf.FloorToInt(r.seconds / 60f), secs = Mathf.FloorToInt(r.seconds % 60f);
            resultStats.text = $"Time  {minutes}:{secs:00}   Clues  {r.cluesFound}";
            if (resultGoals) resultGoals.text = "";
            resultCoins.text = UiStrings.SurveyBack.Format(UiStrings.Duration(Game.Hunt.HuntSurveys.SecondsLeft(session.SurveyHunt)));
            if (resultLevel)
                resultLevel.text = r.dailyDone.Count == 1 ? UiStrings.DailyMissionDone.Format(UiStrings.Mission(r.dailyDone[0]))
                    : r.dailyDone.Count > 1 ? UiStrings.DailyMissionsDone.Format(r.dailyDone.Count.ToString(System.Globalization.CultureInfo.CurrentCulture)) : "";
            againButton.gameObject.SetActive(!farmButton);
            if (farmButton)
            {
                farmButton.gameObject.SetActive(true);
                var home = (RectTransform)farmButton.transform;
                if (farmX == null) farmX = home.anchoredPosition.x;
                home.anchoredPosition = new Vector2(0f, home.anchoredPosition.y);
            }
            if (cameraButton) cameraButton.gameObject.SetActive(false);
            if (clueTab) clueTab.gameObject.SetActive(false);
        }

        /// <summary>The gun button beside Start, only when there is a choice (Start moves over to make room).</summary>
        void ShowGun()
        {
            if (!gunButton) return;
            var loadout = WeaponLoadout.Active;
            bool choice = loadout && loadout.Owned().Count > 1;
            gunButton.gameObject.SetActive(choice);
            var start = (RectTransform)startButton.transform;
            start.anchoredPosition = new Vector2(choice ? StartShift : 0f, start.anchoredPosition.y);
            if (choice && gunLabel && loadout.Current && loadout.Current.definition)
                gunLabel.text = UiStrings.BriefGun.Format(loadout.Current.definition.displayName);
        }

        /// <summary>Where Start sits when the gun button is beside it.</summary>
        const float StartShift = 230f;

        void Show(HuntStage stage)
        {
            bool brief = stage == HuntStage.Briefing, done = stage == HuntStage.Result;
            briefing.SetActive(brief);
            result.SetActive(done);
            foreach (var g in hideWithCards) if (g) g.SetActive(!brief && !done);
            var hunt = session.Hunt;
            if (brief)
            {
                briefingTitle.text = hunt.title;
                briefingBody.text = session.Resumed != null ? ResumedText(session.Resumed) : hunt.briefing;
                if (briefingFacts)
                {
                    var wind = Game.Core.Wind.WindSystem.Active;
                    string facts = UiStrings.BriefSuspect.Format(UiStrings.Species(hunt.predator));
                    if (wind) facts += "      " + UiStrings.Wind(wind.DirectionDegrees, wind.Strength);
                    briefingFacts.text = facts;
                }
                if (briefingGoals) briefingGoals.text = GoalLines(hunt, Game.Save.SaveGame.Data.StarsMask(hunt.huntId), 0, false);
                ShowGun();
                ShowPhoto();
            }
            if (done && session.Report.outcome == HuntOutcome.Set) ShowSet();
            else if (done)
            {
                var r = session.Report;
                resultTitle.text = session.ResultTitle;
                resultStars.text = new string('★', r.stars) + new string('☆', 3 - r.stars);
                resultBody.text = session.ResultText;
                int minutes = Mathf.FloorToInt(r.seconds / 60f), secs = Mathf.FloorToInt(r.seconds % 60f);
                string shot = r.shotDistance > 0f ? $"   Shot  {r.shotDistance:0} m" : "";
                resultStats.text = session.Mode ? session.Mode.ResultStats(r, minutes, secs) ?? $"Time  {minutes}:{secs:00}   Clues  {r.cluesFound} of {r.cluesTotal}   Shots  {r.shots}{shot}"
                                 : $"Time  {minutes}:{secs:00}   Clues  {r.cluesFound} of {r.cluesTotal}   Shots  {r.shots}{shot}";
                if (resultGoals) resultGoals.text = GoalLines(hunt, r.goalsMet, r.goalsNew, true);
                ShowPay();
                if (resultLevel)
                {
                    // M4: daily missions finished in this hunt, always on one line so the card keeps its room
                    // ("Daily mission done: Win a hunt", or "2 daily missions done. Claim them on the farm.")
                    string line = LevelLine(r);
                    string daily = r.dailyDone.Count == 1 ? UiStrings.DailyMissionDone.Format(UiStrings.Mission(r.dailyDone[0]))
                        : r.dailyDone.Count > 1 ? UiStrings.DailyMissionsDone.Format(r.dailyDone.Count.ToString(System.Globalization.CultureInfo.CurrentCulture)) : "";
                    if (daily.Length > 0) line += (line.Length > 0 ? "\n" : "") + daily;
                    // the daily hunt (M4): its gems and the streak, or that today's was already won
                    string dailyHunt = !r.daily ? "" : r.dailyPaid ? UiStrings.DailyResult.Format(r.dailyGems, r.streakDay)
                                     : DailyHunt.WonToday ? UiStrings.DailyResultPaid.Text : "";
                    if (dailyHunt.Length > 0) line = dailyHunt + (line.Length > 0 ? "\n" : "") + line;
                    resultLevel.text = line;
                }
                // side by side when both show, "Hunt again" centred alone (a test scene without the farm)
                // a won daily hunt is not played again that day: only Back to the farm, centred
                bool farm = farmButton;
                bool againShown = !(farm && r.daily && DailyHunt.WonToday);
                againButton.gameObject.SetActive(againShown);
                if (farmButton)
                {
                    farmButton.gameObject.SetActive(true);
                    var home = (RectTransform)farmButton.transform;
                    if (farmX == null) farmX = home.anchoredPosition.x;
                    home.anchoredPosition = new Vector2(againShown ? farmX.Value : 0f, home.anchoredPosition.y);
                }
                var again = (RectTransform)againButton.transform;
                again.anchoredPosition = new Vector2(farm ? -210f : 0f, again.anchoredPosition.y);
                ShowTabs();
            }
        }
    }
}
