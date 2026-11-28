using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>Client deployment gate and production routing for BE's "Frontier" Cloud Code module (the two Cargo endpoints).
    /// While UnityCloudCodeFrontierGateway.ModuleDeployed is false nothing reaches Cloud Code and Cargo stays unavailable;
    /// flipping it to true takes the normal call path; Confirm never opens without a real server eligibility answer.</summary>
    public class FrontierDeploymentGateTests
    {
        private sealed class Probe : UnityCloudCodeFrontierGateway
        {
            public int CloudCodeCalls;
            public readonly List<(string Module, string Endpoint, Dictionary<string, object> Request)> Calls = new List<(string, string, Dictionary<string, object>)>();
            public Cc10CargoEligibilityEnvelope Eligibility;
            public Cc10CargoLockEnvelope Lock;

            protected override Task<T> InvokeCloudCodeAsync<T>(string module, string endpoint, Dictionary<string, object> request, CancellationToken cancellationToken)
            {
                CloudCodeCalls++;
                Calls.Add((module, endpoint, request));
                object r = endpoint == Cc10CargoWire.GetEligibility ? (object)Eligibility : Lock;
                return Task.FromResult((T)r);
            }
        }

        private sealed class LegacyGateway : ICc10FrontierGateway
        {
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : Cc10ResultBase
            {
                if (endpoint == Cc10Endpoints.GetFrontierState)
                    return Task.FromResult((T)(object)new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000 });
                throw new System.InvalidOperationException("unexpected legacy call " + endpoint);
            }
        }

        private bool _saved;

        [SetUp]
        public void SetUp() => _saved = UnityCloudCodeFrontierGateway.ModuleDeployed;

        [TearDown]
        public void TearDown() => UnityCloudCodeFrontierGateway.ModuleDeployed = _saved;

        private static async Task<Cc10FrontierClient> Online(Probe probe)
        {
            var c = new Cc10FrontierClient(new LegacyGateway()) { CargoAuthority = probe, CallerAccountId = "me" };
            await c.RefreshAsync();
            return c;
        }

        private static Cc10CargoEligibilityEnvelope Eligible(long version = 7, long generation = 2) => new Cc10CargoEligibilityEnvelope
        {
            state = Cc10BeState.Success,
            data = new Cc10CargoArmyEligibilitySnapshotDto { cargoId = "c1", armyId = "army1", formationId = "f1", state = Cc10CargoEligibilityState.Eligible, catalogVersion = "cat", snapshotUtcMs = 1_000_000, stateVersion = version, disableGeneration = generation },
        };

        private static Cc10CargoLockEnvelope Held(string owner = "me", long expires = 9_000_000_000L, string request = null) => new Cc10CargoLockEnvelope
        {
            state = Cc10BeState.Success,
            data = new Cc10CargoLockResultData
            {
                requestId = request, receiptId = "R1", serverUtcMs = 1_000_001, stateVersion = 8, disableGeneration = 2,
                @lock = new Cc10CargoParticipantLockDto { lockId = "L1", ownerAccountId = owner, cargoId = "c1", armyId = "army1", formationId = "f1", state = Cc10ParticipantLockState.Held, expiresUtcMs = expires, stateVersion = 8 },
            },
        };

        [Test]
        public void TheFlag_DefaultsToFalse() => Assert.IsFalse(_saved, "No dated deployment evidence for the Frontier module: gated by default.");

        // ---- routing allow-list ----

        [TestCase("Frontier", "GetCargoArmyEligibility", true)]
        [TestCase("Frontier", "AcquireCargoParticipantLock", true)]
        [TestCase("CC10Frontier", "GetCargoArmyEligibility", false)]
        [TestCase("Frontier", "GetCargoSelectionCatalog", false)]
        [TestCase("Frontier", "AcceptCargoParticipants", false)]
        [TestCase("Frontier", "PlaceWorldMapBase", false)]
        [TestCase("Mail", "AcquireCargoParticipantLock", false)]
        [TestCase(null, "GetCargoArmyEligibility", false)]
        public void OnlyTheFrontierCargoEndpoints_AreRoutable(string module, string endpoint, bool permitted)
        {
            Assert.AreEqual(permitted, Cc10CargoWire.IsPermittedRoute(module, endpoint));
        }

        [Test]
        public void ProductionGateway_RefusesEveryOtherRoute_BeforeAnythingIsSent()
        {
            var g = new UnityCloudCodeFrontierGateway();
            Assert.ThrowsAsync<System.ArgumentException>(async () => await g.CallModuleAsync<Cc10CargoEligibilityEnvelope>("CC10Frontier", Cc10CargoWire.GetEligibility, new Dictionary<string, object>(), CancellationToken.None));
            Assert.ThrowsAsync<System.ArgumentException>(async () => await g.CallModuleAsync<Cc10CargoEligibilityEnvelope>("Frontier", "GetCargoSelectionCatalog", new Dictionary<string, object>(), CancellationToken.None));
            Assert.ThrowsAsync<System.ArgumentException>(async () => await g.CallModuleAsync<Cc10CargoLockEnvelope>("Frontier", "AcceptCargoParticipants", new Dictionary<string, object>(), CancellationToken.None));
        }

        [Test]
        public void ProductionClient_PairsTheFrontierGateway_ButAFakeGatewayLeavesCargoUnconfigured()
        {
            var production = new Cc10FrontierClient(new UnityCloudCodeCc10FrontierGateway());
            Assert.IsTrue(production.CargoAuthorityConfigured);
            Assert.IsInstanceOf<UnityCloudCodeFrontierGateway>(production.CargoAuthority);
            Assert.IsFalse(new Cc10FrontierClient(new LegacyGateway()).CargoAuthorityConfigured);
        }

        // ---- gate false ----

        [Test]
        public async Task Gated_ReturnsBesOwnUnavailableEnvelope_WithoutAnyCloudCodeCall()
        {
            UnityCloudCodeFrontierGateway.ModuleDeployed = false;
            var g = new Probe();

            var elig = await g.CallModuleAsync<Cc10CargoEligibilityEnvelope>(Cc10CargoWire.Module, Cc10CargoWire.GetEligibility, new Dictionary<string, object>(), CancellationToken.None);
            var lk = await g.CallModuleAsync<Cc10CargoLockEnvelope>(Cc10CargoWire.Module, Cc10CargoWire.AcquireLock, new Dictionary<string, object>(), CancellationToken.None);

            Assert.AreEqual(0, g.CloudCodeCalls, "No initialize, sign-in or Cloud Code call is made.");
            foreach (string state in new[] { elig.state, lk.state }) Assert.AreEqual(Cc10BeState.Unavailable, state);
            Assert.AreEqual("CAPABILITY_UNAVAILABLE", elig.errorCode);
            Assert.AreEqual(UnityCloudCodeFrontierGateway.ModuleNotDeployedReason, elig.unavailableReason);
            Assert.IsNull(elig.data, "Nothing is invented: no snapshot, version or catalog.");
            Assert.IsNull(lk.data, "...and no lock or receipt.");
        }

        [Test]
        public async Task Gated_CargoIsUnavailable_NothingIsAsked_AndConfirmStaysClosed()
        {
            UnityCloudCodeFrontierGateway.ModuleDeployed = false;
            var g = new Probe { Eligibility = Eligible(), Lock = Held() };
            var c = await Online(g);

            Cc10CargoReadOutcome read = await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1");
            Cc10CargoLockOutcome lockOut = await c.AcquireCargoParticipantLockAsync("c1", "army1", "f1");

            Assert.IsFalse(read.Accepted);
            Assert.AreEqual(Cc10CargoEligibilityGate.ServiceUnavailable, read.Message, "Cargo shows its existing unavailable state.");
            Assert.IsNull(c.CargoArmyEligibility);
            Assert.AreEqual(Cc10Outcome.Rejected, lockOut.Outcome);
            Assert.AreEqual(Cc10CargoGate.Missing, c.EvaluateCargoSelection("c1", "army1", "f1").Gate);
            Assert.AreEqual(0, g.CloudCodeCalls);
            Assert.IsNull(c.CargoParticipantLock);
        }

        // ---- gate true ----

        [Test]
        public async Task FlippingTheFlagToTrue_TakesTheNormalPath_WithBootstrapZeroZero_AndTheServersVersionsAfterwards()
        {
            UnityCloudCodeFrontierGateway.ModuleDeployed = true;
            var g = new Probe { Eligibility = Eligible(7, 2) };
            var c = await Online(g);

            Assert.IsTrue((await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1")).Accepted);

            Assert.AreEqual(1, g.CloudCodeCalls);
            Assert.AreEqual("Frontier", g.Calls[0].Module);
            Assert.AreEqual("GetCargoArmyEligibility", g.Calls[0].Endpoint);
            CollectionAssert.AreEquivalent(new[] { "cargoId", "armyId", "formationId", "requestId", "expectedStateVersion", "disableGeneration" }, g.Calls[0].Request.Keys.ToArray(),
                "Lower-camel-case BE fields, and NO accountId.");
            Assert.AreEqual(0L, g.Calls[0].Request["expectedStateVersion"], "Bootstrap read.");
            Assert.AreEqual(0L, g.Calls[0].Request["disableGeneration"]);
            Assert.AreEqual(7L, c.CargoArmyEligibility.stateVersion, "The server's authoritative version is adopted.");

            g.Lock = Held();
            Cc10CargoLockOutcome o = await c.AcquireCargoParticipantLockAsync("c1", "army1", "f1");
            Assert.AreEqual("AcquireCargoParticipantLock", g.Calls[1].Endpoint);
            Assert.AreEqual(7L, g.Calls[1].Request["expectedStateVersion"], "The lock uses the exact server version.");
            Assert.AreEqual(2L, g.Calls[1].Request["disableGeneration"]);
            Assert.IsFalse(g.Calls[1].Request.ContainsKey("accountId"));
            Assert.AreEqual(Cc10Outcome.Applied, o.Outcome);
        }

        [Test]
        public async Task Confirm_StaysClosed_WithoutARealEligibleAnswer_AndForAForeignOrExpiredLock()
        {
            UnityCloudCodeFrontierGateway.ModuleDeployed = true;
            var g = new Probe { Eligibility = new Cc10CargoEligibilityEnvelope { state = Cc10BeState.Unavailable, errorCode = "CAPABILITY_UNAVAILABLE", unavailableReason = "cargo_eligibility_gateway" }, Lock = Held() };
            var c = await Online(g);

            Assert.IsFalse((await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1")).Accepted);
            Assert.AreEqual(Cc10CargoGate.Missing, c.EvaluateCargoSelection("c1", "army1", "f1").Gate, "No real eligibility: closed.");
            Assert.AreEqual(Cc10Outcome.Rejected, (await c.AcquireCargoParticipantLockAsync("c1", "army1", "f1")).Outcome);

            // A real Eligible answer opens the gate; a lock held by someone else, or expired, closes it again.
            g.Eligibility = Eligible();
            await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1");
            Assert.IsTrue(c.EvaluateCargoSelection("c1", "army1", "f1").Allowed);
            g.Lock = Held(owner: "someone-else");
            Cc10CargoLockOutcome foreign = await c.AcquireCargoParticipantLockAsync("c1", "army1", "f1");
            Assert.AreEqual(Cc10Outcome.Rejected, foreign.Outcome, "A lock that is not ours is not a held lock.");
            Assert.IsNull(c.CargoParticipantLock);
        }

        [Test]
        public async Task TheFlagIsPerModule_CC10FrontierAndMailStayIndependent()
        {
            UnityCloudCodeFrontierGateway.ModuleDeployed = true;
            Assert.IsFalse(UnityCloudCodeCc10FrontierGateway.ModuleDeployed, "Flipping Frontier does not ungate CC10Frontier.");
            Assert.IsFalse(UnityCloudCodeMailGateway.ModuleDeployed, "...or Mail.");
            var gated = await new UnityCloudCodeCc10FrontierGateway().CallAsync<Cc10FrontierSnapshot>(Cc10Endpoints.GetFrontierState, null, CancellationToken.None);
            Assert.IsFalse(gated.success);
        }
    }
}
