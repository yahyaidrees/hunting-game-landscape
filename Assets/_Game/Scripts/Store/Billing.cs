using System;
using System.Collections.Generic;

namespace Game.Store
{
    /// <summary>How a purchase ended.</summary>
    public enum BillingResult
    {
        Paid,
        /// <summary>The player closed the payment sheet.</summary>
        Cancelled,
        /// <summary>The payment is not through yet (cash at a shop, a slow card); it is delivered when it is.</summary>
        Pending,
        /// <summary>No connection to the store, or the product is not on sale there.</summary>
        Unavailable,
        Failed,
    }

    /// <summary>A product's price as Google Play gives it for this player.</summary>
    public struct BillingPrice
    {
        public string id;
        /// <summary>Ready to show: "$0.99", "Rs 280".</summary>
        public string text;
        public string currency;
        public double amount;
    }

    /// <summary>A paid order to deliver. It is delivered again on every connection until it is confirmed.</summary>
    public sealed class BillingOrder
    {
        public string productId;
        /// <summary>The store's own id for this order: the same each time it is delivered.</summary>
        public string orderId;
        /// <summary>The account already had it when the game connected (not bought just now).</summary>
        public bool restored;
        /// <summary>The billing library's own object, for <see cref="IBilling.Confirm"/>.</summary>
        public object native;
    }

    /// <summary>
    /// The way to a real shop. <see cref="Shop"/> speaks only to this, so the game does not depend on the billing
    /// library: Google Play on phones, the test store in the editor, a fake in the tests.
    /// </summary>
    public interface IBilling
    {
        /// <summary>For analytics: "google", "test".</summary>
        string Name { get; }
        /// <summary>Connected, with the products on sale and their prices (again whenever they change).</summary>
        event Action<IReadOnlyList<BillingPrice>> Priced;
        /// <summary>The connection failed or was lost; the reason is for analytics.</summary>
        event Action<string> Lost;
        /// <summary>A paid order, its receipt checked: give the goods, save, then <see cref="Confirm"/> it.</summary>
        event Action<BillingOrder> Paid;
        /// <summary>A purchase that did not end in an order: the product, why, and a detail for analytics.</summary>
        event Action<string, BillingResult, string> NotPaid;
        /// <summary>All products whose payment is still on its way, each time the shop is asked what this account bought
        /// (one that is no longer in the list was dropped, at the counter or by the bank).</summary>
        event Action<IReadOnlyList<string>> Waiting;

        void Connect(IReadOnlyList<StoreProduct> products);
        void Buy(string productId);
        /// <summary>Tells the shop the goods are given and saved (it uses up a consumable, so it can be bought again).</summary>
        void Confirm(BillingOrder order);
        /// <summary>Asks for paid orders that came while nobody looked (a payment that went through at a counter). They
        /// come as <see cref="Paid"/> and <see cref="Waiting"/>.</summary>
        void Refresh();
        /// <summary>Asks again for what this account owns; each comes as a restored <see cref="Paid"/>.</summary>
        void Restore(Action<bool> done);
    }
}
