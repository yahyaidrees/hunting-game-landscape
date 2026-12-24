using Game.Save;
using Game.Store;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The editor's test shop (<see cref="TestBilling"/>): what the next purchase does, payments that wait, and
    /// starting the store over in the editor's save. Nothing here is in a build.
    /// </summary>
    public static class StoreMenu
    {
        const string Next = "Game/Store/Next Test Purchase/";

        [MenuItem(Next + "Pays")] static void Pays() => TestBilling.Next = TestBilling.Answer.Pays;
        [MenuItem(Next + "The Player Cancels")] static void Cancels() => TestBilling.Next = TestBilling.Answer.PlayerCancels;
        [MenuItem(Next + "The Payment Waits")] static void Waits() => TestBilling.Next = TestBilling.Answer.PaymentWaits;
        [MenuItem(Next + "Fails")] static void Fails() => TestBilling.Next = TestBilling.Answer.Fails;
        [MenuItem(Next + "No Connection")] static void NoConnection() => TestBilling.Next = TestBilling.Answer.NoConnection;

        [MenuItem(Next + "Pays", true)] static bool PaysMark() => Mark("Pays", TestBilling.Answer.Pays);
        [MenuItem(Next + "The Player Cancels", true)] static bool CancelsMark() => Mark("The Player Cancels", TestBilling.Answer.PlayerCancels);
        [MenuItem(Next + "The Payment Waits", true)] static bool WaitsMark() => Mark("The Payment Waits", TestBilling.Answer.PaymentWaits);
        [MenuItem(Next + "Fails", true)] static bool FailsMark() => Mark("Fails", TestBilling.Answer.Fails);
        [MenuItem(Next + "No Connection", true)] static bool NoConnectionMark() => Mark("No Connection", TestBilling.Answer.NoConnection);

        static bool Mark(string item, TestBilling.Answer answer) { Menu.SetChecked(Next + item, TestBilling.Next == answer); return true; }

        [MenuItem("Game/Store/Let Waiting Payments Through")]
        static void Through()
        {
            int n = TestBilling.WaitingPayments;
            TestBilling.LetWaitingThrough();
            Debug.Log($"[store] {n} waiting payment(s) went through" + (EditorApplication.isPlaying ? "" : ": they arrive at the next farm visit"));
        }

        /// <summary>The offer's 48 hours begin now, whatever the farm's day (and again if it was bought or had run out).</summary>
        [MenuItem("Game/Store/Offer The Starter Pack Now")]
        static void Offer()
        {
            if (!EditorApplication.isPlaying) SaveGame.UsePath(null);   // the file as it is now, not a copy from earlier
            var s = SaveGame.Data.store;
            s.bought.Remove(StoreConfig.Starter);
            s.starterFromUtc = SaveGame.Now;
            s.starterSeen = false;
            SaveGame.Save();
            Debug.Log("[store] the starter pack is on offer for 48 hours in the editor's save");
        }

        /// <summary>The editor's save and the test shop forget every purchase. What they gave stays.</summary>
        [MenuItem("Game/Store/Forget Purchases")]
        static void Forget()
        {
            if (!EditorApplication.isPlaying) SaveGame.UsePath(null);
            SaveGame.Data.store = new StoreData();
            SaveGame.Data.entitlements.noAds = false;
            SaveGame.Save();
            TestBilling.Forget();
            Debug.Log("[store] forgotten: the editor's save and the test shop have no purchases (gems, coins and items given stay)");
        }
    }
}
