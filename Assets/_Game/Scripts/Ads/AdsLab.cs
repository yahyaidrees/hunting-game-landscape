#if GAME_PERFLAB
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Game.Ads
{
    /// <summary>
    /// Test builds only (GAME_PERFLAB, never in store builds): reads adslab.txt from the app's files folder once at the
    /// start, key=value lines, pushed like perflab.txt (Game.Core.Settings.PerfLab). Keys:
    /// europe=1 with consentphone=ID: Google's consent form as a player in Europe gets it (the library writes the
    /// phone's ID to logcat at the first start); forget=1: asks again at every start;
    /// adphone=ID: this phone gets test ads only (its advertising ID, from Android's settings); debugger=1: opens
    /// AppLovin's page that shows which ad networks work; verbose=1: AppLovin's detailed log in logcat.
    /// Never tap a real ad on a test phone: ad networks close accounts for it.
    /// </summary>
    public static class AdsLab
    {
        static Dictionary<string, string> values;

        static string Get(string key)
        {
            if (values == null)
            {
                values = new Dictionary<string, string>();
                string path = Path.Combine(Application.persistentDataPath, "adslab.txt");
                if (File.Exists(path))
                    foreach (var line in File.ReadAllLines(path))
                    {
                        int eq = line.IndexOf('=');
                        if (eq > 0) values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                    }
            }
            return values.TryGetValue(key, out var v) ? v : "";
        }

        public static string ConsentPhone => Get("consentphone");
        public static bool Europe => Get("europe") == "1" && ConsentPhone != "";
        public static bool Forget => Get("forget") == "1";

        public static void BeforeStart()
        {
            if (Get("verbose") == "1") MaxSdk.SetVerboseLogging(true);
            if (Get("adphone") != "") MaxSdk.SetTestDeviceAdvertisingIdentifiers(new[] { Get("adphone") });
            if (Get("debugger") == "1") MaxSdkCallbacks.OnSdkInitializedEvent += _ => MaxSdk.ShowMediationDebugger();
        }
    }
}
#endif
