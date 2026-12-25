using System;
using System.Collections.Generic;
using System.IO;
using Game.Core.Analytics;
using Game.Save;
using UnityEngine;

namespace Game.Economy
{
    /// <summary>
    /// The trail camera in the running game (M4): <see cref="TrailCamRules"/> on the player's save and the save's
    /// clock (like the buildings' timers), the photo files beside the save, and the pay. The hunt scene takes the
    /// photos when the camera is left (Game.Hunt.TrailCamShooter); the farm shows them when they are ready.
    /// </summary>
    public static class TrailCam
    {
        static TrailCamConfig config;

        /// <summary>The camera was left, or its photos were collected.</summary>
        public static event Action Changed;

        /// <summary>For tests: the clock (unix seconds) instead of the save's.</summary>
        public static Func<long> ClockOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { config = null; Changed = null; ClockOverride = null; }

        public static TrailCamConfig Config
        {
            get
            {
                if (config) return config;
                config = Resources.Load<TrailCamConfig>(TrailCamConfig.ResourceName);
                if (!config)
                {
                    Debug.LogWarning("[trailcam] no TrailCamConfig under Resources; using the defaults in code");
                    config = ScriptableObject.CreateInstance<TrailCamConfig>();
                }
                return config;
            }
        }

        static TrailCamData Data => SaveGame.Data.trailCam;
        static long Now => ClockOverride != null ? ClockOverride() : SaveGame.Now;

        public static bool Placed => Data.placed;
        public static bool Ready => TrailCamRules.Ready(Data, Now);
        public static long SecondsLeft => TrailCamRules.SecondsLeft(Data, Now);
        public static string Place => Data.place;
        public static IReadOnlyList<TrailPhoto> Roll => Data.roll;
        public static IReadOnlyList<TrailPhoto> Album => Data.album;
        public static (int coins, int xp) RollReward => TrailCamRules.Reward(Config, Data.roll.Count);

        /// <summary>Where the photo files are kept (beside the save).</summary>
        public static string PhotoDir => Path.Combine(Path.GetDirectoryName(SaveGame.FilePath) ?? "", "TrailCam");
        public static string PhotoPath(string file) => Path.Combine(PhotoDir, file);

        /// <summary>A name for the roll's next photo file.</summary>
        public static string NewFileName(int index) => $"cam_{Now}_{index}.jpg";

        /// <summary>Saves a photo's bytes; false when the phone would not write it.</summary>
        public static bool WritePhoto(string file, byte[] jpg)
        {
            try
            {
                Directory.CreateDirectory(PhotoDir);
                File.WriteAllBytes(PhotoPath(file), jpg);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[trailcam] could not save a photo: " + e.Message);
                return false;
            }
        }

        /// <summary>A photo as a texture (destroy it when done), or null when its file is gone.</summary>
        public static Texture2D LoadPhoto(string file)
        {
            string path = PhotoPath(file);
            if (string.IsNullOrEmpty(file) || !File.Exists(path)) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (tex.LoadImage(File.ReadAllBytes(path))) return tex;
            UnityEngine.Object.Destroy(tex);
            return null;
        }

        /// <summary>Leaves the camera with the photos it will show; false when it is already out.</summary>
        public static bool Leave(string place, string huntId, IList<TrailPhoto> photos)
        {
            if (!TrailCamRules.Place(Data, Config, Now, place, huntId, photos)) return false;
            AnalyticsEvents.Log("trailcam_place", ("hunt", huntId), ("photos", photos.Count), ("hours", Config.hoursToPhotos),
                                ("species", string.Join("+", ToSpecies(photos))), ("rolls", Data.rolls));
            SaveGame.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>The photos it is taking are ready now (the player watched an ad for it). False when it waits for none.</summary>
        public static bool RevealNow()
        {
            if (!Placed || Ready) return false;
            AnalyticsEvents.Log("trailcam_reveal", ("photos", Data.roll.Count), ("seconds_left", (int)SecondsLeft));
            Data.readyUtc = Now;
            SaveGame.Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Takes the ready photos into the album and pays for them.</summary>
        public static bool Collect(out int coins, out int xp)
        {
            long waited = Now - Data.placedUtc;
            if (!TrailCamRules.Collect(Data, Config, Now, out coins, out xp, out var collected, out var dropped)) return false;
            foreach (var file in dropped)
                try { if (!string.IsNullOrEmpty(file)) File.Delete(PhotoPath(file)); } catch (Exception) { /* a lost old photo is harmless */ }
            // the player's other phone left this camera out (cloud save): the pictures are there, so there is nothing to keep here
            Data.album.RemoveAll(p => collected.Contains(p) && !File.Exists(PhotoPath(p.file)));
            Wallet.Add(Currency.Coins, coins, "trail_camera", false);
            Progression.AddHunterXp(xp, "trail_camera");
            AnalyticsEvents.Log("trailcam_collect", ("photos", collected.Count), ("coins", coins), ("xp", xp),
                                ("waited_hours", Mathf.RoundToInt(waited / 3600f)), ("album", Data.album.Count));
            SaveGame.Save();
            Changed?.Invoke();
            return true;
        }

        static IEnumerable<string> ToSpecies(IList<TrailPhoto> photos)
        {
            foreach (var p in photos) yield return p.species;
        }
    }
}
