using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using AppLovinMax.ThirdParty.MiniJson;
using Game.Ads;
using UnityEditor;
using UnityEditor.Android;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// AppLovin MAX in the project and in a build (Phase 2 plan, M5). The library's key never enters the project: it is
    /// the owner's Windows user variable APPLOVIN_SDK_KEY, written into the generated Android project here, after
    /// AppLovin's own build step has written its settings file without it.
    /// </summary>
    public sealed class AdsBuild : IPostGenerateGradleAndroidProject
    {
        public const string KeyVariable = "APPLOVIN_SDK_KEY";
        const string SettingsFile = "src/main/res/raw/applovin_settings.json", KeyField = "sdk_key";

        /// <summary>The game's AdMob app (public, it is in every copy of the game): the old game's.</summary>
        const string AdMobApp = "ca-app-pub-1160606341904088~3810113229";

        static string Key => (Environment.GetEnvironmentVariable(KeyVariable, EnvironmentVariableTarget.User)
                              ?? Environment.GetEnvironmentVariable(KeyVariable))?.Trim();

        public int callbackOrder => int.MaxValue - 5;   // AppLovin's is int.MaxValue - 10

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string problem = WriteKey(Path.Combine(path, SettingsFile), Key);
            if (problem != null) Debug.LogWarning("[ads] " + problem);
            QuietLog(Path.Combine(path, "src/main/AndroidManifest.xml"));
        }

        /// <summary>
        /// AppLovin's detailed log stays out of every build. Its switch is an editor preference of this PC, shared by all
        /// projects on it, so it can be on without anyone asking for it here. (Test builds turn it on with adslab.txt.)
        /// </summary>
        public static bool QuietLog(string manifest)
        {
            if (!File.Exists(manifest)) return false;
            var doc = XDocument.Load(manifest);
            XName name = XName.Get("name", "http://schemas.android.com/apk/res/android");
            var log = doc.Descendants("meta-data").Where(m => (string)m.Attribute(name) == "applovin.sdk.verbose_logging").ToList();
            if (log.Count == 0) return false;
            log.Remove();
            doc.Save(manifest);
            return true;
        }

        /// <summary>Null when the key is in, otherwise what is wrong. Never says the key itself.</summary>
        public static string WriteKey(string file, string key)
        {
            if (string.IsNullOrEmpty(key)) return KeyVariable + " is not set: this build shows no ads";
            var settings = File.Exists(file) ? Json.Deserialize(File.ReadAllText(file)) as Dictionary<string, object> : null;
            if (settings == null) return "AppLovin's settings file is missing from the build: it shows no ads";
            settings[KeyField] = key;
            File.WriteAllText(file, Json.Serialize(settings));
            return null;
        }

        /// <summary>What would keep a build from showing ads, one line each; empty when nothing would.</summary>
        public static string Problems()
        {
            var config = Resources.Load<AdsConfig>(AdsConfig.ResourceName);
            string text = "";
            if (string.IsNullOrEmpty(Key)) text += "WARNING " + KeyVariable + " is not set: this build shows no ads\n";
            if (!config || string.IsNullOrWhiteSpace(config.rewardedUnit) || string.IsNullOrWhiteSpace(config.betweenUnit))
                text += "WARNING no ad units in " + AdsConfig.ResourceName + ".asset: this build shows no ads\n";
            if (AppLovinSettings.Instance.QualityServiceEnabled) text += "WARNING AppLovin's Quality Service is on: Game > Ads > Set Up AppLovin turns it off\n";
            if (!string.IsNullOrEmpty(AppLovinSettings.Instance.SdkKey)) text += "WARNING the AppLovin key is in the project (AppLovinSettings.asset): take it out before a commit\n";
            return text;
        }

        /// <summary>
        /// AppLovin's settings as the game wants them: the AdMob app named, no key, and the Quality Service off (it
        /// changes the finished app and reports about it to AppLovin). Its consent flow is off by default.
        /// </summary>
        [MenuItem("Game/Ads/Set Up AppLovin")]
        public static void SetUp()
        {
            var s = AppLovinSettings.Instance;
            s.QualityServiceEnabled = false;
            s.SdkKey = "";
            s.AdMobAndroidAppId = AdMobApp;
            s.SaveAsync();
            AssetDatabase.SaveAssets();
            string problems = Problems();
            Debug.Log("[ads] AppLovin set up. " + (problems == "" ? "Nothing is missing for real ads in a build." : problems));
        }
    }
}
