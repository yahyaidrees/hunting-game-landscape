using System;
using System.Collections.Generic;
using Game.Save;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>
    /// The trail camera's values (Phase 2 plan, M4; owner, 2026-12-15: left at the kill site after a won hunt, its
    /// photos reveal what came by in the night and pay a small reward). Loaded from Resources.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Economy/Trail Camera Config", fileName = "TrailCamConfig")]
    public sealed class TrailCamConfig : ScriptableObject
    {
        public const string ResourceName = "TrailCamConfig";

        [Tooltip("Hours from leaving the camera to its photos being ready.")]
        public float hoursToPhotos = 4f;
        [Tooltip("Photos on a roll.")]
        public int photos = 3;
        public int coinsPerPhoto = 20;
        public int xpPerPhoto = 15;
        [Tooltip("Collected photos kept in the album (the oldest are deleted past this).")]
        public int albumMax = 24;
        [Tooltip("The night the photos are stamped in: from this many minutes after midnight (21:00) to the next morning's (05:00).")]
        public int nightFromMinute = 21 * 60, nightToMinute = 5 * 60;
        [Tooltip("Photo size in pixels.")]
        public int width = 768, height = 432;
    }

    /// <summary>The trail camera's rules (M4), apart from Unity so they can be tested.</summary>
    public static class TrailCamRules
    {
        public static bool Ready(TrailCamData d, long now) => d.placed && now >= d.readyUtc;

        public static long SecondsLeft(TrailCamData d, long now) => d.placed ? Math.Max(0L, d.readyUtc - now) : 0L;

        /// <summary>Leaves the camera with its photos; false (and nothing changes) when it is already out.</summary>
        public static bool Place(TrailCamData d, TrailCamConfig c, long now, string place, string huntId, IList<TrailPhoto> photos)
        {
            if (d.placed || photos == null || photos.Count == 0) return false;
            d.placed = true;
            d.placedUtc = now;
            d.readyUtc = now + (long)Math.Round(Math.Max(0f, c.hoursToPhotos) * 3600f);
            d.place = place ?? "";
            d.huntId = huntId ?? "";
            d.roll = new List<TrailPhoto>(photos);
            d.rolls++;
            return true;
        }

        /// <summary>The reward for a roll of this many photos.</summary>
        public static (int coins, int xp) Reward(TrailCamConfig c, int photos) =>
            (Math.Max(0, c.coinsPerPhoto) * Math.Max(0, photos), Math.Max(0, c.xpPerPhoto) * Math.Max(0, photos));

        /// <summary>
        /// Takes the ready photos: they go to the front of the album (the oldest past its size are dropped, their
        /// files to delete) and the camera is free again. False (and nothing changes) when they are not ready.
        /// </summary>
        public static bool Collect(TrailCamData d, TrailCamConfig c, long now, out int coins, out int xp, out List<TrailPhoto> collected, out List<string> dropped)
        {
            coins = xp = 0;
            collected = new List<TrailPhoto>();
            dropped = new List<string>();
            if (!Ready(d, now)) return false;
            collected.AddRange(d.roll);
            (coins, xp) = Reward(c, collected.Count);
            d.album.InsertRange(0, collected);
            int max = Math.Max(0, c.albumMax);
            while (d.album.Count > max)
            {
                dropped.Add(d.album[d.album.Count - 1].file);
                d.album.RemoveAt(d.album.Count - 1);
            }
            d.roll.Clear();
            d.placed = false;
            return true;
        }

        /// <summary>The photos' times in the night (minutes after midnight), in the order they were taken.</summary>
        public static int[] Times(TrailCamConfig c, ulong seed, int count)
        {
            int span = (c.nightToMinute + 24 * 60 - c.nightFromMinute) % (24 * 60);
            if (span <= 0) span = 8 * 60;
            var offsets = new int[Math.Max(0, count)];
            ulong s = seed;
            for (int i = 0; i < offsets.Length; i++)
            {
                s = s * 6364136223846793005UL + 1442695040888963407UL;
                offsets[i] = (int)((s >> 33) % (ulong)span);
            }
            Array.Sort(offsets);
            var times = new int[offsets.Length];
            for (int i = 0; i < offsets.Length; i++) times[i] = (c.nightFromMinute + offsets[i]) % (24 * 60);
            return times;
        }

        /// <summary>"02:14".</summary>
        public static string Stamp(int minute)
        {
            minute = ((minute % 1440) + 1440) % 1440;
            return $"{minute / 60:00}:{minute % 60:00}";
        }

        /// <summary>
        /// Who comes by on each photo: mostly what the player hunts next, the middle one tomorrow's daily prowler
        /// when that is someone else (the plan: "usually the next hunt's predator, sometimes tomorrow's daily").
        /// </summary>
        public static string[] Visitors(int count, string next, string tomorrow)
        {
            if (string.IsNullOrEmpty(next)) next = tomorrow;
            if (string.IsNullOrEmpty(tomorrow)) tomorrow = next;
            var v = new string[Math.Max(0, count)];
            for (int i = 0; i < v.Length; i++) v[i] = next ?? "";
            if (v.Length >= 2 && tomorrow != next) v[v.Length / 2] = tomorrow;
            return v;
        }
    }
}
