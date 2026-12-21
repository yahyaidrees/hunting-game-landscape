using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Analytics;
using Game.Core.Settings;
using Game.Farm;
using Game.Save;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.Notifications.Android;
#endif

namespace Game.UI
{
    /// <summary>How turning farm alerts on ended.</summary>
    public enum NotifyPermission { Allowed, Denied, Blocked }

    /// <summary>
    /// Phone notifications in the running game (M4; decision 8: scheduled on the phone, no server; owner, 2026-12-16:
    /// raids and full storage, quiet 22:00 to 08:00, asked for by a farm card after the first win). They are planned
    /// when the game goes to the background (or quits) from the farm's own timers, and all cancelled when the player
    /// comes back: nothing pops up while they play. Rules in <see cref="NotifyRules"/>; values are remote-tunable.
    /// In the editor nothing is sent: what would be is logged as [notify] lines.
    /// </summary>
    public static class PhoneNotifications
    {
        public const string ChannelId = "farm";
        /// <summary>The small icon's id in Project Settings > Mobile Notifications (a white wolf head).</summary>
        public const string SmallIcon = "icon_wolf";

        public static int MaxPerDay => Mathf.Max(0, Mathf.RoundToInt(RemoteTuning.GetFloat("notify_max_per_day", 2f)));
        public static int QuietStart => Mathf.RoundToInt(RemoteTuning.GetFloat("notify_quiet_start", 22f));
        public static int QuietEnd => Mathf.RoundToInt(RemoteTuning.GetFloat("notify_quiet_end", 8f));
        public static float AskAgainDays => RemoteTuning.GetFloat("notify_ask_again_days", 3f);

        /// <summary>For tests: the clock (Unix seconds); null: the save's.</summary>
        public static Func<long> ClockOverride;
        /// <summary>The last plan made on leaving (for tests and the editor log).</summary>
        public static IReadOnlyList<Notice> LastPlan => lastPlan;

        static Host host;
        static readonly List<Notice> lastPlan = new List<Notice>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            host = null; ClockOverride = null; lastPlan.Clear();
#if UNITY_ANDROID && !UNITY_EDITOR
            channelReady = false; lastOpenedId = -1;
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (host) return;
            var go = new GameObject("[PhoneNotifications]");
            UnityEngine.Object.DontDestroyOnLoad(go);
            host = go.AddComponent<Host>();
            Back();
        }

        static long Now => ClockOverride != null ? ClockOverride() : SaveGame.Now;
        static TimeSpan Offset => TimeZoneInfo.Local.GetUtcOffset(DateTime.Now);

        // ---------- on or off ----------

