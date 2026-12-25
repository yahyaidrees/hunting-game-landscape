using System.Collections.Generic;
using System.Globalization;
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
    /// The login ladder on the farm (Phase 2 plan, M4): seven day cards (the seventh, larger, shows the week's big
    /// reward: the bolt-action rifle in the first week), the Take button when today's reward is ready, otherwise the
    /// time to the next one, and a line saying a missed day only pauses the ladder. It pays through <see cref="Login"/>.
    /// </summary>
    public sealed class LoginPanel : MonoBehaviour
    {
        [SerializeField] KitPanel panel;
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text intro;
        [Tooltip("Days 1 to 7 (the last is the big one).")]
        [SerializeField] LoginDayCard[] days;
        [SerializeField] TMP_Text bigTitle;
        [SerializeField] Button takeButton;
        [SerializeField] TMP_Text takeLabel;
        [SerializeField] TMP_Text next;
        [SerializeField] FarmToast toast;
        [SerializeField] SoundCue takeCue;

        [Header("Pictures")]
        [SerializeField] Sprite coinIcon, gemIcon, woodIcon, ironIcon, leatherIcon;
        [Tooltip("Item pictures by item id (the rifle).")]
        [SerializeField] string[] itemIds;
        [SerializeField] Sprite[] itemPictures;

        public bool IsOpen => panel && panel.IsOpen;

        float nextTick;

        void Awake() => takeButton.onClick.AddListener(Take);
        void OnEnable() => Login.Changed += Show;
        void OnDisable() => Login.Changed -= Show;

        public void Open(bool automatic)
        {
            panel.Open();
            Show();
            Login.View(out int week, out int taken);
            AnalyticsEvents.Log("login_open", ("automatic", automatic), ("ready", Login.Ready), ("week", week + 1), ("taken", taken));
        }

        public void Close() => panel.Close();

        void Update()
        {
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            Show();   // the timer, and a new day at midnight with the panel open
        }

        void Show()
        {
            if (!gameObject.activeInHierarchy) return;
            title.text = UiStrings.LoginTitle.Text;
            intro.text = UiStrings.LoginIntro.Text;

            bool ready = Login.Ready;
            Login.View(out int week, out int taken);
            for (int i = 0; i < days.Length; i++)
            {
                bool done = i < taken;
                var r = Login.RewardAt(week, i, done);
                var state = done ? LoginDayCard.State.Taken : (ready && i == taken ? LoginDayCard.State.Today : LoginDayCard.State.Later);
                days[i].Show(UiStrings.LoginDay.Format(i + 1), Picture(r), Amounts(r, i == days.Length - 1), state);
                if (i == days.Length - 1 && bigTitle) bigTitle.text = r.HasItem ? r.itemTitle : UiStrings.LoginBigReward.Text;
            }

            takeButton.gameObject.SetActive(ready);
            takeLabel.text = UiStrings.LoginTake.Text;
            next.gameObject.SetActive(!ready);
            next.text = Login.Started ? UiStrings.LoginNext.Format(UiStrings.Duration(Daily.SecondsToNewDay)) : "";
        }

        Sprite Picture(LoginReward r)
        {
            if (r.HasItem && itemIds != null)
                for (int i = 0; i < itemIds.Length && i < itemPictures.Length; i++)
                    if (itemIds[i] == r.itemId) return itemPictures[i];
            if (r.gems > 0) return gemIcon;
            if (r.coins > 0) return coinIcon;
            return r.materials > 0 ? MaterialIcon(r.material) : null;
        }

        Sprite MaterialIcon(Currency c) => c switch
        {
            Currency.Wood => woodIcon,
            Currency.Iron => ironIcon,
            Currency.Leather => leatherIcon,
            _ => null,
        };

        /// <summary>"150 coins" and "2 iron" on their own lines; the item's name is the big card's title, not here.</summary>
        static string Amounts(LoginReward r, bool big)
        {
            var lines = new List<string>();
            if (r.coins > 0) lines.Add(UiStrings.DailyAmountCoins.Format(r.coins.ToString("N0", CultureInfo.CurrentCulture)));
            if (r.materials > 0) lines.Add(UiStrings.DailyAmountMaterial.Format(r.materials.ToString("N0", CultureInfo.CurrentCulture), EconomyValues.Name(r.material)));
            if (r.gems > 0) lines.Add(UiStrings.DailyAmountGems.Format(r.gems.ToString("N0", CultureInfo.CurrentCulture)));
            if (r.HasItem && !big) lines.Add(r.itemTitle);
            return string.Join(big ? "  ·  " : "\n", lines);
        }

        void Take()
        {
            if (!Login.Claim(out var reward, out int step)) return;
            if (takeCue) AudioService.Play(takeCue, Vector3.zero);
            var parts = new List<string>();
            if (reward.HasItem) parts.Add(reward.itemTitle);
            string amounts = Amounts(reward, true);
            if (amounts.Length > 0) parts.Add(amounts.Replace("  ·  ", ", "));
            toast.Show(UiStrings.DailyGot.Format(string.Join(", ", parts)));
        }
    }
}
