using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Game.Economy;
using Game.Save;
using Game.Store;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// Google Play behind the shop: the receipts and their signature, and what each of Google's answers comes to on
    /// the player's save. The billing library itself only runs on a phone; <see cref="FakePlay"/> answers for it.
    /// </summary>
    public sealed class GoogleBillingTests
    {
        const string Package = "com.example.game";

        /// <summary>The billing library, answering when the test says so.</summary>
        sealed class FakePlay : IPlayStore
        {
            public event Action Connected;
            public event Action<string> Disconnected;
            public event Action<IReadOnlyList<BillingPrice>> Products;
            public event Action<string> NoProducts;
            public event Action<IReadOnlyList<PlayPurchase>> Purchases;
            public event Action<string> NoPurchases;
            public event Action<PlayPurchase> Bought;
            public event Action<string, PlayRefusal, string> NotBought;

            public int connects, asked;
            public string buying;
            public readonly List<string> finished = new List<string>();

            public void Connect() => connects++;
            public void AskProducts(IReadOnlyList<StoreProduct> products) { }
            public void AskPurchases() => asked++;
            public void Buy(string productId) => buying = productId;
            public void Finish(PlayPurchase p, bool oneTime) => finished.Add(p.token + (oneTime ? " keep" : " use up"));

            /// <summary>Connects and prices everything Google knows, the old game's products among them.</summary>
            public void Open(params PlayPurchase[] has)
            {
                Connected?.Invoke();
                Products?.Invoke(StoreConfig.DefaultProducts().Select(p => new BillingPrice { id = p.id, text = "₹85.00", amount = 85, currency = "INR" }).ToList());
                Tell(has);
            }
            public void Reach() => Connected?.Invoke();
            public void Lose(string why) => Disconnected?.Invoke(why);
            public void Unknown(string why) => NoProducts?.Invoke(why);
            public void Tell(params PlayPurchase[] has) => Purchases?.Invoke(has);
            public void TellNothing(string why) => NoPurchases?.Invoke(why);
            public void Sell(PlayPurchase p) => Bought?.Invoke(p);
            public void Refuse(string id, PlayRefusal why) => NotBought?.Invoke(id, why, "test");
        }

        static RSACryptoServiceProvider google, somebody;
        static string licenceKey;
        string dir;
        FakePlay play;
        readonly List<PurchaseReport> reports = new List<PurchaseReport>();

        static int Gems => Wallet.Get(Currency.Gems);

        [OneTimeSetUp]
        public void MakeKeys()
        {
            google = new RSACryptoServiceProvider(2048);
            somebody = new RSACryptoServiceProvider(1024);
            licenceKey = LicenceKey(google);
        }

        [OneTimeTearDown]
        public void DropKeys() { google.Dispose(); somebody.Dispose(); }

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "fotj-play-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveGame.UsePath(Path.Combine(dir, SaveGame.FileName));
            NewSave();
            play = new FakePlay();
            Shop.UseBilling(new GoogleBilling(play, licenceKey, Package));
            reports.Clear();
            Shop.Finished += reports.Add;
            Shop.Begin();
        }

        [TearDown]
        public void TearDown()
        {
            Shop.Finished -= reports.Add;
            Shop.UseBilling(null);
            SaveGame.UsePath(null);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        static void NewSave()
        {
            SaveGame.DeleteFiles();
            SaveGame.Data.wallet = new WalletData();
            SaveGame.Data.entitlements = new EntitlementData();
            SaveGame.Data.huntsDone.Clear();
            Login.Begin();
        }

        // ---------- receipts as Google Play and Unity IAP write them ----------

        static byte[] Der(byte kind, params byte[][] parts)
        {
            var body = parts.SelectMany(p => p).ToArray();
            var head = new List<byte> { kind };
            if (body.Length < 0x80) head.Add((byte)body.Length);
            else if (body.Length < 0x100) head.AddRange(new byte[] { 0x81, (byte)body.Length });
            else head.AddRange(new byte[] { 0x82, (byte)(body.Length >> 8), (byte)body.Length });
            return head.Concat(body).ToArray();
        }

        static string LicenceKey(RSACryptoServiceProvider rsa)
        {
            var k = rsa.ExportParameters(false);
            var rsaEncryption = new byte[] { 0x06, 0x09, 0x2a, 0x86, 0x48, 0x86, 0xf7, 0x0d, 0x01, 0x01, 0x01, 0x05, 0x00 };
            var numbers = Der(0x30, Der(0x02, new byte[] { 0 }, k.Modulus), Der(0x02, k.Exponent));
            return Convert.ToBase64String(Der(0x30, Der(0x30, rsaEncryption), Der(0x03, new byte[] { 0 }, numbers)));
        }

        static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("/", "\\/") + "\"";

        static string Receipt(string product, string token, RSACryptoServiceProvider signer, string package = Package, bool acknowledged = false)
        {
            string json = $"{{\"orderId\":\"GPA.3300-1111-2222-33333\",\"packageName\":\"{package}\",\"productId\":\"{product}\",\"purchaseTime\":1800000000000,"
                        + $"\"purchaseState\":0,\"purchaseToken\":\"{token}\",\"quantity\":1,\"acknowledged\":{(acknowledged ? "true" : "false")}}}";
            string signature = Convert.ToBase64String(signer.SignHash(new SHA1Managed().ComputeHash(Encoding.UTF8.GetBytes(json)), "1.3.14.3.2.26"));
            string payload = $"{{\"json\":{Quote(json)},\"signature\":{Quote(signature)},\"skuDetails\":[{Quote("{\"title\":\"x\"}")}]}}";
            return $"{{\"Payload\":{Quote(payload)},\"Store\":\"GooglePlay\",\"TransactionID\":\"{token}\"}}";
        }

        static PlayPurchase Purchase(string product, string token, PlayState state = PlayState.Paid, bool acknowledged = false) => new PlayPurchase
        {
            productId = product, token = token, state = state, receipt = Receipt(product, token, google, Package, acknowledged),
        };

        static PlayReceipt.Check Verify(string receipt, string key, string product = "gems_1", string token = "tok") =>
            PlayReceipt.Verify(PlayReceipt.Read(receipt), key, Package, product, token);

        [Test]
        public void OnlyGooglesOwnSignatureForThisPurchaseCounts()
        {
            string good = Receipt("gems_1", "tok", google);
            Assert.AreEqual(PlayReceipt.Check.Good, Verify(good, licenceKey));
            Assert.AreEqual(PlayReceipt.Check.Good, Verify(good, " " + licenceKey.Insert(64, "\n") + "\n"), "a key pasted over several lines");

            Assert.AreEqual(PlayReceipt.Check.Bad, Verify(Receipt("gems_1", "tok", somebody), licenceKey), "signed by somebody else");
            Assert.AreEqual(PlayReceipt.Check.Bad, Verify(good.Replace("1800000000000", "1800000000001"), licenceKey), "changed after it was signed");
            Assert.AreEqual(PlayReceipt.Check.Bad, Verify(good, licenceKey, "gems_5"), "a small pack's receipt for a large pack");
            Assert.AreEqual(PlayReceipt.Check.Bad, Verify(good, licenceKey, "gems_1", "another"), "another purchase's receipt");
            Assert.AreEqual(PlayReceipt.Check.Bad, Verify(Receipt("gems_1", "tok", google, "com.other.game"), licenceKey), "another game's receipt");
            foreach (var junk in new[] { null, "", "junk", "{}", "{\"Payload\":\"\"}", "{\"Payload\":\"{}\"}" })
                Assert.AreEqual(PlayReceipt.Check.Bad, Verify(junk, licenceKey), "not a receipt: " + junk);
        }

        [Test]
        public void AKeyThatIsNoneIsSaid()
        {
            string good = Receipt("gems_1", "tok", google);
            foreach (var key in new[] { null, "", "  ", "not a key", "AAAA", licenceKey.Substring(0, 200), Convert.ToBase64String(new byte[300]) })
            {
                Assert.IsFalse(PlayReceipt.TryKey(key, out _), "key: " + key);
                Assert.AreEqual(PlayReceipt.Check.NoKey, Verify(good, key));
            }
            Assert.IsTrue(PlayReceipt.TryKey(licenceKey, out var k));
            Assert.AreEqual(256, k.Modulus.Length);
        }

        // ---------- the connection ----------

        [Test]
        public void PricesOpenTheShopAndTheOldGamesProductsStayOut()
        {
            Assert.AreEqual(1, play.connects);
            Assert.AreEqual(ShopState.Connecting, Shop.State);
            play.Open();
            Assert.AreEqual(ShopState.Ready, Shop.State);
            Assert.AreEqual("google", Shop.BillingName);
            Assert.AreEqual(1, play.asked, "it asks what the account has");
            Assert.AreEqual("₹85.00", Shop.PriceText("gems_1"));
            Assert.AreEqual("INR 85", Shop.PlainPrice("gems_1"));
            Assert.IsNull(Shop.PriceText(StoreConfig.OldRemoveAds));

            play.Unknown("some products were not found");
            Assert.AreEqual(ShopState.Ready, Shop.State, "the old products may be off sale");
        }

        [Test]
        public void WithoutGoogleTheShopIsLostAndTriesAgain()
        {
            play.Lose("billing unavailable");
            Assert.AreEqual(ShopState.Lost, Shop.State);
            Shop.Retry();
            play.Reach();
            play.Unknown("no products");
            Assert.AreEqual(ShopState.Lost, Shop.State, "connected, but nothing is on sale");
            Shop.Retry();
            play.Open();
            Assert.AreEqual(ShopState.Ready, Shop.State);
            Assert.AreEqual(3, play.connects);
        }

        // ---------- buying ----------

        [Test]
        public void APurchaseIsPaidOutSavedAndUsedUp()
        {
            play.Open();
            Assert.IsTrue(Shop.Buy("gems_1"));
            Assert.AreEqual("gems_1", play.buying);
            play.Sell(Purchase("gems_1", "tok1"));
            Assert.AreEqual(80, Gems);
            Assert.AreEqual("tok1 use up", play.finished.Single());
            Assert.IsNull(Shop.Buying);
            string noted = SaveGame.Data.store.orders.Single();
            Assert.AreEqual(GoogleBilling.OrderId("tok1"), noted);
            Assert.AreEqual(35, noted.Length, "the save keeps a fingerprint, not the token");

            play.Tell(Purchase("gems_1", "tok1"));
            Assert.AreEqual(80, Gems, "Google did not hear it: the order comes again and is not paid twice");
            Assert.AreEqual(2, play.finished.Count, "it is confirmed again");
            play.Sell(Purchase("gems_1", "tok2"));
            Assert.AreEqual(160, Gems, "a new purchase is a new order");
        }

        [Test]
        public void AOneTimeProductIsKeptAndNotUsedUp()
        {
            play.Open();
            Shop.Buy(StoreConfig.NoAds);
            play.Sell(Purchase(StoreConfig.NoAds, "tok"));
            Assert.IsTrue(SaveGame.Data.entitlements.noAds);
            Assert.AreEqual("tok keep", play.finished.Single());
        }

        [Test]
        public void AMadeUpPurchaseGivesNothing()
        {
            play.Open();
            Shop.Buy("gems_5");
            var fake = Purchase("gems_5", "tok");
            fake.receipt = Receipt("gems_5", "tok", somebody);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("did not sign"));
            play.Sell(fake);
            Assert.AreEqual(0, Gems);
            Assert.AreEqual(BillingResult.Failed, reports.Single().result);
            Assert.IsNull(Shop.Buying);
            play.Tell(fake);
            Assert.AreEqual(0, Gems);
            Assert.IsEmpty(play.finished, "never confirmed: real money would come back after three days");
            Assert.AreEqual(1, reports.Count, "said once");
        }

        [Test]
        public void WithoutAKeyPurchasesStillWork()
        {
            Shop.UseBilling(new GoogleBilling(play = new FakePlay(), "", Package));
            Shop.Begin();
            play.Open();
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("licence key"));
            play.Sell(Purchase("gems_1", "tok"));
            Assert.AreEqual(80, Gems);
        }

        [TestCase(PlayRefusal.Cancelled, BillingResult.Cancelled)]
        [TestCase(PlayRefusal.Unavailable, BillingResult.Unavailable)]
        [TestCase(PlayRefusal.Failed, BillingResult.Failed)]
        public void ARefusalIsToldForTheProductBeingBought(PlayRefusal why, BillingResult told)
        {
            play.Open();
            Shop.Buy("gems_2");
            play.Refuse("a-purchase-token-instead-of-a-product", why);
            Assert.AreEqual("gems_2", reports.Single().productId);
            Assert.AreEqual(told, reports.Single().result);
            Assert.IsNull(Shop.Buying);
            play.Refuse(null, why);
            Assert.AreEqual(1, reports.Count, "nothing was being bought");
        }

        [Test]
        public void ASlowPaymentWaitsAndIsGivenWhenThePlayerComesBack()
        {
            play.Open();
            Shop.Buy("gems_3");
            play.Sell(Purchase("gems_3", "tok", PlayState.Waiting));
            Assert.AreEqual(BillingResult.Pending, reports.Single().result);
            Assert.IsTrue(Shop.Waits("gems_3"));
            Assert.IsFalse(Shop.CanBuy("gems_3"));
            Assert.AreEqual(0, Gems);

            int asked = play.asked;
            Shop.Begin();
            Assert.AreEqual(asked + 1, play.asked, "the farm opens again: it asks");
            play.Tell(Purchase("gems_3", "tok", PlayState.Waiting));
            Assert.IsTrue(Shop.Waits("gems_3"));
            play.Tell(Purchase("gems_3", "tok"));
            Assert.AreEqual(460, Gems);
            Assert.IsFalse(Shop.Waits("gems_3"));
            Assert.AreEqual("tok use up", play.finished.Single());
        }

        [Test]
        public void SomethingPaidEarlierAndNeverGivenComesWhenItIsBoughtAgain()
        {
            play.Open();
            Shop.Buy("gems_1");
            play.Refuse("gems_1", PlayRefusal.AlreadyOwned);
            Assert.AreEqual("gems_1", Shop.Buying, "it looks first");
            play.Tell(Purchase("gems_1", "old"));
            Assert.AreEqual(80, Gems);
            Assert.IsNull(Shop.Buying);
            Assert.AreEqual(BillingResult.Paid, reports.Single().result);

            Shop.Buy("gems_1");
            play.Refuse("gems_1", PlayRefusal.AlreadyOwned);
            play.Tell();
            Assert.IsNull(Shop.Buying, "nothing there after all");
            Assert.AreEqual(BillingResult.Failed, reports.Last().result);

            Shop.Buy("gems_1");
            play.Refuse("gems_1", PlayRefusal.AlreadyOwned);
            play.TellNothing("no connection");
            Assert.IsNull(Shop.Buying);
            Assert.AreEqual(3, reports.Count);
        }

        // ---------- a new phone, the old game ----------

        [Test]
        public void AnAccountsPurchasesComeBackOnANewPhone()
        {
            play.Open(Purchase(StoreConfig.OldRemoveAds, "a", PlayState.Kept, true),
                      Purchase(StoreConfig.OldUnlockAll, "b", PlayState.Paid, true));   // the package did not know that product
            Assert.IsTrue(SaveGame.Data.entitlements.noAds);
            Assert.IsTrue(SaveGame.Data.Owns("scope_6x"));
            Assert.IsTrue(reports.All(r => r.restored));
            Assert.AreEqual(2, reports.Count);
            Assert.IsEmpty(play.finished, "Google knows of them already");

            int restored = -1;
            Shop.Restored += (ok, n) => restored = ok ? n : -2;
            Assert.IsTrue(Shop.Restore());
            play.Tell(Purchase(StoreConfig.OldRemoveAds, "a", PlayState.Kept, true));
            Assert.AreEqual(1, restored);
            Assert.AreEqual(2, reports.Count, "nothing is given or told twice");
            Assert.IsTrue(Shop.Restore());
            play.TellNothing("no connection");
            Assert.AreEqual(-2, restored);
            Assert.IsTrue(Shop.Restore());
            play.Lose("gone");
            Assert.AreEqual(-2, restored, "a lost connection ends the asking");
            Shop.Retry();
            play.Open();
            Assert.IsTrue(Shop.Restore(), "and it can be asked again");
        }
    }
}
