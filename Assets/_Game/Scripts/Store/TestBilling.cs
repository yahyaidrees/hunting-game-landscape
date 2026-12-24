#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;

namespace Game.Store
{
    /// <summary>
    /// The editor's shop: no account and no money. It answers the way Google Play does: the planned prices after a
    /// moment, a paid order that comes again until it is confirmed, one-time products that stay owned, and every way
    /// a purchase can end. The menu Game > Store picks what the next purchase does. It remembers until Unity closes.
    /// </summary>
    public sealed class TestBilling : IBilling
    {
        public enum Answer { Pays, PlayerCancels, PaymentWaits, Fails, NoConnection }

        const string AnswerKey = "fotj.test_shop.answer", OwnedKey = "fotj.test_shop.owned", OrdersKey = "fotj.test_shop.orders";
        const float ConnectSeconds = 0.5f, PaySeconds = 0.8f;

        /// <summary>What the next purchase does.</summary>
        public static Answer Next
        {
            get => (Answer)SessionState.GetInt(AnswerKey, 0);
            set => SessionState.SetInt(AnswerKey, (int)value);
        }

        static TestBilling active;
        IReadOnlyList<StoreProduct> products = Array.Empty<StoreProduct>();

        public TestBilling() => active = this;

        public string Name => "test";
        public event Action<IReadOnlyList<BillingPrice>> Priced;
        public event Action<string> Lost;
        public event Action<BillingOrder> Paid;
        public event Action<string, BillingResult, string> NotPaid;
        public event Action<IReadOnlyList<string>> Waiting;

        public void Connect(IReadOnlyList<StoreProduct> list)
        {
            products = list;
            Later(ConnectSeconds, () =>
            {
                if (Next == Answer.NoConnection) { Lost?.Invoke("test_no_connection"); return; }
                Priced?.Invoke(list.Where(p => !p.restoreOnly).Select(p => new BillingPrice
                {
                    id = p.id, amount = p.plannedUsd, currency = "USD", text = "$" + p.plannedUsd.ToString("0.00", CultureInfo.InvariantCulture),
                }).ToList());
                Deliver();
                NameOwned();
            });
        }

        /// <summary>What this account has: the one-time products, and the payments still on their way.</summary>
        void NameOwned()
        {
            foreach (var id in Owned) Paid?.Invoke(new BillingOrder { productId = id, orderId = "TEST-" + id, restored = true });
            Waiting?.Invoke(Orders.Where(o => o.waits).Select(o => o.product).ToList());
        }

        public void Buy(string productId) => Later(PaySeconds, () =>
        {
            switch (Next)
            {
                case Answer.PlayerCancels: NotPaid?.Invoke(productId, BillingResult.Cancelled, "test"); return;
                case Answer.Fails: NotPaid?.Invoke(productId, BillingResult.Failed, "test"); return;
                case Answer.NoConnection: NotPaid?.Invoke(productId, BillingResult.Unavailable, "test"); return;
            }
            bool waits = Next == Answer.PaymentWaits;
            bool oneTime = products.Any(p => p.id == productId && p.oneTime);
            var orders = Orders;
            orders.Add((productId, oneTime ? "TEST-" + productId : "TEST-" + DateTime.UtcNow.Ticks, waits));
            Orders = orders;
            if (waits) NotPaid?.Invoke(productId, BillingResult.Pending, "test");
            else Deliver();
        });

        /// <summary>Paid orders not confirmed yet, each with the same id every time.</summary>
        void Deliver()
        {
            foreach (var (product, order, waits) in Orders)
                if (!waits) Paid?.Invoke(new BillingOrder { productId = product, orderId = order });
        }

        public void Confirm(BillingOrder order)
        {
            var orders = Orders;
            if (orders.RemoveAll(o => o.order == order.orderId) == 0) return;
            Orders = orders;
            if (!products.Any(p => p.id == order.productId && p.oneTime)) return;
            var owned = Owned;
            if (!owned.Contains(order.productId)) owned.Add(order.productId);
            Owned = owned;
        }

        public void Refresh() => Later(ConnectSeconds, () =>
        {
            if (Next == Answer.NoConnection) return;
            Deliver();
            NameOwned();
        });

        public void Restore(Action<bool> done) => Later(ConnectSeconds, () =>
        {
            if (Next == Answer.NoConnection) { done(false); return; }
            NameOwned();
            done(true);
        });

        // ---------- the menu ----------

        public static int WaitingPayments => Orders.Count(o => o.waits);

        /// <summary>The waiting payments go through (the player paid at the counter).</summary>
        public static void LetWaitingThrough()
        {
            Orders = Orders.Select(o => (o.product, o.order, false)).ToList();
            active?.Deliver();
        }

        /// <summary>Makes this account the owner of a product, as if bought long ago (the old game's removeads).</summary>
        public static void Own(string productId)
        {
            var owned = Owned;
            if (!owned.Contains(productId)) owned.Add(productId);
            Owned = owned;
        }

        /// <summary>A new account that has bought nothing.</summary>
        public static void Forget() { Orders = new List<(string, string, bool)>(); Owned = new List<string>(); Next = Answer.Pays; }

        // ---------- its memory ----------

        static List<string> Owned
        {
            get => SessionState.GetString(OwnedKey, "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            set => SessionState.SetString(OwnedKey, string.Join("|", value));
        }

        static List<(string product, string order, bool waits)> Orders
        {
            get => SessionState.GetString(OrdersKey, "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)
                               .Select(s => s.Split('/')).Where(a => a.Length == 3).Select(a => (a[0], a[1], a[2] == "1")).ToList();
            set => SessionState.SetString(OrdersKey, string.Join("|", value.Select(o => $"{o.product}/{o.order}/{(o.waits ? 1 : 0)}")));
        }

        /// <summary>Like the real shop, it never answers within the call. Nothing comes after Play mode has ended.</summary>
        static void Later(float seconds, Action then)
        {
            double at = EditorApplication.timeSinceStartup + seconds;
            void Step()
            {
                if (!EditorApplication.isPlaying) { EditorApplication.update -= Step; return; }
                if (EditorApplication.timeSinceStartup < at) return;
                EditorApplication.update -= Step;
                then();
            }
            EditorApplication.update += Step;
        }
    }
}
#endif