        /// <summary>The phone lets the game post notifications (the editor: always).</summary>
        public static bool PermissionAllowed
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return AndroidNotificationCenter.UserPermissionToPost == PermissionStatus.Allowed;
#else
                return true;
#endif
            }
        }

        /// <summary>Farm alerts are on: the player said yes and the phone allows them.</summary>
        public static bool On => GameSettings.Notifications && PermissionAllowed;

        /// <summary>
        /// Turns farm alerts on: asks the phone (Android 13 and later show their dialog; older ones allow at once).
        /// <paramref name="openPhoneSettings"/>: when the phone will not ask again, open its notification settings
        /// (from the Settings switch; never from the farm card).
        /// </summary>
        public static void TurnOn(string from, bool openPhoneSettings, Action<NotifyPermission> done = null)
        {
            Begin();
            host.StartCoroutine(Ask(from, openPhoneSettings, done));
        }

        public static void TurnOff(string from)
        {
            GameSettings.Notifications = false;
            CancelAll();
            AnalyticsEvents.Log("notify_off", ("from", from));
        }

        static IEnumerator Ask(string from, bool openPhoneSettings, Action<NotifyPermission> done)
        {
            var result = NotifyPermission.Allowed;
#if UNITY_ANDROID && !UNITY_EDITOR
            var request = new PermissionRequest();
            bool shown = request.Status == PermissionStatus.RequestPending;
            while (request.Status == PermissionStatus.RequestPending) yield return null;
            result = request.Status == PermissionStatus.Allowed ? NotifyPermission.Allowed
                   : shown ? NotifyPermission.Denied : NotifyPermission.Blocked;
            if (result == NotifyPermission.Blocked && openPhoneSettings) AndroidNotificationCenter.OpenNotificationSettings();
#else
            yield return null;
            Debug.Log($"[notify] permission asked ({from}): allowed in the editor");
#endif
            GameSettings.Notifications = result == NotifyPermission.Allowed;
            AnalyticsEvents.Log("notify_permission", ("from", from), ("result", result.ToString()));
            done?.Invoke(result);
        }

        // ---------- the farm card ----------

        /// <summary>The farm card should ask now (see <see cref="NotifyRules.ShouldAsk"/>).</summary>
        public static bool ShouldAsk
        {
            get
            {
                var s = SaveGame.Data;
                return NotifyRules.ShouldAsk(s.notify, GameSettings.Notifications, s.huntsDone.Count, s.farm.lastHuntWonUtc, Now, AskAgainDays);
            }
        }

        /// <summary>The farm card is shown.</summary>
        public static void Asked()
        {
            NotifyRules.Asked(SaveGame.Data.notify, Now);
            SaveGame.Save();
            AnalyticsEvents.Log("notify_ask_shown", ("ask", SaveGame.Data.notify.asks));
        }

        /// <summary>The farm card's answer: yes asks the phone next.</summary>
        public static void Answer(bool yes, Action<NotifyPermission> done)
        {
            AnalyticsEvents.Log("notify_ask_answer", ("ask", SaveGame.Data.notify.asks), ("answer", yes ? "yes" : "not_now"));
            if (yes) TurnOn("farm_card", false, done);
        }

        // ---------- leaving and coming back ----------

        /// <summary>What is due while the player is away: the next raid, and the storage filling up.</summary>
        public static List<Notice> Upcoming(long now)
        {
            var list = new List<Notice>();
            var f = SaveGame.Data.farm;
            if (f == null || !f.started) return list;
            var t = Game.Farm.Farm.Tuning;
            long raid = FarmRules.RaidStartUtc(f, t);
            if (raid > now) list.Add(new Notice(NoticeKind.Raid, raid));
            var c = Game.Farm.Farm.Catalog;   // known once the farm was opened this run
            if (c)
            {
                long full = FarmRules.StorageFullUtc(f, c, t, now);
                if (full > now) list.Add(new Notice(NoticeKind.StorageFull, full));
            }
            return list;
        }

        /// <summary>Leaving the game: plan what is due and hand it to the phone.</summary>
        public static void Away()
        {
            long now = Now;
            var d = SaveGame.Data.notify;
            CancelAll();
            lastPlan.Clear();
            d.plannedUtc.Clear();
            if (!On) { SaveGame.Save(); return; }
            var plan = NotifyRules.Plan(Upcoming(now), d.sentUtc, now, Offset, QuietStart, QuietEnd, MaxPerDay);
            foreach (var n in plan)
            {
                Send(n);
                d.plannedUtc.Add(n.atUtc);
                lastPlan.Add(n);
            }
            SaveGame.Save();
            if (plan.Count > 0)
                AnalyticsEvents.Log("notify_scheduled", ("count", plan.Count), ("first", plan[0].kind.ToString()),
                                    ("hours", Mathf.RoundToInt((plan[0].atUtc - now) / 3600f)));
        }

        /// <summary>Back in the game: what was sent counts toward the cap, the rest is cancelled.</summary>
        public static void Back()
        {
            NotifyRules.Returned(SaveGame.Data.notify, Now);
            CancelAll();
#if UNITY_ANDROID && !UNITY_EDITOR
            var opened = AndroidNotificationCenter.GetLastNotificationIntent();
            if (opened != null && opened.Id != lastOpenedId)
            {
                lastOpenedId = opened.Id;
                AnalyticsEvents.Log("notify_opened", ("kind", opened.Notification.IntentData ?? ""));
            }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static int lastOpenedId = -1;
#endif

        public static (string title, string text) Texts(NoticeKind kind)
        {
            var f = SaveGame.Data.farm;
            var c = Game.Farm.Farm.Catalog;
            var t = Game.Farm.Farm.Tuning;
            switch (kind)
            {
                case NoticeKind.Raid:
                    int loss = c ? Mathf.RoundToInt((float)(FarmRules.RaidLossAt(f, c, t, FarmRules.RaidStartUtc(f, t)) * 100)) : 0;
                    return (UiStrings.FarmRaidAlert.Text, loss > 0 ? UiStrings.NotifyRaid.Format(loss) : UiStrings.NotifyRaidNoLoss.Text);
                default:
                    int coins = c ? (int)Math.Floor(FarmRules.Capacity(f, c, t)) : 0;
                    return (UiStrings.NotifyFullTitle.Text, UiStrings.NotifyFull.Format(coins.ToString("N0", CultureInfo.CurrentCulture)));
            }
        }

        static void Send(Notice n)
        {
            var (title, text) = Texts(n.kind);
            var when = DateTimeOffset.FromUnixTimeSeconds(n.atUtc).LocalDateTime;
#if UNITY_ANDROID && !UNITY_EDITOR
            EnsureChannel();
            var note = new AndroidNotification(title, text, when)
            {
                SmallIcon = SmallIcon,
                IntentData = n.kind.ToString(),
                ShouldAutoCancel = true,
            };
            AndroidNotificationCenter.SendNotification(note, ChannelId);
#else
            Debug.Log($"[notify] would send at {when:yyyy-MM-dd HH:mm} ({n.kind}): {title} / {text}");
#endif
        }

        static void CancelAll()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!AndroidNotificationCenter.Initialize()) return;
            AndroidNotificationCenter.CancelAllScheduledNotifications();
            AndroidNotificationCenter.CancelAllDisplayedNotifications();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static bool channelReady;

        static void EnsureChannel()
        {
            if (channelReady) return;
            channelReady = true;
            AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(
                ChannelId, UiStrings.NotifyChannel.Text, UiStrings.NotifyChannelInfo.Text, Importance.Default));
        }
#endif

        /// <summary>Hears the game going to the background and coming back.</summary>
        sealed class Host : MonoBehaviour
        {
            bool away;

            void OnApplicationPause(bool paused) => Switch(paused);
            void OnApplicationQuit() => Switch(true);

            void Switch(bool leaving)
            {
                if (leaving == away) return;
                away = leaving;
                if (leaving) Away(); else Back();
            }
        }
    }
}
