using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Metagame.DemoData;
using MyriadOfDragons.Realm;
using MyriadOfDragons.Save;
using MyriadOfDragons.Social;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-38 items 3 and 4, end to end with fakes: a block accepted by the Safety route disappears from the Chat and Friends lists (a refused block does not); the BE-63 grant error codes map to the flow's outcomes, and a donation or store receipt is applied once and acknowledged.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class Mt38WiringTests
    {
        private string _blockedFile, _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _blockedFile = Path.Combine(Path.GetTempPath(), "blocked_mt38_" + System.Guid.NewGuid().ToString("N") + ".json");
            BlockedPlayers.UsePathForTests(_blockedFile);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            RealmRequestIds.ClearForTests();
            _dir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsMt38_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
            if (_host != null) Object.DestroyImmediate(_host);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            BlockedPlayers.ResetForTests();
            SaveSystem.ClearRootDirectoryOverride();
            if (File.Exists(_blockedFile)) File.Delete(_blockedFile);
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static T Run<T>(Task<T> t) => t.GetAwaiter().GetResult();

        // ---------- 3: report / block ----------

        [Test]
        public void ABlockTheServerAccepted_DisappearsFromChatAndFriends_ARefusedBlockDoesNot()
        {
            var safety = new FakeSafetyGateway();
            var adapter = new SafetyGatewayAdapter(safety);
            string senderId = DemoChatSocialGateway.DemoSenderPrefix + "1", friend = DemoFriendsGateway.Names[1];

            safety.Fail = RealmCode.Offline;
            Assert.Throws<SocialSafetyGatewayException>(() => Run(adapter.BlockAccountAsync(senderId, CancellationToken.None)));
            Assert.IsFalse(BlockedPlayers.IsBlocked(senderId), "a refused block hides nobody");

            safety.Fail = RealmCode.Success;
            Run(adapter.BlockAccountAsync(senderId, CancellationToken.None));
            Run(adapter.BlockAccountAsync(friend, CancellationToken.None));

            var chat = Run(new DemoChatSocialGateway().FetchChannelHistoryAsync("global", 50, CancellationToken.None)).messages;
            Assert.IsFalse(BlockedPlayers.Visible(chat, m => m.senderAccountId).Any(m => m.senderAccountId == senderId), "the blocked sender's chat lines are gone");
            var friends = Run(new DemoFriendsGateway().ListFriendsAsync(CancellationToken.None)).friends;
            Assert.IsFalse(BlockedPlayers.Visible(friends, f => f.counterpartAliasId).Any(f => f.counterpartAliasId == friend), "the blocked friend is gone");
            Assert.IsTrue(safety.Blocked.Contains(senderId), "the server holds the block");
        }

        [Test]
        public void AReport_IsIdempotentByRequestId_AndAFailureKeepsTheSameId()
        {
            var safety = new FakeSafetyGateway();
            string id = RealmRequestIds.Intent("report:acc-9");
            safety.Fail = RealmCode.Offline;
            Run(safety.ReportAsync("acc-9", "spam", id));
            Assert.AreEqual(id, RealmRequestIds.Intent("report:acc-9"), "kept until the server answered");
            safety.Fail = RealmCode.Success;
            Run(safety.ReportAsync("acc-9", "spam", id));
            Run(safety.ReportAsync("acc-9", "spam", id));
            Assert.AreEqual(1, safety.Reports.Count, "the replay counts once");
        }

        // ---------- 4: grant error codes and receipts ----------

        [Test]
        public void TheBe63ErrorCodes_MapToTheClientOutcomes()
        {
            Assert.AreEqual(RealmCode.Conflict, UnityGrantGateway.CodeOf("LIMIT_REACHED"));
            Assert.AreEqual(RealmCode.Conflict, UnityGrantGateway.CodeOf("ALREADY_CLAIMED"));
            Assert.AreEqual(RealmCode.Conflict, UnityGrantGateway.CodeOf("CONFLICT"));
            foreach (string refusal in new[] { "NOT_ELIGIBLE", "NOT_FOUND", "FORBIDDEN", "INVALID_AMOUNT", "INVALID_ITEM", "INSUFFICIENT_CONTRIBUTION" }) Assert.AreEqual(RealmCode.Locked, UnityGrantGateway.CodeOf(refusal), refusal);
            Assert.AreEqual(RealmCode.Success, UnityGrantGateway.CodeOf("Success"));
            Assert.AreEqual(RealmCode.Unavailable, UnityGrantGateway.CodeOf("UNAVAILABLE"));
        }

        private sealed class ScriptedGrants : IGrantGateway
        {
            public RealmCode Next = RealmCode.Success;
            public GrantReceipt Receipt = new GrantReceipt { ReceiptId = "grant-x", Kind = "GuildDonation", PayloadJson = "{\"goldToDeduct\":450}", GoldToDeduct = 450 };
            public readonly List<string> Acked = new List<string>();
            public Task<GrantResult> ClaimHotspotAsync(string cargoId) => Task.FromResult(Result());
            public Task<GrantResult> DonateAsync(string guildId, int amount) => Task.FromResult(Result());
            public Task<GrantResult> StorePurchaseAsync(string guildId, string itemId) => Task.FromResult(Result());
            public Task<List<GrantReceipt>> ListUnackedAsync() => Task.FromResult(new List<GrantReceipt>());
            public Task<bool> AcknowledgeAsync(string receiptId) { Acked.Add(receiptId); return Task.FromResult(true); }
            private GrantResult Result() => Next == RealmCode.Success ? new GrantResult { Code = Next, Receipt = Receipt } : GrantResult.Of(Next);
        }

        [Test]
        public void ADonationRefusedByTheDailyLimit_TakesNoGold_AndAReceiptTakesItOnceAndIsAcknowledged()
        {
            var grants = new ScriptedGrants { Next = RealmCode.Conflict };
            var profile = new PlayerProfile { gold = 2000 };
            var store = new MemoryDonationReceiptStore();
            Assert.AreEqual(DonateOutcome.AlreadyToday, Run(GuildDonationFlow.DonateAsync(grants, profile, "g1", 0, store)));
            Assert.AreEqual(2000, profile.gold);
            grants.Next = RealmCode.Success;
            Assert.AreEqual(DonateOutcome.Donated, Run(GuildDonationFlow.DonateAsync(grants, profile, "g1", 0, store)));
            Assert.AreEqual(1550, profile.gold);
            Run(GuildDonationFlow.DonateAsync(grants, profile, "g1", 0, store));      // the same receipt answered again
            Assert.AreEqual(1550, profile.gold, "the receipt id is applied once");
            CollectionAssert.Contains(grants.Acked, "grant-x");
        }

        [Test]
        public void AStorePurchaseReceipt_IsAppliedOnce_AndAnOfflineAnswerGrantsNothing()
        {
            var grants = new ScriptedGrants { Receipt = new GrantReceipt { ReceiptId = "grant-s", Kind = "guildStore", PayloadJson = "{\"gold\":300}" } };
            var profile = new PlayerProfile { gold = 100 };
            var store = new MemoryDonationReceiptStore();
            grants.Next = RealmCode.Offline;
            Assert.AreEqual(GrantOutcome.Offline, Run(GrantFlow.StorePurchaseAsync(grants, profile, "g1", "gold_bundle", store)).outcome);
            Assert.AreEqual(100, profile.gold);
            grants.Next = RealmCode.Success;
            Run(GrantFlow.StorePurchaseAsync(grants, profile, "g1", "gold_bundle", store));
            Run(GrantFlow.StorePurchaseAsync(grants, profile, "g1", "gold_bundle", store));
            Assert.AreEqual(400, profile.gold, "once");
        }
    }
}
