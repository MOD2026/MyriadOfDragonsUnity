using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MyriadOfDragons.Purchasing;
using MyriadOfDragons.Realm;
using MyriadOfDragons.Save;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-29: grant receipts (hotspot claim, guild donation, guild store purchase) are applied to the profile exactly once, by receipt id; a replay does not double-grant; a crash after apply and before acknowledge re-lists the receipt and does not double-apply; wallet debt is untouched.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class GrantGatewayTests
    {
        private string _dir;
        private PlayerProfile _p;
        private MemoryDonationReceiptStore _applied;
        private FakeGrantGateway _grants;

        [SetUp]
        public void SetUp()
        {
            RealmRequestIds.ClearForTests();
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsGrants_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            _p = new PlayerProfile { gold = 1000, constructionMaterials = 10 };
            _applied = new MemoryDonationReceiptStore();
            _grants = new FakeGrantGateway();
            GrantApplier.EventLedgerActive = () => false;
        }

        [TearDown]
        public void TearDown()
        {
            GrantApplier.EventLedgerActive = () => MyriadOfDragons.Metagame.MemoryExpeditionService.EventLedgerActive;
            WalletServices.ForTests(null);
            SaveSystem.ClearRootDirectoryOverride();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static T Run<T>(Task<T> t) => t.GetAwaiter().GetResult();

        [Test]
        public void AHotspotClaim_AddsGoldAndMaterialsOnce_AndAcknowledges()
        {
            var res = Run(GrantFlow.ClaimHotspotAsync(_grants, _p, "cargo-1", _applied));
            Assert.AreEqual(GrantOutcome.Claimed, res.outcome);
            Assert.AreEqual(1000 + _grants.HotspotGold, _p.gold);
            Assert.AreEqual(10 + _grants.HotspotMaterials, _p.constructionMaterials);
            Assert.AreEqual(0, _grants.Unacked.Count, "acknowledged");
        }

        [Test]
        public void AReplayedReceipt_GrantsNothingTheSecondTime()
        {
            // MT-87: a finished claim clears its request id (RealmRequestIds.Done), so asking again is a NEW claim with a new receipt.
            // What must hold is that the same receipt, delivered again (a lost acknowledge, a recovery), is applied once.
            GrantResult r = Run(_grants.ClaimHotspotAsync("cargo-1"));
            GrantApplier.Apply(_p, r.Receipt, _applied);
            int gold = _p.gold, materials = _p.constructionMaterials;
            GrantApplier.Applied again = GrantApplier.Apply(_p, r.Receipt, _applied);
            Assert.IsTrue(again.Already, "the receipt id is already applied");
            Assert.AreEqual(gold, _p.gold);
            Assert.AreEqual(materials, _p.constructionMaterials);
        }

        [Test]
        public void ACrash_AfterApplyBeforeAcknowledge_ReListsTheReceipt_AndDoesNotApplyItTwice()
        {
            GrantResult r = Run(_grants.ClaimHotspotAsync("cargo-2"));
            GrantApplier.Apply(_p, r.Receipt, _applied);      // applied; the app dies before GrantAck
            int gold = _p.gold;
            Assert.AreEqual(1, _grants.Unacked.Count, "the server still lists it");
            int newlyApplied = Run(GrantServices.RecoverAsync(_grants, _p, _applied));
            Assert.AreEqual(0, newlyApplied, "already applied: nothing is applied again");
            Assert.AreEqual(gold, _p.gold);
            Assert.AreEqual(0, _grants.Unacked.Count, "now acknowledged");
        }

        [Test]
        public void ACrash_BeforeApply_IsAppliedOnceByTheRecovery()
        {
            Run(_grants.ClaimHotspotAsync("cargo-3"));      // the answer was lost
            int newlyApplied = Run(GrantServices.RecoverAsync(_grants, _p, _applied));
            Assert.AreEqual(1, newlyApplied);
            Assert.AreEqual(1000 + _grants.HotspotGold, _p.gold);
            Assert.AreEqual(0, Run(GrantServices.RecoverAsync(_grants, _p, _applied)), "a second recovery finds nothing");
            Assert.AreEqual(1000 + _grants.HotspotGold, _p.gold);
        }

        [Test]
        public void ADonation_TakesTheGoldOnlyWhenTheReceiptArrives()
        {
            var world = GuildServices.SeedReviewWorld(new FakeGuildWorld());
            var me = new FakeGuildGateway(world, GuildServices.ReviewAccount);
            var grants = new FakeGrantGateway(me);
            string guildId = world.Guilds.Values.First(g => g.Ranks.ContainsKey(GuildServices.ReviewAccount)).Id;
            grants.Fail = RealmCode.Offline;
            Assert.AreEqual(DonateOutcome.Offline, Run(GuildDonationFlow.DonateAsync(grants, _p, guildId, 0, _applied)));
            Assert.AreEqual(1000, _p.gold, "no receipt, no deduction");
            grants.Fail = RealmCode.Success;
            Assert.AreEqual(DonateOutcome.Donated, Run(GuildDonationFlow.DonateAsync(grants, _p, guildId, 0, _applied)));
            Assert.AreEqual(1000 - 450, _p.gold);
            Assert.AreEqual(0, grants.Unacked.Count);
        }

        [Test]
        public void ADonationReceiptRecoveredAfterACrash_DeductsOnce_FromItsPayload()
        {
            var r = new GrantReceipt { ReceiptId = "grant-d1", Kind = "GuildDonation", PayloadJson = "{\"goldToDeduct\":450}" };
            GrantApplier.Apply(_p, r, _applied);
            GrantApplier.Apply(_p, r, _applied);
            Assert.AreEqual(1000 - 450, _p.gold);
        }

        [Test]
        public void AGuildStorePurchase_AppliesItsReceiptOnce()
        {
            var res = Run(GrantFlow.StorePurchaseAsync(_grants, _p, "g-avalor", "gold_bundle", _applied));
            Assert.AreEqual(GrantOutcome.Claimed, res.outcome);
            Assert.AreEqual(1300, _p.gold);
            // MT-87: a second purchase is a new purchase (new request, new receipt); the SAME receipt delivered again is the no-op.
            Assert.IsTrue(GrantApplier.Apply(_p, new GrantReceipt { ReceiptId = _grants.Acked.Last(), Kind = "Gold", PayloadJson = "{}" }, _applied).Already, "the replay is a no-op");
            Assert.AreEqual(1300, _p.gold);
        }

        [Test]
        public void EventMedals_AreAddedOnlyWhileTheLedgerIsActive()
        {
            var r = new GrantReceipt { ReceiptId = "grant-m1", Kind = "Cargo", PayloadJson = "{\"eventMedals\":2}" };
            GrantApplier.Apply(_p, r, _applied);
            Assert.AreEqual(0, _p.eventMedals, "ledger off: no medals");
            GrantApplier.EventLedgerActive = () => true;
            GrantApplier.Apply(_p, new GrantReceipt { ReceiptId = "grant-m2", Kind = "Cargo", PayloadJson = "{\"eventMedals\":2}" }, _applied);
            Assert.AreEqual(2, _p.eventMedals);
        }

        [Test]
        public void Offline_GrantsNothing_AndShowsTheNeutralLine()
        {
            _grants.Fail = RealmCode.Offline;
            var res = Run(GrantFlow.ClaimHotspotAsync(_grants, _p, "cargo-9", _applied));
            Assert.AreEqual(GrantOutcome.Offline, res.outcome);
            Assert.AreEqual(1000, _p.gold);
            Assert.AreEqual(RealmCopy.Neutral, GrantFlow.Copy(res.outcome, res.applied));
        }

        [Test]
        public void TheDebtState_IsUnaffectedByAGrant()
        {
            var wallet = new FakeWallet { Debt = 40 };
            var gems = new GemsWallet(() => 5, v => { }, wallet, wallet, new MemoryWalletLocalStore());
            WalletServices.ForTests(gems);
            Run(gems.RefreshAsync());
            Assert.IsTrue(gems.PurchasesBlocked);
            int gemsBefore = _p.gems;
            Run(GrantFlow.ClaimHotspotAsync(_grants, _p, "cargo-5", _applied));
            Assert.IsTrue(gems.PurchasesBlocked, "still in debt");
            Assert.AreEqual(gemsBefore, _p.gems);
        }

        [Test]
        public void TheAppliedIdStore_KeepsTheLast200_AcrossAReload()
        {
            string path = Path.Combine(_dir, "applied_test.json");
            var a = new AppliedGrantStore(path);
            for (int i = 0; i < 205; i++) a.Add("r" + i);
            var b = new AppliedGrantStore(path);
            Assert.IsFalse(b.Has("r0"), "the oldest dropped");
            Assert.IsFalse(b.Has("r4"));
            Assert.IsTrue(b.Has("r5"));
            Assert.IsTrue(b.Has("r204"));
        }
    }
}
