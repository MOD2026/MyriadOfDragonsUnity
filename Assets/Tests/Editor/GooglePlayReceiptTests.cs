using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Purchasing;
using MyriadOfDragons.Realm;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-85 step 1: the server verifies the Google Play purchase TOKEN, so the receipt Unity IAP hands over (a wrapper) is unwrapped before it is sent. Compile-checked only; NOT RUN (Unity freeze).</summary>
    public class GooglePlayReceiptTests
    {
        [Serializable] private sealed class Wrapper { public string Store; public string TransactionID; public string Payload; }
        [Serializable] private sealed class PayloadBody { public string json; public string signature; }
        [Serializable] private sealed class PurchaseJson { public string orderId; public string purchaseToken; public string productId; public string packageName; }

        /// <summary>A receipt shaped the way Unity IAP produces it for Google Play, built with the same escaping rules (JSON inside JSON inside JSON).</summary>
        private static string UnityReceipt(string token, string order = "GPA.1234-5678-9012-34567")
        {
            string inner = JsonUtility.ToJson(new PurchaseJson { orderId = order, purchaseToken = token, productId = "gems_150", packageName = "com.example.mod" });
            string payload = JsonUtility.ToJson(new PayloadBody { json = inner, signature = "c2ln" });
            return JsonUtility.ToJson(new Wrapper { Store = "GooglePlay", TransactionID = order, Payload = payload });
        }

        [TearDown]
        public void TearDown()
        {
            RealmCloudCode.TransportForTests = null;
            ReleaseFlags.SetSnapshotForTests(null);
        }

        [Test]
        public void ThePurchaseToken_IsTakenOutOfTheUnityWrapper()
        {
            string receipt = UnityReceipt("abcDEF.AO-J1Ozz_long.token");
            Assert.AreEqual("abcDEF.AO-J1Ozz_long.token", GooglePlayReceipt.PurchaseToken(receipt));
            Assert.AreEqual("GPA.1234-5678-9012-34567", GooglePlayReceipt.OrderId(receipt));
        }

        [Test]
        public void ARawToken_PassesUnchanged_AndAnythingElseIsNotMistakenForAWrapper()
        {
            Assert.AreEqual("rawtoken", GooglePlayReceipt.TokenForServer("rawtoken"));
            Assert.IsNull(GooglePlayReceipt.PurchaseToken("rawtoken"));
            Assert.IsNull(GooglePlayReceipt.PurchaseToken(null));
            Assert.IsNull(GooglePlayReceipt.PurchaseToken(string.Empty));
            Assert.IsNull(GooglePlayReceipt.PurchaseToken("{not json"));
        }

        [Test]
        public void AnotherStoresReceipt_IsNotUnwrapped()
        {
            string apple = JsonUtility.ToJson(new Wrapper { Store = "AppleAppStore", TransactionID = "1", Payload = "base64" });
            Assert.IsNull(GooglePlayReceipt.PurchaseToken(apple));
            Assert.AreEqual(apple, GooglePlayReceipt.TokenForServer(apple), "left as it came; the server refuses it as invalid");
        }

        [Test]
        public void AWrapperWithNoToken_FallsBackToTheReceipt_NotToANullTokenOnTheWire()
        {
            string receipt = UnityReceipt(string.Empty);
            Assert.IsNull(GooglePlayReceipt.PurchaseToken(receipt));
            Assert.AreEqual(receipt, GooglePlayReceipt.TokenForServer(receipt));
        }

        [Test]
        public void TheServerGateway_SendsTheTokenAndTheOrderId_NotTheWrapper()
        {
            ReleaseFlags.SetSnapshotForTests(ReleaseFlags.Defaults(true));
            Dictionary<string, object> sent = null; string endpoint = null;
            RealmCloudCode.TransportForTests = (e, r) => { endpoint = e; sent = r; return Task.FromResult<object>(null); };
            string receipt = UnityReceipt("the-purchase-token");
            var tx = new StoreTransaction { productId = "gems_150", transactionId = "GPA.1234-5678-9012-34567", receipt = receipt, store = "GooglePlay" };

            PurchaseServerResult res = new UnityPurchaseServerGateway().ValidateAndGrantAsync("req-1", tx).GetAwaiter().GetResult();

            Assert.AreEqual(UnityPurchaseServerGateway.Function, endpoint);
            Assert.AreEqual("the-purchase-token", sent["receiptToken"]);
            Assert.AreEqual("the-purchase-token", sent["purchaseToken"]);
            Assert.AreEqual("GPA.1234-5678-9012-34567", sent["orderId"]);
            Assert.AreEqual("gems_150", sent["productId"]);
            Assert.AreEqual(PurchaseServerState.Unavailable, res.State, "no answer is a retry, never a grant");
        }
    }
}
