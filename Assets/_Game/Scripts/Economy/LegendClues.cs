using System;
using Game.Core.Analytics;
using Game.Save;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>
    /// The signs of a legend: the one named, scarred animal of a region, met only after its clues. The pine forest's is
    /// Three-Toes, a big cat with a toe missing. Its first sign turns up in the Meadow already, after a hunt won on the
    /// player's fourth day (Gate C, day 3): it goes into the farmer's journal and shows that the pine forest comes next.
    /// The other signs lie in the forest itself (Phase 3).
    /// </summary>
    public static class LegendClues
    {
        /// <summary>The track by the kill in the Meadow. Kept in saves: never change it once shipped.</summary>
        public const string ThreeToesTrack = "threetoes_1";
        /// <summary>The signs Three-Toes leaves in all.</summary>
        public const int ThreeToesTotal = 5;
        /// <summary>The Meadow's last story hunt: who has won it does not have to wait for the day.</summary>
        public const string LastMeadowHunt = "R01_H10";

        /// <summary>Days after the first farm visit from which the first sign can turn up (legend_first_day).</summary>
        public static int FromDay => Mathf.Max(0, RemoteTuning.GetInt("legend_first_day", 3));

        static StoryData Story => SaveGame.Data.story;

        /// <summary>Whole days since the first farm visit: 0 on that day, and before it.</summary>
        public static int DayNumber(int firstFarmDay, int today) => firstFarmDay == 0 ? 0 : Math.Max(0, PassRules.DaysBetween(firstFarmDay, today));

        /// <summary>The first sign turns up with the next hunt won.</summary>
        public static bool IsDue(StoryData story, int day, int fromDay, bool meadowWon) =>
            !story.legendClues.Contains(ThreeToesTrack) && (meadowWon || day >= fromDay);

        /// <summary>A hunt was won. True when a sign was found with it (the caller stores the save).</summary>
        public static bool AfterWin(string huntId)
        {
            var d = SaveGame.Data;
            int day = DayNumber(d.login.startDay, Daily.Today);
            if (!IsDue(d.story, day, FromDay, d.IsHuntDone(LastMeadowHunt))) return false;
            d.story.legendClues.Add(ThreeToesTrack);
            SaveGame.MarkDirty();
            AnalyticsEvents.Log("legend_clue", ("clue", ThreeToesTrack), ("hunt", huntId), ("day", day));
            return true;
        }

        public static bool Found(string clue) => Story.legendClues.Contains(clue);

        /// <summary>How many of Three-Toes' signs were found.</summary>
        public static int ThreeToesFound
        {
            get
            {
                int n = 0;
                foreach (var c in Story.legendClues) if (c.StartsWith("threetoes_", StringComparison.Ordinal)) n++;
                return n;
            }
        }

        /// <summary>A sign was found whose journal page was not read yet.</summary>
        public static bool Unread
        {
            get
            {
                foreach (var c in Story.legendClues) if (!Story.legendRead.Contains(c)) return true;
                return false;
            }
        }

        /// <summary>The page about a sign was opened, by itself on the farm or from the hunt board. True the first time.</summary>
        public static bool Read(string clue, string from)
        {
            if (!Found(clue)) return false;
            bool first = !Story.legendRead.Contains(clue);
            AnalyticsEvents.Log("legend_page", ("clue", clue), ("from", from), ("first", first));
            if (!first) return false;
            Story.legendRead.Add(clue);
            SaveGame.Save();
            return true;
        }
    }
}
