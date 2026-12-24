using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Game.Store
{
    /// <summary>
    /// Google Play's receipt of one purchase, and the check that Google signed it (decision 4). Play signs each
    /// purchase with the app's own key; its public half is the licence key in Play Console. A purchase made up by a
    /// "free purchases" tool has no such signature. The check runs on the phone: it stops those tools, not somebody
    /// who changes the game itself.
    /// </summary>
    public sealed class PlayReceipt
    {
        public enum Check
        {
            Good,
            /// <summary>There is no usable licence key to check it with.</summary>
            NoKey,
            /// <summary>Not readable, for another app, product or purchase, or not signed by Google.</summary>
            Bad,
        }

        /// <summary>The names are Google's: this is its purchase JSON.</summary>
        [Serializable]
        sealed class Purchase
        {
            public string packageName = "";
            public string productId = "";
            public string purchaseToken = "";
            public bool acknowledged;
        }

        /// <summary>Unity's wrapping around it.</summary>
        [Serializable] sealed class Wrapped { public string Payload = ""; }
        [Serializable] sealed class Signed { public string json = "", signature = ""; }

        Purchase purchase;
        string json, signature;

        /// <summary>Google was told of this purchase before: the account has it, it is not bought just now.</summary>
        public bool Acknowledged => purchase.acknowledged;

        /// <summary>Reads the receipt as the billing library gives it (null: not one).</summary>
        public static PlayReceipt Read(string receipt)
        {
            try
            {
                var signed = JsonUtility.FromJson<Signed>(JsonUtility.FromJson<Wrapped>(receipt).Payload);
                var p = JsonUtility.FromJson<Purchase>(signed.json);
                return p == null || string.IsNullOrEmpty(p.purchaseToken) ? null : new PlayReceipt { purchase = p, json = signed.json, signature = signed.signature };
            }
            catch (Exception) { return null; }
        }

        /// <summary>Whether Google signed this receipt, and for this very purchase.</summary>
        public static Check Verify(PlayReceipt r, string licenceKey, string package, string productId, string token)
        {
            if (!TryKey(licenceKey, out var key)) return Check.NoKey;
            if (r == null || r.purchase.packageName != package || r.purchase.productId != productId || r.purchase.purchaseToken != token) return Check.Bad;
            try
            {
                using var rsa = new RSACryptoServiceProvider();
                rsa.ImportParameters(key);
                using var sha = new SHA1Managed();   // Play signs with SHA1withRSA
                return rsa.VerifyHash(sha.ComputeHash(Encoding.UTF8.GetBytes(r.json)), null, Convert.FromBase64String(r.signature)) ? Check.Good : Check.Bad;
            }
            catch (Exception) { return Check.Bad; }
        }

        /// <summary>The licence key as Play Console shows it: one long line of Base64, an RSA public key inside.</summary>
        public static bool TryKey(string base64, out RSAParameters key)
        {
            key = default;
            if (string.IsNullOrWhiteSpace(base64)) return false;
            try
            {
                var der = Convert.FromBase64String(base64);
                int at = 0;
                Enter(der, ref at, 0x30);                        // the key: which algorithm, then its bits
                int algorithm = Enter(der, ref at, 0x30);
                at += algorithm;
                Enter(der, ref at, 0x03);
                if (der[at++] != 0) return false;                // a whole number of bytes
                Enter(der, ref at, 0x30);
                key.Modulus = Number(der, ref at);
                key.Exponent = Number(der, ref at);
                return key.Modulus.Length >= 128 && key.Exponent.Length > 0;
            }
            catch (Exception) { return false; }
        }

        /// <summary>Goes into the next part, which must be of this kind; returns how long it is.</summary>
        static int Enter(byte[] der, ref int at, byte kind)
        {
            if (der[at++] != kind) throw new FormatException();
            int length = der[at++];
            if (length < 0x80) return length;
            int bytes = length & 0x7f;
            length = 0;
            while (bytes-- > 0) length = checked((length << 8) | der[at++]);
            return length;
        }

        static byte[] Number(byte[] der, ref int at)
        {
            int length = Enter(der, ref at, 0x02);
            int from = at;
            at += length;
            while (length > 1 && der[from] == 0) { from++; length--; }   // a leading zero only says "not negative"
            var n = new byte[length];
            Array.Copy(der, from, n, 0, length);
            return n;
        }
    }
}
