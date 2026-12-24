using System.Collections.Generic;
using Game.Core.Analytics;
using Game.Core.Audio;
using Game.Economy;
using Game.Store;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// The hunter pass on the farm (Phase 2 plan, M5): the step the player is on, the way to the next and the season's
    /// time left; the steps side by side, everyone's rewards above the rail and premium's below; under them "Take all"
    /// and premium at Google Play's own price. It pays through <see cref="HunterPass"/> and sells through <see cref="Shop"/>.
    /// </summary>
    public sealed class PassPanel : MonoBehaviour
    {
        [SerializeField] KitPanel panel;
        [SerializeField] TMP_Text title;
        [Header("Where the player is")]
        [SerializeField] TMP_Text step;
        [SerializeField] TMP_Text points;
        [SerializeField] RectTransform pointsFill;
        [SerializeField] TMP_Text timeLeft;
        [SerializeField] TMP_Text how;
        [Header("The steps")]
        [SerializeField] ScrollRect scroll;
        [Tooltip("Copied for each step when the panel first opens.")]
        [SerializeField] PassStepColumn template;
        [Tooltip("From one step to the next.")]
        [SerializeField] float pitch = 176f;
        [SerializeField] TMP_Text freeLabel, premiumLabel;
        [SerializeField] GameObject premiumLock;
        [Header("Under them")]
        [SerializeField] Button takeAll;
        [SerializeField] TMP_Text takeAllLabel;
        [Tooltip("In its place while nothing is waiting.")]
        [SerializeField] TMP_Text nothing;
        [SerializeField] TMP_Text offerTitle, offerNote;
        [SerializeField] Button buy;
        [SerializeField] TMP_Text price;
        [Tooltip("In the price's place once premium is bought.")]
        [SerializeField] GameObject bought;
        [SerializeField] FarmToast toast;
        [Tooltip("The season is over: the rewards that were still waiting.")]
        [SerializeField] StoreThanks overCard;
        [SerializeField] GoodsPictures pictures;
        [SerializeField] SoundCue takeCue;

        readonly List<PassStepColumn> columns = new List<PassStepColumn>();
        float nextTick;
        int shownSeason;

        public bool IsOpen => panel && panel.IsOpen;
        /// <summary>The panel's own message strip (the farm's is behind it).</summary>
        public FarmToast Toast => toast;

        void Awake()
        {
            takeAll.onClick.AddListener(TakeAll);
            buy.onClick.AddListener(() => Shop.Buy(StoreConfig.HunterPass));
        }

        void OnEnable() { HunterPass.Changed += Show; Shop.Changed += Show; }
        void OnDisable() { HunterPass.Changed -= Show; Shop.Changed -= Show; }

        /// <param name="from">What was tapped (analytics).</param>
        public void Open(string from)
        {
            if (!HunterPass.Open) return;
            // a finger on a dense screen moves a few pixels in a tap: that is not a drag of the steps yet
            var events = EventSystem.current;
            if (events) events.pixelDragThreshold = Mathf.Max(events.pixelDragThreshold, Mathf.RoundToInt(Screen.dpi / 160f * 12f));
            panel.Open();
            Shop.Retry();
            shownSeason = 0;
            Show();
            AnalyticsEvents.Log("pass_open", ("from", from), ("season", HunterPass.Number), ("step", HunterPass.Reached), ("waiting", HunterPass.Waiting),
                                ("premium", HunterPass.Premium), ("days_left", (int)(HunterPass.SecondsLeft / 86400)));
        }

        public void Close() => panel.Close();

        void Update()
        {
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            if (HunterPass.Open) ShowProgress();   // the time left
        }

        void Show()
        {
            if (!gameObject.activeInHierarchy) return;
            if (!HunterPass.Open) { Close(); return; }   // the season ended while it was open, and no new one began
            title.text = UiStrings.PassTitleSeason.Format(HunterPass.Number);
            ShowProgress();
            ShowSteps();
            ShowOffer();
            if (shownSeason == HunterPass.Number) return;
            shownSeason = HunterPass.Number;
            ScrollToCurrent();
        }

        void ShowProgress()
        {
            int steps = HunterPass.Steps, reached = HunterPass.Reached;
            var (have, need) = HunterPass.Progress;
            step.text = UiStrings.PassStep.Format(reached, steps);
            points.text = reached >= steps ? UiStrings.PassAllReached.Text : UiStrings.PassToNext.Format(have, need);
            pointsFill.anchorMax = new Vector2(Mathf.Max(0.02f, have / (float)Mathf.Max(1, need)), 1f);
            timeLeft.text = UiStrings.StoreEnds.Format(UiStrings.LongDuration(HunterPass.SecondsLeft));
            how.text = UiStrings.PassHow.Format(HunterPass.HuntPoints(0, false), HunterPass.StarPoints, HunterPass.MissionPoints(MissionTier.Easy),
                                                HunterPass.MissionPoints(MissionTier.Hard), HunterPass.DailyHuntPoints);
        }

        void ShowSteps()
        {
            int steps = HunterPass.Steps, reached = HunterPass.Reached;
            var (have, need) = HunterPass.Progress;
            freeLabel.text = UiStrings.PassFree.Text;
            premiumLabel.text = UiStrings.PassPremium.Text;
            premiumLock.SetActive(!HunterPass.Premium);
            while (columns.Count < steps)
            {
                var c = Instantiate(template, scroll.content);
                var r = (RectTransform)c.transform;
                r.anchoredPosition += new Vector2(columns.Count * pitch, 0f);
                c.gameObject.SetActive(true);
                c.Tapped += Tap;
                columns.Add(c);
            }
            // the template stands where the first step does: as much room is left after the last
            var first = (RectTransform)template.transform;
            scroll.content.sizeDelta = new Vector2(2f * first.anchoredPosition.x + first.rect.width + (steps - 1) * pitch, scroll.content.sizeDelta.y);
            for (int i = 0; i < columns.Count; i++)
            {
                columns[i].gameObject.SetActive(i < steps);
                if (i >= steps) continue;
                float toNext = i < reached - 1 ? 1f : i == reached - 1 ? have / (float)Mathf.Max(1, need) : 0f;
                columns[i].Show(i, i < reached, toNext, i == steps - 1);
                ShowReward(columns[i].Free, i, false);
                ShowReward(columns[i].Premium, i, true);
            }
        }

        void ShowReward(PassRewardTile tile, int i, bool premium)
        {
            string text = pictures.Tile(HunterPass.RewardAt(i, premium), out var picture);
            tile.Show(picture, text, HunterPass.Taken(i, premium) ? PassRewardTile.State.Taken
                                   : HunterPass.CanTake(i, premium) ? PassRewardTile.State.Ready
                                   : premium && !HunterPass.Premium ? PassRewardTile.State.NeedsPremium : PassRewardTile.State.Later);
        }

        void ShowOffer()
        {
            int waiting = HunterPass.Waiting;
            takeAll.gameObject.SetActive(waiting > 0);
            takeAllLabel.text = UiStrings.PassTakeAll.Format(waiting);
            nothing.gameObject.SetActive(waiting == 0);
            nothing.text = HunterPass.Reached >= HunterPass.Steps ? UiStrings.PassAllTaken.Text : UiStrings.PassNothing.Text;

            bool have = HunterPass.Premium;
            offerTitle.text = (have ? UiStrings.PassHavePremium : UiStrings.PassOffer).Text;
            bool waits = Shop.Waits(StoreConfig.HunterPass);
            offerNote.text = have ? UiStrings.PassHavePremiumNote.Text : waits ? UiStrings.StorePending.Text : UiStrings.PassOfferNote.Text;
            bought.SetActive(have);
            buy.gameObject.SetActive(!have);
            buy.interactable = Shop.CanBuy(StoreConfig.HunterPass);
            price.text = Shop.Buying == StoreConfig.HunterPass ? UiStrings.StoreBuying.Text : waits ? UiStrings.StoreWaiting.Text
                       : MoneyLabel.Fit(Shop.PriceText(StoreConfig.HunterPass), Shop.PlainPrice(StoreConfig.HunterPass), price.font) ?? UiStrings.StoreNoPrice.Text;
        }

        /// <summary>Puts the first reward that is waiting, or the player's step, a little left of the middle.</summary>
        void ScrollToCurrent()
        {
            int at = Mathf.Max(0, HunterPass.Reached - 1);
            for (int i = 0; i < HunterPass.Steps; i++)
                if (HunterPass.CanTake(i, false) || HunterPass.CanTake(i, true)) { at = i; break; }
            Canvas.ForceUpdateCanvases();   // the viewport's size, when the panel has only just opened
            float room = scroll.viewport.rect.width, most = Mathf.Max(0f, scroll.content.rect.width - room);
            scroll.StopMovement();
            scroll.content.anchoredPosition = new Vector2(-Mathf.Clamp((at + 0.5f) * pitch - room * 0.35f, 0f, most), scroll.content.anchoredPosition.y);
        }

        // ---------- taking ----------

        void Tap(int i, bool premium)
        {
            if (HunterPass.Take(i, premium, out var got))
            {
                Took(new List<Goods> { got });
                (premium ? columns[i].Premium : columns[i].Free).Pop();
            }
            else if (HunterPass.Taken(i, premium)) { }
            else if (premium && !HunterPass.Premium) toast.Show(UiStrings.PassNeedsPremium.Text);
            else toast.Show(UiStrings.PassPointsTo.Format(GoodsPictures.N(HunterPass.PointsTo(i))));
        }

        void TakeAll()
        {
            var got = HunterPass.TakeAll();
            if (got.Count > 0) Took(got);
        }

        void Took(List<Goods> got)
        {
            if (takeCue) AudioService.Play(takeCue, Vector3.zero);
            toast.Show(GoodsPictures.Got(pictures.Sum(got, out _)));
        }

        /// <summary>A season is over: a card with the rewards that were still waiting in it. The farm calls it.</summary>
        public void TellOver(PassNews news)
        {
            var what = pictures.Sum(news.paid, out var icons);
            overCard.Open(UiStrings.PassOverTitle.Format(news.ended), UiStrings.PassOverBody.Format(news.endedStep), pictures.Of(StoreConfig.HunterPass), what, icons);
        }
    }
}
