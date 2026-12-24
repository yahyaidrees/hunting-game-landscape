using System;
using System.Collections.Generic;
using System.Linq;
using Game.Store;

namespace Game.Tests
{
    /// <summary>A shop that answers when the test says so.</summary>
    sealed class FakeBilling : IBilling
    {
        public string Name => "fake";
        public event Action<IReadOnlyList<BillingPrice>> Priced;
        public event Action<string> Lost;
        public event Action<BillingOrder> Paid;
        public event Action<string, BillingResult, string> NotPaid;
        public event Action<IReadOnlyList<string>> Waiting;

        public readonly List<string> confirmed = new List<string>();
        public string asked;
        public int connects, refreshes;
        public List<string> owned = new List<string>();

        public void Connect(IReadOnlyList<StoreProduct> products) => connects++;
        public void Buy(string productId) => asked = productId;
        public void Confirm(BillingOrder order) => confirmed.Add(order.orderId);
        public void Refresh() => refreshes++;
        public void Restore(Action<bool> done)
        {
            foreach (var id in owned) Deliver(id, "OLD-" + id, true);
            done(true);
        }

        public void Open(params string[] without) => Priced?.Invoke(StoreConfig.DefaultProducts()
            .Where(p => !p.restoreOnly && !without.Contains(p.id))
            .Select(p => new BillingPrice { id = p.id, text = "$" + p.plannedUsd, amount = Math.Round(p.plannedUsd, 2), currency = "USD" }).ToList());
        public void Lose() => Lost?.Invoke("test");
        public void Deliver(string productId, string orderId, bool restored = false) =>
            Paid?.Invoke(new BillingOrder { productId = productId, orderId = orderId, restored = restored });
        public void Refuse(string productId, BillingResult why) => NotPaid?.Invoke(productId, why, "test");
        public void NameWaiting(params string[] products) => Waiting?.Invoke(products);
    }
}
