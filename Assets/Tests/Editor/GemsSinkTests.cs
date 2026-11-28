using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Purchasing;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>The Gems sinks on the two-bucket wallet (MT-20): Shop potions and stub items, VIP plans, display. Fake wallet calls complete synchronously, so an async purchase finishes inside the test call.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class GemsSinkTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;
        private FakeWallet _server;
        private GemsWallet _wallet;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);      // MT-87: the Stamina ladder needs the review-build switch (a store build refuses it until connected)
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsGemsSink_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            VipSubscriptionOpenValues.SetNowUtcTicksForTests(null);
            PaidPurchaseRecovery.RecoveredPackReceipts.Clear();
            _server = new FakeWallet();
            _wallet = new GemsWallet(() => SaveSystem.CurrentProfile.gems, v => { SaveSystem.CurrentProfile.gems = v; SaveSystem.Save(SaveSystem.CurrentProfile); }, _server, _server, new MemoryWalletLocalStore());
            WalletServices.ForTests(_wallet);
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            PaidPurchaseRecovery.RecoveredPackReceipts.Clear();
            WalletServices.ForTests(null);
            VipSubscriptionOpenValues.SetNowUtcTicksForTests(null);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private ShopPresenter SpawnShop(PlayerProfile profile)
        {
            var go = new GameObject("ShopPresenterUnderTest_GemsSink");
            _spawned.Add(go);
            var shop = go.AddComponent<ShopPresenter>();
            shop.Initialize(profile, onBackToHome: null);
            GameObject shopCanvas = GameObject.Find("ShopCanvas");
            if (shopCanvas != null) _spawned.Add(shopCanvas);
            return shop;
        }

        private static readonly string PotionSku = ShopStaminaCatalog.SkuIdForGemCost(30);

        // ---------- display ----------

        [Test]
        public void Display_IsFreeGemsPlusThePaidBalance()
        {
            _server.Paid = 300;
            _wallet.RefreshAsync().GetAwaiter().GetResult();
            Assert.AreEqual(400, WalletServices.DisplayedWith(100));
            Assert.AreEqual(300, WalletServices.DisplayedWith(0));
        }

        // ---------- Shop: potions and the stub items ----------

        [Test]
        public void Shop_FreeGemsCoverIt_UsesTheOldPath_AndNeverCallsTheServer()
        {
            PlayerProfile p = SaveSystem.CurrentProfile; p.gems = 500;
            SpawnShop(p).PurchaseForTests(PotionSku);
            Assert.AreEqual(470, p.gems);
            Assert.AreEqual(0, _server.SpendCalls);
        }

        [Test]
        public void Shop_PartlyPaid_TakesFreeFirstThenPaid_AndGrantsTheItem()
        {
            PlayerProfile p = SaveSystem.CurrentProfile; p.gems = 10; p.stamina = 10;
            _server.Paid = 100;
            _wallet.RefreshAsync().GetAwaiter().GetResult();
            SpawnShop(p).PurchaseForTests(PotionSku);
            Assert.AreEqual(0, p.gems, "the 10 free Gems went first");
            Assert.AreEqual(80, _server.Paid, "the other 20 came from the paid bucket");
            Assert.Greater(p.stamina, 10, "the Energy Potion was granted");
        }

        [Test]
        public void Shop_NotEnoughInEitherBucket_ChangesNothing()
        {
            PlayerProfile p = SaveSystem.CurrentProfile; p.gems = 10; p.stamina = 10;
            _server.Paid = 5;
            _wallet.RefreshAsync().GetAwaiter().GetResult();
            SpawnShop(p).PurchaseForTests(PotionSku);
            Assert.AreEqual(10, p.gems);
            Assert.AreEqual(5, _server.Paid);
            Assert.AreEqual(10, p.stamina);
        }

        [Test]
        public void Shop_DebtOutstanding_BlocksTheGemPurchase_EvenWhenFreeGemsCoverIt()
        {
            PlayerProfile p = SaveSystem.CurrentProfile; p.gems = 500; p.stamina = 10;
            _server.Debt = 40;
            _wallet.RefreshAsync().GetAwaiter().GetResult();
            SpawnShop(p).PurchaseForTests(PotionSku);
            Assert.AreEqual(500, p.gems);
            Assert.AreEqual(10, p.stamina);
        }

        [Test]
        public void Shop_OfflineDuringThePaidPart_ChangesNothing_AndARetryCompletesWithoutADoubleCharge()
        {
            PlayerProfile p = SaveSystem.CurrentProfile; p.gems = 10; p.stamina = 10;
            _server.Paid = 100;
            _wallet.RefreshAsync().GetAwaiter().GetResult();
            ShopPresenter shop = SpawnShop(p);
            _server.Reachable = WalletStatus.Offline;
            shop.PurchaseForTests(PotionSku);
            Assert.AreEqual(10, p.gems);
            Assert.AreEqual(10, p.stamina);
            _server.Reachable = WalletStatus.Ok;
            shop.PurchaseForTests(PotionSku);
            Assert.AreEqual(80, _server.Paid, "charged once");
            Assert.AreEqual(0, p.gems);
        }

        // ---------- VIP ----------

        [Test]
        public void Vip_FreeGemsCoverIt_IsTheOldSynchronousPath()
        {
            PlayerProfile p = SaveSystem.CurrentProfile; p.gems = 1000;
            VipSubscriptionActionResult r = VipSubscriptionOpenValues.TrySubscribeWithWalletAsync(VipPlanKind.Weekly).GetAwaiter().GetResult();
            Assert.AreEqual(VipSubscriptionActionStatus.Applied, r.Status);
            Assert.AreEqual(200, p.gems);
            Assert.AreEqual(0, _server.SpendCalls);
        }

        [Test]
        public void Vip_PartlyPaid_TakesFreeFirstThenPaid_ThenAppliesThePlan()
        {
            PlayerProfile p = SaveSystem.CurrentProfile; p.gems = 100;
            _server.Paid = 900;
            _wallet.RefreshAsync().GetAwaiter().GetResult();
            VipSubscriptionActionResult r = VipSubscriptionOpenValues.TrySubscribeWithWalletAsync(VipPlanKind.Weekly).GetAwaiter().GetResult();
            Assert.AreEqual(VipSubscriptionActionStatus.Applied, r.Status);
            Assert.AreEqual(0, p.gems);
            Assert.AreEqual(200, _server.Paid, "800 price: 100 free, 700 paid");
            Assert.IsFalse(string.IsNullOrEmpty(p.vipPlanId));
        }

        [Test]
        public void Vip_NotEnough_ChangesNothing_WithANeutralMessage()
        {
            PlayerProfile p = SaveSystem.CurrentProfile; p.gems = 100;
            _server.Paid = 50;
            _wallet.RefreshAsync().GetAwaiter().GetResult();
            VipSubscriptionActionResult r = VipSubscriptionOpenValues.TrySubscribeWithWalletAsync(VipPlanKind.Weekly).GetAwaiter().GetResult();
            Assert.AreEqual(VipSubscriptionActionStatus.InsufficientGems, r.Status);
            Assert.AreEqual(GemsCopy.NotEnough, r.Message);
            Assert.AreEqual(100, p.gems);
            Assert.AreEqual(50, _server.Paid);
            Assert.IsTrue(string.IsNullOrEmpty(p.vipPlanId));
        }

        [Test]
        public void Vip_Debt_BlocksThePurchase_WithANeutralMessage()
        {
            PlayerProfile p = SaveSystem.CurrentProfile; p.gems = 5000;
            _server.Debt = 10;
            _wallet.RefreshAsync().GetAwaiter().GetResult();
            VipSubscriptionActionResult r = VipSubscriptionOpenValues.TrySubscribeWithWalletAsync(VipPlanKind.Weekly).GetAwaiter().GetResult();
            Assert.AreEqual(VipSubscriptionActionStatus.InsufficientGems, r.Status);
            Assert.AreEqual(GemsCopy.NeedsAttention, r.Message);
            Assert.AreEqual(5000, p.gems);
        }
        // ---------- packs (CollectionPackReceiptService.TryOpenPackPrepaid) ----------

        private GameObject NewCardDatabase()
        {
            var go = new GameObject("CardDatabase_GemsSinkTests");
            _spawned.Add(go);
            go.AddComponent<MyriadOfDragons.Cards.CardDatabase>().Initialize();
            return go;
        }

        private static PlayerProfile MigratedProfile(int gems)
        {
            var p = new PlayerProfile { gems = gems };
            CollectionSchemaMigration.Apply(p);
            return p;
        }

        [Test]
        public void Prepaid_OpensThePack_WithoutCheckingOrDeductingProfileGems()
        {
            NewCardDatabase();
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            PlayerProfile p = MigratedProfile(5);      // far below the price: the Gems were paid elsewhere
            bool ok = CollectionPackReceiptService.TryOpenPackPrepaid(p, CollectionPackCatalog.SingleSigilSkuId, new System.Random(1), "rcpt-1", out PackReceiptResult r, _ => true);
            Assert.IsTrue(ok);
            Assert.IsTrue(r.Success);
            Assert.AreEqual(5, p.gems);
            Assert.Greater(p.cardProgression.Count, 0);
        }

        [Test]
        public void Prepaid_SameReceiptId_ReplaysTheCachedResult_AndGrantsNothingTwice()
        {
            NewCardDatabase();
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            PlayerProfile p = MigratedProfile(5);
            CollectionPackReceiptService.TryOpenPackPrepaid(p, CollectionPackCatalog.SingleSigilSkuId, new System.Random(1), "rcpt-2", out PackReceiptResult first, _ => true);
            int copies = 0; foreach (CardProgressionRecord c in p.cardProgression) copies += c.copyCount;
            Assert.IsTrue(CollectionPackReceiptService.TryOpenPackPrepaid(p, CollectionPackCatalog.SingleSigilSkuId, new System.Random(2), "rcpt-2", out PackReceiptResult again, _ => true));
            int copiesAfter = 0; foreach (CardProgressionRecord c in p.cardProgression) copiesAfter += c.copyCount;
            Assert.AreEqual(copies, copiesAfter);
            Assert.AreEqual(first.ReceiptId, again.ReceiptId);
        }

        [Test]
        public void ThePlainOverload_StillRefusesWhenGemsAreShort()
        {
            NewCardDatabase();
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            PlayerProfile p = MigratedProfile(5);
            Assert.IsFalse(CollectionPackReceiptService.TryOpenPack(p, CollectionPackCatalog.SingleSigilSkuId, new System.Random(1), null, out PackReceiptResult r));
            Assert.AreEqual(PackReceiptError.InsufficientGems, r.Error);
        }

        [Test]
        public void Shop_PackPartlyPaid_PaysFreeThenServer_ThenOpensThePack_AndClosesTheWalletEntry()
        {
            NewCardDatabase();
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            ShopPresenter.SetPackRngSeedForTests(42);
            Assert.IsTrue(CollectionPackCatalog.TryGetSku(CollectionPackCatalog.SingleSigilSkuId, out CollectionPackSku sku));
            PlayerProfile p = MigratedProfile(sku.GemCost - 10);
            SaveSystem.CurrentProfile = p;
            _server.Paid = 10;
            _wallet.RefreshAsync().GetAwaiter().GetResult();
            SpawnShop(p).PurchaseForTests(CollectionPackCatalog.SingleSigilSkuId);
            Assert.AreEqual(0, p.gems, "all the free Gems were used first");
            Assert.AreEqual(0, _server.Paid, "the last 10 came from the paid bucket");
            Assert.Greater(p.cardProgression.Count, 0, "the pack opened");
            Assert.IsNull(_wallet.PendingRequestFor("shop:" + CollectionPackCatalog.SingleSigilSkuId), "the wallet entry closed after the pack opened");
        }

        [Test]
        public void Shop_PackNotEnoughInEitherBucket_ChangesNothing()
        {
            NewCardDatabase();
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            PlayerProfile p = MigratedProfile(3);
            SaveSystem.CurrentProfile = p;
            _server.Paid = 2;
            _wallet.RefreshAsync().GetAwaiter().GetResult();
            SpawnShop(p).PurchaseForTests(CollectionPackCatalog.SingleSigilSkuId);
            Assert.AreEqual(3, p.gems);
            Assert.AreEqual(2, _server.Paid);
            Assert.AreEqual(0, p.cardProgression.Count);
        }
        [Test]
        public void PaidPack_RepeatedWithTheSameId_ReplaysBothHalves_AndOpensOnce()
        {
            NewCardDatabase();
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            Assert.IsTrue(CollectionPackCatalog.TryGetSku(CollectionPackCatalog.SingleSigilSkuId, out CollectionPackSku sku));
            PlayerProfile p = MigratedProfile(0);
            SaveSystem.CurrentProfile = p;
            _server.Paid = sku.GemCost;
            string reason = "shop:" + sku.SkuId, id = "rcpt-both";
            Assert.AreEqual(SpendOutcome.Success, _wallet.SpendGemsAsync(sku.GemCost, reason, id, true).GetAwaiter().GetResult());
            Assert.IsTrue(CollectionPackReceiptService.TryOpenPackPrepaid(p, sku.SkuId, new System.Random(3), id, out PackReceiptResult first, _ => true));
            _wallet.CompleteSpend(id);
            int copies = 0; foreach (CardProgressionRecord c in p.cardProgression) copies += c.copyCount;
            // the player (or a crash recovery) repeats the same purchase with the same id
            Assert.AreEqual(SpendOutcome.Success, _wallet.SpendGemsAsync(sku.GemCost, reason, id, true).GetAwaiter().GetResult(), "the wallet half replays");
            Assert.IsTrue(CollectionPackReceiptService.TryOpenPackPrepaid(p, sku.SkuId, new System.Random(4), id, out PackReceiptResult again, _ => true), "the pack half replays");
            _wallet.CompleteSpend(id);
            int copiesAfter = 0; foreach (CardProgressionRecord c in p.cardProgression) copiesAfter += c.copyCount;
            Assert.AreEqual(0, _server.Paid, "the server debited once");
            Assert.AreEqual(copies, copiesAfter, "the pack opened once");
            Assert.AreEqual(first.ReceiptId, again.ReceiptId);
        }

        [Test]
        public void PaidPack_SaveFailsAfterPayment_RetryWithTheSameIdConverges_WithoutASecondCharge()
        {
            NewCardDatabase();
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            Assert.IsTrue(CollectionPackCatalog.TryGetSku(CollectionPackCatalog.SingleSigilSkuId, out CollectionPackSku sku));
            PlayerProfile p = MigratedProfile(0);
            SaveSystem.CurrentProfile = p;
            _server.Paid = sku.GemCost;
            string reason = "shop:" + sku.SkuId, id = "rcpt-fail";
            Assert.AreEqual(SpendOutcome.Success, _wallet.SpendGemsAsync(sku.GemCost, reason, id, true).GetAwaiter().GetResult());
            Assert.IsFalse(CollectionPackReceiptService.TryOpenPackPrepaid(p, sku.SkuId, new System.Random(5), id, out PackReceiptResult failed, _ => false));
            Assert.AreEqual(PackReceiptError.SaveFailed, failed.Error);
            Assert.AreEqual(0, p.cardProgression.Count, "the failed save rolled the pack back");
            Assert.AreEqual(id, _wallet.PendingRequestFor(reason), "the wallet entry is still open: the payment is not forgotten");
            // retry with the same id
            Assert.AreEqual(SpendOutcome.Success, _wallet.SpendGemsAsync(sku.GemCost, reason, id, true).GetAwaiter().GetResult());
            Assert.IsTrue(CollectionPackReceiptService.TryOpenPackPrepaid(p, sku.SkuId, new System.Random(5), id, out PackReceiptResult ok, _ => true));
            _wallet.CompleteSpend(id);
            Assert.Greater(p.cardProgression.Count, 0);
            Assert.AreEqual(0, _server.Paid, "paid exactly once");
            Assert.IsNull(_wallet.PendingRequestFor(reason));
        }

        [Test]
        public void Shop_PackWhileInDebt_IsBlocked_EvenWhenFreeGemsCoverIt()
        {
            NewCardDatabase();
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            Assert.IsTrue(CollectionPackCatalog.TryGetSku(CollectionPackCatalog.SingleSigilSkuId, out CollectionPackSku sku));
            PlayerProfile p = MigratedProfile(sku.GemCost + 100);
            SaveSystem.CurrentProfile = p;
            _server.Debt = 25;
            _wallet.RefreshAsync().GetAwaiter().GetResult();
            SpawnShop(p).PurchaseForTests(CollectionPackCatalog.SingleSigilSkuId);
            Assert.AreEqual(sku.GemCost + 100, p.gems);
            Assert.AreEqual(0, p.cardProgression.Count);
        }
        // ---------- recovery of paid-but-undelivered purchases (MT-23) ----------

        private (MemoryWalletLocalStore store, GemsWallet wallet) Restart(MemoryWalletLocalStore store) =>
            (store, new GemsWallet(() => SaveSystem.CurrentProfile.gems, v => { SaveSystem.CurrentProfile.gems = v; SaveSystem.Save(SaveSystem.CurrentProfile); }, _server, _server, store));

        private (CollectionPackSku sku, PlayerProfile p, MemoryWalletLocalStore store, GemsWallet wallet) PaidPackThenCrash(bool withDatabase)
        {
            if (withDatabase) NewCardDatabase();
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            Assert.IsTrue(CollectionPackCatalog.TryGetSku(CollectionPackCatalog.SingleSigilSkuId, out CollectionPackSku sku));
            PlayerProfile p = MigratedProfile(0);
            SaveSystem.CurrentProfile = p;
            _server.Paid = sku.GemCost;
            var store = new MemoryWalletLocalStore();
            GemsWallet first = Restart(store).wallet;
            Assert.AreEqual(SpendOutcome.Success, first.SpendGemsAsync(sku.GemCost, "shop:" + sku.SkuId, "rcpt-recover", true).GetAwaiter().GetResult());
            // crash here: the server took the Gems, no pack was opened
            return (sku, p, store, Restart(store).wallet);      // the next start
        }

        [Test]
        public void Recovery_AfterACrashFollowingPayment_OpensThePackOnce_AndQueuesTheRewardScreenOnce()
        {
            var c = PaidPackThenCrash(true);
            Assert.AreEqual(1, c.wallet.PaidUndelivered().Count);
            Assert.AreEqual("shop", c.wallet.PaidUndelivered()[0].kind);
            Assert.AreEqual(c.sku.SkuId, c.wallet.PaidUndelivered()[0].skuId);
            Assert.AreEqual(1, PaidPurchaseRecovery.Recover(c.wallet, new LaunchDelivery()));
            Assert.Greater(c.p.cardProgression.Count, 0);
            Assert.AreEqual(1, PaidPurchaseRecovery.RecoveredPackReceipts.Count);
            Assert.AreEqual(0, c.wallet.PaidUndelivered().Count);
            Assert.AreEqual(0, _server.Paid, "paid once");
        }

        [Test]
        public void Recovery_RunTwice_DoesNothingMore()
        {
            var c = PaidPackThenCrash(true);
            PaidPurchaseRecovery.Recover(c.wallet, new LaunchDelivery());
            int copies = 0; foreach (CardProgressionRecord r in c.p.cardProgression) copies += r.copyCount;
            Assert.AreEqual(0, PaidPurchaseRecovery.Recover(c.wallet, new LaunchDelivery()));
            int after = 0; foreach (CardProgressionRecord r in c.p.cardProgression) after += r.copyCount;
            Assert.AreEqual(copies, after);
            Assert.AreEqual(1, PaidPurchaseRecovery.RecoveredPackReceipts.Count, "the reward screen is queued once");
            Assert.AreEqual(0, _server.Paid);
        }

        [Test]
        public void Recovery_LeavesTheDebtStateAlone()
        {
            var c = PaidPackThenCrash(true);
            _server.Debt = 25;
            c.wallet.RefreshAsync().GetAwaiter().GetResult();
            PaidPurchaseRecovery.Recover(c.wallet, new LaunchDelivery());
            Assert.AreEqual(25, c.wallet.Debt);
            Assert.IsTrue(c.wallet.PurchasesBlocked);
            Assert.Greater(c.p.cardProgression.Count, 0, "what was already paid is still delivered");
        }

        [Test]
        public void Recovery_ThatCannotDeliverYet_WaitsQuietly_AndSucceedsOnALaterTrigger()
        {
            var c = PaidPackThenCrash(false);      // no card database yet (the launch has not loaded it)
            _server.Reachable = WalletStatus.Offline;      // and no connection: neither blocks a delivery that is already paid for, and nothing is shown
            Assert.AreEqual(0, PaidPurchaseRecovery.Recover(c.wallet, new LaunchDelivery()), "nothing delivered, no exception");
            Assert.AreEqual(1, c.wallet.PaidUndelivered().Count, "the entry waits");
            Assert.AreEqual(0, PaidPurchaseRecovery.RecoveredPackReceipts.Count);
            NewCardDatabase();
            Assert.AreEqual(1, PaidPurchaseRecovery.Recover(c.wallet, new LaunchDelivery()), "the next trigger finishes it");
            Assert.Greater(c.p.cardProgression.Count, 0);
        }

        [Test]
        public void Recovery_OfAPaidPotion_IsDeliveredWhenTheShopOpens_Once()
        {
            PlayerProfile p = SaveSystem.CurrentProfile; p.gems = 0; p.stamina = 10;
            _server.Paid = 30;
            var store = new MemoryWalletLocalStore();
            GemsWallet w = Restart(store).wallet;
            Assert.AreEqual(SpendOutcome.Success, w.SpendGemsAsync(30, "shop:" + PotionSku, "rcpt-potion", true).GetAwaiter().GetResult());
            WalletServices.ForTests(Restart(store).wallet);      // the next start
            SpawnShop(p);      // opening the Shop recovers it
            int granted = p.stamina;
            Assert.Greater(granted, 10);
            Assert.AreEqual(0, WalletServices.Wallet.PaidUndelivered().Count);
            SpawnShop(p);
            Assert.AreEqual(granted, p.stamina, "a closed entry never grants again");
            Assert.AreEqual(0, _server.Paid);
        }

        [Test]
        public void Recovery_OfAPaidVipPlan_AppliesItOnce()
        {
            PlayerProfile p = SaveSystem.CurrentProfile; p.gems = 0;
            _server.Paid = 800;
            var store = new MemoryWalletLocalStore();
            GemsWallet w = Restart(store).wallet;
            Assert.AreEqual(SpendOutcome.Success, w.SpendGemsAsync(800, "vip:weekly", "rcpt-vip", true).GetAwaiter().GetResult());
            GemsWallet next = Restart(store).wallet;
            Assert.AreEqual(1, PaidPurchaseRecovery.Recover(next, new LaunchDelivery()));
            Assert.AreEqual("weekly", p.vipPlanId);
            long expires = p.vipExpiresUtcTicks;
            Assert.AreEqual(0, PaidPurchaseRecovery.Recover(next, new LaunchDelivery()));
            Assert.AreEqual(expires, p.vipExpiresUtcTicks);
        }
    }
}
