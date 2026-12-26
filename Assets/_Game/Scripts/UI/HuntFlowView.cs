using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Ads;
using Game.Economy;
using Game.Hunt;
using Game.Save;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The hunt's two full-screen cards: the briefing before it starts (the suspect, the wind, the story, the goals, the gun,
    /// Start) and the result after it ends (outcome, stars, the figures, the goals, the pay, Hunt again and Back to the
    /// farm). The hunt HUD underneath is hidden while a card shows.
    /// </summary>
    public sealed class HuntFlowView : MonoBehaviour
    {
        /// <summary>An optional goal: its star, its words and, on the result, a "New!" behind them.</summary>
        [Serializable]
        public struct GoalRow
        {
            public GameObject root;
            public Image star;
            public TMP_Text text;
            public TMP_Text fresh;
        }

        /// <summary>One figure of the result: a value over a word.</summary>
        [Serializable]
        public struct Figure
        {
            public GameObject root;
            public TMP_Text value, label;
        }

        [Header("Briefing")]
        [SerializeField] GameObject briefing;
        [SerializeField] TMP_Text briefingTitle;
        [SerializeField] TMP_Text briefingBody;
        [SerializeField] Image suspectIcon;
        [SerializeField] TMP_Text suspect;
        [Tooltip("Points where the wind blows, north up.")]
        [SerializeField] RectTransform windNeedle;
        [SerializeField] TMP_Text wind;
        [Tooltip("The three optional goals, a star each, earned ones filled (M3).")]
        [SerializeField] TMP_Text goalsTitle;
        [SerializeField] GoalRow[] briefingGoals = Array.Empty<GoalRow>();
        [SerializeField] Button startButton;
        [SerializeField] TMP_Text startLabel;
        [Tooltip("The gun taken on the hunt; with more than one, a tap opens the rack.")]
        [SerializeField] Button gunButton;
        [SerializeField] GunRackView gunRack;
        [SerializeField] Image gunPicture;
        [SerializeField] TMP_Text gunLabel;
        [SerializeField] TMP_Text gunChange;
        [Tooltip("The picture of a gun that has none of its own.")]
        [SerializeField] Sprite anyGun;
        [Tooltip("Hunt 6, part two: the trail camera's night photo beside the story, with its time under it.")]
        [SerializeField] RectTransform briefingPhotoFrame;
        [SerializeField] RawImage briefingPhoto;
        [SerializeField] TMP_Text briefingPhotoCaption;

        [Header("Result")]
        [SerializeField] GameObject result;
        [Tooltip("The card; it moves over for its tabs on a narrow screen, and fades in.")]
        [SerializeField] CanvasGroup resultCard;
        [SerializeField] TMP_Text resultTitle;
        [Tooltip("The three stars, left to right; they land one after another.")]
        [SerializeField] Image[] resultStars = Array.Empty<Image>();
        [Tooltip("In the stars' place on a hunt's first visit (the trap is set, the camera is up).")]
        [SerializeField] GameObject setPictures;
        [SerializeField] TMP_Text resultBody;
        [SerializeField] Figure[] figures = Array.Empty<Figure>();
        [Tooltip("Each optional goal, met or not, and the stars new this time (M3).")]
        [SerializeField] GoalRow[] resultGoals = Array.Empty<GoalRow>();
        [Header("The pay: coins and the material")]
        [SerializeField] RectTransform pay;
        [SerializeField] GameObject coinIcon;
        [SerializeField] TMP_Text coins;
        [SerializeField] Image materialIcon;
        [SerializeField] TMP_Text materials;
        [SerializeField] GameObject doubledTag;
        [Tooltip("In its place: no reward, or when a set trap's hunt opens.")]
        [SerializeField] TMP_Text payNote;
        [SerializeField] Sprite wood, iron, leather;
        [Tooltip("Hunter XP paid and the hunter level, with what a new level opens (M3), and the day's missions.")]
        [SerializeField] TMP_Text resultLevel;
        [SerializeField] Button againButton;
        [SerializeField] TMP_Text againLabel;
        [Tooltip("Back to the farm (the home screen).")]
        [SerializeField] Button farmButton;
        [SerializeField] TMP_Text farmLabel;

        [Tooltip("After a won hunt: leave the trail camera here (M4). Its label says when the photos come.")]
        [SerializeField] Button cameraButton;
        [SerializeField] TMP_Text cameraLabel;
        [Tooltip("A sign of the legend was found after this hunt (Gate C): the camera's counterpart on the card's left edge.")]
        [SerializeField] RectTransform clueTab;
        [SerializeField] TMP_Text clueLabel;
        [Tooltip("M5, in the same place beside the pay: an ad for the pay once more after a win, or for another go after a loss.")]
        [SerializeField] AdOfferButton doubleOffer, retryOffer;

        [Tooltip("Hunt HUD parts hidden while a card shows (sticks, buttons, panels).")]
        [SerializeField] GameObject[] hideWithCards;

        /// <summary>A star not earned, on parchment.</summary>
        static readonly Color NoStar = Color.Lerp(UiPalette.Parchment, UiPalette.Ink, 0.26f);

        const float FadeSeconds = 0.25f, FirstStar = 0.35f, StarEvery = 0.32f, StarSeconds = 0.3f, CountSeconds = 0.7f;

        HuntSession session;
        Texture2D photo;
        float? bodyRight, payRight, farmX, againX, startX, gunRight;
        bool leaving;
        float resultAt = -1f;     // the moment the result card opened; its show runs from there
        int starsWon, coinsPaid, coinsShown = -1;

        void Awake()
        {
            startButton.onClick.AddListener(() => { if (session) session.BeginHunt(); });
            againButton.onClick.AddListener(() => Leave(() => session.Restart()));
            farmButton.onClick.AddListener(() => Leave(() => session.ToFarm()));
            doubleOffer.Bind(AdPlacement.DoubleHunt, () => session && session.CanPayAgain, () => UiStrings.AdDoubleHunt.Text,
                             () => { if (session.PayAgain()) ShowPay(); });
            doubleOffer.ShownChanged += MakeRoom;
            retryOffer.Bind(AdPlacement.Retry, () => session && session.RetryFrom != null,
                            () => (session.Mode is WatchPost ? UiStrings.AdRetryWave : UiStrings.AdRetry).Text,
                            () => { leaving = true; session.Retry(); });
            retryOffer.ShownChanged += MakeRoom;
            gunButton.onClick.AddListener(() => gunRack.Open("briefing"));
            cameraButton.onClick.AddListener(LeaveCamera);
            briefing.SetActive(false);
            result.SetActive(false);
        }

        void OnEnable() => Guns.Taken += OnGunTaken;
        void OnDisable() => Guns.Taken -= OnGunTaken;

        // another gun from the rack: the slip shows it (its model comes into the hands behind the card)
        void OnGunTaken(Game.Weapons.WeaponDefinition gun)
        {
            if (briefing.activeSelf) ShowGun(gun);
        }

        void Update()
        {
            if (resultAt >= 0f) Play();
            if (session) return;
            session = HuntSession.Active;
            if (!session) return;
            session.StageChanged += Show;
            Show(session.Stage);
        }

        void OnDestroy()
        {
            if (session) session.StageChanged -= Show;
            if (photo) Destroy(photo);
        }

        void Show(HuntStage stage)
        {
            bool brief = stage == HuntStage.Briefing, done = stage == HuntStage.Result;
            briefing.SetActive(brief);
            result.SetActive(done);
            foreach (var g in hideWithCards) if (g) g.SetActive(!brief && !done);
            if (WeaponLoadout.Active) WeaponLoadout.Active.Holster(brief || done);
            if (brief) ShowBriefing();
            if (done) ShowResult();
        }

        static string N(int n) => n.ToString(CultureInfo.CurrentCulture);

        // ---------- the briefing ----------

        void ShowBriefing()
        {
            var hunt = session.Hunt;
            briefingTitle.text = hunt.title;
            briefingBody.text = session.Resumed != null ? ResumedText(session.Resumed) : hunt.briefing;
            suspectIcon.sprite = hunt.predatorIcon;
            suspectIcon.enabled = hunt.predatorIcon;
            suspect.text = UiStrings.BriefSuspect.Format(UiStrings.Species(hunt.predator));
            var air = Game.Core.Wind.WindSystem.Active;
            windNeedle.gameObject.SetActive(air);
            wind.text = air ? UiStrings.Wind(air.DirectionDegrees, air.Strength) : "";
            if (air) windNeedle.localRotation = Quaternion.Euler(0f, 0f, -air.DirectionDegrees);
            goalsTitle.text = hunt.goals != null && hunt.goals.Length > 0 ? UiStrings.BriefGoals.Text : "";
            ShowGoals(briefingGoals, hunt, SaveGame.Data.StarsMask(hunt.huntId), 0);
            startLabel.text = UiStrings.BriefStart.Text;
            var loadout = WeaponLoadout.Active;
            ShowGun(loadout && loadout.Current ? loadout.Current.definition : null);
            ShowPhoto();
        }

        // the briefing of a lost hunt taken up again says where it goes on
        string ResumedText(HuntCheckpoint from) => session.Mode is WatchPost post
            ? UiStrings.BriefResumedWave.Format(from.wave + 1, post.Waves) : UiStrings.BriefResumed.Text;

        /// <summary>One row per goal: a full star when met, a pale one when not; on the result, new ones are marked.</summary>
        static void ShowGoals(GoalRow[] rows, HuntDefinition hunt, int met, int fresh)
        {
            int n = hunt.goals != null ? Mathf.Min(hunt.goals.Length, HuntGoals.Max) : 0;
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].root.SetActive(i < n);
                if (i >= n) continue;
                rows[i].star.color = HuntGoals.Has(met, i) ? UiPalette.Amber : NoStar;
                rows[i].text.text = UiStrings.Goal(hunt.goals[i]);
                if (rows[i].fresh) rows[i].fresh.text = HuntGoals.Has(fresh, i) ? UiStrings.BoardNew.Text + "!" : "";
            }
        }

        /// <summary>The gun taken along, left of Start; with a single gun there is nothing to change.</summary>
        void ShowGun(Game.Weapons.WeaponDefinition gun)
        {
            gunButton.gameObject.SetActive(gun);
            var start = (RectTransform)startButton.transform;
            startX ??= start.anchoredPosition.x;
            start.anchoredPosition = new Vector2(gun ? startX.Value : 0f, start.anchoredPosition.y);
            if (!gun) return;
            bool choice = WeaponLoadout.Active && WeaponLoadout.Active.Choice;
            gunButton.interactable = choice;
            gunPicture.sprite = gun.picture ? gun.picture : anyGun;
            gunLabel.text = gun.displayName;
            gunChange.transform.parent.gameObject.SetActive(choice);
            gunChange.text = UiStrings.BriefGunChange.Text;
            var words = gunLabel.rectTransform;   // without "Change" the name has the rest of the slip
            gunRight ??= words.offsetMax.x;
            words.offsetMax = new Vector2(choice ? gunRight.Value : -20f, words.offsetMax.y);
        }

        // the camera's photo of the vixen on part two's briefing (hunt 6); the story narrows to make room for it
        void ShowPhoto()
        {
            string file = session.BriefingPhoto;
            if (!photo && !string.IsNullOrEmpty(file)) photo = TrailCam.LoadPhoto(file);
            bool show = photo;
            briefingPhotoFrame.gameObject.SetActive(show);
            if (show) briefingPhoto.texture = photo;
            briefingPhotoCaption.text = show ? session.Hunt.photoCaption : "";
            var body = briefingBody.rectTransform;
            bodyRight ??= body.offsetMax.x;
            body.offsetMax = new Vector2(show ? bodyRight.Value - briefingPhotoFrame.rect.width - 30f : bodyRight.Value, body.offsetMax.y);
        }

        // ---------- the result ----------

        void ShowResult()
        {
            var r = session.Report;
            bool set = r.outcome == HuntOutcome.Set;   // a trap and survey hunt's first visit (hunt 6): nothing is paid or played again
            resultTitle.text = session.ResultTitle;
            resultBody.text = session.ResultText;
            foreach (var s in resultStars) s.gameObject.SetActive(!set);
            setPictures.SetActive(set);
            ShowGoals(resultGoals, session.Hunt, r.goalsMet, r.goalsNew);
            if (set) foreach (var g in resultGoals) g.root.SetActive(false);
            ShowFigures(r, set);
            if (set)
            {
                pay.gameObject.SetActive(false);
                payNote.text = UiStrings.SurveyBack.Format(UiStrings.Duration(HuntSurveys.SecondsLeft(session.SurveyHunt)));
                resultLevel.text = MissionLine(r);
            }
            else
            {
                ShowPay();
                resultLevel.text = LevelText(r);
            }
            ShowExits(!set && !(r.daily && DailyHunt.WonToday));   // a won daily hunt is not played again that day
            if (set)
            {
                cameraButton.gameObject.SetActive(false);
                clueTab.gameObject.SetActive(false);
                FitTabs(false, false);
            }
            else ShowTabs();

            starsWon = set ? 0 : r.stars;
            resultAt = Time.unscaledTime;
            Play();
        }

        void ShowFigures(HuntReport r, bool set)
        {
            var list = new List<(string label, string value)>
            {
                (UiStrings.ResultTime.Text, $"{Mathf.FloorToInt(r.seconds / 60f)}:{Mathf.FloorToInt(r.seconds % 60f):00}")
            };
            var own = session.Mode && !set ? session.Mode.ResultStats(r) : null;
            if (own != null) list.AddRange(own);
            else
            {
                list.Add((UiStrings.ResultClues.Text, set ? N(r.cluesFound) : UiStrings.CountOf.Format(r.cluesFound, r.cluesTotal)));
                if (!set) list.Add((UiStrings.ResultShots.Text, N(r.shots)));
                if (r.shotDistance > 0f) list.Add((UiStrings.ResultDistance.Text, UiStrings.Metres.Format(Mathf.RoundToInt(r.shotDistance))));
            }
            for (int i = 0; i < figures.Length; i++)
            {
                bool has = i < list.Count;
                figures[i].root.SetActive(has);
                if (!has) continue;
                figures[i].label.text = list[i].label;
                figures[i].value.text = list[i].value;
            }
        }

        void ShowPay()
        {
            var r = session.Report;
            int times = r.doubled ? 2 : 1;
            bool paid = r.coins > 0;
            pay.gameObject.SetActive(paid);
            payNote.text = paid ? "" : UiStrings.ResultNoReward.Text;
            coinIcon.SetActive(paid);
            coinsPaid = r.coins * times;
            if (resultAt < 0f) CoinsText(coinsPaid);   // doubled later: straight to the new sum
            bool goods = paid && r.materials > 0;
            materialIcon.gameObject.SetActive(goods);
            materials.gameObject.SetActive(goods);
            if (goods)
            {
                materialIcon.sprite = r.material switch { Currency.Iron => iron, Currency.Leather => leather, _ => wood };
                materials.text = "+" + N(r.materials * times);
            }
            doubledTag.SetActive(r.doubled);
        }

        // side by side when both show; Back to the farm alone stands in the middle
        void ShowExits(bool again)
        {
            var home = (RectTransform)farmButton.transform;
            var more = (RectTransform)againButton.transform;
            farmX ??= home.anchoredPosition.x;
            againX ??= more.anchoredPosition.x;
            againButton.gameObject.SetActive(again);
            home.anchoredPosition = new Vector2(again ? farmX.Value : 0f, home.anchoredPosition.y);
            againLabel.text = UiStrings.ResultHuntAgain.Text;
            farmLabel.text = UiStrings.ResultToFarm.Text;
        }

        // the card fades in, its stars land one after another, the coins count up
        void Play()
        {
            float t = Time.unscaledTime - resultAt;
            resultCard.alpha = Mathf.Clamp01(t / FadeSeconds);
            for (int i = 0; i < resultStars.Length; i++)
            {
                bool won = i < starsWon;
                float k = won ? Mathf.Clamp01((t - FirstStar - i * StarEvery) / StarSeconds) : 0f;
                resultStars[i].color = k > 0f ? UiPalette.Amber : NoStar;
                // it drops from above the paper and settles with a small bounce
                float s = k <= 0f ? 1f : k < 0.6f ? Mathf.Lerp(1.9f, 0.88f, k / 0.6f) : Mathf.Lerp(0.88f, 1f, (k - 0.6f) / 0.4f);
                resultStars[i].rectTransform.localScale = new Vector3(s, s, 1f);
            }
            float left = 1f - Mathf.Clamp01((t - FirstStar) / CountSeconds);
            CoinsText(Mathf.RoundToInt(coinsPaid * (1f - left * left)));
            if (t > FirstStar + 3f * StarEvery + StarSeconds + CountSeconds) resultAt = -1f;
        }

        void CoinsText(int n)
        {
            if (n == coinsShown) return;
            coinsShown = n;
            coins.text = "+" + N(n);
        }

        // off the result card, one way or the other: an ad may show first (M5)
        void Leave(Action go)
        {
            if (!session || leaving || Ads.Ads.Showing) return;
            leaving = true;
            var r = session.Report;
            Ads.Ads.AtBreak(new HuntBreak { won = session.Won, tutorial = session.Hunt.guided && r.firstWin, rewardWatched = r.doubled }, go);
        }

        // the pay moves to the left of the offer beside it
        void MakeRoom()
        {
            var row = (RectTransform)pay.parent;
            payRight ??= row.offsetMax.x;
            var offer = doubleOffer.Shown ? doubleOffer : retryOffer.Shown ? retryOffer : null;
            float room = offer ? ((RectTransform)offer.transform).rect.width + 24f : 0f;
            row.offsetMax = new Vector2(payRight.Value - room, row.offsetMax.y);
        }

        static string MissionLine(HuntReport r) => r.dailyDone.Count == 1 ? UiStrings.DailyMissionDone.Format(UiStrings.Mission(r.dailyDone[0]))
            : r.dailyDone.Count > 1 ? UiStrings.DailyMissionsDone.Format(N(r.dailyDone.Count)) : "";

        /// <summary>The daily hunt's gems and streak, the hunter's points and level, and the day's missions: a line each.</summary>
        static string LevelText(HuntReport r)
        {
            string text = !r.daily ? "" : r.dailyPaid ? UiStrings.DailyResult.Format(r.dailyGems, r.streakDay)
                        : DailyHunt.WonToday ? UiStrings.DailyResultPaid.Text : "";
            foreach (var line in new[] { LevelLine(r), MissionLine(r) })
                if (line.Length > 0) text += (text.Length > 0 ? "\n" : "") + line;
            return text;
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
            var opened = Progression.UnlocksBetween(UnlockTrack.Hunter, r.levelBefore, r.levelAfter);
            if (opened.Count > 0) line += "\n" + UiStrings.LevelUnlocked.Format(string.Join(", ", opened.ConvertAll(u => u.title)));
            else if (Progression.NextUnlock(UnlockTrack.Hunter, r.levelAfter, out var next))
                line += "\n" + UiStrings.LevelNext.Format(next.title, next.level);   // a level that opens nothing says what the next one brings
            return line;
        }

        // ---------- the tabs on the result card's sides ----------

        // The photos are taken on the spot: a few frames' work, once.
        void LeaveCamera()
        {
            var shooter = TrailCamShooter.Active;
            bool left = shooter && session && shooter.Leave(session);
            cameraLabel.text = left ? UiStrings.CamLeft.Format(Mathf.RoundToInt(TrailCam.Config.hoursToPhotos)) : UiStrings.CamFailed.Text;
            cameraButton.interactable = false;
        }

        void ShowTabs()
        {
            bool clue = session.Report.legendClue;
            clueTab.gameObject.SetActive(clue);
            clueLabel.text = UiStrings.LegendResult.Text;
            var shooter = TrailCamShooter.Active;
            bool can = shooter && shooter.CanLeave(session);
            cameraButton.gameObject.SetActive(can);
            cameraButton.interactable = can;
            cameraLabel.text = UiStrings.CamLeave.Text;
            FitTabs(clue, can);
        }

        /// <summary>What stays free at each side of the screen beside the result card.</summary>
        const float EdgeRoom = 20f;

        // The tabs hang off the card's sides: the legend's sign on the left, the camera on the right. Where the screen is too
        // narrow for them (4:3) the card moves over to the other side, everything a little smaller if that is not enough.
        void FitTabs(bool left, bool right)
        {
            var card = (RectTransform)resultCard.transform;
            float room = ((RectTransform)card.parent).rect.width * 0.5f - EdgeRoom;   // from the screen's middle to a side
            float half = card.rect.width * 0.5f;
            float toLeft = half + (left ? Beside(clueTab) : 0f), toRight = half + (right ? Beside((RectTransform)cameraButton.transform) : 0f);
            float scale = Mathf.Min(1f, 2f * room / (toLeft + toRight));
            card.localScale = new Vector3(scale, scale, 1f);
            card.anchoredPosition = new Vector2(Mathf.Clamp(0f, toLeft * scale - room, room - toRight * scale), card.anchoredPosition.y);
        }

        /// <summary>How far a tab reaches beyond the card.</summary>
        static float Beside(RectTransform tab) => Mathf.Abs(tab.anchoredPosition.x) + tab.rect.width;
    }
}
