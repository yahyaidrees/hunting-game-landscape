using System;
using Game.Core.Analytics;
using Game.Save;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>
    /// The hunting dog in the running game (Phase 2 plan, M4; decision 3): <see cref="DogRules"/> on the player's
    /// save and the phone's date (the same clock as <see cref="Daily"/>, so its override moves both). The farm calls
    /// <see cref="Begin"/> when it opens; the next day the dog is <see cref="Due"/> and the farm introduces it.
    /// </summary>
    public static class Dog
    {
        /// <summary>The dog came, was renamed, or found a sign.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;

        static DogData Data => SaveGame.Data.dog;

        /// <summary>Notes the first farm visit (the dog comes a later day).</summary>
        public static void Begin()
        {
            if (!DogRules.Begin(Data, Daily.Today)) return;
            AnalyticsEvents.Log("dog_first_day", ("day", Data.firstDay));
            SaveGame.Save();
        }

        /// <summary>The dog is waiting at the farm to be named.</summary>
        public static bool Due => DogRules.Due(Data, Daily.Today);

        /// <summary>The dog is here: on the farm, and with the hunter on hunts.</summary>
        public static bool Arrived => Data.arrived;

        public static string Name => DogRules.NameOf(Data);

        public static int SignsFound => Data.signsFound;

        /// <summary>Names the dog and keeps it.</summary>
        public static bool Adopt(string name)
        {
            if (!DogRules.Adopt(Data, name, Daily.Today, SaveGame.Now)) return false;
            // the name is the player's own text: only its length goes to analytics
            AnalyticsEvents.Log("dog_arrived", ("first_day", Data.firstDay), ("day", Daily.Today), ("name_length", Data.name.Length),
                                ("suggested", Array.IndexOf(DogRules.Names, Data.name) >= 0));
            SaveGame.Save();
            Changed?.Invoke();
            return true;
        }

        public static bool Rename(string name)
        {
            if (!DogRules.Rename(Data, name)) return false;
            AnalyticsEvents.Log("dog_renamed", ("name_length", Data.name.Length));
            SaveGame.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>The dog led the hunter to a sign that was then read (saved with the hunt's end).</summary>
        public static void CountSign()
        {
            Data.signsFound++;
            Changed?.Invoke();
        }
    }
}
