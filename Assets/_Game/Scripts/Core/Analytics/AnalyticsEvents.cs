using System;
using System.Text;
using Game.Core.Consent;
using UnityEngine;

namespace Game.Core.Analytics
{
    /// <summary>Where analytics events go: Firebase Analytics (Game.Analytics sets it at start-up).</summary>
    public interface IAnalyticsSink
    {
        void Send(string eventName, (string key, object value)[] parameters);
    }

    /// <summary>
    /// The game's analytics events (plan section 16: hunt funnel, clue use, shots, results, abandon rate). Code
    /// calls Log with an event name and a few parameters; a sink sends them on. Without the player's yes
    /// (<see cref="Privacy.Statistics"/>) an event goes nowhere and is not kept for later either. Editor and
    /// development builds also write them to the console so the funnel can be checked by hand.
    /// </summary>
    public static class AnalyticsEvents
    {
        const int MaxEarly = 50;
        static IAnalyticsSink sink;
        /// <summary>Events logged before any sink was set (the save loads before Firebase hooks in).</summary>
        static readonly System.Collections.Generic.List<(string, (string, object)[])> early = new System.Collections.Generic.List<(string, (string, object)[])>();

        /// <summary>Setting the first sink sends the events logged before it.</summary>
        public static IAnalyticsSink Sink
        {
            get => sink;
            set
            {
                sink = value;
                if (sink == null || early.Count == 0) return;
                if (Privacy.Statistics)
                    foreach (var (name, parameters) in early) sink.Send(name, parameters);
                early.Clear();
            }
        }

        /// <summary>Raised for every event (tests and the dev overlay).</summary>
        public static event Action<string> Logged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { sink = null; early.Clear(); Logged = null; }

        public static void Log(string eventName, params (string key, object value)[] parameters)
        {
            bool allowed = Privacy.Statistics;
            if (allowed)
            {
                if (sink != null) sink.Send(eventName, parameters);
                else if (early.Count < MaxEarly) early.Add((eventName, parameters));
            }
            if (Application.isEditor || Debug.isDebugBuild)   // also with Firebase on: the funnel stays checkable by hand
            {
                var sb = new StringBuilder(allowed ? "[analytics] " : "[analytics, not sent] ").Append(eventName);
                foreach (var (key, value) in parameters) sb.Append(' ').Append(key).Append('=').Append(value);
                Debug.Log(sb.ToString());
            }
            Logged?.Invoke(eventName);
        }
    }
}
