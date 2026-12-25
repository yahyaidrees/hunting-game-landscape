using System.Linq;
using Game.Cloud;
using Game.Hunt;
using Game.Save;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The editor's cloud save (<see cref="TestCloud"/>): a stand-in for Google Play Games with its server in a file under
    /// Library. It is off until it is switched on here. Nothing here is in a build.
    /// </summary>
    public static class CloudMenu
    {
        const string Use = "Game/Cloud/Use The Test Cloud", SignedIn = "Game/Cloud/Signed In", Online = "Game/Cloud/With A Connection";
        const string StoryCatalogPath = "Assets/_Game/Data/Hunts/HuntCatalog_Story.asset";

        /// <summary>From the next Play on, until the editor closes.</summary>
        [MenuItem(Use)]
        static void UseIt()
        {
            TestCloud.On = !TestCloud.On;
            Debug.Log(TestCloud.On
                ? "[cloud] from the next Play on the farm is stored in the editor's test cloud. A stored farm is joined with the editor's save: empty the test cloud before you test from a fresh start."
                : "[cloud] the test cloud is off from the next Play on");
        }

        [MenuItem(Use, true)] static bool UseMark() { Menu.SetChecked(Use, TestCloud.On); return true; }

        [MenuItem(SignedIn)] static void SignInOut() { TestCloud.Phone.signedIn = !TestCloud.Phone.signedIn; TestCloud.Keep(); }
        [MenuItem(SignedIn, true)] static bool SignedInMark() { Menu.SetChecked(SignedIn, TestCloud.Phone.signedIn); return TestCloud.On; }

        [MenuItem(Online)] static void OnOffline() { TestCloud.Phone.online = !TestCloud.Phone.online; TestCloud.Keep(); }
        [MenuItem(Online, true)] static bool OnlineMark() { Menu.SetChecked(Online, TestCloud.Phone.online); return TestCloud.On; }

        /// <summary>Another account in the same phone: its farm is not this one's.</summary>
        [MenuItem("Game/Cloud/Change The Account")]
        static void Account()
        {
            var p = TestCloud.Phone;
            bool first = p.account == "player-1";
            p.account = first ? "player-2" : "player-1";
            p.name = first ? "Second Hunter" : "Test Hunter";
            p.copy = ""; p.version = 0; p.pending = false;
            TestCloud.Keep();
            Debug.Log($"[cloud] signed in as {p.name} from the next Play on");
        }

        /// <summary>A second phone takes the stored farm, wins the next hunt, and stores it.</summary>
        [MenuItem("Game/Cloud/Another Phone Plays On")]
        static void AnotherPhone()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<HuntCatalog>(StoryCatalogPath);
            string won = "";
            var save = TestCloud.AnotherPhone(d =>
            {
                var next = catalog ? catalog.story.FirstOrDefault(e => e.hunt && !d.IsHuntDone(e.hunt.huntId)) : default;
                if (next.hunt) { d.MarkHuntDone(next.hunt.huntId); won = $" and won \"{next.hunt.title}\""; }
                d.wallet.coins += 250;
                d.hunterXp += 120;
            });
            Debug.Log(save == null ? "[cloud] nothing is stored yet: open the farm with the test cloud on first"
                                   : $"[cloud] the other phone earned 250 coins{won}. The farm looks for it when it opens, and every {Resources.Load<CloudConfig>(CloudConfig.ResourceName)?.lookEvery ?? 300} s");
        }

        [MenuItem("Game/Cloud/Say What Is Stored")]
        static void Say()
        {
            var problem = CloudText.Read(TestCloud.Stored.text, out var d, out var id);
            Debug.Log(problem != CloudText.Problem.None ? "[cloud] stored for " + TestCloud.Phone.name + ": " + problem
                : $"[cloud] stored for {TestCloud.Phone.name}: game {id} (version {TestCloud.Stored.version}), {d.wallet.coins} coins, {d.wallet.gems} gems, {d.huntsDone.Count} hunts, {TestCloud.Stored.text.Length / 1024f:0.0} KB");
        }

        [MenuItem("Game/Cloud/Empty The Test Cloud")]
        static void Forget()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[cloud] stop Play mode first"); return; }
            TestCloud.Forget();
            Debug.Log("[cloud] the test cloud is empty");
        }
    }
}
