using System;
using Game.Core.Analytics;
using Game.Economy;
using Game.Save;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// The rules of a trap and survey hunt (M4, hunt 6 "The vixen"; owner, 2026-12-16): the first visit sets the cage
    /// trap and the trail camera; the hunt itself opens a few hours later (real time), or at once for gems. Pure, on
    /// the save's data and a clock, so the edit-mode tests can run it.
    /// </summary>
    public static class HuntSurveyRules
    {
        public static HuntSurveyData Find(SaveData save, string huntId)
        {
            if (save?.surveys == null || string.IsNullOrEmpty(huntId)) return null;
            foreach (var s in save.surveys) if (s != null && s.huntId == huntId) return s;
            return null;
        }

        /// <summary>The trap and the camera are out (the first part is done).</summary>
        public static bool IsSet(SaveData save, string huntId)
        {
            var s = Find(save, huntId);
            return s != null && s.setUtc > 0;
        }

        /// <summary>Marks the first part done now, with the camera's photo file (may be empty).</summary>
        public static void Set(SaveData save, string huntId, long now, string photo)
        {
            if (save == null || string.IsNullOrEmpty(huntId)) return;
            save.surveys ??= new System.Collections.Generic.List<HuntSurveyData>();
            var s = Find(save, huntId);
            if (s == null) save.surveys.Add(s = new HuntSurveyData { huntId = huntId });
            s.setUtc = Math.Max(1, now);
            s.photo = photo ?? "";
        }

        static long WaitSeconds(double waitHours) => Math.Max(0L, (long)Math.Round(waitHours * 3600.0));

        /// <summary>
        /// Seconds until the hunt opens: 0 when it is open, or when nothing is set. A clock moved back before the
        /// setting time counts as the full wait, never more.
        /// </summary>
        public static long SecondsLeft(SaveData save, string huntId, double waitHours, long now)
        {
            var s = Find(save, huntId);
            if (s == null || s.setUtc <= 0) return 0;
            long wait = WaitSeconds(waitHours);
            long elapsed = Math.Max(0L, now - s.setUtc);
            return Math.Max(0L, wait - elapsed);
        }

        /// <summary>Set, and its wait is over.</summary>
        public static bool Ready(SaveData save, string huntId, double waitHours, long now) =>
            IsSet(save, huntId) && SecondsLeft(save, huntId, waitHours, now) == 0;

        /// <summary>Ends the wait now (paid for elsewhere); false when nothing is waiting.</summary>
        public static bool Rush(SaveData save, string huntId, double waitHours, long now)
        {
            var s = Find(save, huntId);
            if (s == null || s.setUtc <= 0 || SecondsLeft(save, huntId, waitHours, now) == 0) return false;
            s.setUtc = Math.Max(1, now - WaitSeconds(waitHours));
            return true;
        }
    }

    /// <summary>Trap and survey hunts in the running game: <see cref="HuntSurveyRules"/> on the player's save and clock.</summary>
    public static class HuntSurveys
    {
        /// <summary>For tests: the clock (Unix seconds) instead of the save's.</summary>
        public static Func<long> ClockOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => ClockOverride = null;

        static long Now => ClockOverride != null ? ClockOverride() : SaveGame.Now;

        /// <summary>A two-part hunt: its first visit sets the trap and the camera.</summary>
        public static bool IsSurvey(HuntDefinition h) => h && h.surveyWaitHours > 0f;

        /// <summary>Hours between the two parts (remote key hunt_survey_wait_hours; the hunt's own value by default).</summary>
        public static float WaitHours(HuntDefinition h) =>
            h ? Mathf.Max(0f, RemoteTuning.GetFloat("hunt_survey_wait_hours", h.surveyWaitHours)) : 0f;

        public static bool IsSet(HuntDefinition h) => h && HuntSurveyRules.IsSet(SaveGame.Data, h.huntId);

        /// <summary>The trap and camera are out and the hunt is not open yet.</summary>
        public static bool Waiting(HuntDefinition h) => IsSurvey(h) && IsSet(h) && SecondsLeft(h) > 0;

        public static long SecondsLeft(HuntDefinition h) =>
            h ? HuntSurveyRules.SecondsLeft(SaveGame.Data, h.huntId, WaitHours(h), Now) : 0;

        /// <summary>Gems to open the hunt now (the building upgrades' rate).</summary>
        public static int RushGems(HuntDefinition h) => WorkshopRules.FinishNowGems(SecondsLeft(h), EconomyValues.FinishMinutesPerGem);

        /// <summary>The camera's photo file, or empty.</summary>
        public static string Photo(HuntDefinition h)
        {
            var s = h ? HuntSurveyRules.Find(SaveGame.Data, h.huntId) : null;
            return s != null ? s.photo ?? "" : "";
        }

        /// <summary>The first part is done: the trap and the camera are out from now.</summary>
        public static void Set(HuntDefinition h, string photo, float seconds)
        {
            if (!h) return;
            HuntSurveyRules.Set(SaveGame.Data, h.huntId, Now, photo);
            AnalyticsEvents.Log("survey_set", ("hunt", h.huntId), ("hours", WaitHours(h)), ("seconds", Mathf.RoundToInt(seconds)),
                                ("photo", !string.IsNullOrEmpty(photo)));
            SaveGame.Save();
        }

        /// <summary>Pays the gems and opens the hunt now; false when it is not waiting or the gems are short.</summary>
        public static bool Rush(HuntDefinition h)
        {
            if (!Waiting(h)) return false;
            int gems = RushGems(h);
            long left = SecondsLeft(h);
            if (!Wallet.TrySpend(Currency.Gems, gems, "survey_" + h.huntId, false)) return false;
            HuntSurveyRules.Rush(SaveGame.Data, h.huntId, WaitHours(h), Now);
            AnalyticsEvents.Log("survey_rush", ("hunt", h.huntId), ("gems", gems), ("minutes_left", Mathf.CeilToInt(left / 60f)));
            SaveGame.Save();
            return true;
        }
    }
}
