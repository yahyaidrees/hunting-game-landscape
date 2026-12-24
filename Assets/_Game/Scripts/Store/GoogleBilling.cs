using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Game.Store
{
    public enum PlayState
    {
        /// <summary>Paid, and Google waits to hear that the goods are given (after three days it pays the player back).</summary>
        Paid,
        /// <summary>A one-time product the account has, all done.</summary>
        Kept,
        /// <summary>The payment is on its way.</summary>
        Waiting,
    }

    /// <summary>One purchase as Google Play tells of it.</summary>
    public sealed class PlayPurchase
    {
        public string productId;
        /// <summary>Google's name for this purchase, the same each time.</summary>
        public string token;
        public string receipt;
        public PlayState state;
        /// <summary>The billing library's own object.</summary>
        public object native;
    }

    public enum PlayRefusal { Cancelled, AlreadyOwned, Unavailable, Failed }

    /// <summary>
    /// What the billing library can do, in the game's words: <see cref="UnityPlayStore"/> on a phone, a fake in the
    /// tests. All of it answers later, on the main thread.
    /// </summary>
    public interface IPlayStore
    {
        event Action Connected;
        event Action<string> Disconnected;
        /// <summary>The products Google knows, with prices (the ones it does not know are left out).</summary>
        event Action<IReadOnlyList<BillingPrice>> Products;
        event Action<string> NoProducts;
        /// <summary>Everything this account has bought, is owed, or still pays for.</summary>
        event Action<IReadOnlyList<PlayPurchase>> Purchases;
        event Action<string> NoPurchases;
        /// <summary>A purchase just now, or one that went through while the game ran.</summary>
        event Action<PlayPurchase> Bought;
        /// <summary>A purchase that came to nothing. The library does not always know which product it was (null).</summary>
        event Action<string, PlayRefusal, string> NotBought;

        void Connect();
        void AskProducts(IReadOnlyList<StoreProduct> products);
        void AskPurchases();
        void Buy(string productId);
        void Finish(PlayPurchase purchase, bool oneTime);
    }

    /// <summary>
    /// The real shop on a phone: Google Play, through Unity IAP (decision 4). It checks each receipt and turns what
    /// Google tells into the game's orders. An order comes again on every connection, and each time the player comes
    /// back to the game, until <see cref="Confirm"/> reaches Google. Nothing here gives goods or keeps a memory of its
    /// own: that is <see cref="Shop"/> and the save.
    /// </summary>
    public sealed class GoogleBilling : IBilling
    {
        readonly IPlayStore play;
        readonly string licenceKey, package;
        readonly HashSet<string> refused = new HashSet<string>();
        IReadOnlyList<StoreProduct> products = Array.Empty<StoreProduct>();
        Action<bool> restoreDone;
        /// <summary>The product being bought, and the one Google says the account has already.</summary>
        string buying, alreadyOwned;
        bool connected, priced, warned;

        public GoogleBilling(IPlayStore play, string licenceKey, string package)
        {
            this.play = play;
            this.licenceKey = licenceKey;
            this.package = package;
            play.Connected += OnConnected;
            play.Disconnected += OnDisconnected;
            play.Products += OnProducts;
            play.NoProducts += OnNoProducts;
            play.Purchases += OnPurchases;
            play.NoPurchases += OnNoPurchases;
            play.Bought += OnBought;
            play.NotBought += OnNotBought;
        }

        public string Name => "google";
        public event Action<IReadOnlyList<BillingPrice>> Priced;
        public event Action<string> Lost;
        public event Action<BillingOrder> Paid;
        public event Action<string, BillingResult, string> NotPaid;
        public event Action<IReadOnlyList<string>> Waiting;

        // ---------- the connection: prices first, then what the account has ----------

        public void Connect(IReadOnlyList<StoreProduct> list)
        {
            products = list;
            connected = priced = false;
            play.Connect();
        }

        void OnConnected()
        {
            connected = true;
            play.AskProducts(products);
        }

        void OnDisconnected(string reason)
        {
            connected = priced = false;
            EndRestore(false);
            Lost?.Invoke(reason);
        }

        void OnProducts(IReadOnlyList<BillingPrice> prices)
        {
            priced = true;
            var onSale = new List<BillingPrice>();
            foreach (var p in prices)
                if (TryProduct(p.id, out var known) && !known.restoreOnly) onSale.Add(p);
            Priced?.Invoke(onSale);
            play.AskPurchases();
        }

        void OnNoProducts(string reason)
        {
            if (!priced) Lost?.Invoke(reason);   // some without a price is no reason: the old game's products may be off sale
        }

        public void Refresh()
        {
            if (connected && priced) play.AskPurchases();
        }

        public void Restore(Action<bool> done)
        {
            if (!connected) { done(false); return; }
            restoreDone = done;
            play.AskPurchases();
        }

        void EndRestore(bool ok)
        {
            var done = restoreDone;
            restoreDone = null;
            done?.Invoke(ok);
        }

        void OnPurchases(IReadOnlyList<PlayPurchase> list)
        {
            string owned = alreadyOwned;
            alreadyOwned = null;
            var waiting = new List<string>();
            bool told = false;
            foreach (var p in list)
            {
                if (p.state == PlayState.Waiting) { waiting.Add(p.productId); continue; }
                told |= Deliver(p) && p.productId == owned;
            }
            Waiting?.Invoke(waiting);
            EndRestore(true);
            if (owned != null && !told) NotPaid?.Invoke(owned, BillingResult.Failed, "already_owned");
        }

        void OnNoPurchases(string reason)
        {
            string owned = alreadyOwned;
            alreadyOwned = null;
            EndRestore(false);
            if (owned != null) NotPaid?.Invoke(owned, BillingResult.Failed, "already_owned " + reason);
        }

        // ---------- buying ----------

        public void Buy(string productId)
        {
            buying = productId;
            play.Buy(productId);
        }

        void OnBought(PlayPurchase p)
        {
            bool mine = p.productId == buying;
            if (mine) buying = null;
            if (p.state == PlayState.Waiting) NotPaid?.Invoke(p.productId, BillingResult.Pending, "");
            else if (!Deliver(p) && mine) NotPaid?.Invoke(p.productId, BillingResult.Failed, "bad_receipt");
        }

        void OnNotBought(string productId, PlayRefusal why, string detail)
        {
            string id = TryProduct(productId, out _) ? productId : buying;
            buying = null;
            if (id == null) return;
            if (why == PlayRefusal.AlreadyOwned)
            {
                // paid for earlier and never given or never used up here: ask what the account has, that brings it
                alreadyOwned = id;
                play.AskPurchases();
                return;
            }
            NotPaid?.Invoke(id, why == PlayRefusal.Cancelled ? BillingResult.Cancelled
                              : why == PlayRefusal.Unavailable ? BillingResult.Unavailable : BillingResult.Failed, detail);
        }

        /// <summary>Hands on a paid purchase, if Google really signed it. A refused one is never confirmed, so if the
        /// money was real after all, Google gives it back after three days.</summary>
        bool Deliver(PlayPurchase p)
        {
            var receipt = PlayReceipt.Read(p.receipt);
            switch (PlayReceipt.Verify(receipt, licenceKey, package, p.productId, p.token))
            {
                case PlayReceipt.Check.Bad:
                    if (refused.Add(p.token ?? "")) Debug.LogWarning("[store] a receipt that Google did not sign for this purchase: " + p.productId);
                    return false;
                case PlayReceipt.Check.NoKey when !warned:
                    warned = true;
                    Debug.LogWarning("[store] no usable licence key in " + StoreConfig.ResourceName + ".asset: receipts are not checked");
                    break;
            }
            bool kept = p.state == PlayState.Kept || (TryProduct(p.productId, out var product) && product.oneTime && receipt != null && receipt.Acknowledged);
            Paid?.Invoke(new BillingOrder { productId = p.productId, orderId = OrderId(p.token), restored = kept, native = p });
            return true;
        }

        public void Confirm(BillingOrder order)
        {
            // when this does not get through, the order comes again and is confirmed then
            if (order.native is PlayPurchase p && !order.restored) play.Finish(p, TryProduct(p.productId, out var product) && product.oneTime);
        }

        /// <summary>Google's token is some 150 characters long; the save keeps a short fingerprint of it.</summary>
        public static string OrderId(string token)
        {
            if (string.IsNullOrEmpty(token)) return "";
            using var sha = new SHA256Managed();
            var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(token));
            var text = new StringBuilder("gp-", 35);
            for (int i = 0; i < 16; i++) text.Append(hash[i].ToString("x2"));
            return text.ToString();
        }

        bool TryProduct(string id, out StoreProduct product)
        {
            foreach (var p in products)
                if (p.id == id) { product = p; return true; }
            product = default;
            return false;
        }
    }
}
