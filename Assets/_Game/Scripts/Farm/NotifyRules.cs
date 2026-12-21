using System;
using System.Collections.Generic;
using Game.Save;

namespace Game.Farm
{
    /// <summary>What a phone notification is about (owner, 2026-12-16: raids and full storage only). Lower is more
    /// important: when more are due in a day than the cap allows, the most important are kept.</summary>
    public enum NoticeKind { Raid = 0, StorageFull = 1 }

    /// <summary>One notification and when it is due (Unix seconds, UTC).</summary>
    public struct Notice
    {
        public NoticeKind kind;
        public long atUtc;
        public Notice(NoticeKind kind, long atUtc) { this.kind = kind; this.atUtc = atUtc; }
        public override string ToString() => $"{kind}@{atUtc}";
    }

    /// <summary>
    /// The rules of phone notifications (M4; owner, 2026-12-16), pure so the edit-mode tests can run them: at most a
    /// few a day, never in the night's quiet hours (those due then come at the hours' end), and the farm card that asks
    /// for them: after the first win, and once more after a later win at least a few days on.
    /// </summary>
    public static class NotifyRules
    {
        /// <summary>The farm card asks at most this often; after that only the Settings switch.</summary>
        public const int MaxAsks = 2;
        /// <summary>Sent notifications are remembered this long (they only count toward today's cap).</summary>
        public const long KeepSentSeconds = 2 * 86400;

        /// <summary>A moment inside the quiet hours (local time, by whole hours; start after end wraps past midnight)
        /// moved to their end; any other moment unchanged. Equal start and end: no quiet hours.</summary>
        public static long OutOfQuietHours(long utc, TimeSpan offset, int quietStart, int quietEnd)
        {
            quietStart = ((quietStart % 24) + 24) % 24;
            quietEnd = ((quietEnd % 24) + 24) % 24;
            if (quietStart == quietEnd) return utc;
            var local = DateTimeOffset.FromUnixTimeSeconds(utc).ToOffset(offset);
            int h = local.Hour;
            bool wraps = quietStart > quietEnd;
            bool quiet = wraps ? h >= quietStart || h < quietEnd : h >= quietStart && h < quietEnd;
            if (!quiet) return utc;
            var end = new DateTimeOffset(local.Year, local.Month, local.Day, quietEnd, 0, 0, offset);
            if (wraps && h >= quietStart) end = end.AddDays(1);   // the evening part: the next morning
            return end.ToUnixTimeSeconds();
        }

        /// <summary>The local calendar day of a moment (days since 1970).</summary>
        public static long LocalDay(long utc, TimeSpan offset) =>
            (long)Math.Floor((utc + offset.TotalSeconds) / 86400.0);

        /// <summary>
        /// What to schedule now: the notices still ahead, moved out of the quiet hours, at most
        /// <paramref name="maxPerDay"/> on a local day counting those already sent that day; the most important kept,
        /// the earlier among equals. Returned in time order.
        /// </summary>
        public static List<Notice> Plan(IEnumerable<Notice> due, IEnumerable<long> sentUtc, long now, TimeSpan offset,
                                        int quietStart, int quietEnd, int maxPerDay)
        {
            var ahead = new List<Notice>();
            if (due != null)
                foreach (var n in due)
                    if (n.atUtc > now) ahead.Add(new Notice(n.kind, OutOfQuietHours(n.atUtc, offset, quietStart, quietEnd)));
            ahead.Sort((a, b) => a.kind != b.kind ? a.kind.CompareTo(b.kind) : a.atUtc.CompareTo(b.atUtc));

            var perDay = new Dictionary<long, int>();
            if (sentUtc != null)
                foreach (var s in sentUtc)
                {
                    long d = LocalDay(s, offset);
                    perDay[d] = perDay.TryGetValue(d, out int c) ? c + 1 : 1;
                }
            var kept = new List<Notice>();
            foreach (var n in ahead)
            {
                long d = LocalDay(n.atUtc, offset);
                int c = perDay.TryGetValue(d, out int had) ? had : 0;
                if (c >= Math.Max(0, maxPerDay)) continue;
                perDay[d] = c + 1;
                kept.Add(n);
            }
            kept.Sort((a, b) => a.atUtc.CompareTo(b.atUtc));
            return kept;
        }

        /// <summary>Back in the game: the planned notifications already due were sent (they count toward the cap);
        /// the rest are cancelled. Old ones are forgotten.</summary>
        public static void Returned(NotifyData d, long now)
        {
            if (d == null) return;
            d.sentUtc ??= new List<long>();
            d.plannedUtc ??= new List<long>();
            foreach (var p in d.plannedUtc) if (p <= now) d.sentUtc.Add(p);
            d.plannedUtc.Clear();
            d.sentUtc.RemoveAll(s => s < now - KeepSentSeconds || s > now);
        }

        /// <summary>
        /// Whether the farm card should ask now: never while they are on; first after the first won hunt; once more
        /// when a hunt was won after the first ask and at least <paramref name="againDays"/> have passed; never after.
        /// </summary>
        public static bool ShouldAsk(NotifyData d, bool on, int huntsWon, long lastWinUtc, long now, double againDays)
        {
            if (d == null || on || huntsWon <= 0) return false;
            if (d.asks <= 0) return true;
            if (d.asks >= MaxAsks) return false;
            return now - d.lastAskUtc >= (long)(againDays * 86400.0) && lastWinUtc > d.lastAskUtc;
        }

        /// <summary>The farm card asked now.</summary>
        public static void Asked(NotifyData d, long now)
        {
            if (d == null) return;
            d.asks++;
            d.lastAskUtc = now;
        }
    }
}
