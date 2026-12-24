using Game.Ads;
using Game.Core.Consent;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The editor's stand-in for the consent form (<see cref="TestConsentForm"/>): where the player is, and starting
    /// over. Nothing here is in a build.
    /// </summary>
    public static class PrivacyMenu
    {
        const string Is = "Game/Privacy/The Player Is/", Elsewhere = "Outside Europe", Europe = "In Europe", Offline = "In Europe, Without A Connection";

        [MenuItem(Is + Elsewhere)] static void SetElsewhere() => Set(TestConsentForm.Place.Elsewhere);
        [MenuItem(Is + Europe)] static void SetEurope() => Set(TestConsentForm.Place.Europe);
        [MenuItem(Is + Offline)] static void SetOffline() => Set(TestConsentForm.Place.EuropeOffline);

        [MenuItem(Is + Elsewhere, true)] static bool ElsewhereMark() => Mark(Elsewhere, TestConsentForm.Place.Elsewhere);
        [MenuItem(Is + Europe, true)] static bool EuropeMark() => Mark(Europe, TestConsentForm.Place.Europe);
        [MenuItem(Is + Offline, true)] static bool OfflineMark() => Mark(Offline, TestConsentForm.Place.EuropeOffline);

        static bool Mark(string item, TestConsentForm.Place place) { Menu.SetChecked(Is + item, TestConsentForm.Where == place); return true; }

        /// <summary>Another place is another player: the answers start over.</summary>
        static void Set(TestConsentForm.Place place)
        {
            TestConsentForm.Where = place;
            Forget();
        }

        /// <summary>As on a phone the game has just been installed on: the form comes again (in Europe), and the switches in
        /// Settings stand where they start.</summary>
        [MenuItem("Game/Privacy/Forget The Answers")]
        static void Forget()
        {
            TestConsentForm.Forget();
            Privacy.Forget();
            if (EditorApplication.isPlaying) Ads.Ads.Prepare();
            Debug.Log($"[privacy] the answers on this computer are forgotten; the player is {TestConsentForm.Where switch { TestConsentForm.Place.Elsewhere => "outside Europe", TestConsentForm.Place.Europe => "in Europe", _ => "in Europe, without a connection" }}");
        }
    }
}
