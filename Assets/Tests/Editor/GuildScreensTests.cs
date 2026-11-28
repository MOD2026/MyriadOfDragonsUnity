using System.Linq;
using System.Threading.Tasks;
using MyriadOfDragons.Realm;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>The Guild screens on IGuildGateway: members and offices from the gateway, role rules, donations with the Gold taken only on the server receipt. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class GuildScreensTests
    {
        private FakeGuildWorld _world;
        private FakeGuildGateway _me;
        private PlayerProfile _profile;
        private MemoryDonationReceiptStore _receipts;
        private GameObject _host;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            RealmRequestIds.ClearForTests();
            _world = GuildServices.SeedReviewWorld(new FakeGuildWorld());
            _me = new FakeGuildGateway(_world, GuildServices.ReviewAccount);
            _profile = new PlayerProfile { gold = 10000 };
            _receipts = new MemoryDonationReceiptStore();
            _dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MyriadOfDragonsGuildScreens_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            if (System.IO.Directory.Exists(_dir)) System.IO.Directory.Delete(_dir, true);
        }

        private static T Run<T>(Task<T> t) => t.GetAwaiter().GetResult();

        private string GuildId => _world.Guilds.Values.First(g => g.Ranks.ContainsKey(GuildServices.ReviewAccount)).Id;

        private DonateOutcome Donate(int tier, FakeGuildGateway gw = null) => Run(GuildDonationFlow.DonateAsync(new FakeGrantGateway(gw ?? _me), _profile, GuildId, tier, _receipts));

        // ---------- the gateway reads ----------

        [Test]
        public void TheGateway_ReturnsTheGuildWithItsMembersSortedByRank_AndTheOwnRank()
        {
            GuildView v = Run(_me.GetMyGuildAsync());
            Assert.AreEqual("Knights of Avalor", v.Name);
            Assert.AreEqual("R2", v.MyRank);
            Assert.AreEqual("R5", v.Members[0].Rank);
            Assert.AreEqual("Thorne", v.Members[0].Name);
            for (int i = 1; i < v.Members.Count; i++) Assert.LessOrEqual(FakeGuildWorld.Rank(v.Members[i].Rank), FakeGuildWorld.Rank(v.Members[i - 1].Rank));
        }

        [Test]
        public void AnAccountWithNoGuild_GetsNull_AndTheListOfGuildsToJoin()
        {
            var newcomer = new FakeGuildGateway(_world, "newcomer");
            Assert.IsNull(Run(newcomer.GetMyGuildAsync()));
            var rows = Run(newcomer.ListGuildsAsync(""));
            Assert.AreEqual(3, rows.Count);
            Assert.AreEqual(1, Run(newcomer.ListGuildsAsync("ember")).Count, "the search filters by name");
        }

        [Test]
        public void TheRealGateway_HasNoReadYet_SoTheScreenShowsItsEmptyState()
        {
            var real = new UnityGuildGateway();
            Assert.IsNull(Run(real.GetMyGuildAsync()));
            Assert.AreEqual(0, Run(real.ListGuildsAsync("")).Count);
        }

        // ---------- the donation flow ----------

        [Test]
        public void ADonation_TakesTheGoldOnlyAfterTheServerReceipt_AndGivesTheTierContribution()
        {
            Assert.AreEqual(DonateOutcome.Donated, Donate(0));
            Assert.AreEqual(10000 - 450, _profile.gold);
            Assert.AreEqual(10, Run(_me.GetMyGuildAsync()).Contribution);
        }

        [Test]
        public void NotEnoughGold_AsksNothingOfTheServer()
        {
            _profile.gold = 449;
            Assert.AreEqual(DonateOutcome.NotEnoughGold, Donate(0));
            Assert.AreEqual(449, _profile.gold);
            Assert.AreEqual(0, Run(_me.GetMyGuildAsync()).Contribution);
        }

        [Test]
        public void OneOfEachTierPerUtcDay_AndTheSecondAttemptTakesNoGold()
        {
            Donate(1);
            int after = _profile.gold;
            Assert.AreEqual(DonateOutcome.AlreadyToday, Donate(1));
            Assert.AreEqual(after, _profile.gold);
            Assert.AreEqual(DonateOutcome.Donated, Donate(2), "a different tier is still open");
            Assert.AreEqual(25 + 50, Run(_me.GetMyGuildAsync()).Contribution);
        }

        [Test]
        public void ANewUtcDay_OpensTheTiersAgain()
        {
            var now = new System.DateTime(2026, 10, 19, 10, 0, 0, System.DateTimeKind.Utc);
            _world.Clock = () => now;
            Donate(0);
            now = now.AddDays(1);
            Assert.AreEqual(DonateOutcome.Donated, Donate(0));
        }

        [Test]
        public void Offline_TakesNoGold_AndAReceiptAlreadyAppliedIsNeverAppliedTwice()
        {
            _me.Fail = RealmCode.Offline;
            Assert.AreEqual(DonateOutcome.Offline, Donate(0));
            Assert.AreEqual(10000, _profile.gold);
            _me.Fail = RealmCode.Success;
            var grants = new FakeGrantGateway(_me);
            Assert.AreEqual(DonateOutcome.Donated, Run(GuildDonationFlow.DonateAsync(grants, _profile, GuildId, 0, _receipts)));
            Assert.AreEqual(10000 - 450, _profile.gold);
            // MT-87: the store holds the GRANT receipt (MT-29), not the guild world's own id; a retry after a lost answer finds it already applied
            Assert.IsTrue(_receipts.Has(grants.Acked.Single()));
        }

        // ---------- the screen ----------

        private GuildSocialActionsPresenter Screen(FakeGuildGateway gw)
        {
            _host = new GameObject("GuildScreenHost");
            var p = _host.AddComponent<GuildSocialActionsPresenter>();
            p.Initialize(null, gw, _profile, _receipts);
            return p;
        }

        [Test]
        public void TheMembersScreen_ListsTheMembersFromTheGateway_NotFromHardCodedNames()
        {
            GuildSocialActionsPresenter p = Screen(_me);
            Assert.AreEqual(GuildSocialActionsPresenter.GuildScreen.Hall, p.ScreenForTests, "a guild member lands on the hall");
            Assert.IsNull(p.CanvasObjectForTests.transform.Find("MemberRow_0"), "the hall shows no member list");
            p.OpenMembersForTests();
            Assert.AreEqual(GuildSocialActionsPresenter.GuildScreen.Members, p.ScreenForTests);
            Assert.IsNull(p.CanvasObjectForTests.transform.Find("RolePanel"), "no side sheet until a member is selected");
            Assert.IsNotNull(p.CanvasObjectForTests.transform.Find("MemberRow_0"));
            Assert.AreEqual("Knights of Avalor", p.ViewForTests.Name);
            string text = string.Join("|", p.CanvasObjectForTests.GetComponentsInChildren<Text>().Select(t => t.text));
            StringAssert.Contains("Thorne", text);
            StringAssert.Contains("Kaelith", text);
        }

        [Test]
        public void TheRoleRules_FollowTheServer_AndAnR2HasNoManagementControls()
        {
            Assert.IsFalse(GuildSocialActionsPresenter.CanSetRole(2, 1, 2));
            Assert.IsTrue(GuildSocialActionsPresenter.CanSetRole(4, 2, 3));
            Assert.IsFalse(GuildSocialActionsPresenter.CanSetRole(4, 2, 4), "an R4 cannot make an R4");
            Assert.IsTrue(GuildSocialActionsPresenter.CanSetRole(5, 4, 4));
            Assert.IsFalse(GuildSocialActionsPresenter.CanSetRole(5, 5, 4), "the leader is not changed by a role change");
            GuildSocialActionsPresenter p = Screen(_me);
            p.SelectMemberForTests(0);
            Assert.IsNotNull(p.CanvasObjectForTests.transform.Find("RolePanel"));
            Button kick = p.CanvasObjectForTests.transform.Find("Btn_KICK").GetComponent<Button>();
            Assert.IsFalse(kick.interactable);
        }

        [Test]
        public void ThePlayerWithNoGuild_SeesTheEmptyStateAndTheJoinList()
        {
            GuildSocialActionsPresenter p = Screen(new FakeGuildGateway(_world, "newcomer"));
            Assert.IsNull(p.ViewForTests);
            Assert.AreEqual(GuildSocialActionsPresenter.GuildScreen.Start, p.ScreenForTests);
            Assert.IsNull(p.CanvasObjectForTests.transform.Find("HallStrip"));
            Assert.IsNotNull(p.CanvasObjectForTests.transform.Find("NoGuild"));
            Assert.IsNotNull(p.CanvasObjectForTests.transform.Find("GuildRow_0"));
        }

        [Test]
        public void TheDonationModal_GivesATier_TakesTheGold_AndTheSameTierAgainTakesNothing()
        {
            GuildSocialActionsPresenter p = Screen(_me);
            p.OpenDonateForTests();
            Assert.IsNotNull(p.DonationForTests);
            p.DonationForTests.GiveForTests(1);
            Assert.AreEqual(10000 - 1300, _profile.gold);
            Assert.AreEqual(GuildDonationFlow.Copy(DonateOutcome.Donated), p.DonationForTests.LineForTests);
            p.DonationForTests.GiveForTests(1);
            Assert.AreEqual(10000 - 1300, _profile.gold);
        }
    }
}
