using System;
using Game.Ads;
using Game.Save;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The editor's test ads (<see cref="TestAds"/>): what the next one does, and the rules that keep ads away from new
    /// players and count them by the day. Nothing here is in a build.
    /// </summary>
    public static class AdsMenu
    {
        const string Next = "Game/Ads/Next Test Ad/";

        [MenuItem(Next + "Plays")] static void Plays() => TestAds.Next = TestAds.Answer.Plays;
        [MenuItem(Next + "Fails To Show")] static void Fails() => TestAds.Next = TestAds.Answer.FailsToShow;
        [MenuItem(Next + "None Loaded")] static void None() => TestAds.Next = TestAds.Answer.NoneLoaded;

        [MenuItem(Next + "Plays", true)] static bool PlaysMark() => Mark("Plays", TestAds.Answer.Plays);
        [MenuItem(Next + "Fails To Show", true)] static bool FailsMark() => Mark("Fails To Show", TestAds.Answer.FailsToShow);
        [MenuItem(Next + "None Loaded", true)] static bool NoneMark() => Mark("None Loaded", TestAds.Answer.NoneLoaded);

        const string Plugin = "Game/Ads/Use AppLovin's Test Screens";

        /// <summary>Until the editor closes, from the next Play on.</summary>
        [MenuItem(Plugin)] static void UsePlugin() => TestAds.UsePlugin = !TestAds.UsePlugin;
        [MenuItem(Plugin, true)] static bool UsePluginMark() { Menu.SetChecked(Plugin, TestAds.UsePlugin); return true; }

        static bool Mark(string item, TestAds.Answer answer) { Menu.SetChecked(Next + item, TestAds.Next == answer); return true; }

        /// <summary>Ads between hunts can show from the next won hunt on, without waiting for a second visit.</summary>
        [MenuItem("Game/Ads/Skip The New Player Rule")]
        static void Skip()
        {
            Change(d =>
            {
                d.sessions = Math.Max(d.sessions, 2);
                d.playSeconds = Math.Max(d.playSeconds, 3600);
                d.lastBetweenUtc = d.lastRewardedUtc = 0;
            });
            Debug.Log("[ads] the editor's save counts as a returning player with an hour of play: ads between hunts can show");
        }

        [MenuItem("Game/Ads/Start Today's Counts Over")]
        static void Today()
        {
            Change(d => { d.watched.Clear(); d.betweenToday = 0; d.lastBetweenUtc = d.lastRewardedUtc = 0; });
            Debug.Log("[ads] no ads counted today in the editor's save");
        }

        [MenuItem("Game/Ads/Back To A First Visit")]
        static void First()
        {
            Change(d => { d.sessions = 1; d.playSeconds = 0; d.lastSeenUtc = SaveGame.Now; });
            Debug.Log("[ads] the editor's save is on its first visit again: no ads between hunts until the second");
        }

        static void Change(Action<AdsData> change)
        {
            if (!EditorApplication.isPlaying) SaveGame.UsePath(null);   // the file as it is now, not a copy from earlier
            change(SaveGame.Data.ads);
            SaveGame.Save();
        }
    }
}
