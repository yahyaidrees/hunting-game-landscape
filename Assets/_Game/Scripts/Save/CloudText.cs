using System;
using UnityEngine;

namespace Game.Save
{
    /// <summary>
    /// A save as it is stored in the cloud (M6): a first line with a sign, the stored game's id and a checksum, then the
    /// save as JSON. The first line is enough to tell whether the cloud still holds the game this phone last saw.
    /// </summary>
    public static class CloudText
    {
        const string Sign = "FOTJC", Version = "1";

        public enum Problem
        {
            None,
            /// <summary>Nothing is stored yet.</summary>
            Empty,
            /// <summary>A newer version of the game wrote it: this one must not touch it.</summary>
            Newer,
            /// <summary>It cannot be read.</summary>
            Damaged,
        }

        /// <summary>What a stored game with this id begins with.</summary>
        public static string Start(string id) => Sign + Version + " " + id + " ";

        /// <summary>A name for this run of the game; the ids of the games it stores are this and a number (<see cref="Id"/>).</summary>
        public static string NewRun() => Guid.NewGuid().ToString("N").Substring(0, 10);

        public static string Id(string run, int number) => run + "." + number.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public static string Write(SaveData save, string id)
        {
            var json = JsonUtility.ToJson(save);
            return Start(id) + SaveFile.Checksum(json) + "\n" + json;
        }

        public static Problem Read(string text, out SaveData save, out string id)
        {
            save = null;
            id = "";
            if (string.IsNullOrEmpty(text)) return Problem.Empty;
            int line = text.IndexOf('\n');
            var head = line < 0 ? Array.Empty<string>() : text.Substring(0, line).Split(' ');
            if (head.Length == 0 || !head[0].StartsWith(Sign, StringComparison.Ordinal)) return Problem.Damaged;
            if (head[0] != Sign + Version) return Problem.Newer;
            var json = text.Substring(line + 1);
            if (head.Length != 3 || head[2] != SaveFile.Checksum(json)) return Problem.Damaged;
            try { save = JsonUtility.FromJson<SaveData>(json); }
            catch (Exception) { return Problem.Damaged; }
            if (save == null) return Problem.Damaged;
            id = head[1];
            if (save.version > SaveData.CurrentVersion) { save = null; return Problem.Newer; }
            SaveMigrations.Migrate(save);
            return Problem.None;
        }
    }
}
