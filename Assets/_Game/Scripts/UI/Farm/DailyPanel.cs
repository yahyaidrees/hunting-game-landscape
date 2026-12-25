using Game.Ads;
using Game.Core.Analytics;
using Game.Core.Audio;
using Game.Economy;
using Game.Save;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// The daily panel on the farm (Phase 2 plan, M4): the free daily chest on the left, the day's three missions
    /// on the right (one easy, one medium, one hard), the bonus for finishing all three, and when the next ones come.
    /// Everything it pays goes through <see cref="Daily"/>.
    /// </summary>
    public sealed class DailyPanel : MonoBehaviour
    {
        [SerializeField] KitPanel panel;
        [SerializeField] TMP_Text title;

        [Header("The chest")]
        [SerializeField] TMP_Text chestTitle;
        [SerializeField] TMP_Text chestNote;
        [SerializeField] RectTransform chestPicture;
        [SerializeField] Image chestImage;
        [SerializeField] Sprite chestClosed, chestOpen;
        [SerializeField] Button chestButton;
        [SerializeField] TMP_Text chestLabel;
        [Tooltip("In the button's place once the chest is open: another one, for an ad (M5).")]
        [SerializeField] AdOfferButton anotherOffer;

        [Header("The missions")]
        [SerializeField] MissionRow[] rows;
        [Tooltip("An icon for each MissionKind, in its order.")]
        [SerializeField] Sprite[] kindIcons;
        [SerializeField] Sprite woodIcon, ironIcon, leatherIcon;

        [Header("Bonus and the next day")]
        [SerializeField] TMP_Text bonusText;
        [SerializeField] Button bonusButton;
        [SerializeField] TMP_Text bonusLabel;
        [SerializeField] TMP_Text newIn;
        [Tooltip("What the chest or a mission paid, on the panel itself (the farm's toast is behind it).")]
        [SerializeField] FarmToast toast;
        [SerializeField] SoundCue takeCue;

        public bool IsOpen => panel && panel.IsOpen;

        float nextTick, punch;

        void Awake()
        {
            chestButton.onClick.AddListener(OpenChest);
            bonusButton.onClick.AddListener(TakeBonus);
            foreach (var r in rows) r.Claim += ClaimRow;
            anotherOffer.Bind(AdPlacement.SecondChest, () => !Daily.ChestReady, () => UiStrings.AdSecondChest.Text,
                              () => Got(Daily.OpenExtraChest()), toast.Show);
        }

        void OnEnable() => Daily.Changed += Show;
        void OnDisable() => Daily.Changed -= Show;

        public void Open()
        {
            panel.Open();
            Show();
            AnalyticsEvents.Log("daily_open", ("finished", Daily.Finished), ("chest_ready", Daily.ChestReady), ("waiting", Daily.Waiting));
        }

        public void Close() => panel.Close();

        void Update()
        {
            // the chest's little jump when it opens
            if (punch > 0f)
            {
                punch = Mathf.Max(0f, punch - Time.unscaledDeltaTime * 2.5f);
                float s = 1f + 0.18f * Mathf.Sin(punch * Mathf.PI) * punch;
                chestPicture.localScale = new Vector3(s, s, 1f);
            }
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            Show();   // the timers, and a new day at midnight with the panel open
        }

        void Show()
        {
            if (!gameObject.activeInHierarchy) return;
            title.text = UiStrings.DailyTitle.Text;

            bool chest = Daily.ChestReady;
            chestTitle.text = UiStrings.DailyChestTitle.Text;
            chestImage.sprite = chest ? chestClosed : chestOpen;
            chestNote.text = chest ? UiStrings.DailyChestReady.Text : UiStrings.DailyChestNext.Format(UiStrings.Duration(Daily.SecondsToNewDay));
            chestButton.gameObject.SetActive(chest);
            chestLabel.text = UiStrings.DailyChestOpen.Text;
            anotherOffer.Look();

            var missions = Daily.Missions;
            for (int i = 0; i < rows.Length; i++)
            {
                if (i >= missions.Count || !Daily.TryDef(missions[i], out var def)) { rows[i].Hide(); continue; }
                int k = (int)def.kind;
                rows[i].Show(i, def, missions[i], kindIcons != null && k < kindIcons.Length ? kindIcons[k] : null, MaterialIcon(def.material),
                             HunterPass.MissionPoints(def.tier));
            }

            bool ready = Daily.BonusReady;
            bonusButton.gameObject.SetActive(ready);
            bonusLabel.text = UiStrings.DailyBonusTake.Text;
            bonusText.text = Daily.BonusTaken ? UiStrings.DailyBonusTaken.Text : UiStrings.DailyBonus.Format(Daily.BonusGems);
            newIn.text = UiStrings.DailyNewIn.Format(UiStrings.Duration(Daily.SecondsToNewDay));
        }

        Sprite MaterialIcon(Currency c) => c switch
        {
            Currency.Wood => woodIcon,
            Currency.Iron => ironIcon,
            Currency.Leather => leatherIcon,
            _ => null,
        };

        void OpenChest()
        {
            if (Daily.OpenChest(out var reward)) Got(reward);
        }

        void Got(DailyReward reward)
        {
            punch = 1f;
            Tell(UiStrings.Reward(reward));
        }

        void ClaimRow(MissionRow row)
        {
            if (!Daily.Claim(row.Index, out var def)) return;
            string paid = UiStrings.Reward(new DailyReward { coins = def.coins, material = def.material, materials = def.materials });
            int points = HunterPass.MissionPoints(def.tier);
            if (points > 0) paid += ", " + UiStrings.PassPoints.Format(points);   // the hunter pass (M5)
            Tell(paid);
        }

        void TakeBonus()
        {
            if (Daily.TakeBonus(out var reward)) Tell(UiStrings.Reward(reward));
        }

        void Tell(string paid)
        {
            if (takeCue) AudioService.Play(takeCue, Vector3.zero);
            toast.Show(UiStrings.DailyGot.Format(paid));
        }
    }
}
