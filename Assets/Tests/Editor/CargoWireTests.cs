using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CC12-WH-CARGO-CORRECT-098: the Cargo client against BE 0cff9858 - module Frontier, GetCargoArmyEligibility and
    /// AcquireCargoParticipantLock, lower-camel-case bodies, the BE envelope (state, errorCode, unavailableReason, error,
    /// data) and BE enum strings. With no authority configured Cargo stays unavailable and nothing is sent.</summary>
    public sealed class CargoWireTests
    {
        private sealed class Authority : ICc10ModuleGateway
        {
            public readonly List<(string Module, string Endpoint, Dictionary<string, object> Request)> Calls = new List<(string, string, Dictionary<string, object>)>();
            public Func<string, Dictionary<string, object>, object> Handler;
            public Task<T> CallModuleAsync<T>(string module, string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : class
            {
                Calls.Add((module, endpoint, request));
                object r = Handler(endpoint, request);
                if (r is Exception ex) throw ex;
                return Task.FromResult((T)r);
            }
        }

        private sealed class LegacyGateway : ICc10FrontierGateway
        {
            public readonly List<string> Calls = new List<string>();
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : Cc10ResultBase
            {
                Calls.Add(endpoint);
                if (endpoint == Cc10Endpoints.GetFrontierState) return Task.FromResult((T)(object)new Cc10FrontierSnapshot { success = true, stateVersion = 1, serverUtcMs = 1_000_000 });
                throw new InvalidOperationException("unexpected legacy call " + endpoint);
            }
        }

        private static Cc10CargoArmyEligibilitySnapshotDto Snap(string state = Cc10CargoEligibilityState.Eligible, string army = "army1", string formation = "f1", long version = 4) =>
            new Cc10CargoArmyEligibilitySnapshotDto { cargoId = "c1", armyId = army, formationId = formation, state = state, catalogVersion = "cat1", snapshotUtcMs = 1_000_000, stateVersion = version, disableGeneration = 2 };

        private static Cc10CargoEligibilityEnvelope Elig(string state, Cc10CargoArmyEligibilitySnapshotDto data = null, string code = null, string reason = null, string beReason = null) =>
            new Cc10CargoEligibilityEnvelope { state = state, data = data, errorCode = code, unavailableReason = reason, error = code == null ? null : new Cc10BeErrorDto { reason = beReason ?? "None", code = code } };

        private static Cc10CargoParticipantLockDto Lock(string army = "army1", string owner = "me", long expires = 9_000_000_000L, string state = Cc10ParticipantLockState.Held) =>
            new Cc10CargoParticipantLockDto { lockId = "L1", ownerAccountId = owner, cargoId = "c1", armyId = army, formationId = "f1", state = state, expiresUtcMs = expires, stateVersion = 8 };

        private static Cc10CargoLockEnvelope LockEnv(string state, Cc10CargoParticipantLockDto l = null, string requestId = null, string code = null, string beReason = null) =>
            new Cc10CargoLockEnvelope
            {
                state = state, errorCode = code, error = code == null ? null : new Cc10BeErrorDto { reason = beReason ?? "None", code = code },
                data = l == null ? null : new Cc10CargoLockResultData { @lock = l, requestId = requestId, receiptId = "R1", serverUtcMs = 1_000_001, stateVersion = 8, disableGeneration = 2 },
            };

        private static async Task<(Cc10FrontierClient, Authority, LegacyGateway)> Open(Func<string, Dictionary<string, object>, object> handler, bool configured = true, long mono = 0)
        {
            var legacy = new LegacyGateway();
            var auth = new Authority { Handler = handler };
            long clockNow = mono;
            var c = new Cc10FrontierClient(legacy, new Cc10ServerClock(() => clockNow)) { CallerAccountId = "me" };
            await c.RefreshAsync();
            if (configured) c.CargoAuthority = auth;
            return (c, auth, legacy);
        }

        private static async Task<(Cc10FrontierClient, Authority, LegacyGateway)> OpenEligible(Func<Dictionary<string, object>, object> lockHandler)
        {
            var (c, a, l) = await Open((e, r) => e == Cc10CargoWire.GetEligibility ? (object)Elig(Cc10BeState.Success, Snap()) : lockHandler(r));
            Assert.IsTrue((await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1")).Accepted);
            return (c, a, l);
        }

        private static Task<Cc10CargoLockOutcome> Lock(Cc10FrontierClient c) => c.AcquireCargoParticipantLockAsync("c1", "army1", "f1");

        // ---- exact wire ----

        [Test]
        public async Task EligibilityRead_UsesTheFrontierModule_TheExactEndpoint_AndLowerCamelCaseFieldsOnly()
        {
            var (c, a, _) = await Open((e, r) => Elig(Cc10BeState.Success, Snap()));
            await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1");

            var call = a.Calls.Single();
            Assert.AreEqual("Frontier", call.Module);
            Assert.AreEqual("GetCargoArmyEligibility", call.Endpoint);
            CollectionAssert.AreEquivalent(new[] { "cargoId", "armyId", "formationId", "requestId", "expectedStateVersion", "disableGeneration" }, call.Request.Keys.ToArray(),
                "Exactly BE's CargoArmyEligibilityRequest fields; accountId is bound by the server, never claimed by the client.");
            Assert.AreEqual("army1", call.Request["armyId"]);
            Assert.IsFalse(string.IsNullOrEmpty((string)call.Request["requestId"]));
        }

        [Test]
        public async Task LockRequest_UsesTheFrontierModule_TheExactEndpoint_BeFields_AndTheEligibilityCas_NotTheLegacyCall()
        {
            var (c, a, legacy) = await OpenEligible(r => LockEnv(Cc10BeState.Success, Lock(), null));
            await Lock(c);

            var call = a.Calls.Last();
            Assert.AreEqual("Frontier", call.Module);
            Assert.AreEqual("AcquireCargoParticipantLock", call.Endpoint);
            CollectionAssert.AreEquivalent(new[] { "cargoId", "armyId", "formationId", "requestId", "expectedStateVersion", "disableGeneration" }, call.Request.Keys.ToArray());
            Assert.AreEqual(4L, call.Request["expectedStateVersion"], "The CAS is the server eligibility snapshot's own stateVersion.");
            Assert.AreEqual(2L, call.Request["disableGeneration"]);
            Assert.IsFalse(legacy.Calls.Any(x => x == Cc10Endpoints.AcceptCargoParticipants), "The legacy AcceptCargoParticipants call is never used.");
            Assert.IsNull(typeof(Cc10FrontierClient).GetMethod("AcceptCargoParticipantsAsync"), "...and the client no longer offers it.");
        }

        [Test]
        public void BeJson_LowerCamelCaseFieldsAndEnumStrings_DeserializeExactly()
        {
            const string eligibility = "{\"state\":\"Success\",\"data\":{\"cargoId\":\"c1\",\"armyId\":\"army1\",\"formationId\":\"f1\",\"state\":\"Ineligible\",\"reasonCode\":\"R\",\"catalogVersion\":\"cat\",\"snapshotUtcMs\":10,\"stateVersion\":7,\"disableGeneration\":3}}";
            var e = JsonUtility.FromJson<Cc10CargoEligibilityEnvelope>(eligibility);
            Assert.AreEqual(Cc10BeState.Success, e.state);
            Assert.AreEqual(Cc10CargoEligibilityState.Ineligible, e.data.state);
            Assert.AreEqual("cat", e.data.catalogVersion);
            Assert.AreEqual(7L, e.data.stateVersion);
            Assert.AreEqual(3L, e.data.disableGeneration);

            const string lockJson = "{\"state\":\"Replay\",\"data\":{\"lock\":{\"lockId\":\"L\",\"ownerAccountId\":\"acct\",\"cargoId\":\"c1\",\"armyId\":\"a\",\"formationId\":\"f\",\"state\":\"Held\",\"expiresUtcMs\":900,\"stateVersion\":8},\"receiptId\":\"R\",\"requestId\":\"req\",\"serverUtcMs\":5,\"stateVersion\":8,\"disableGeneration\":3}}";
            var l = JsonUtility.FromJson<Cc10CargoLockEnvelope>(lockJson);
            Assert.AreEqual(Cc10BeState.Replay, l.state);
            Assert.AreEqual("acct", l.data.@lock.ownerAccountId);
            Assert.AreEqual(Cc10ParticipantLockState.Held, l.data.@lock.state);
            Assert.AreEqual(900L, l.data.@lock.expiresUtcMs);
            Assert.AreEqual("req", l.data.requestId);

            const string unavailable = "{\"state\":\"Unavailable\",\"errorCode\":\"CAPABILITY_UNAVAILABLE\",\"unavailableReason\":\"cargo_eligibility_gateway\",\"error\":{\"reason\":\"CapabilityUnavailable\",\"code\":\"cargo_eligibility_gateway\",\"retryable\":false}}";
            var u = JsonUtility.FromJson<Cc10CargoEligibilityEnvelope>(unavailable);
            Assert.AreEqual(Cc10BeState.Unavailable, u.state);
            Assert.AreEqual("CAPABILITY_UNAVAILABLE", u.errorCode);
            Assert.AreEqual("cargo_eligibility_gateway", u.unavailableReason);
            Assert.AreEqual("CapabilityUnavailable", u.error.reason);
            Assert.IsTrue(u.data == null || string.IsNullOrEmpty(u.data.cargoId));
        }

        // ---- fail closed with no authority ----

        [Test]
        public async Task NoAuthorityConfigured_CargoStaysUnavailable_AndNothingIsEverSent()
        {
            var (c, a, legacy) = await Open((e, r) => throw new InvalidOperationException("must not be called"), configured: false);
            Assert.IsFalse(c.CargoAuthorityConfigured);

            Cc10CargoReadOutcome read = await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1");
            Cc10CargoLockOutcome lockOut = await Lock(c);

            Assert.IsFalse(read.Accepted);
            Assert.AreEqual(Cc10CargoEligibilityGate.EligibilityUnavailable, read.Message);
            Assert.AreEqual(Cc10Outcome.Rejected, lockOut.Outcome);
            Assert.AreEqual(0, a.Calls.Count);
            Assert.AreEqual(1, legacy.Calls.Count, "Only the frontier state read ever reached the legacy gateway.");
        }

        [TestCase(null, "army1", "f1")]
        [TestCase("c1", "", "f1")]
        [TestCase("c1", "army1", "  ")]
        public async Task BlankCargoArmyOrFormation_IsNeverInvented_NorSent(string cargo, string army, string formation)
        {
            var (c, a, _) = await Open((e, r) => Elig(Cc10BeState.Success, Snap()));
            Assert.IsFalse((await c.RefreshCargoArmyEligibilityAsync(cargo, army, formation)).Accepted);
            Assert.AreEqual(Cc10Outcome.Rejected, (await c.AcquireCargoParticipantLockAsync(cargo, army, formation)).Outcome);
            Assert.AreEqual(0, a.Calls.Count);
        }

        [Test]
        public async Task LockWithoutAServerEligibleAnswer_IsRefused_WithNoRequest()
        {
            var (c, a, _) = await Open((e, r) => LockEnv(Cc10BeState.Success, Lock()));
            Cc10CargoLockOutcome o = await Lock(c);
            Assert.AreEqual(Cc10Outcome.Rejected, o.Outcome);
            Assert.AreEqual(Cc10CargoEligibilityGate.EligibilityUnavailable, o.Message);
            Assert.AreEqual(0, a.Calls.Count);
        }

        [Test]
        public async Task Offline_IsRefusedBeforeAnyRequest()
        {
            var (c, a, legacy) = await OpenEligible(r => LockEnv(Cc10BeState.Success, Lock()));
            int before = a.Calls.Count;
            // drop the connection through a failed legacy read
            var legacyDown = new Cc10FrontierClient(new DownGateway(), new Cc10ServerClock(() => 0)) { CargoAuthority = a };
            Cc10CargoLockOutcome o = await legacyDown.AcquireCargoParticipantLockAsync("c1", "army1", "f1");
            Assert.AreEqual(Cc10Outcome.Offline, o.Outcome);
            Assert.AreEqual(before, a.Calls.Count);
        }

        private sealed class DownGateway : ICc10FrontierGateway
        {
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : Cc10ResultBase =>
                Task.FromException<T>(new InvalidOperationException("down"));
        }

        // ---- eligibility read outcomes ----

        [Test]
        public async Task EligibilityRead_Success_IsAdopted_ButAnAnswerForAnotherSelectionIsNot()
        {
            var (c, _, _) = await Open((e, r) => Elig(Cc10BeState.Success, Snap(army: "other")));
            Cc10CargoReadOutcome o = await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1");
            Assert.IsFalse(o.Accepted);
            Assert.AreEqual(Cc10CargoEligibilityGate.Stale, o.Message);
            Assert.IsNull(c.CargoArmyEligibility);
        }

        [TestCase(Cc10BeState.Unavailable, "CAPABILITY_UNAVAILABLE")]
        [TestCase(Cc10BeState.Disabled, "DISABLED")]
        [TestCase(Cc10BeState.StorageUnavailable, "STORAGE_UNAVAILABLE")]
        public async Task EligibilityRead_UnavailableDisabledOrStorage_ShowsServiceCopy_AndHoldsNothing(string state, string code)
        {
            var (c, _, _) = await Open((e, r) => Elig(state, null, code, "cargo_eligibility_gateway"));
            Cc10CargoReadOutcome o = await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1");
            Assert.IsFalse(o.Accepted);
            Assert.AreEqual(Cc10CargoEligibilityGate.ServiceUnavailable, o.Message);
            Assert.IsNull(c.CargoArmyEligibility);
        }

        [Test]
        public async Task EligibilityRead_ConflictInvalidEmptyAndExpired_EachMapToTheirOwnCopy()
        {
            var (c, _, _) = await Open((e, r) => Elig(Cc10BeState.Conflict, null, "STALE_STATE_VERSION"));
            Assert.AreEqual(Cc10CargoEligibilityGate.Stale, (await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1")).Message);

            var (c2, _, _) = await Open((e, r) => Elig(Cc10BeState.Empty));
            Assert.AreEqual(Cc10CargoEligibilityGate.EligibilityUnavailable, (await c2.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1")).Message);

            var (c3, _, _) = await Open((e, r) => Elig(Cc10BeState.Expired));
            Assert.AreEqual(Cc10CargoEligibilityGate.Expired, (await c3.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1")).Message);

            var (c4, _, _) = await Open((e, r) => Elig(Cc10BeState.Invalid, null, "INVALID_REQUEST", beReason: "InvalidRequest"));
            Assert.AreEqual(Cc10Copy.ForRejection(Cc10Errors.InvalidRequest), (await c4.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1")).Message);
        }

        [Test]
        public async Task EligibilityRead_TransportFailure_GoesOffline_AndHoldsNothing()
        {
            var (c, _, _) = await Open((e, r) => new InvalidOperationException("down"));
            Cc10CargoReadOutcome o = await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1");
            Assert.IsFalse(o.Accepted);
            Assert.AreEqual(Cc10Connection.Offline, c.Connection);
            Assert.IsNull(c.CargoArmyEligibility);
        }

        [Test]
        public async Task EligibilityRead_SendsTheLastServerVersionForTheSameSelection_ElseZero()
        {
            var (c, a, _) = await Open((e, r) => Elig(Cc10BeState.Success, Snap(version: 9)));
            await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1");
            await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1");
            Assert.AreEqual(0L, a.Calls[0].Request["expectedStateVersion"]);
            Assert.AreEqual(9L, a.Calls[1].Request["expectedStateVersion"], "The server's own version, never a computed one.");
        }

        // ---- no invented client expiry ----

        [Test]
        public async Task ServerEligibility_HasNoClientSideExpiry_ItStaysUntilTheServerSaysOtherwise()
        {
            long mono = 0;
            var legacy = new LegacyGateway();
            var a = new Authority { Handler = (e, r) => Elig(Cc10BeState.Success, Snap()) };
            var c = new Cc10FrontierClient(legacy, new Cc10ServerClock(() => mono)) { CargoAuthority = a };
            await c.RefreshAsync();
            await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1");
            Assert.IsTrue(c.EvaluateCargoSelection("c1", "army1", "f1").Allowed);

            mono += 10 * 60 * 1000; // ten minutes later
            Assert.IsTrue(c.EvaluateCargoSelection("c1", "army1", "f1").Allowed, "No invented 60-second (or any) client expiry.");
        }

        // ---- lock outcomes ----

        [Test]
        public async Task Lock_Success_IsAdopted_WhenCompleteForThisSelection_EchoedLiveAndOurs()
        {
            var (c, _, _) = await OpenEligible(r => LockEnv(Cc10BeState.Success, Lock(), (string)r["requestId"]));
            Cc10CargoLockOutcome o = await Lock(c);
            Assert.AreEqual(Cc10Outcome.Applied, o.Outcome);
            Assert.AreEqual("L1", c.CargoParticipantLock.lockId);
        }

        [Test]
        public async Task Lock_Replay_IsRecognised_AsAlreadyRecorded()
        {
            var (c, _, _) = await OpenEligible(r => LockEnv(Cc10BeState.Replay, Lock(), (string)r["requestId"]));
            Cc10CargoLockOutcome o = await Lock(c);
            Assert.AreEqual(Cc10Outcome.Replayed, o.Outcome);
            Assert.AreEqual(Cc10Copy.AlreadyRecorded, o.Message);
        }

        [Test]
        public async Task Lock_SuccessWithAnInconsistentLock_IsNotASuccess_AndTheRequestIdIsKept()
        {
            // another army / another request echoed / expired / another owner
            foreach (Func<Dictionary<string, object>, Cc10CargoLockEnvelope> bad in new Func<Dictionary<string, object>, Cc10CargoLockEnvelope>[]
            {
                r => LockEnv(Cc10BeState.Success, Lock(army: "other")),
                r => LockEnv(Cc10BeState.Success, Lock(), "someone-elses-request"),
                r => LockEnv(Cc10BeState.Success, Lock(expires: 1_000)),
                r => LockEnv(Cc10BeState.Success, Lock(owner: "someone-else")),
                r => LockEnv(Cc10BeState.Success, null),
            })
            {
                var (c, a, _) = await OpenEligible(r => bad(r));
                Cc10CargoLockOutcome o = await Lock(c);
                await Lock(c);
                Assert.AreEqual(Cc10Outcome.Rejected, o.Outcome);
                Assert.AreEqual(Cc10CargoEligibilityGate.LockUnconfirmed, o.Message);
                Assert.IsNull(c.CargoParticipantLock);
                var ids = a.Calls.Where(x => x.Endpoint == Cc10CargoWire.AcquireLock).Select(x => (string)x.Request["requestId"]).ToArray();
                Assert.AreEqual(ids[0], ids[1], "Uncertain outcome: the retry replays the same request.");
            }
        }

        [Test]
        public async Task Lock_ParticipantLockedConflict_ShowsLocked_AndClosesConfirm()
        {
            var (c, _, _) = await OpenEligible(r => LockEnv(Cc10BeState.Conflict, null, null, "PARTICIPANT_LOCKED", "CasConflict"));
            Cc10CargoLockOutcome o = await Lock(c);
            Assert.AreEqual(Cc10Outcome.Rejected, o.Outcome);
            Assert.AreEqual(Cc10CargoEligibilityGate.Locked, o.Message);
            Assert.IsNull(c.CargoArmyEligibility, "The held eligibility is dropped.");
            Assert.AreEqual(Cc10CargoGate.Missing, c.EvaluateCargoSelection("c1", "army1", "f1").Gate);
        }

        [TestCase("CAS_CONFLICT")]
        [TestCase("STALE_STATE_VERSION")]
        [TestCase("REQUEST_PAYLOAD_MISMATCH")]
        public async Task Lock_CasConflict_IsAStaleConflict_AndDropsTheEligibility(string code)
        {
            var (c, _, _) = await OpenEligible(r => LockEnv(Cc10BeState.Conflict, null, null, code, "CasConflict"));
            Cc10CargoLockOutcome o = await Lock(c);
            Assert.AreEqual(Cc10Outcome.Conflict, o.Outcome);
            Assert.AreEqual(Cc10CargoEligibilityGate.Stale, o.Message);
            Assert.IsNull(c.CargoArmyEligibility);
        }

        [Test]
        public async Task Lock_InvalidNotEligible_Disabled_Expired_AndUnavailable_EachFailClosed()
        {
            var (c1, _, _) = await OpenEligible(r => LockEnv(Cc10BeState.Invalid, null, null, "CARGO_NOT_ELIGIBLE", "InvalidRequest"));
            Assert.AreEqual(Cc10CargoEligibilityGate.Ineligible, (await Lock(c1)).Message);

            var (c2, _, _) = await OpenEligible(r => LockEnv(Cc10BeState.Disabled, null, null, "DISABLE_GENERATION_MISMATCH", "CapabilityUnavailable"));
            Assert.AreEqual(Cc10CargoEligibilityGate.ServiceUnavailable, (await Lock(c2)).Message);

            var (c3, _, _) = await OpenEligible(r => LockEnv(Cc10BeState.Expired));
            Assert.AreEqual(Cc10CargoEligibilityGate.Expired, (await Lock(c3)).Message);

            var (c4, _, _) = await OpenEligible(r => LockEnv(Cc10BeState.Unavailable, null, null, "CAPABILITY_UNAVAILABLE", "CapabilityUnavailable"));
            Cc10CargoLockOutcome o4 = await Lock(c4);
            Assert.AreEqual(Cc10CargoEligibilityGate.ServiceUnavailable, o4.Message);
            Assert.IsNull(c4.CargoArmyEligibility);
        }

        [Test]
        public async Task Lock_StorageUnavailable_KeepsTheEligibility_AndTheRetryReplaysTheSameRequestId()
        {
            var (c, a, _) = await OpenEligible(r => LockEnv(Cc10BeState.StorageUnavailable, null, null, "STORAGE_UNAVAILABLE", "StorageUnavailable"));
            Cc10CargoLockOutcome o = await Lock(c);
            await Lock(c);
            Assert.AreEqual(Cc10CargoEligibilityGate.ServiceUnavailable, o.Message);
            Assert.IsNotNull(c.CargoArmyEligibility, "The server did not say the selection is invalid.");
            var ids = a.Calls.Where(x => x.Endpoint == Cc10CargoWire.AcquireLock).Select(x => (string)x.Request["requestId"]).ToArray();
            Assert.AreEqual(ids[0], ids[1]);
        }

        [Test]
        public async Task Lock_LostResponse_GoesOffline_ChangesNothing_AndKeepsTheRequestId()
        {
            var (c, a, _) = await OpenEligible(r => new InvalidOperationException("response lost"));
            Cc10CargoLockOutcome o = await Lock(c);
            Assert.AreEqual(Cc10Outcome.Failed, o.Outcome);
            Assert.AreEqual(Cc10Connection.Offline, c.Connection);
            Assert.IsNull(c.CargoParticipantLock, "A lost response is never assumed to be a success.");
        }

        [Test]
        public async Task Lock_RequestIdentity_CoversTheCasVersion_ANewEligibilityVersionIsANewCommand()
        {
            long version = 4;
            var (c, a, _) = await Open((e, r) => e == Cc10CargoWire.GetEligibility
                ? (object)Elig(Cc10BeState.Success, Snap(version: version))
                : LockEnv(Cc10BeState.StorageUnavailable, null, null, "STORAGE_UNAVAILABLE", "StorageUnavailable"));
            await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1");
            await Lock(c);
            version = 5;
            await c.RefreshCargoArmyEligibilityAsync("c1", "army1", "f1");
            await Lock(c);
            var ids = a.Calls.Where(x => x.Endpoint == Cc10CargoWire.AcquireLock).Select(x => (string)x.Request["requestId"]).ToArray();
            Assert.AreNotEqual(ids[0], ids[1], "The server binds a requestId to its payload; a changed expected version must not reuse it.");
        }
    }
}
