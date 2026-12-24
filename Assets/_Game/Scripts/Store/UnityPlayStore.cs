using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Purchasing;

namespace Game.Store
{
    /// <summary>
    /// <see cref="IPlayStore"/> on Unity IAP. The package stays at 5.3.1: from 5.4 on it reports every purchase to
    /// Unity, whatever the player chose under Privacy (Docs/DecisionsLog.md, 2026-12-25). Nothing here may start
    /// Unity Gaming Services either: the package would send its diagnostics through them.
    /// </summary>
    public sealed class UnityPlayStore : IPlayStore
    {
        /// <summary>The shop tries again by itself, at its own pace, and says so on the screen.</summary>
        sealed class Once : IRetryPolicy
        {
            public Task<bool> ShouldRetry(IRetryPolicyInformation info) => Task.FromResult(false);
        }

        readonly StoreController store;

        public event Action Connected;
        public event Action<string> Disconnected;
        public event Action<IReadOnlyList<BillingPrice>> Products;
        public event Action<string> NoProducts;
        public event Action<IReadOnlyList<PlayPurchase>> Purchases;
        public event Action<string> NoPurchases;
        public event Action<PlayPurchase> Bought;
        public event Action<string, PlayRefusal, string> NotBought;

        /// <param name="storeName">Always named: without a name, a build that lacks the package's settings file gets
        /// its pretend shop, where everything is free.</param>
        public UnityPlayStore(string storeName = GooglePlay.Name)
        {
            store = UnityIAPServices.StoreController(storeName);
            store.SetStoreReconnectionRetryPolicyOnDisconnection(new Once());
            store.ProcessPendingOrdersOnPurchasesFetched(false);   // they come with the list, each time and not only once
            store.OnStoreConnected += () => Connected?.Invoke();
            store.OnStoreDisconnected += d => Disconnected?.Invoke(d.Message);
            store.OnProductsFetched += list => Products?.Invoke(list.Where(p => p.availableToPurchase).Select(p => new BillingPrice
            {
                id = p.definition.id, text = p.metadata.localizedPriceString, currency = p.metadata.isoCurrencyCode, amount = (double)p.metadata.localizedPrice,
            }).ToList());
            store.OnProductsFetchFailed += f => NoProducts?.Invoke(f.FailureReason);
            store.OnPurchasesFetched += o => Purchases?.Invoke(o.PendingOrders.Select(x => Read(x, PlayState.Paid))
                .Concat(o.ConfirmedOrders.Select(x => Read(x, PlayState.Kept)))
                .Concat(o.DeferredOrders.Select(x => Read(x, PlayState.Waiting))).ToList());
            store.OnPurchasesFetchFailed += f => NoPurchases?.Invoke(f.Message);
            store.OnPurchasePending += o => Bought?.Invoke(Read(o, PlayState.Paid));
            store.OnPurchaseDeferred += o => Bought?.Invoke(Read(o, PlayState.Waiting));
            store.OnPurchaseFailed += o => NotBought?.Invoke(ProductOf(o)?.id, Why(o.FailureReason), o.FailureReason + " " + o.Details);
            store.OnPurchaseConfirmed += o =>
            {
                if (o is FailedOrder f && f.FailureReason != PurchaseFailureReason.ExistingPurchasePending)
                    Debug.LogWarning("[store] Google did not take a confirmation, it is tried again later: " + f.FailureReason + " " + f.Details);
            };
        }

        public async void Connect()
        {
            try { await store.Connect(); }
            catch (Exception e) { Disconnected?.Invoke(e.Message); }
        }

        public void AskProducts(IReadOnlyList<StoreProduct> products) =>
            store.FetchProducts(products.Select(p => new ProductDefinition(p.id, p.oneTime ? ProductType.NonConsumable : ProductType.Consumable)).ToList(), new Once());

        public void AskPurchases() => store.FetchPurchases();
        public void Buy(string productId) => store.PurchaseProduct(productId);

        public void Finish(PlayPurchase purchase, bool oneTime)
        {
            if (!(purchase.native is PendingOrder order)) return;
            // Google did not name this product (it was taken off sale), so the package does not know that it must be
            // used up and would only mark it as seen: it could never be bought again
            if (!oneTime && ProductOf(order)?.type != ProductType.Consumable) return;
            store.ConfirmPurchase(order);
        }

        static PlayPurchase Read(Order o, PlayState state) => new PlayPurchase
        {
            productId = ProductOf(o)?.id, token = o.Info.TransactionID, receipt = o.Info.Receipt, state = state, native = o,
        };

        static ProductDefinition ProductOf(Order o)
        {
            var items = o.CartOrdered.Items();
            return items.Count > 0 ? items[0].Product?.definition : null;
        }

        static PlayRefusal Why(PurchaseFailureReason why) => why switch
        {
            PurchaseFailureReason.UserCancelled => PlayRefusal.Cancelled,
            PurchaseFailureReason.DuplicateTransaction => PlayRefusal.AlreadyOwned,
            PurchaseFailureReason.StoreNotConnected or PurchaseFailureReason.PurchasingUnavailable or PurchaseFailureReason.ProductUnavailable => PlayRefusal.Unavailable,
            _ => PlayRefusal.Failed,
        };
    }
}
