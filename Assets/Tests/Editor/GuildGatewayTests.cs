using System;
using System.Threading.Tasks;
using MyriadOfDragons.Realm;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>IGuildGateway against the fake that mirrors the BE GuildAuthority rules, plus GuildClient request ids. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class GuildGatewayTests
    {
        private FakeGuildWorld _world;
        private FakeGuildGateway _leader, _member, _other;
        private string _guild;

        [SetUp]
        public void SetUp()
        {
            RealmRequestIds.ClearForTests();
            _world = new FakeGuildWorld();
            _leader = new FakeGuildGateway(_world, "leader");
            _member = new FakeGuildGateway(_world, "member");
            _other = new FakeGuildGateway(_world, "other");
        }

        private static T Run<T>(Task<T> t) => t.GetAwaiter().GetResult();

        private void MakeGuild()
        {
            Assert.IsTrue(Run(_leader.CreateAsync("Dawn", true, "c1")).Ok);
            foreach (var g in _world.Guilds.Values) _guild = g.Id;
        }

        [Test]
        public void Create_NeedsALinkedAccount_AndAUniqueName()
        {
            Assert.AreEqual(RealmCode.Conflict, Run(_leader.CreateAsync("Dawn", false, "c0")).Code);
            Assert.IsTrue(Run(_leader.CreateAsync("Dawn", true, "c1")).Ok);
            Assert.AreEqual(RealmCode.Conflict, Run(_member.CreateAsync("Dawn", true, "c2")).Code);
        }

        [Test]
        public void Join_IsOneGuildPerAccount_AndCappedAtFifty()
        {
            MakeGuild();
            Assert.IsTrue(Run(_member.JoinAsync(_guild, "j1")).Ok);
            Assert.AreEqual("R1", _world.RankOf(_guild, "member"));
            Assert.AreEqual(RealmCode.Conflict, Run(_member.JoinAsync(_guild, "j2")).Code, "already in a guild");
            for (int i = _world.Guilds[_guild].Ranks.Count; i < FakeGuildWorld.MaxMembers; i++) _world.Guilds[_guild].Ranks["x" + i] = "R1";
            Assert.AreEqual(RealmCode.Conflict, Run(_other.JoinAsync(_guild, "j3")).Code, "full");
        }

        [Test]
        public void ALeader_CannotLeave_ButAMemberCan()
        {
            MakeGuild();
            Run(_member.JoinAsync(_guild, "j1"));
            Assert.AreEqual(RealmCode.Conflict, Run(_leader.LeaveAsync(_guild, "l1")).Code);
            Assert.IsTrue(Run(_member.LeaveAsync(_guild, "l2")).Ok);
            Assert.IsNull(_world.RankOf(_guild, "member"));
        }

        [Test]
        public void Kick_NeedsAHigherOffice_AndNeverRemovesTheLeader()
        {
            MakeGuild();
            Run(_member.JoinAsync(_guild, "j1")); Run(_other.JoinAsync(_guild, "j2"));
            Assert.AreEqual(RealmCode.Conflict, Run(_member.KickAsync(_guild, "other", "k0")).Code, "an R1 cannot kick");
            Assert.AreEqual(RealmCode.Conflict, Run(_leader.KickAsync(_guild, "leader", "k1")).Code);
            Assert.IsTrue(Run(_leader.KickAsync(_guild, "other", "k2")).Ok);
        }

        [Test]
        public void Role_FollowsTheOfficeRules()
        {
            MakeGuild();
            Run(_member.JoinAsync(_guild, "j1")); Run(_other.JoinAsync(_guild, "j2"));
            Assert.IsTrue(Run(_leader.SetRoleAsync(_guild, "member", "R4", "s1")).Ok);
            Assert.AreEqual(RealmCode.Conflict, Run(_member.SetRoleAsync(_guild, "other", "R4", "s2")).Code, "an R4 cannot make an R4");
            Assert.IsTrue(Run(_member.SetRoleAsync(_guild, "other", "R3", "s3")).Ok);
            Assert.AreEqual(RealmCode.Conflict, Run(_leader.SetRoleAsync(_guild, "other", "R5", "s4")).Code, "R5 only by transfer");
        }

        [Test]
        public void Transfer_MovesTheCrown_AndTheOldLeaderBecomesR4()
        {
            MakeGuild();
            Run(_member.JoinAsync(_guild, "j1"));
            Assert.AreEqual(RealmCode.Conflict, Run(_member.TransferLeadershipAsync(_guild, "leader", "t0")).Code);
            Assert.IsTrue(Run(_leader.TransferLeadershipAsync(_guild, "member", "t1")).Ok);
            Assert.AreEqual("R5", _world.RankOf(_guild, "member"));
            Assert.AreEqual("R4", _world.RankOf(_guild, "leader"));
        }

        [Test]
        public void Writ_CostsContribution_OncePerWeek()
        {
            MakeGuild();
            DateTime now = new DateTime(2026, 10, 19, 9, 0, 0, DateTimeKind.Utc);
            _world.Clock = () => now;
            _world.Contribution[_guild + "|leader"] = 3200;
            Assert.IsTrue(Run(_leader.PurchaseRelocationWritAsync(_guild, "w1")).Ok);
            Assert.AreEqual(1700, _world.Contribution[_guild + "|leader"]);
            now = now.AddDays(2);
            Assert.AreEqual(RealmCode.Conflict, Run(_leader.PurchaseRelocationWritAsync(_guild, "w2")).Code, "once per rolling 7 days");
            now = now.AddDays(6);
            Assert.IsTrue(Run(_leader.PurchaseRelocationWritAsync(_guild, "w3")).Ok);
            Assert.AreEqual(200, _world.Contribution[_guild + "|leader"]);
            now = now.AddDays(8);
            Assert.AreEqual(RealmCode.Conflict, Run(_leader.PurchaseRelocationWritAsync(_guild, "w4")).Code, "not enough contribution");
        }

        [Test]
        public void Donate_AddsContribution_ForAMemberOnly_AndIsIdempotentByRequestId()
        {
            MakeGuild();
            Run(_member.JoinAsync(_guild, "j1"));
            Assert.AreEqual(RealmCode.Conflict, Run(_other.DonateAsync(_guild, 450, "d0")).Code, "not a member");
            Assert.AreEqual(RealmCode.Conflict, Run(_member.DonateAsync(_guild, 0, "d1")).Code, "nothing to donate");
            Assert.AreEqual(RealmCode.Conflict, Run(_member.DonateAsync(_guild, 400, "d1b")).Code, "not one of the three amounts");
            RealmResult first = Run(_member.DonateAsync(_guild, 450, "d2"));
            Assert.IsTrue(first.Ok);
            Assert.AreEqual(10, _world.Contribution[_guild + "|member"], "the smallest tier gives 10 Contribution");
            RealmResult again = Run(_member.DonateAsync(_guild, 450, "d2"));
            Assert.IsTrue(again.Replayed);
            Assert.AreEqual(first.ReceiptId, again.ReceiptId);
            Assert.AreEqual(10, _world.Contribution[_guild + "|member"], "a replay adds nothing");
            Assert.AreEqual(RealmCode.Conflict, Run(_member.DonateAsync(_guild, 1300, "d2")).Code, "the same id with another amount is a conflict");
            Assert.AreEqual(RealmCode.Conflict, Run(_member.DonateAsync(_guild, 450, "d3")).Code, "one of each tier per UTC day");
            Assert.IsTrue(Run(_member.DonateAsync(_guild, 1300, "d4")).Ok);
            Assert.IsTrue(Run(_member.DonateAsync(_guild, 2500, "d5")).Ok);
            Assert.AreEqual(85, _world.Contribution[_guild + "|member"], "10 + 25 + 50");
        }

        [Test]
        public void Donations_FundTheRelocationWrit()
        {
            MakeGuild();
            _world.Contribution[_guild + "|leader"] = FakeGuildWorld.WritCost - 10;
            Run(_leader.DonateAsync(_guild, 450, "d1"));      // 10 Contribution takes the balance to the writ price
            Assert.IsTrue(Run(_leader.PurchaseRelocationWritAsync(_guild, "w1")).Ok);
            Assert.AreEqual(0, _world.Contribution[_guild + "|leader"]);
        }

        [Test]
        public void GuildClient_DonationKeepsItsRequestIdThroughAnOutage()
        {
            MakeGuild();
            var client = new GuildClient(_leader);
            _leader.Fail = RealmCode.Offline;
            Assert.AreEqual(RealmCode.Offline, Run(client.DonateAsync(_guild, 450)).Code);
            _leader.Fail = RealmCode.Success;
            Assert.IsTrue(Run(client.DonateAsync(_guild, 450)).Ok);
            Assert.AreEqual(10, _world.Contribution[_guild + "|leader"]);
        }

        [Test]
        public void ARepeatedRequestId_ReplaysItsReceipt_AndADifferentPayloadUnderTheSameIdIsRefused()
        {
            MakeGuild();
            RealmResult first = Run(_member.JoinAsync(_guild, "same"));
            RealmResult again = Run(_member.JoinAsync(_guild, "same"));
            Assert.IsTrue(again.Ok); Assert.IsTrue(again.Replayed); Assert.AreEqual(first.ReceiptId, again.ReceiptId);
            Assert.AreEqual(RealmCode.Conflict, Run(_member.LeaveAsync(_guild, "same")).Code);
        }

        [Test]
        public void GuildClient_KeepsTheRequestIdThroughAnOutage_ThenUsesAFreshOneForTheNextAction()
        {
            MakeGuild();
            var client = new GuildClient(_member);
            _member.Fail = RealmCode.Offline;
            Assert.AreEqual(RealmCode.Offline, Run(client.JoinAsync(_guild)).Code);
            _member.Fail = RealmCode.Success;
            RealmResult ok = Run(client.JoinAsync(_guild));
            Assert.IsTrue(ok.Ok);
            Assert.AreEqual(RealmCopy.Neutral, RealmCopy.For(RealmCode.Offline));
            Assert.IsTrue(Run(client.LeaveAsync(_guild)).Ok, "a new action is a new intent");
        }
    }
}
