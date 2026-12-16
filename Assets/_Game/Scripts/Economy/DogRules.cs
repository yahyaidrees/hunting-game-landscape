using System.Text;
using Game.Save;

namespace Game.Economy
{
    /// <summary>
    /// The hunting dog's rules (Phase 2 plan, M4; decision 3), on the save alone so tests can run any number of days:
    /// it arrives the day after the first farm visit, once named it stays, and its name is cleaned to something
    /// short that the screen can show. Game.Economy.Dog runs them on the real save and the phone's date.
    /// </summary>
    public static class DogRules
    {
        /// <summary>The longest name kept (characters): it has to fit the hunt's Dog button.</summary>
        public const int MaxNameLength = 12;

        /// <summary>Names offered when the dog comes (a hill farm's dog names); the player can type another.</summary>
        public static readonly string[] Names = { "Sheru", "Moti", "Raja", "Bholu", "Kalu", "Tiger", "Rani", "Shera", "Bruno", "Toofan", "Heera", "Lali" };

        /// <summary>Notes the first farm visit's day. True the first time.</summary>
        public static bool Begin(DogData d, int today)
        {
            if (d.firstDay != 0 || d.arrived) return false;
            d.firstDay = today;
            return true;
        }

        /// <summary>The dog is waiting to be met: the first visit was on an earlier day, and it has not been named yet.</summary>
        public static bool Due(DogData d, int today) => !d.arrived && d.firstDay != 0 && today > d.firstDay;

        /// <summary>Names the dog and keeps it. False when it is not due (already here, or the first day is today).</summary>
        public static bool Adopt(DogData d, string name, int today, long nowUtc)
        {
            if (!Due(d, today)) return false;
            d.arrived = true;
            d.arrivedUtc = nowUtc;
            d.name = CleanName(name);
            return true;
        }

        /// <summary>A new name for a dog that is here. False when it has not come yet.</summary>
        public static bool Rename(DogData d, string name)
        {
            if (!d.arrived) return false;
            d.name = CleanName(name);
            return true;
        }

        /// <summary>The name to show: the saved one, or the first offered name for a save without one.</summary>
        public static string NameOf(DogData d) => string.IsNullOrEmpty(d.name) ? Names[0] : d.name;

        /// <summary>
        /// Letters, digits, spaces, apostrophes and hyphens only (no rich-text tags), spaces collapsed, trimmed, at
        /// most <see cref="MaxNameLength"/> characters, first letter upper case. Empty after cleaning: the first offered name.
        /// </summary>
        public static string CleanName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return Names[0];
            var sb = new StringBuilder(raw.Length);
            bool space = false;
            foreach (char c in raw)
            {
                bool keep = char.IsLetterOrDigit(c) || c == '\'' || c == '-';
                if (char.IsWhiteSpace(c)) { space = sb.Length > 0; continue; }
                if (!keep) continue;
                if (space) { sb.Append(' '); space = false; }
                sb.Append(c);
                if (sb.Length >= MaxNameLength) break;
            }
            string s = sb.ToString().Trim();
            if (s.Length == 0) return Names[0];
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        /// <summary>One of the offered names that is not <paramref name="current"/>, by a 0..1 roll.</summary>
        public static string Suggest(string current, double roll)
        {
            int n = Names.Length;
            int i = (int)(roll * n) % n;
            if (i < 0) i += n;
            if (Names[i] == current) i = (i + 1) % n;
            return Names[i];
        }
    }
}
