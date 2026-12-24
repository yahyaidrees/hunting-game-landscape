using System;
using UnityEngine;

namespace Game.Core.Consent
{
    /// <summary>
    /// Reads what the phone says about where it is (<see cref="RegionHints"/>): needs no permission, asks nobody, and
    /// nothing of it leaves the phone. Used once a run, to know before any connection whether statistics have to wait.
    /// </summary>
    public static class PhoneRegion
    {
        public static RegionHints Read()
        {
            var at = new RegionHints();
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var phone = activity.Call<AndroidJavaObject>("getSystemService", "phone"))
                {
                    if (phone != null)
                    {
                        at.network = phone.Call<string>("getNetworkCountryIso");
                        at.sim = phone.Call<string>("getSimCountryIso");
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[privacy] the phone network's country is not known: " + e.Message); }
            try
            {
                using (var zones = new AndroidJavaClass("java.util.TimeZone"))
                using (var zone = zones.CallStatic<AndroidJavaObject>("getDefault"))
                    at.timeZone = zone.Call<string>("getID");
            }
            catch (Exception e) { Debug.LogWarning("[privacy] the phone's time zone is not known: " + e.Message); }
#else
            at.timeZone = "";
#endif
            return at;
        }
    }
}
