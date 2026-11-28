using System;
using UnityEngine;

namespace MyriadOfDragons.Purchasing
{
    /// <summary>MT-85: what the server's Google Play verifier needs from a Unity IAP receipt. Unity wraps a Play purchase as
    /// <c>{"Store":"GooglePlay","TransactionID":"GPA.…","Payload":"{\"json\":\"{…\\\"purchaseToken\\\":\\\"…\\\"…}\",\"signature\":\"…\"}"}</c>. The server calls the Play Developer API with
    /// <c>purchases/products/{productId}/tokens/{purchaseToken}</c> (GooglePlayPurchaseVerifier), so the wrapper must not be sent as the token. Plain code with no SDK type, so it is tested in EditMode.</summary>
    public static class GooglePlayReceipt
    {
        [Serializable] private sealed class Wrapper { public string Store; public string TransactionID; public string Payload; }
        [Serializable] private sealed class PayloadBody { public string json; public string signature; }
        [Serializable] private sealed class PurchaseJson { public string orderId; public string purchaseToken; public string productId; public string packageName; }

        /// <summary>The Play purchase token inside a Unity receipt, or null when the receipt is not a Google Play one or is malformed.</summary>
        public static string PurchaseToken(string unityReceipt)
        {
            PurchaseJson p = Purchase(unityReceipt);
            return p != null && !string.IsNullOrEmpty(p.purchaseToken) ? p.purchaseToken : null;
        }

        /// <summary>The Google order id (GPA.…) inside the receipt, or null.</summary>
        public static string OrderId(string unityReceipt)
        {
            PurchaseJson p = Purchase(unityReceipt);
            return p != null && !string.IsNullOrEmpty(p.orderId) ? p.orderId : null;
        }

        /// <summary>The token to send to the server: the purchase token when the receipt is a Unity Google Play receipt, else the receipt as it came (a raw token already, or something the server will refuse as invalid).</summary>
        public static string TokenForServer(string receipt)
        {
            string token = PurchaseToken(receipt);
            return token ?? receipt;
        }

        private static PurchaseJson Purchase(string unityReceipt)
        {
            if (string.IsNullOrEmpty(unityReceipt) || unityReceipt[0] != '{') return null;
            try
            {
                Wrapper w = JsonUtility.FromJson<Wrapper>(unityReceipt);
                if (w == null || !string.Equals(w.Store, "GooglePlay", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(w.Payload)) return null;
                PayloadBody body = JsonUtility.FromJson<PayloadBody>(w.Payload);
                if (body == null || string.IsNullOrEmpty(body.json)) return null;
                return JsonUtility.FromJson<PurchaseJson>(body.json);
            }
            catch (Exception) { return null; }
        }
    }
}
