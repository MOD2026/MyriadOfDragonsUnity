using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CC10 client integration against the real, published server contract
    /// (CloudCode/CC10Frontier). Server is faked; nothing here asserts server behaviour. Covers
    /// DTOs, state tables, reconnect, offline/disabled read-only gating, duplicate-response
    /// idempotency, conflict/authority-generation reload, and no-local-reward-mutation.</summary>
    public class Cc10FrontierTests
    {
        private sealed class FakeGateway : ICc10FrontierGateway
        {
            public Func<string, Dictionary<string, object>, object> Handler;
            public readonly List<KeyValuePair<string, Dictionary<string, object>>> Calls =
                new List<KeyValuePair<string, Dictionary<string, object>>>();

            public int CommandCalls => Calls.Count(c => c.Key != Cc10Endpoints.GetFrontierState);

            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct)
                where T : Cc10ResultBase
            {
                Calls.Add(new KeyValuePair<string, Dictionary<string, object>>(endpoint, request));
                object r = Handler(endpoint, request);
                if (r is Exception ex) throw ex;
                if (r is Task<T> pending) return pending;
                return Task.FromResult((T)r);
            }
        }

        private static Cc10FrontierSnapshot Snap(long version = 1, long authorityGen = 1, params Cc10MissionDto[] missions)
        {
            return new Cc10FrontierSnapshot
            {
                success = true,
                serverUtcMs = 1_000_000,
                stateVersion = version,
                authorityGeneration = authorityGen,
                gold = new Cc10GoldLedgerDto { cap = 900 },
                missions = missions,
                nodes = new[] { new Cc10MapNodeDto { nodeId = "hub", regionId = "frontier", discovered = true, neighbors = new[] { "patrol_road" } } },
                spots = Array.Empty<Cc10NpcSpotDto>(),
            };
        }

        private static Cc10MissionDto Mission(string id, string status, long readyUtcMs = 1_060_000) =>
            new Cc10MissionDto { missionId = id, type = Cc10MissionType.NpcPatrol, status = status, readyUtcMs = readyUtcMs };

        private static Cc10CommandResult Ok(string receipt = "r1") =>
            new Cc10CommandResult { success = true, serverUtcMs = 1_000_500, stateVersion = 2, receipt = new Cc10Receipt { receiptId = receipt, goldCredit = 300, materialsCredit = 200 } };

        /// <summary>CC11-MS-RESEARCH-005: real-shaped GetResearchCatalog fixture (BE baac6c8b),
        /// same node ids/relationships the retired client-side preview table used, so every
        /// existing research test keeps exercising the same scenarios against the real endpoint.</summary>
        private static Cc10ResearchCatalogResult ResearchCatalogFixture() => new Cc10ResearchCatalogResult
        {
            success = true, serverUtcMs = 1_000_000,
            nodes = new[]
            {
                new Cc10ResearchNodeDefinitionDto { nodeId = "IND_CAPACITY_01", scope = Cc10ResearchScope.Individual, prerequisites = Array.Empty<string>(), requiredTavernLevel = 3, goldCost = 200, materialsCost = 100, durationMs = 1_800_000 },
                new Cc10ResearchNodeDefinitionDto { nodeId = "IND_CONSTRUCTION_01", scope = Cc10ResearchScope.Individual, prerequisites = new[] { "IND_CAPACITY_01" }, requiredTavernLevel = 5, goldCost = 300, materialsCost = 150, durationMs = 2_700_000 },
                new Cc10ResearchNodeDefinitionDto { nodeId = "IND_CODEX_01", scope = Cc10ResearchScope.Individual, prerequisites = new[] { "IND_CONSTRUCTION_01" }, requiredPhase = Cc10MapPhase.CentralRealm, goldCost = 400, materialsCost = 200, durationMs = 3_600_000 },
                new Cc10ResearchNodeDefinitionDto { nodeId = "IND_EXPEDITION_01", scope = Cc10ResearchScope.Individual, prerequisites = new[] { "IND_CODEX_01" }, requiredPhase = Cc10MapPhase.CentralRealm, goldCost = 500, materialsCost = 250, durationMs = 5_400_000 },
                new Cc10ResearchNodeDefinitionDto { nodeId = "GUILD_TERRITORY_01", scope = Cc10ResearchScope.Guild, prerequisites = Array.Empty<string>(), requiredPlayerPhase = Cc10MapPhase.CentralRealm, requiresTopThreeGuild = true, goldCost = 500, materialsCost = 300, durationMs = 3_600_000 },
                new Cc10ResearchNodeDefinitionDto { nodeId = "GUILD_RESEARCH_01", scope = Cc10ResearchScope.Guild, prerequisites = new[] { "GUILD_TERRITORY_01" }, goldCost = 700, materialsCost = 400, durationMs = 7_200_000 },
                new Cc10ResearchNodeDefinitionDto { nodeId = "GUILD_CHRONICLE_01", scope = Cc10ResearchScope.Guild, prerequisites = new[] { "GUILD_RESEARCH_01" }, goldCost = 900, materialsCost = 500, durationMs = 10_800_000 },
            },
        };

        private static async Task<Cc10FrontierClient> OnlineClient(FakeGateway gw, Cc10FrontierSnapshot snap, Func<string> ids = null)
        {
            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)snap
                : e == Cc10Endpoints.GetResearchCatalog ? (object)ResearchCatalogFixture()
                : Ok();
            var client = new Cc10FrontierClient(gw, new Cc10ServerClock(() => 0), ids);
            Assert.IsTrue(await client.RefreshAsync());
            Assert.IsTrue(await client.RefreshResearchCatalogAsync());
            return client;
        }

        // ---- DTOs / real contract shape ----------------------------------------------------

        [Test]
        public void Snapshot_DeserializesRealServerJson()
        {
            const string json = "{\"success\":true,\"stateVersion\":7,\"authorityGeneration\":2,\"serverUtcMs\":1234," +
                "\"tavern\":{\"level\":3}," +
                "\"missions\":[{\"missionId\":\"m1\",\"type\":\"NpcPatrol\",\"status\":\"Completed\"}]," +
                "\"disabledSystems\":[\"Cargo\"]}";
            Cc10FrontierSnapshot s = UnityEngine.JsonUtility.FromJson<Cc10FrontierSnapshot>(json);
            Assert.AreEqual(7, s.stateVersion);
            Assert.AreEqual(2, s.authorityGeneration);
            Assert.AreEqual(3, s.tavern.level);
            Assert.AreEqual("m1", s.missions[0].missionId);
            Assert.IsTrue(s.IsSystemDisabled(Cc10SystemId.Cargo));
            Assert.IsFalse(s.IsSystemDisabled(Cc10SystemId.Tavern));
        }

        [Test]
        public void MissionType_And_Status_ConstantsMatchPublishedEnumNames()
        {
            // JsonConverter(StringEnumConverter) on the server means these string literals ARE the
            // wire values - a mismatch here is a silent parse failure, not a compile error.
            Assert.AreEqual("NpcPatrol", Cc10MissionType.NpcPatrol);
            Assert.AreEqual("RelicRescue", Cc10MissionType.RelicRescue);
            Assert.AreEqual("VeinConvoy", Cc10MissionType.VeinConvoy);
            Assert.AreEqual("Active", Cc10MissionStatus.Active);
            Assert.AreEqual("Claimed", Cc10MissionStatus.Claimed);
            Assert.AreEqual("Delivered", Cc10CargoStatus.Delivered);
            Assert.AreEqual("Intercepted", Cc10CargoStatus.Intercepted);
        }

        // ---- locked rules (from CC10RowSet, validated server-side) --------------------------

        [Test]
        public void LockedBetaNumbers_MatchPublishedRowSet()
        {
            Assert.AreEqual(5400, Cc10Rules.TavernTotalGold);
            Assert.AreEqual(5400, Cc10Rules.TavernTotalMaterials);
            Assert.AreEqual(1605, Cc10Rules.TavernTotalMinutes, "26h45m");
            Assert.AreEqual(10, Cc10Rules.MissionStaminaCost);
            Assert.AreEqual(300, Cc10Rules.MissionGoldReward);
            Assert.AreEqual(200, Cc10Rules.MissionMaterialReward);
            Assert.AreEqual(900, Cc10Rules.GoldCapPerUtcDay);
            Assert.AreEqual(330, Cc10Rules.MaxExpeditionGoldPerReport);
            Assert.AreEqual(2300, Cc10Rules.CampaignMaterialsSourceTotal);

            Cc10Rules.TryGetMissionRule(Cc10MissionType.NpcPatrol, out var patrol);
            Cc10Rules.TryGetMissionRule(Cc10MissionType.RelicRescue, out var relic);
            Cc10Rules.TryGetMissionRule(Cc10MissionType.VeinConvoy, out var vein);
            Assert.AreEqual((30, 3, 8, 2), (patrol.Minutes, patrol.DailyLimit, patrol.RefreshHours, patrol.UnlockTavernLevel));
            Assert.AreEqual((60, 2, 12, 4), (relic.Minutes, relic.DailyLimit, relic.RefreshHours, relic.UnlockTavernLevel));
            Assert.AreEqual((120, 1, 24, 6), (vein.Minutes, vein.DailyLimit, vein.RefreshHours, vein.UnlockTavernLevel));
            Assert.IsFalse(Cc10Rules.TryGetMissionRule("Unknown", out _));
        }

        [Test]
        public void CardTraining_UsesExistingCostAndLevelCap()
        {
            Assert.AreEqual(100, Cc10Rules.CardTrainingCost(1));
            Assert.AreEqual(500, Cc10Rules.CardTrainingCost(5));
            Assert.AreEqual(100, Cc10Rules.CardLevelCap == 100 ? 100 : -1);
        }

        [Test]
        public void MissionStateMachine_AcceptsOnlyLegalEdges_FromPublishedEnum()
        {
            Assert.IsTrue(Cc10StateMachine.IsMissionTransitionLegal("Active", "Completed"));
            Assert.IsTrue(Cc10StateMachine.IsMissionTransitionLegal("Completed", "Claimed"));
            Assert.IsTrue(Cc10StateMachine.IsMissionTransitionLegal("Active", "Failed"));
            Assert.IsTrue(Cc10StateMachine.IsMissionTransitionLegal("Active", "Active"), "idempotent replay");
            Assert.IsFalse(Cc10StateMachine.IsMissionTransitionLegal("Claimed", "Completed"), "terminal is final");
            Assert.IsFalse(Cc10StateMachine.IsMissionTransitionLegal("Failed", "Claimed"));
            Assert.IsTrue(Cc10StateMachine.IsMissionTerminal("Claimed"));
            Assert.IsTrue(Cc10StateMachine.IsMissionTerminal("Expired"));
            Assert.IsFalse(Cc10StateMachine.IsMissionTerminal("Active"));
        }

        [Test]
        public void CargoStateMachine_TerminalsAreFinal_AndClaimNeedsDelivery()
        {
            Assert.IsTrue(Cc10StateMachine.IsCargoTransitionLegal("Active", "Delivered"));
            Assert.IsTrue(Cc10StateMachine.IsCargoTransitionLegal("Active", "Intercepted"));
            Assert.IsTrue(Cc10StateMachine.IsCargoTransitionLegal("Delivered", "Claimed"));
            Assert.IsFalse(Cc10StateMachine.IsCargoTransitionLegal("Intercepted", "Delivered"));
            Assert.IsFalse(Cc10StateMachine.IsCargoTransitionLegal("Active", "Claimed"), "must pass through Delivered");
            Assert.IsTrue(Cc10StateMachine.IsCargoClaimable("Delivered"));
            Assert.IsFalse(Cc10StateMachine.IsCargoClaimable("Intercepted"));
        }

        [Test]
        public void ServerClock_IsMonotonicDisplay_DeviceClockCannotMoveIt()
        {
            long mono = 0;
            var clock = new Cc10ServerClock(() => mono);
            Assert.AreEqual(0, clock.RemainingMs(5000), "no sample: unknown, not a guess");
            clock.Sample(1_000_000);
            Assert.AreEqual(60_000, clock.RemainingMs(1_060_000));
            mono = 30_000;
            Assert.AreEqual(30_000, clock.RemainingMs(1_060_000));
            mono = 90_000;
            Assert.AreEqual(0, clock.RemainingMs(1_060_000));
            Assert.AreEqual("Ready", Cc10ServerClock.FormatRemaining(0));
            Assert.AreEqual("1h 30m", Cc10ServerClock.FormatRemaining(90 * 60_000));
        }

        // ---- client: reconnect / offline / stale --------------------------------------------

        [Test]
        public async Task Refresh_Failure_GoesOffline_KeepsLastSnapshotReadOnly()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap(1, 1, Mission("m1", "Completed")));
            gw.Handler = (e, r) => new InvalidOperationException("network");

            Assert.IsFalse(await client.RefreshAsync());
            Assert.AreEqual(Cc10Connection.Offline, client.Connection);
            Assert.IsTrue(client.HasState, "last authoritative snapshot stays visible");
            Assert.IsTrue(client.IsReadOnly(Cc10SystemId.Missions));
        }

        [Test]
        public async Task Offline_CommandIsBlocked_WithoutCallingTheServer()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap(1, 1, Mission("m1", "Completed")));
            gw.Handler = (e, r) => new InvalidOperationException("network");
            await client.RefreshAsync();
            gw.Calls.Clear();

            Cc10CommandOutcome r2 = await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission,
                new Dictionary<string, object> { { "missionId", "m1" } }, "m1");

            Assert.AreEqual(Cc10Outcome.Offline, r2.Outcome);
            Assert.AreEqual(Cc10Copy.Offline, r2.Message);
            Assert.AreEqual(0, gw.Calls.Count, "no offline claim is even attempted");
        }

        [Test]
        public async Task NeverLoaded_IsReadOnly_AndCommandIsBlocked()
        {
            var gw = new FakeGateway { Handler = (e, r) => new InvalidOperationException("down") };
            var client = new Cc10FrontierClient(gw);
            Assert.IsFalse(await client.RefreshAsync());
            Assert.IsTrue(client.IsReadOnly(Cc10SystemId.Tavern));
            Cc10CommandOutcome r = await client.ExecuteAsync(Cc10SystemId.Tavern, Cc10Endpoints.StartTavernUpgrade, null, "t");
            Assert.AreEqual(Cc10Outcome.Offline, r.Outcome);
        }

        [Test]
        public async Task Reconnect_ReloadsAuthoritativeState_ThenCommandsWork()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap(1, 1, Mission("m1", "Completed")));
            gw.Handler = (e, r) => new InvalidOperationException("network");
            await client.RefreshAsync();

            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)Snap(3, 1, Mission("m1", "Claimed")) : Ok();
            Assert.IsTrue(await client.RefreshAsync());
            Assert.AreEqual(Cc10Connection.Online, client.Connection);
            Assert.AreEqual("Claimed", client.Snapshot.missions[0].status);
            Assert.IsFalse(client.IsReadOnly(Cc10SystemId.Missions));
        }

        [Test]
        public async Task StaleSnapshot_OlderThanOnScreen_IsIgnored()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap(5, 1, Mission("m1", "Completed")));
            gw.Handler = (e, r) => Snap(4, 1, Mission("m1", "Active"));
            Assert.IsFalse(await client.RefreshAsync());
            Assert.AreEqual(5, client.Snapshot.stateVersion);
        }

        [Test]
        public async Task IllegalStateJump_IsRecordedAsAnomaly_ButServerStateStillWins()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap(1, 1, Mission("m1", "Claimed")));
            gw.Handler = (e, r) => Snap(2, 1, Mission("m1", "Completed"));
            Assert.IsTrue(await client.RefreshAsync());
            Assert.AreEqual(1, client.StateAnomalies.Count);
            Assert.AreEqual("Completed", client.Snapshot.missions[0].status, "server is authoritative");
        }

        // ---- client: disabled / errors -------------------------------------------------------

        [Test]
        public async Task ServerDisabledSystem_IsReadOnly_AndRejectsMutationWithoutOverwritingState()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap(1, 1, Mission("m1", "Completed"));
            snap.disabledSystems = new[] { Cc10SystemId.Missions };
            Cc10FrontierClient client = await OnlineClient(gw, snap);
            gw.Calls.Clear();

            Assert.IsTrue(client.IsSystemDisabled(Cc10SystemId.Missions));
            Assert.IsFalse(client.IsSystemDisabled(Cc10SystemId.Tavern));
            Cc10CommandOutcome r = await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission, null, "m1");
            Assert.AreEqual(Cc10Outcome.Disabled, r.Outcome);
            Assert.AreEqual(0, gw.Calls.Count);
        }

        [Test]
        public async Task DisableArrivingInResponse_FlipsSystemReadOnly_WithoutReceiptEvent()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap(1, 1, Mission("m1", "Completed")));
            int receipts = 0;
            client.ReceiptReceived += _ => receipts++;
            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState
                ? (object)MarkedDisabled(Snap(1, 1, Mission("m1", "Completed")))
                : new Cc10CommandResult { success = false, errorCode = Cc10Errors.SystemDisabled };

            Cc10CommandOutcome r = await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission, null, "m1");
            Assert.AreEqual(Cc10Outcome.Disabled, r.Outcome);
            Assert.IsTrue(client.IsReadOnly(Cc10SystemId.Missions));
            Assert.AreEqual(0, receipts);
        }

        private static Cc10FrontierSnapshot MarkedDisabled(Cc10FrontierSnapshot s)
        {
            s.disabledSystems = new[] { Cc10SystemId.Missions };
            return s;
        }

        [Test]
        public async Task GoldCapReached_IsRejectedWithPlainCopy_AndNoReceipt()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap(1, 1, Mission("m1", "Completed")));
            int receipts = 0;
            client.ReceiptReceived += _ => receipts++;
            gw.Handler = (e, r) => new Cc10CommandResult { success = false, errorCode = Cc10Errors.GoldCapExceeded };

            Cc10CommandOutcome r = await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission, null, "m1");
            Assert.AreEqual(Cc10Outcome.Rejected, r.Outcome);
            Assert.AreEqual(Cc10Copy.CapReached, r.Message);
            StringAssert.DoesNotContain("GoldCapExceeded", r.Message, "raw backend codes never reach the player");
            Assert.AreEqual(0, receipts);
        }

        [Test]
        public async Task OfflineClaimRejected_UsesPlainCopy()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap(1, 1, Mission("m1", "Completed")));
            gw.Handler = (e, r) => new Cc10CommandResult { success = false, errorCode = Cc10Errors.OfflineClaimRejected };
            Cc10CommandOutcome r = await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission, null, "m1");
            Assert.AreEqual(Cc10Copy.OfflineClaimRejected, r.Message);
        }

        [Test]
        public async Task Conflict_ReloadsState_AndReportsConflict()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap(1, 1, Mission("m1", "Completed")));
            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState
                ? (object)Snap(4, 1, Mission("m1", "Claimed"))
                : new Cc10CommandResult { success = false, errorCode = Cc10Errors.Conflict };

            Cc10CommandOutcome r = await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission, null, "m1");
            Assert.AreEqual(Cc10Outcome.Conflict, r.Outcome);
            Assert.AreEqual("Claimed", client.Snapshot.missions[0].status, "first valid CAS wins; client reloads");
        }

        [Test]
        public async Task AuthorityStale_ReloadsAndTreatsAsConflict()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap(1, 1, Mission("m1", "Completed")));
            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState
                ? (object)Snap(2, 2, Mission("m1", "Completed"))
                : new Cc10CommandResult { success = false, errorCode = Cc10Errors.AuthorityStale };

            Cc10CommandOutcome r = await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission, null, "m1");
            Assert.AreEqual(Cc10Outcome.Conflict, r.Outcome);
            Assert.AreEqual(2, client.Snapshot.authorityGeneration, "reconnect reloads the new authority generation");
        }

        // ---- client: duplicates / idempotency -------------------------------------------------

        [Test]
        public async Task DuplicateReceipt_IsReplayed_ReceiptEventRaisedOnce()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap(1, 1, Mission("m1", "Completed")));
            var receipts = new List<Cc10Receipt>();
            client.ReceiptReceived += receipts.Add;

            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)Snap(2, 1, Mission("m1", "Claimed")) : Ok("rcpt-A");
            Cc10CommandOutcome first = await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission, null, "m1");

            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState
                ? (object)Snap(2, 1, Mission("m1", "Claimed"))
                : new Cc10CommandResult { success = true, replayed = true, receipt = new Cc10Receipt { receiptId = "rcpt-A" } };
            Cc10CommandOutcome second = await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission, null, "m1");

            Assert.AreEqual(Cc10Outcome.Applied, first.Outcome);
            Assert.AreEqual(Cc10Outcome.Replayed, second.Outcome);
            Assert.AreEqual(Cc10Copy.AlreadyRecorded, second.Message);
            Assert.AreEqual(1, receipts.Count, "one receipt, one event - never double-applied");
        }

        [Test]
        public async Task LostResponse_RetryReusesTheOriginalRequestId()
        {
            var gw = new FakeGateway();
            int n = 0;
            Cc10FrontierClient client = await OnlineClient(gw, Snap(1, 1, Mission("m1", "Completed")), () => "req-" + (++n));

            gw.Handler = (e, r) => new TimeoutException("lost");
            Cc10CommandOutcome lost = await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission, null, "m1");
            Assert.AreEqual(Cc10Outcome.Failed, lost.Outcome);
            Assert.AreEqual(1, client.PendingRequestCount, "request id kept for replay");

            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)Snap(1, 1, Mission("m1", "Completed")) : Ok();
            Assert.IsTrue(await client.RefreshAsync());

            Cc10CommandOutcome retry = await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission, null, "m1");
            Assert.AreEqual(Cc10Outcome.Applied, retry.Outcome);
            string first = (string)gw.Calls.First(c => c.Key == Cc10Endpoints.ClaimMission).Value["requestId"];
            string last = (string)gw.Calls.Last(c => c.Key == Cc10Endpoints.ClaimMission).Value["requestId"];
            Assert.AreEqual("req-1", first);
            Assert.AreEqual(first, last, "same requestId lets the server replay the original receipt");
            Assert.AreEqual(0, client.PendingRequestCount);
        }

        [Test]
        public async Task DoubleTap_WhileInFlight_SendsOnlyOneRequest()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap(1, 1, Mission("m1", "Completed")));
            var tcs = new TaskCompletionSource<Cc10CommandResult>();
            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)Snap(2, 1, Mission("m1", "Claimed")) : tcs.Task;
            gw.Calls.Clear();

            Task<Cc10CommandOutcome> a = client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission, null, "m1");
            Cc10CommandOutcome b = await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission, null, "m1");
            Assert.AreEqual(Cc10Outcome.InFlight, b.Outcome);

            tcs.SetResult(Ok("rcpt-D"));
            Assert.AreEqual(Cc10Outcome.Applied, (await a).Outcome);
            Assert.AreEqual(1, gw.Calls.Count(c => c.Key == Cc10Endpoints.ClaimMission));
        }

        [Test]
        public async Task Command_SendsRequestIdAndExpectedStateVersion_NeverRewardOrTime()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap(9, 1, Mission("m1", "Completed")));
            await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission,
                new Dictionary<string, object> { { "missionId", "m1" } }, "m1");
            Dictionary<string, object> body = gw.Calls.First(c => c.Key == Cc10Endpoints.ClaimMission).Value;
            Assert.AreEqual((long)9, body["expectedStateVersion"]);
            Assert.AreEqual((long)1, body["expectedAuthorityGeneration"]);
            Assert.AreEqual("m1", body["missionId"]);
            Assert.IsFalse(body.ContainsKey("goldReward") || body.ContainsKey("reward") || body.ContainsKey("serverUtcMs"),
                "the client never sends rewards or authoritative time");
        }

        // ---- no local reward mutation --------------------------------------------------------

        [Test]
        public async Task ClaimFlow_NeverTouchesLocalProfile_SettlementSurfacesOnlyAsReceiptEvent()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap(1, 1, Mission("m1", "Completed")));
            Cc10Receipt captured = null;
            client.ReceiptReceived += r => captured = r;
            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)Snap(2, 1, Mission("m1", "Claimed")) : Ok("rcpt-Z");

            await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission, null, "m1");

            Assert.IsNotNull(captured, "settlement instruction must reach the host");
            Assert.AreEqual(300, captured.goldCredit);
            Assert.AreEqual(200, captured.materialsCredit);
            // The client layer has no reference to PlayerProfile/SaveSystem anywhere in this flow -
            // applying goldCredit/materialsCredit to the wallet is entirely the host's job.
        }

        // ---- view models -----------------------------------------------------------------------

        private static Cc10SectionVm Vm(Cc10FrontierClient c, string systemId) => Cc10ViewModels.Build(c, systemId);

        [Test]
        public async Task Offline_EveryAction_IsDisabled_WithReason_RowsStillShown()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap(1, 1, Mission("m1", "Completed"));
            Cc10FrontierClient client = await OnlineClient(gw, snap);
            gw.Handler = (e, r) => new InvalidOperationException("network");
            await client.RefreshAsync();

            Cc10SectionVm vm = Vm(client, Cc10SystemId.Missions);
            Assert.AreEqual(Cc10Copy.Offline, vm.Banner);
            Assert.IsTrue(vm.Rows.All(r => !r.HasAction || (!r.ActionEnabled && !string.IsNullOrEmpty(r.DisabledReason))));
        }

        [Test]
        public void NoState_ShowsBannerOnly()
        {
            var client = new Cc10FrontierClient(new FakeGateway());
            Cc10SectionVm vm = Vm(client, Cc10SystemId.Tavern);
            Assert.AreEqual(0, vm.Rows.Count);
            Assert.IsTrue(vm.ReadOnly);
            Assert.IsNotEmpty(vm.Banner);
        }

        [Test]
        public async Task UnsupportedQuery_Sections_AreExplicitlyUnavailable_NotSilentlyEmpty()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap());
            foreach (string sys in new[] { Cc10SystemId.GuildRankings, Cc10SystemId.IndividualRankings })
            {
                Cc10SectionVm vm = Vm(client, sys);
                Assert.IsTrue(vm.ReadOnly, sys);
                StringAssert.Contains("Opens later", vm.Banner, sys);      // MT-87: D441 reworded "Not available" to "Opens later."
            }
        }

        [Test]
        public async Task Missions_ActionsFollowServerState()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap(1, 1, Mission("c", "Active"), Mission("d", "Completed"), Mission("e", "Claimed"));
            Cc10FrontierClient client = await OnlineClient(gw, snap);
            List<Cc10Row> rows = Vm(client, Cc10SystemId.Missions).Rows;

            Assert.AreEqual(Cc10Endpoints.AbandonMission, rows[0].Endpoint);
            Assert.AreEqual(Cc10Endpoints.ClaimMission, rows[1].Endpoint);
            Assert.IsFalse(rows[2].HasAction, "claimed is terminal and read-only");
        }

        [Test]
        public async Task Missions_OffersAssignableSlot_OnlyWhenASpotIsAvailable()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.spots = new[] { new Cc10NpcSpotDto { spotId = "s1", missionType = Cc10MissionType.NpcPatrol, status = Cc10SpotStatus.Available } };
            Cc10FrontierClient client = await OnlineClient(gw, snap);
            Cc10Row assign = Vm(client, Cc10SystemId.Missions).Rows.Single();
            Assert.AreEqual(Cc10Endpoints.AssignMission, assign.Endpoint);
            Assert.AreEqual(Cc10MissionType.NpcPatrol, assign.Payload["missionType"]);
            Assert.AreEqual("s1", assign.Payload["spotId"]);
        }

        [Test]
        public async Task Missions_WhenActiveMissionSlotsAreFull_AssignIsDisabled_UsingOnlyServerNumbers()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap(missions: new[] { Mission("m1", Cc10MissionStatus.Active), Mission("m2", Cc10MissionStatus.Active) });
            snap.tavern = new Cc10TavernDto { level = 1, activeMissionSlots = 2 };
            snap.spots = new[] { new Cc10NpcSpotDto { spotId = "s1", missionType = Cc10MissionType.NpcPatrol, status = Cc10SpotStatus.Available } };
            Cc10FrontierClient client = await OnlineClient(gw, snap);
            Cc10Row assign = Vm(client, Cc10SystemId.Missions).Rows.Single(r => r.EntityKey == "assign:s1");
            Assert.IsFalse(assign.ActionEnabled, "2/2 active - no per-level cap table reimplemented client-side, only the server's own two numbers.");
            Assert.AreEqual(Cc10Copy.MissionSlotsFull, assign.DisabledReason);
        }

        [Test]
        public async Task Tavern_Row_ShowsTheServerDerivedActiveMissionSlots()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap(missions: new[] { Mission("m1", Cc10MissionStatus.Active) });
            snap.tavern = new Cc10TavernDto { level = 1, activeMissionSlots = 2 };
            Cc10FrontierClient client = await OnlineClient(gw, snap);
            Cc10Row row = Vm(client, Cc10SystemId.Tavern).Rows.Single();
            StringAssert.Contains("1/2 active missions", row.Detail);
        }

        [Test]
        public async Task MissionSlotsFull_RejectionSurfacesTheServersOwnCopy()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap());
            gw.Handler = (e, r) => new Cc10CommandResult { success = false, errorCode = Cc10Errors.MissionSlotsFull };
            Cc10CommandOutcome outcome = await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.AssignMission, null, "assign:s1");
            Assert.AreEqual(Cc10Copy.MissionSlotsFull, outcome.Message);
        }

        [Test]
        public async Task Tavern_ActiveProject_OffersComplete_NotUpgrade()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.tavern = new Cc10TavernDto { level = 2, activeProject = new Cc10TavernProjectDto { toLevel = 3, goldCost = 400, materialsCost = 400 } };
            Cc10FrontierClient client = await OnlineClient(gw, snap);
            Cc10Row row = Vm(client, Cc10SystemId.Tavern).Rows.Single();
            Assert.AreEqual(Cc10Endpoints.CompleteTavernUpgrade, row.Endpoint);
            StringAssert.Contains("400", row.Detail);
        }

        [Test]
        public async Task Tavern_NoProject_AtMax_DisablesUpgrade()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.tavern = new Cc10TavernDto { level = Cc10Rules.TavernMaxLevel };
            Cc10Row row = Vm(await OnlineClient(gw, snap), Cc10SystemId.Tavern).Rows.Single();
            Assert.IsFalse(row.ActionEnabled);
            // Corrected against BE d99b6c6d: the row now also shows the server-derived active-mission
            // slot count (activeCount/activeMissionSlots), never a client-computed cap table.
            StringAssert.StartsWith("Fully upgraded", row.Detail);
            StringAssert.Contains("active missions", row.Detail);
        }

        [Test]
        public async Task Research_Guild_CanComplete_Individual_CanCancel()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.research = new[]
            {
                new Cc10ResearchDto { nodeId = "i1", scope = Cc10ResearchScope.Individual, status = Cc10ResearchStatus.InProgress, readyUtcMs = 5_000_000 },
                new Cc10ResearchDto { nodeId = "g1", scope = Cc10ResearchScope.Guild, status = Cc10ResearchStatus.InProgress, readyUtcMs = 5_000_000 },
            };
            Cc10FrontierClient client = await OnlineClient(gw, snap);
            Assert.AreEqual(Cc10Endpoints.CancelResearch, Vm(client, Cc10SystemId.IndividualResearch).Rows.Single(r => r.EntityKey == "i1").Endpoint);
            Cc10Row g1 = Vm(client, Cc10SystemId.GuildResearch).Rows.Single(r => r.EntityKey == "g1");
            // Stale expectation corrected against BE 253834ab: CancelGuildResearch now exists with a
            // real Gold/Materials refund receipt, replacing the previously no-op-gate Contribute for
            // an in-progress row (RequiredContributionPoints is 0 for every real row either way).
            Assert.AreEqual(Cc10Endpoints.CancelGuildResearch, g1.Endpoint,
                "in progress guild research now offers a real Cancel+refund, its own endpoint, never the individual one");
        }

        [Test]
        public async Task Research_UnstartedCatalogNodes_OfferStart_GatedByPrerequisite()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.research = Array.Empty<Cc10ResearchDto>();
            Cc10FrontierClient client = await OnlineClient(gw, snap);
            List<Cc10Row> rows = Vm(client, Cc10SystemId.IndividualResearch).Rows;
            Cc10Row first = rows.Single(r => r.EntityKey == "IND_CAPACITY_01");
            Assert.AreEqual(Cc10Endpoints.StartResearch, first.Endpoint);
            Assert.IsTrue(first.ActionEnabled, "no prerequisite");
            Cc10Row second = rows.Single(r => r.EntityKey == "IND_CONSTRUCTION_01");
            Assert.IsFalse(second.ActionEnabled, "IND_CAPACITY_01 not completed yet");

            snap.research = new[] { new Cc10ResearchDto { nodeId = "IND_CAPACITY_01", scope = Cc10ResearchScope.Individual, status = Cc10ResearchStatus.Completed } };
            Cc10FrontierClient client2 = await OnlineClient(gw, snap);
            Cc10Row secondUnlocked = Vm(client2, Cc10SystemId.IndividualResearch).Rows.Single(r => r.EntityKey == "IND_CONSTRUCTION_01");
            Assert.IsTrue(secondUnlocked.ActionEnabled, "prerequisite now completed");
        }

        [Test]
        public async Task GuildResearch_TopThreeGatedNode_NeverDecidedClientSide()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.research = Array.Empty<Cc10ResearchDto>();
            Cc10FrontierClient client = await OnlineClient(gw, snap);
            Cc10Row row = Vm(client, Cc10SystemId.GuildResearch).Rows.Single(r => r.EntityKey == "GUILD_TERRITORY_01");
            Assert.AreEqual(Cc10Endpoints.StartGuildResearch, row.Endpoint);
            Assert.IsTrue(row.ActionEnabled, "client never blocks on top-three eligibility - the server independently re-checks it");
            StringAssert.Contains("top-3", row.DisabledReason);
        }

        [Test]
        public async Task Minigame_IsVeinRelay_AndStatesItsLockedRulesFromTheRulesClass()
        {
            // MT-87: Vein Relay (BS-71) is a rewarded game now, not an optional no-reward one; the row must quote the rules class, not copies of its numbers.
            var gw = new FakeGateway();
            Cc10Row row = Vm(await OnlineClient(gw, Snap()), Cc10SystemId.Minigame).Rows.Single();
            Assert.AreEqual("Vein Relay", row.Title);
            StringAssert.Contains(VeinRelayRules.PassMark.ToString(), row.Detail);
            StringAssert.Contains(VeinRelayRules.RewardGold.ToString(), row.Detail);
            StringAssert.Contains(VeinRelayRules.RewardMaterials.ToString(), row.Detail);
        }

        [Test]
        public async Task Cargo_LifecycleFollowsRealStatuses_ClaimGoesThroughClaimMission()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.cargo = new[]
            {
                new Cc10CargoDto { cargoId = "c1", status = Cc10CargoStatus.Accepted },
                new Cc10CargoDto { cargoId = "c2", status = Cc10CargoStatus.Scouting },
                new Cc10CargoDto { cargoId = "c3", status = Cc10CargoStatus.Active, encounterRequired = true },
                new Cc10CargoDto { cargoId = "c4", status = Cc10CargoStatus.Delivered, haulGold = 300 },
                new Cc10CargoDto { cargoId = "c5", status = Cc10CargoStatus.Intercepted, terminalReason = "npc" },
            };
            List<Cc10Row> rows = Vm(await OnlineClient(gw, snap), Cc10SystemId.Cargo).Rows;
            Assert.AreEqual(Cc10Endpoints.ScoutCargo, rows[0].Endpoint);
            Assert.AreEqual(Cc10Endpoints.DispatchCargo, rows[1].Endpoint);
            Assert.IsFalse(rows[2].ActionEnabled, "encounter must resolve first");
            Assert.AreEqual(Cc10Endpoints.ClaimMission, rows[3].Endpoint);
            Assert.IsFalse(rows[4].HasAction, "terminal");
        }

        // ---- World Map phase model / adjacency expansion / hotspots / contest (BE 3c4e5816+) ------

        [Test]
        public void MapPhase_RankIsUnlockOrder()
        {
            Assert.AreEqual(0, Cc10MapPhase.Rank(Cc10MapPhase.HomeOutpost));
            Assert.AreEqual(1, Cc10MapPhase.Rank(Cc10MapPhase.OuterMarches));
            Assert.AreEqual(2, Cc10MapPhase.Rank(Cc10MapPhase.InnerReach));
            Assert.AreEqual(3, Cc10MapPhase.Rank(Cc10MapPhase.CentralRealm));
        }

        [Test]
        public void PhaseUnlockRules_MatchPublishedRowSet_StrictlyIncreasing()
        {
            Assert.AreEqual(4, Cc10Rules.PhaseUnlocks.Length);
            Assert.AreEqual(3, Cc10Rules.CentralRealmContestDistrictCount);
            int prevLevel = -1;
            foreach (Cc10Rules.PhaseUnlockRule rule in Cc10Rules.PhaseUnlocks)
            {
                Assert.Greater(rule.RequiredTavernLevel, prevLevel, rule.Phase);
                prevLevel = rule.RequiredTavernLevel;
            }
            Cc10Rules.TryGetMissionRule(Cc10MissionType.NpcPatrol, out _); // sanity: old rules still intact
        }

        [Test]
        public void MapNodeDto_DeserializesRealPhaseFields()
        {
            const string json = "{\"nodeId\":\"titan_vein\",\"regionId\":\"frontier\",\"phase\":\"InnerReach\"," +
                "\"encounterBand\":\"Inner\",\"isContestDistrict\":false,\"discovered\":true,\"phaseUnlocked\":true," +
                "\"owned\":false,\"expanded\":false,\"neighbors\":[\"ruined_shrine\",\"inner_hollow\"]}";
            Cc10MapNodeDto n = UnityEngine.JsonUtility.FromJson<Cc10MapNodeDto>(json);
            Assert.AreEqual("InnerReach", n.phase);
            Assert.AreEqual("Inner", n.encounterBand);
            Assert.IsTrue(n.discovered);
            Assert.IsTrue(n.phaseUnlocked);
            Assert.IsFalse(n.owned);
            Assert.AreEqual(2, n.neighbors.Length);
        }

        [Test]
        public async Task WorldMap_ExpandOnlyOffered_WhenPhaseUnlocked_AndAdjacentToOwned()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.nodes = new[]
            {
                new Cc10MapNodeDto { nodeId = "hub", regionId = "frontier", phase = Cc10MapPhase.HomeOutpost, owned = true, discovered = true, neighbors = new[] { "patrol_road" } },
                new Cc10MapNodeDto { nodeId = "patrol_road", regionId = "frontier", phase = Cc10MapPhase.OuterMarches, discovered = true, phaseUnlocked = true, neighbors = new[] { "hub", "ruined_shrine" } },
                new Cc10MapNodeDto { nodeId = "ruined_shrine", regionId = "frontier", phase = Cc10MapPhase.OuterMarches, discovered = true, phaseUnlocked = false, neighbors = new[] { "patrol_road" } },
            };
            List<Cc10Row> rows = Vm(await OnlineClient(gw, snap), Cc10SystemId.WorldMap).Rows;
            Assert.IsFalse(rows[0].HasAction, "already owned");
            Cc10Row expandable = rows.Single(r => r.EntityKey == "patrol_road");
            Assert.AreEqual(Cc10Endpoints.ExpandNode, expandable.Endpoint);
            Assert.IsTrue(expandable.ActionEnabled, "phase unlocked and adjacent to the owned hub");
            Cc10Row locked = rows.Single(r => r.EntityKey == "ruined_shrine");
            Assert.IsFalse(locked.ActionEnabled, "phase not unlocked, even though adjacent to a discovered node");
            StringAssert.Contains("Phase not unlocked", locked.DisabledReason);
        }

        [Test]
        public async Task WorldMap_DiscoverStillGatedByAdjacencyToDiscovered_IndependentOfOwnership()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.nodes = new[]
            {
                new Cc10MapNodeDto { nodeId = "hub", discovered = true, owned = true, neighbors = new[] { "patrol_road" } },
                new Cc10MapNodeDto { nodeId = "patrol_road", discovered = false, neighbors = new[] { "hub", "ruined_shrine" } },
                new Cc10MapNodeDto { nodeId = "ruined_shrine", discovered = false, neighbors = new[] { "patrol_road" } },
            };
            List<Cc10Row> rows = Vm(await OnlineClient(gw, snap), Cc10SystemId.WorldMap).Rows;
            Assert.AreEqual(Cc10Endpoints.DiscoverNode, rows.Single(r => r.EntityKey == "patrol_road").Endpoint);
            Assert.IsTrue(rows.Single(r => r.EntityKey == "patrol_road").ActionEnabled);
            Assert.IsFalse(rows.Single(r => r.EntityKey == "ruined_shrine").ActionEnabled, "not adjacent to any discovered node");
        }

        [Test]
        public async Task WorldMap_PhaseLadder_ShowsUnlockedAndLockedRows()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.phase = Cc10MapPhase.OuterMarches;
            snap.phases = new[]
            {
                new Cc10PhaseDto { phase = Cc10MapPhase.HomeOutpost, unlocked = true, requiredTavernLevel = 1 },
                new Cc10PhaseDto { phase = Cc10MapPhase.OuterMarches, unlocked = true, requiredTavernLevel = 3, requiredCampaignChapter = 1 },
                new Cc10PhaseDto { phase = Cc10MapPhase.InnerReach, unlocked = false, requiredTavernLevel = 5, requiredCampaignChapter = 2 },
                new Cc10PhaseDto { phase = Cc10MapPhase.CentralRealm, unlocked = false, requiredTavernLevel = 7, requiredCampaignChapter = 3 },
            };
            List<Cc10Row> rows = Vm(await OnlineClient(gw, snap), Cc10SystemId.WorldMap).Rows;
            Cc10Row currentPhaseRow = rows.First(r => r.EntityKey.StartsWith("phase:"));
            StringAssert.Contains("(current)", rows.Single(r => r.EntityKey == "phase:OuterMarches").Title);
            Cc10Row lockedPhase = rows.Single(r => r.EntityKey == "phase:InnerReach");
            StringAssert.Contains("Locked", lockedPhase.Detail);
            StringAssert.Contains("Campaign ch. 2", lockedPhase.Detail);
            Assert.IsFalse(lockedPhase.HasAction, "phase rows are read-only - unlocking is server-side");
        }

        [Test]
        public async Task NpcHotspots_AreReadOnly_AndNameTheirNode()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.spots = new[] { new Cc10NpcSpotDto { spotId = "spot-1", nodeId = "titan_vein", missionType = Cc10MissionType.VeinConvoy, status = Cc10SpotStatus.Available } };
            Cc10Row row = Vm(await OnlineClient(gw, snap), Cc10SystemId.NpcSpots).Rows.Single();
            Assert.IsFalse(row.HasAction);
            StringAssert.Contains("titan_vein", row.Title);
            StringAssert.Contains("Vein Convoy", row.Title);
        }

        [Test]
        public async Task GuildTerritory_ShowsContestDistricts_EnrollOnlyWhenEligible()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.contestDistricts = new[]
            {
                new Cc10ContestDistrictDto { districtId = "central_ashfall", status = Cc10ContestStatus.NotEnrolled, callerGuildEligible = true },
                new Cc10ContestDistrictDto { districtId = "central_ember", status = Cc10ContestStatus.NotEnrolled, callerGuildEligible = false },
                new Cc10ContestDistrictDto { districtId = "central_ironquarry", status = Cc10ContestStatus.Owned, ownerGuildColorToken = "GC04" },
            };
            List<Cc10Row> rows = Vm(await OnlineClient(gw, snap), Cc10SystemId.GuildTerritory).Rows;
            Assert.IsTrue(rows[0].ActionEnabled);
            Assert.AreEqual(Cc10Endpoints.EnrollContestDistrict, rows[0].Endpoint);
            Assert.IsFalse(rows[1].ActionEnabled, "not top-3 this season");
            Assert.IsFalse(rows[2].HasAction, "already owned - no resolve action client-side (operator-gated)");
            StringAssert.Contains("Owned", rows[2].Detail);
            StringAssert.DoesNotContain("Guild-", rows[2].Detail, "No guild identity - the removed legacy pseudonym is never shown.");
        }

        [Test]
        public async Task ContestEnroll_RejectionCodes_MapToPlainCopy_NoRawCode()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap());
            foreach (var (code, expected) in new[]
                     {
                         (Cc10Errors.NotEligible, Cc10Copy.NotEligible),
                         (Cc10Errors.DistrictTaken, Cc10Copy.DistrictTaken),
                         (Cc10Errors.AlreadyEnrolledElsewhere, Cc10Copy.AlreadyEnrolledElsewhere),
                         (Cc10Errors.WindowClosed, Cc10Copy.WindowClosed),
                     })
            {
                gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)Snap() : new Cc10CommandResult { success = false, errorCode = code };
                Cc10CommandOutcome outcome = await client.ExecuteAsync(Cc10SystemId.GuildTerritory, Cc10Endpoints.EnrollContestDistrict, null, "d1");
                Assert.AreEqual(expected, outcome.Message, code);
            }
        }

        [Test]
        public async Task ExpandNode_PhaseLockedOrNotAdjacent_MapToPlainCopy()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap());
            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)Snap() : new Cc10CommandResult { success = false, errorCode = Cc10Errors.PhaseLocked };
            Assert.AreEqual(Cc10Copy.PhaseLocked, (await client.ExecuteAsync(Cc10SystemId.WorldMap, Cc10Endpoints.ExpandNode, null, "n1")).Message);

            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)Snap() : new Cc10CommandResult { success = false, errorCode = Cc10Errors.NotAdjacent };
            Assert.AreEqual(Cc10Copy.NotAdjacent, (await client.ExecuteAsync(Cc10SystemId.WorldMap, Cc10Endpoints.ExpandNode, null, "n1")).Message);
        }

        [Test]
        public async Task ExpandNode_NeverSendsAPhaseOrCostValue()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap());
            await client.ExecuteAsync(Cc10SystemId.WorldMap, Cc10Endpoints.ExpandNode,
                new Dictionary<string, object> { { "nodeId", "patrol_road" } }, "patrol_road");
            Dictionary<string, object> body = gw.Calls.First(c => c.Key == Cc10Endpoints.ExpandNode).Value;
            Assert.AreEqual("patrol_road", body["nodeId"]);
            Assert.IsFalse(body.ContainsKey("phase") || body.ContainsKey("cost") || body.ContainsKey("threat"),
                "expansion cost/phase/threat are entirely server-decided (locked at 0/0/0)");
        }

        [Test]
        public async Task EnrollContestDistrict_NeverSendsEligibilityOrOutcome()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap());
            await client.ExecuteAsync(Cc10SystemId.GuildTerritory, Cc10Endpoints.EnrollContestDistrict,
                new Dictionary<string, object> { { "districtId", "central_ashfall" }, { "guildId", "g1" }, { "seasonId", "s1" } }, "central_ashfall");
            Dictionary<string, object> body = gw.Calls.First(c => c.Key == Cc10Endpoints.EnrollContestDistrict).Value;
            Assert.IsFalse(body.ContainsKey("eligible") || body.ContainsKey("status") || body.ContainsKey("ownerGuildPseudonym"),
                "eligibility/status/ownership are entirely server-decided");
        }

        [Test]
        public async Task DisabledWorldMap_BlocksExpandAndDiscover_WithoutCallingTheServer()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.disabledSystems = new[] { Cc10SystemId.WorldMap };
            Cc10FrontierClient client = await OnlineClient(gw, snap);
            gw.Calls.Clear();

            Cc10CommandOutcome r1 = await client.ExecuteAsync(Cc10SystemId.WorldMap, Cc10Endpoints.ExpandNode, null, "n1");
            Cc10CommandOutcome r2 = await client.ExecuteAsync(Cc10SystemId.WorldMap, Cc10Endpoints.DiscoverNode, null, "n2");
            Assert.AreEqual(Cc10Outcome.Disabled, r1.Outcome);
            Assert.AreEqual(Cc10Outcome.Disabled, r2.Outcome);
            Assert.AreEqual(0, gw.Calls.Count);
        }

        // ---- BE 5ca919f6: GetGuildState, minigame states, research catalog, cargo interception ---

        [Test]
        public void MinigameStatus_TerminalSet_MatchesPublishedEnum()
        {
            Assert.IsTrue(Cc10MinigameStatus.IsTerminal(Cc10MinigameStatus.Claimed));
            Assert.IsTrue(Cc10MinigameStatus.IsTerminal(Cc10MinigameStatus.Failed));
            Assert.IsTrue(Cc10MinigameStatus.IsTerminal(Cc10MinigameStatus.Expired));
            Assert.IsTrue(Cc10MinigameStatus.IsTerminal(Cc10MinigameStatus.Abandoned));
            Assert.IsFalse(Cc10MinigameStatus.IsTerminal(Cc10MinigameStatus.Active));
            Assert.IsFalse(Cc10MinigameStatus.IsTerminal(Cc10MinigameStatus.Submitted));
            Assert.IsFalse(Cc10MinigameStatus.IsTerminal(Cc10MinigameStatus.Verified));
        }

        [Test]
        public void MinigameTransitions_FollowThePublishedLifecycle()
        {
            // Corrected against BE 6e93d10d's real, verified graph: Available -> Active
            // (StartMinigameSession) -> Verified/Failed (SubmitMinigameResult, no observable
            // Submitted state) -> Claimed (ClaimMinigameResult). Submitted stays declared for wire
            // compatibility only; the server never actually assigns it.
            Assert.IsTrue(Cc10StateMachine.IsMinigameTransitionLegal(Cc10MinigameStatus.Available, Cc10MinigameStatus.Active));
            Assert.IsTrue(Cc10StateMachine.IsMinigameTransitionLegal(Cc10MinigameStatus.Active, Cc10MinigameStatus.Verified));
            Assert.IsTrue(Cc10StateMachine.IsMinigameTransitionLegal(Cc10MinigameStatus.Active, Cc10MinigameStatus.Failed));
            Assert.IsTrue(Cc10StateMachine.IsMinigameTransitionLegal(Cc10MinigameStatus.Verified, Cc10MinigameStatus.Claimed));
            Assert.IsTrue(Cc10StateMachine.IsMinigameTransitionLegal(Cc10MinigameStatus.Active, Cc10MinigameStatus.Abandoned));
            Assert.IsTrue(Cc10StateMachine.IsMinigameTransitionLegal(Cc10MinigameStatus.Available, Cc10MinigameStatus.Abandoned));
            Assert.IsFalse(Cc10StateMachine.IsMinigameTransitionLegal(Cc10MinigameStatus.Claimed, Cc10MinigameStatus.Active), "terminal is final");
            Assert.IsFalse(Cc10StateMachine.IsMinigameTransitionLegal(Cc10MinigameStatus.Active, Cc10MinigameStatus.Claimed), "cannot skip Verified");
        }

        [Test]
        public async Task Minigame_EveryStatusRendersItsOwnRowAndAction()
        {
            var gw = new FakeGateway();
            (string status, string expectedEndpoint, string expectedDetailFragment)[] cases =
            {
                (Cc10MinigameStatus.Available, Cc10Endpoints.StartMinigameSession, "Ready - not started yet"),
                (Cc10MinigameStatus.Active, Cc10Endpoints.AbandonMinigameSession, "In progress"),
                (Cc10MinigameStatus.Submitted, null, "awaiting verification"),
                (Cc10MinigameStatus.Verified, Cc10Endpoints.ClaimMinigameResult, "Verified"),
                (Cc10MinigameStatus.Claimed, null, "Claimed"),
                (Cc10MinigameStatus.Failed, Cc10Endpoints.CreateMinigameSession, "Failed"),
                (Cc10MinigameStatus.Expired, Cc10Endpoints.CreateMinigameSession, "Expired"),
                (Cc10MinigameStatus.Abandoned, Cc10Endpoints.CreateMinigameSession, "Abandoned"),
            };
            foreach (var (status, expectedEndpoint, detailFragment) in cases)
            {
                Cc10FrontierSnapshot snap = Snap();
                snap.minigame = new Cc10MinigameSessionDto { sessionId = "sess1", status = status, verifiedScore = 42 };
                Cc10Row row = Vm(await OnlineClient(gw, snap), Cc10SystemId.Minigame).Rows.Single();
                StringAssert.Contains(detailFragment, row.Detail, status);
                Assert.AreEqual(expectedEndpoint ?? string.Empty, row.Endpoint, status);
            }
        }

        [Test]
        public async Task Minigame_ClaimAndAbandon_NeverSendScoreOrReward()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.minigame = new Cc10MinigameSessionDto { sessionId = "sess1", status = Cc10MinigameStatus.Verified };
            Cc10FrontierClient client = await OnlineClient(gw, snap);
            await client.ExecuteAsync(Cc10SystemId.Minigame, Cc10Endpoints.ClaimMinigameResult,
                new Dictionary<string, object> { { "sessionId", "sess1" } }, "minigame");
            Dictionary<string, object> body = gw.Calls.First(c => c.Key == Cc10Endpoints.ClaimMinigameResult).Value;
            Assert.AreEqual("sess1", body["sessionId"]);
            Assert.IsFalse(body.ContainsKey("score") || body.ContainsKey("verifiedScore") || body.ContainsKey("reward"));
        }

        [Test]
        public async Task MinigameCoolingDown_MapsToPlainCopy()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap());
            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)Snap() : new Cc10CommandResult { success = false, errorCode = Cc10Errors.MinigameCoolingDown };
            Cc10CommandOutcome outcome = await client.ExecuteAsync(Cc10SystemId.Minigame, Cc10Endpoints.CreateMinigameSession, null, "minigame");
            Assert.AreEqual(Cc10Copy.MinigameCoolingDown, outcome.Message);
        }

        [Test]
        public async Task Cargo_Intercepted_ShowsPlainExplanation_NoActionOffered()
        {
            var gw = new FakeGateway();
            Cc10FrontierSnapshot snap = Snap();
            snap.cargo = new[] { new Cc10CargoDto { cargoId = "c1", status = Cc10CargoStatus.Intercepted, terminalReason = "npc_patrol" } };
            Cc10Row row = Vm(await OnlineClient(gw, snap), Cc10SystemId.Cargo).Rows.Single();
            Assert.IsFalse(row.HasAction);
            StringAssert.Contains("Intercepted", row.Detail);
            StringAssert.Contains("permanent progression untouched", row.Detail);
        }

        [Test]
        public async Task GuildState_LoadsTerritories_ContributeGatedByAlreadyContributedThisWindow()
        {
            var gw = new FakeGateway();
            gw.Handler = (e, r) => e == Cc10Endpoints.GetGuildState
                ? (object)new Cc10GuildSnapshot
                {
                    success = true,
                    territories = new[]
                    {
                        new Cc10TerritoryDto { territoryId = "territory.ashen_ridge", ownerGuildPseudonym = "Guild-A", contributedMembers = new[] { "me" } },
                        new Cc10TerritoryDto { territoryId = "territory.ember_hollow", contributedMembers = Array.Empty<string>() },
                    },
                }
                : throw new InvalidOperationException("unexpected");
            var client = new Cc10FrontierClient(gw);
            Assert.IsTrue(await client.RefreshGuildStateAsync("g1"));

            Cc10SectionVm vm = Cc10ViewModels.BuildGuildTerritory(client, "me");
            Cc10Row ashen = vm.Rows.Single(r => r.EntityKey == "territory.ashen_ridge");
            Assert.IsFalse(ashen.ActionEnabled, "already contributed this window");
            StringAssert.Contains("Guild-A", ashen.Detail);
            Cc10Row ember = vm.Rows.Single(r => r.EntityKey == "territory.ember_hollow");
            Assert.IsTrue(ember.ActionEnabled);
            Assert.AreEqual(Cc10Endpoints.ContributeTerritory, ember.Endpoint);
        }

        [Test]
        public async Task GuildState_FailureKeepsPreviousSnapshot()
        {
            var gw = new FakeGateway { Handler = (e, r) => new Cc10GuildSnapshot { success = true, territories = new[] { new Cc10TerritoryDto { territoryId = "t1" } } } };
            var client = new Cc10FrontierClient(gw);
            Assert.IsTrue(await client.RefreshGuildStateAsync("g1"));
            Assert.AreEqual(1, client.GuildSnapshot.territories.Length);

            gw.Handler = (e, r) => new InvalidOperationException("down");
            Assert.IsFalse(await client.RefreshGuildStateAsync("g1"));
            Assert.AreEqual(1, client.GuildSnapshot.territories.Length, "last good snapshot stays visible");
        }

        [Test]
        public void Ranking_RendersServerTieOrder_NeverReSorted()
        {
            var view = new Cc10RankingViewDto
            {
                seasonId = "S1",
                state = Cc10SeasonState.Published,
                entries = new[]
                {
                    new Cc10RankingEntryDto { rank = 1, subjectPseudonym = "Ada", points = 500 },
                    new Cc10RankingEntryDto { rank = 2, subjectPseudonym = "Zed", points = 500 }, // tie, server already ordered it
                    new Cc10RankingEntryDto { rank = 3, subjectPseudonym = "Bea", points = 400 },
                },
                you = new Cc10RankingEntryDto { rank = 7, subjectPseudonym = "Me", points = 100 },
            };
            Cc10SectionVm vm = Cc10ViewModels.BuildRanking(Cc10SystemId.IndividualRankings, view);
            Assert.AreEqual("#1  Ada", vm.Rows[1].Title, "server's own order is preserved, index 0 is the season header");
            Assert.AreEqual("#2  Zed", vm.Rows[2].Title, "tie order exactly as returned, never re-sorted client-side");
            Assert.AreEqual("#3  Bea", vm.Rows[3].Title);
            Assert.AreEqual("You: #7", vm.Rows[4].Title);
            Assert.IsTrue(vm.Rows.All(r => !r.HasAction), "ranking rows are read-only");
        }

        [Test]
        public void Ranking_NoViewLoaded_ShowsUnavailable()
        {
            Cc10SectionVm vm = Cc10ViewModels.BuildRanking(Cc10SystemId.GuildRankings, null);
            StringAssert.Contains("Opens later", vm.Banner);      // MT-87: D441 wording
        }

        // ---- Journal: a read-only log of the snapshot's own journal[] - no query, no action, no invented fields ----

        [Test]
        public async Task Journal_ShowsSnapshotEntriesVerbatim_NewestFirst_ReadOnly_NoAction()
        {
            Cc10FrontierSnapshot snap = Snap();
            snap.journal = new[]
            {
                new Cc10JournalEntryDto { serverUtcMs = 1_000_000, kind = "MissionClaimed", entityId = "m1", receiptId = "r1" },
                new Cc10JournalEntryDto { serverUtcMs = 1_500_000, kind = "CargoDelivered", entityId = "c1", receiptId = "r2" },
            };
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, snap);

            Cc10SectionVm vm = Cc10ViewModels.Build(client, Cc10SystemId.Journal);
            Assert.IsTrue(vm.ReadOnly, "journal is never actionable from here");
            Assert.AreEqual("Journal", vm.Title);
            Assert.AreEqual(2, vm.Rows.Count);
            Assert.AreEqual("CargoDelivered", vm.Rows[0].Title, "newest first");
            Assert.AreEqual("c1 - receipt r2", vm.Rows[0].Detail, "server fields shown verbatim, nothing invented");
            Assert.AreEqual("MissionClaimed", vm.Rows[1].Title);
            foreach (Cc10Row row in vm.Rows) Assert.IsFalse(row.HasAction, row.Title + ": journal entries are never actionable");
        }

        [Test]
        public async Task Journal_Empty_ShowsABannerNotAFabricatedEntry()
        {
            Cc10FrontierSnapshot snap = Snap();
            snap.journal = Array.Empty<Cc10JournalEntryDto>();
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, snap);

            Cc10SectionVm vm = Cc10ViewModels.Build(client, Cc10SystemId.Journal);
            CollectionAssert.IsEmpty(vm.Rows);
            Assert.AreEqual("No journal entries yet.", vm.Banner);
        }

        [Test]
        public async Task Journal_OfflineOrNoState_UsesTheSameSharedBannerAsEveryOtherSystem()
        {
            var gw = new FakeGateway { Handler = (e, r) => new Exception("network down") };
            var client = new Cc10FrontierClient(gw, new Cc10ServerClock(() => 0));
            Assert.IsFalse(await client.RefreshAsync(), "a real failed attempt, not just an untried client");

            Cc10SectionVm vm = Cc10ViewModels.Build(client, Cc10SystemId.Journal);
            Assert.IsTrue(vm.ReadOnly);
            Assert.AreEqual(Cc10Copy.Offline, vm.Banner, "same shared offline banner as every other system - nothing Journal-specific invented");
        }

        [Test]
        public void Journal_IsAKnownQueryableSystem_WithATitle()
        {
            Assert.IsTrue(Cc10ViewModels.HasQuerySupport(Cc10SystemId.Journal));
            Assert.AreEqual("Journal", Cc10ViewModels.SectionTitle(Cc10SystemId.Journal));
        }

        // ---- GUI-CC11-095: Guild Hall sub-sections (ported from 72ba8b39 onto this integration base) ----

        private static Cc10GuildIdentityResult Identity(bool hasGuild, string guildId) =>
            new Cc10GuildIdentityResult { success = true, hasGuild = hasGuild, guildId = guildId };

        [Test]
        public async Task GuildMembers_Offices_Positions_Store_Research_Announcements_RealDataOnly()
        {
            var management = new Cc10GuildManagementSnapshotDto
            {
                members = new[] { new Cc10GuildMemberDto { memberId = "m1", displayName = "Ada", positionId = "Officer", online = true } },
                offices = new[] { new Cc10GuildOfficeDto { officeId = "Guild Steward", holderMemberId = "Ada" } },
                positions = new[] { new Cc10GuildPositionDto { positionId = "Officer", name = "Officer", permissions = new[] { "invite" } } },
                store = new[] { new Cc10GuildStoreItemDto { itemId = "i1", name = "Stellar Elixir", available = true } },
                research = new[] { new Cc10GuildResearchStateDto { nodeId = "r1", status = Cc10ResearchStatus.InProgress, progress = 2, required = 5 } },
                announcements = new[] { new Cc10GuildAnnouncementDto { announcementId = "a1", authorMemberId = "Ada", body = "Raid tonight." } },
            };
            var gw = new FakeGateway { Handler = (e, r) =>
                e == Cc10Endpoints.GetCallerGuildIdentity ? (object)Identity(true, "g1")
                : e == Cc10Endpoints.GetGuildHallManagement ? new Cc10GuildManagementResult { success = true, guild = management }
                : throw new InvalidOperationException(e) };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshGuildIdentityAsync();
            await client.RefreshGuildHallManagementAsync();

            Cc10Row memberRow = Cc10ViewModels.BuildGuildMembers(client).Rows.Single();
            Assert.AreEqual("Ada", memberRow.Title); Assert.AreEqual("Officer - online", memberRow.Detail); Assert.IsFalse(memberRow.HasAction);

            Cc10Row officeRow = Cc10ViewModels.BuildGuildOffices(client).Rows.Single();
            Assert.AreEqual("Guild Steward", officeRow.Title); Assert.AreEqual("Held by Ada", officeRow.Detail);

            Cc10Row positionRow = Cc10ViewModels.BuildGuildPositions(client).Rows.Single();
            Assert.AreEqual("Officer", positionRow.Title); Assert.AreEqual("invite", positionRow.Detail);

            Cc10Row storeRow = Cc10ViewModels.BuildGuildStore(client).Rows.Single();
            Assert.AreEqual("Stellar Elixir", storeRow.Title); Assert.AreEqual("Available", storeRow.Detail);
            StringAssert.DoesNotContain("price", storeRow.Detail.ToLowerInvariant());

            Cc10Row researchRow = Cc10ViewModels.BuildGuildResearch(client).Rows.Single();
            Assert.AreEqual("r1", researchRow.Title);
            // CC11-MS-RESEARCH-004: readyUtcMs (0 here, unset on this DTO) now also drives a real
            // active-countdown suffix, matching the interactive Guild Research section's own
            // format - still real progress/required verbatim, never fabricated.
            StringAssert.StartsWith("InProgress 2/5 - ", researchRow.Detail);

            Cc10Row announcementRow = Cc10ViewModels.BuildGuildAnnouncements(client).Rows.Single();
            Assert.AreEqual("By Ada", announcementRow.Title); Assert.AreEqual("Raid tonight.", announcementRow.Detail);
        }

        [Test]
        public async Task GuildHallSection_NoGuild_ShowsTheSameBannerForEveryRealDataSection()
        {
            var gw = new FakeGateway { Handler = (e, r) => new Cc10GuildIdentityResult { success = true, serverUtcMs = 1, hasGuild = false } };
            var client = new Cc10FrontierClient(gw);
            // "No guild" is only claimed after the server's own identity read said so.
            await client.RefreshGuildIdentityAsync();
            foreach (string section in Cc10ViewModels.Cc10GuildHallSection.Order)
            {
                if (Array.IndexOf(Cc10ViewModels.Cc10GuildHallSection.Blocked, section) >= 0) continue;
                Cc10SectionVm vm = Cc10ViewModels.BuildGuildHallSection(client, section);
                CollectionAssert.IsEmpty(vm.Rows, section);
                Assert.AreEqual("Join a guild to see its Hall.", vm.Banner, section);
            }
        }

        [Test]
        public void GuildHallSection_Blocked_AlwaysShowsHonestUnavailable_NeverPlaceholderData()
        {
            var gw = new FakeGateway();
            var client = new Cc10FrontierClient(gw);
            foreach (string section in Cc10ViewModels.Cc10GuildHallSection.Blocked)
            {
                Cc10SectionVm vm = Cc10ViewModels.BuildGuildHallSection(client, section);
                CollectionAssert.IsEmpty(vm.Rows, section);
                StringAssert.Contains("Opens later", vm.Banner, section);      // MT-87: D441 wording
            }
        }

        // ---- BE 820be66d / 79a5e208: World Map spatial fields preserved verbatim ----

        [Test]
        public async Task RefreshWorldMapBaseSnapshot_PreservesSpatialCooldownAndEligibilityFields()
        {
            var gw = new FakeGateway { Handler = (e, r) => new Cc10WorldMapBaseSnapshotResult
            {
                success = true, cells = new[] { "n1" }, mapVersion = "m1", occupancyVersion = 2,
                coordinateSystem = new Cc10WorldMapCoordinateSystemDto { units = "layout-grid", originX = 0, originY = 0 },
                mapBounds = new Cc10WorldMapBoundsDto { minX = -5, minY = -6, maxX = 7, maxY = 8 },
                markers = new[] { new Cc10WorldMapMarkerDto { markerId = "k1", markerType = "Npc", locationId = "n1", priority = 3, actions = new[] { "Open" } } },
                playerPrivateOccupancy = new Cc10WorldMapPrivateOccupancyDto { locationId = "n1", occupied = true, occupiedBySelf = true },
                cooldownUntilUtc = 123456L, eligibilityState = "Eligible", playerBaseLocationId = "n1",
            } };
            var client = new Cc10FrontierClient(gw, new Cc10ServerClock(() => 0));
            Assert.IsTrue(await client.RefreshWorldMapBaseSnapshotAsync());
            Cc10WorldMapBaseSnapshotResult b = client.BaseSnapshot;
            Assert.AreEqual("layout-grid", b.coordinateSystem.units);
            Assert.AreEqual(-5, b.mapBounds.minX);
            Assert.AreEqual(8, b.mapBounds.maxY);
            Assert.AreEqual("k1", b.markers[0].markerId);
            Assert.AreEqual(3, b.markers[0].priority);
            Assert.IsTrue(b.playerPrivateOccupancy.occupiedBySelf);
            Assert.AreEqual(123456L, b.cooldownUntilUtc);
            Assert.AreEqual("Eligible", b.eligibilityState);
            Assert.AreEqual("n1", b.playerBaseLocationId);
        }

        [Test]
        public async Task RefreshWorldMapRegion_PreservesAnchorsAndSpatialFields_AndAbsentMeansNull()
        {
            var gw = new FakeGateway { Handler = (e, r) => new Cc10WorldMapRegionSnapshotResult
            {
                success = true, mapVersion = "m1", occupancyVersion = 1,
                cells = new[] { new Cc10WorldMapCellDto { nodeId = "n1", x = 1, y = 2, anchorX = 10, anchorY = 20 }, new Cc10WorldMapCellDto { nodeId = "n2" } },
                mapBounds = new Cc10WorldMapBoundsDto { minX = 0, maxX = 9 },
                cooldownUntilUtc = null, eligibilityState = "Cooldown",
            } };
            var client = new Cc10FrontierClient(gw, new Cc10ServerClock(() => 0));
            Assert.IsTrue(await client.RefreshWorldMapRegionAsync(0, 0, 9, 9));
            Cc10WorldMapRegionSnapshotResult r = client.WorldMapRegion;
            Assert.AreEqual(10, r.cells[0].anchorX);
            Assert.AreEqual(20, r.cells[0].anchorY);
            Assert.IsNull(r.cells[1].anchorX, "an absent anchor stays null - never defaulted to 0");
            Assert.IsNull(r.cooldownUntilUtc);
            Assert.AreEqual("Cooldown", r.eligibilityState);
        }

        [Test]
        public void WorldMapSpatialDtos_HaveExactlyTheApprovedFields()
        {
            string[] F(System.Type t) => t.GetFields().Select(f => f.Name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(new[] { "originX", "originY", "units" }, F(typeof(Cc10WorldMapCoordinateSystemDto)));
            CollectionAssert.AreEqual(new[] { "maxX", "maxY", "minX", "minY" }, F(typeof(Cc10WorldMapBoundsDto)));
            CollectionAssert.AreEqual(new[] { "locationId", "occupied", "occupiedBySelf" }, F(typeof(Cc10WorldMapPrivateOccupancyDto)));
            CollectionAssert.AreEqual(new[] { "actions", "displayName", "id", "labelKey", "locationId", "markerId", "markerType", "priority", "regionId", "sortKey", "status", "type" }, F(typeof(Cc10WorldMapMarkerDto)));
            CollectionAssert.IsSubsetOf(new[] { "anchorX", "anchorY" }, F(typeof(Cc10WorldMapCellDto)));
        }


        // ---- WH World Map snapshot pipeline (GetWorldMapSnapshot / epoch reset), ported from WH ----

        private static async Task<Cc10FrontierClient> ClientWithMap(FakeGateway gw, Cc10FrontierSnapshot frontier, Cc10WorldMapSnapshotResult map)
        {
            gw.Handler = (e, r) =>
                e == Cc10Endpoints.GetFrontierState ? (object)frontier
                : e == Cc10Endpoints.GetWorldMapSnapshot ? (object)map
                : Ok();
            var client = new Cc10FrontierClient(gw, new Cc10ServerClock(() => 0));
            Assert.IsTrue(await client.RefreshAllAsync());
            return client;
        }

        private static Cc10WorldMapSnapshotResult ResetMap(int version, string mapVersion, long serverUtc, params string[] seasons)
        {
            Cc10WorldMapSnapshotResult r = MapResult(version, unlocked: Cc10WorldMapPhaseToken.Central,
                contest: seasons.Select((id, i) => Contest("central_d" + i, season: id)).ToArray());
            r.snapshot.mapVersion = mapVersion;
            r.snapshot.serverUtc = serverUtc;
            return r;
        }

        private static Cc10WorldMapSnapshotResult MapResult(int occupancyVersion = 1, string schema = Cc10WorldMapSnapshotSchema.V1,
            Cc10WorldMapOwnNodeDto[] own = null, Cc10WorldMapContestDto[] contest = null, string unlocked = Cc10WorldMapPhaseToken.Tutorial)
        {
            return new Cc10WorldMapSnapshotResult
            {
                success = true,
                serverUtcMs = 2_000_000,
                snapshot = new Cc10WorldMapSnapshotDto
                {
                    schemaVersion = schema, mapVersion = "worldmap-beta-1", serverUtc = 2_000_000,
                    unlockedPhase = unlocked, occupancyVersion = occupancyVersion,
                    ownOccupiedNodes = own ?? Array.Empty<Cc10WorldMapOwnNodeDto>(),
                    centralContest = contest ?? Array.Empty<Cc10WorldMapContestDto>(),
                },
            };
        }

        private static Cc10WorldMapContestDto Contest(string id, string owned = null, string season = "S1") =>
            new Cc10WorldMapContestDto
            {
                districtId = id, seasonId = season,
                ownershipState = owned == null ? Cc10ContestOwnershipState.Unclaimed : Cc10ContestOwnershipState.GuildOwned,
                guildColorToken = owned,
            };

        [Test]
        public async Task RefreshWorldMap_AcceptsKnownSchema_AndStoresSnapshot()
        {
            var gw = new FakeGateway { Handler = (e, r) => MapResult(3, own: new[] { new Cc10WorldMapOwnNodeDto { nodeId = "hub", phaseId = "Tutorial" } }) };
            var client = new Cc10FrontierClient(gw);
            Assert.IsTrue(await client.RefreshWorldMapAsync());
            Assert.AreEqual(3, client.WorldMap.occupancyVersion);
            Assert.AreEqual(Cc10Connection.Online, client.Connection);
            Assert.AreEqual(Cc10Endpoints.GetWorldMapSnapshot, gw.Calls.Single().Key);
            Assert.IsNull(gw.Calls.Single().Value, "a pure read carries no request body");
        }

        [Test]
        public async Task RefreshWorldMap_UnknownSchema_IsRejected_KeepingLastGoodSnapshot()
        {
            var gw = new FakeGateway { Handler = (e, r) => MapResult(1) };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshWorldMapAsync();
            gw.Handler = (e, r) => MapResult(9, schema: "cc10.worldmap.v2");
            Assert.IsFalse(await client.RefreshWorldMapAsync());
            Assert.AreEqual(1, client.WorldMap.occupancyVersion, "an unknown schema must never replace the last good snapshot");
        }

        [Test]
        public async Task RefreshWorldMap_OlderOccupancyVersion_IsStale_AndIgnored()
        {
            var gw = new FakeGateway { Handler = (e, r) => MapResult(5) };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshWorldMapAsync();
            gw.Handler = (e, r) => MapResult(4);
            Assert.IsFalse(await client.RefreshWorldMapAsync());
            Assert.AreEqual(5, client.WorldMap.occupancyVersion, "occupancyVersion is per-player monotonic - lower means stale");
            gw.Handler = (e, r) => MapResult(5);
            Assert.IsTrue(await client.RefreshWorldMapAsync(), "an equal version is a fine idempotent re-read");
        }

        [Test]
        public async Task RefreshWorldMap_NetworkFailure_GoesOffline_KeepingLastSnapshot()
        {
            var gw = new FakeGateway { Handler = (e, r) => MapResult(2) };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshWorldMapAsync();
            gw.Handler = (e, r) => new InvalidOperationException("down");
            Assert.IsFalse(await client.RefreshWorldMapAsync());
            Assert.AreEqual(Cc10Connection.Offline, client.Connection);
            Assert.AreEqual(2, client.WorldMap.occupancyVersion);
        }

        [Test]
        public async Task RefreshWorldMap_MissingSnapshotOrFailure_IsRejected()
        {
            var gw = new FakeGateway { Handler = (e, r) => new Cc10WorldMapSnapshotResult { success = true, snapshot = null } };
            var client = new Cc10FrontierClient(gw);
            Assert.IsFalse(await client.RefreshWorldMapAsync());
            Assert.IsNull(client.WorldMap);
            gw.Handler = (e, r) => new Cc10WorldMapSnapshotResult { success = false, errorCode = "AUTHORITY_UNAVAILABLE" };
            Assert.IsFalse(await client.RefreshWorldMapAsync());
            Assert.IsNull(client.WorldMap);
        }

        [Test]
        public void WorldMapSnapshot_DeserializesRealServerJson_AllApprovedFields()
        {
            const string json = "{\"success\":true,\"snapshot\":{\"schemaVersion\":\"cc10.worldmap.v1\",\"mapVersion\":\"worldmap-beta-1\"," +
                "\"serverUtc\":1234567,\"unlockedPhase\":\"Central\",\"occupancyVersion\":4," +
                "\"ownOccupiedNodes\":[{\"nodeId\":\"hub\",\"phaseId\":\"Tutorial\"},{\"nodeId\":\"patrol_road\",\"phaseId\":\"Outer\"}]," +
                "\"centralContest\":[{\"districtId\":\"central_ashfall\",\"seasonId\":\"S9\",\"ownershipState\":\"GuildOwned\",\"guildColorToken\":\"GC07\"}]}}";
            Cc10WorldMapSnapshotResult r = UnityEngine.JsonUtility.FromJson<Cc10WorldMapSnapshotResult>(json);
            Assert.IsTrue(r.success);
            Cc10WorldMapSnapshotDto s = r.snapshot;
            Assert.AreEqual(Cc10WorldMapSnapshotSchema.V1, s.schemaVersion);
            Assert.AreEqual("worldmap-beta-1", s.mapVersion);
            Assert.AreEqual(1234567, s.serverUtc);
            Assert.AreEqual(Cc10WorldMapPhaseToken.Central, s.unlockedPhase);
            Assert.AreEqual(4, s.occupancyVersion);
            Assert.AreEqual(2, s.ownOccupiedNodes.Length);
            Assert.AreEqual("Outer", s.ownOccupiedNodes[1].phaseId);
            Assert.AreEqual("S9", s.centralContest[0].seasonId);
            Assert.AreEqual(Cc10ContestOwnershipState.GuildOwned, s.centralContest[0].ownershipState);
            Assert.AreEqual("GC07", s.centralContest[0].guildColorToken);
        }

        [Test]
        public void WorldMapSnapshotDto_HasExactlyTheApprovedFields_NothingMore()
        {
            string[] fields = typeof(Cc10WorldMapSnapshotDto).GetFields().Select(f => f.Name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(new[] { "centralContest", "mapVersion", "occupancyVersion", "ownOccupiedNodes", "schemaVersion", "serverUtc", "unlockedPhase" }, fields,
                "the approved snapshot shape - no ownershipVersion, no top-level seasonId, no placement/well/identity fields");
            CollectionAssert.AreEqual(new[] { "nodeId", "phaseId" }, typeof(Cc10WorldMapOwnNodeDto).GetFields().Select(f => f.Name).OrderBy(n => n).ToArray());
            CollectionAssert.AreEqual(new[] { "districtId", "guildColorToken", "ownershipState", "seasonId" }, typeof(Cc10WorldMapContestDto).GetFields().Select(f => f.Name).OrderBy(n => n).ToArray());
        }

        [Test]
        public async Task RefreshAll_LoadsBothSnapshots_InOneCall()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await ClientWithMap(gw, Snap(), MapResult(2));
            Assert.IsTrue(client.HasState);
            Assert.AreEqual(2, client.WorldMap.occupancyVersion);
            Assert.AreEqual(Cc10WorldMapRefresh.Accepted, client.LastWorldMapRefresh);
            CollectionAssert.AreEquivalent(new[] { Cc10Endpoints.GetFrontierState, Cc10Endpoints.GetWorldMapSnapshot }, gw.Calls.Select(c => c.Key).ToArray());
        }

        [Test]
        public async Task SuccessfulExpand_ReloadsTheHeldWorldMapSnapshot()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await ClientWithMap(gw, Snap(), MapResult(1));
            int mapReads = 0;
            gw.Handler = (e, r) =>
            {
                if (e == Cc10Endpoints.GetFrontierState) return Snap(2);
                if (e == Cc10Endpoints.GetWorldMapSnapshot) { mapReads++; return MapResult(2, own: new[] { new Cc10WorldMapOwnNodeDto { nodeId = "patrol_road", phaseId = "Outer" } }); }
                return Ok();
            };
            Cc10CommandOutcome outcome = await client.ExecuteAsync(Cc10SystemId.WorldMap, Cc10Endpoints.ExpandNode,
                new Dictionary<string, object> { { "nodeId", "patrol_road" } }, "patrol_road");
            Assert.AreEqual(Cc10Outcome.Applied, outcome.Outcome);
            Assert.AreEqual(1, mapReads);
            Assert.AreEqual(2, client.WorldMap.occupancyVersion, "territory version bumped by the server, read back");
        }

        [Test]
        public async Task CommandsOutsideTheMap_DoNotTriggerAWorldMapRead()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await ClientWithMap(gw, Snap(1, 1, Mission("m1", "Completed")), MapResult(1));
            gw.Calls.Clear();
            gw.Handler = (e, r) => e == Cc10Endpoints.GetFrontierState ? (object)Snap(2) : Ok();
            await client.ExecuteAsync(Cc10SystemId.Missions, Cc10Endpoints.ClaimMission, null, "m1");
            Assert.IsFalse(gw.Calls.Any(c => c.Key == Cc10Endpoints.GetWorldMapSnapshot));
        }

        [Test]
        public async Task ExpandWithoutAHeldSnapshot_NeverIssuesAnUnrequestedMapRead()
        {
            var gw = new FakeGateway();
            Cc10FrontierClient client = await OnlineClient(gw, Snap());
            gw.Calls.Clear();
            await client.ExecuteAsync(Cc10SystemId.WorldMap, Cc10Endpoints.ExpandNode, new Dictionary<string, object> { { "nodeId", "n" } }, "n");
            Assert.IsFalse(gw.Calls.Any(c => c.Key == Cc10Endpoints.GetWorldMapSnapshot));
        }

        [Test]
        public async Task LowerOccupancyVersion_IsAccepted_WhenMapVersionChanges_AsAFullReset()
        {
            var gw = new FakeGateway { Handler = (e, r) => ResetMap(9, "worldmap-beta-1", 2_000_000, "S1") };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshWorldMapAsync();
            gw.Handler = (e, r) => ResetMap(0, "worldmap-beta-2", 2_500_000, "S1");
            Assert.IsTrue(await client.RefreshWorldMapAsync());
            Assert.AreEqual(Cc10WorldMapRefresh.AcceptedAfterReset, client.LastWorldMapRefresh);
            Assert.AreEqual(0, client.WorldMap.occupancyVersion, "the reset replaces the whole cache, no merge");
            Assert.AreEqual("worldmap-beta-2", client.WorldMap.mapVersion);
        }

        [Test]
        public async Task LowerOccupancyVersion_IsAccepted_WhenTheSeasonSetChanges_AsAFullReset()
        {
            var gw = new FakeGateway { Handler = (e, r) => ResetMap(7, "worldmap-beta-1", 2_000_000, "S1") };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshWorldMapAsync();
            gw.Handler = (e, r) => ResetMap(1, "worldmap-beta-1", 3_000_000, "S2");
            Assert.IsTrue(await client.RefreshWorldMapAsync());
            Assert.AreEqual(Cc10WorldMapRefresh.AcceptedAfterReset, client.LastWorldMapRefresh);
            Assert.AreEqual(1, client.WorldMap.occupancyVersion);
            Assert.AreEqual("S2", client.WorldMap.centralContest[0].seasonId);
        }

        [Test]
        public async Task LowerOccupancyVersion_SameEpoch_StaysStale()
        {
            var gw = new FakeGateway { Handler = (e, r) => ResetMap(7, "worldmap-beta-1", 2_000_000, "S1") };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshWorldMapAsync();
            gw.Handler = (e, r) => ResetMap(6, "worldmap-beta-1", 3_000_000, "S1");
            Assert.IsFalse(await client.RefreshWorldMapAsync());
            Assert.AreEqual(Cc10WorldMapRefresh.Stale, client.LastWorldMapRefresh);
            Assert.AreEqual(7, client.WorldMap.occupancyVersion);
        }

        [Test]
        public void ExplicitlyUnowned_ParsesFromServerJson_AsAKnownState_WithNullToken()
        {
            const string json = "{\"success\":true,\"snapshot\":{\"schemaVersion\":\"cc10.worldmap.v1\",\"mapVersion\":\"worldmap-beta-1\"," +
                "\"serverUtc\":5,\"unlockedPhase\":\"Central\",\"occupancyVersion\":1,\"ownOccupiedNodes\":[]," +
                "\"centralContest\":[{\"districtId\":\"central_ashfall\",\"seasonId\":\"S4\",\"ownershipState\":\"ExplicitlyUnowned\",\"guildColorToken\":null}]}}";
            Cc10WorldMapContestDto row = UnityEngine.JsonUtility.FromJson<Cc10WorldMapSnapshotResult>(json).snapshot.centralContest[0];
            Assert.AreEqual(Cc10ContestOwnershipState.ExplicitlyUnowned, row.ownershipState);
            Assert.IsTrue(Cc10ContestOwnershipState.IsKnown(row.ownershipState));
            Assert.IsTrue(string.IsNullOrEmpty(row.guildColorToken), "no token on an explicitly-unowned district");
            Assert.AreEqual(Cc10ContestOwnershipState.ExplicitlyUnowned, "ExplicitlyUnowned", "wire value is exact and case-sensitive");
        }

        [Test]
        public void Bl62db223f_ContestDtoShapes_AreUnchanged_ExplicitlyUnownedIsAValueNotAField()
        {
            // BE 62db223f only adds a ContestStatus VALUE (ExplicitlyUnowned), an operator endpoint and the
            // CONTEST_UNRESOLVED (publish-side) error. Neither the snapshot nor the command-result DTO gained a field.
            CollectionAssert.AreEqual(new[] { "districtId", "guildColorToken", "ownershipState", "seasonId" },
                typeof(Cc10WorldMapContestDto).GetFields().Select(f => f.Name).OrderBy(n => n).ToArray());
            // FR keeps four legacy fields (pseudonyms / *ColorKey, no longer sent by BE) so existing presenter code
            // compiles; every BE-current field must be present, and nothing else new may have been added.
            CollectionAssert.IsSubsetOf(new[] { "callerGuildEligible", "districtId", "enrolledGuildColorToken", "ownerGuildColorToken", "status" },
                typeof(Cc10ContestDistrictDto).GetFields().Select(f => f.Name).ToArray());
            CollectionAssert.AreEquivalent(new[] { "enrolledGuildPseudonym", "ownerGuildPseudonym", "enrolledGuildColorKey", "ownerGuildColorKey" },
                typeof(Cc10ContestDistrictDto).GetFields().Select(f => f.Name).Except(new[] { "callerGuildEligible", "districtId", "enrolledGuildColorToken", "ownerGuildColorToken", "status" }).ToArray());
            CollectionAssert.AreEqual(new[] { "centralContest", "mapVersion", "occupancyVersion", "ownOccupiedNodes", "schemaVersion", "serverUtc", "unlockedPhase" },
                typeof(Cc10WorldMapSnapshotDto).GetFields().Select(f => f.Name).OrderBy(n => n).ToArray());
        }

        [Test]
        public void ExplicitlyUnownedStatus_InACommandResult_ParsesAsAPlainStringValue()
        {
            const string json = "{\"success\":true,\"contestDistrict\":{\"districtId\":\"central_ashfall\",\"status\":\"ExplicitlyUnowned\"}}";
            Cc10CommandResult r = UnityEngine.JsonUtility.FromJson<Cc10CommandResult>(json);
            Assert.AreEqual("ExplicitlyUnowned", r.contestDistrict.status);
            Assert.IsNull(r.contestDistrict.ownerGuildColorToken, "no token on an explicitly-unowned district");
            Assert.IsNull(r.contestDistrict.enrolledGuildColorToken);
        }

        [Test]
        public async Task ExplicitlyUnowned_DoesNotChangeTheSeasonEpochInference()
        {
            // A season rollover is still detected only from the seasonId set, not from an ownership value.
            var gw = new FakeGateway { Handler = (e, r) => ResetMap(5, "worldmap-beta-1", 2_000_000, "S4") };
            var client = new Cc10FrontierClient(gw);
            await client.RefreshWorldMapAsync();
            Cc10WorldMapSnapshotResult next = ResetMap(4, "worldmap-beta-1", 3_000_000, "S4");
            next.snapshot.centralContest[0].ownershipState = Cc10ContestOwnershipState.ExplicitlyUnowned;
            gw.Handler = (e, r) => next;
            Assert.IsFalse(await client.RefreshWorldMapAsync(), "same mapVersion + same season set = still stale, whatever the ownership value");
            Assert.AreEqual(Cc10WorldMapRefresh.Stale, client.LastWorldMapRefresh);
        }

        // ---- CC12-WH-BETA-GAP-IMPLEMENT-002: blank armyId is never submitted; per-node research detail ----

        private static async Task<Cc10FrontierClient> ResearchClient(Cc10FrontierSnapshot snap, params Cc10ResearchNodeDefinitionDto[] nodes)
        {
            var gw = new FakeGateway { Handler = (e, r) =>
                e == Cc10Endpoints.GetFrontierState ? (object)snap
                : e == Cc10Endpoints.GetResearchCatalog ? new Cc10ResearchCatalogResult { success = true, nodes = nodes }
                : throw new InvalidOperationException(e) };
            var client = new Cc10FrontierClient(gw, new Cc10ServerClock(() => 0));
            await client.RefreshAsync();
            await client.RefreshResearchCatalogAsync();
            return client;
        }

        [Test]
        public async Task ResearchNodeDetail_ListsRequirements_PrerequisiteAndTavernState_ThenTheExistingAction()
        {
            Cc10FrontierSnapshot snap = Snap();
            snap.tavern.level = 4;
            snap.research = new[] { new Cc10ResearchDto { nodeId = "IND_A_01", scope = Cc10ResearchScope.Individual, status = Cc10ResearchStatus.Completed } };
            var def = new Cc10ResearchNodeDefinitionDto
            {
                nodeId = "IND_B_01", scope = Cc10ResearchScope.Individual, goldCost = 300, materialsCost = 150, durationMs = 2_700_000,
                requiredTavernLevel = 5, requiredPlayerPhase = "InnerReach", prerequisites = new[] { "IND_A_01", "IND_Z_01" },
            };
            Cc10FrontierClient client = await ResearchClient(snap, def);
            var action = new Cc10Row { Title = "IND_B_01", EntityKey = "IND_B_01", ActionLabel = "Start", Endpoint = Cc10Endpoints.StartResearch, ActionEnabled = false, DisabledReason = "Tavern Lv.5" };

            System.Collections.Generic.List<Cc10Row> rows = Cc10ViewModels.BuildResearchNodeDetail(client, action, Cc10ResearchScope.Individual);

            Assert.AreEqual("300 Gold + 150 Materials", rows.Single(r => r.EntityKey == "req-cost").Detail);
            Assert.IsTrue(rows.Single(r => r.EntityKey == "req-tavern").Detail.EndsWith("not met"), "Tavern Lv.4 < required 5, read from the player's own snapshot.");
            Assert.AreEqual("InnerReach", rows.Single(r => r.EntityKey == "req-player-phase").Detail, "Phase is shown as the server states it - no verdict.");
            StringAssert.EndsWith("completed", rows.Single(r => r.EntityKey == "req-prereq-IND_A_01").Detail);
            StringAssert.EndsWith("not completed", rows.Single(r => r.EntityKey == "req-prereq-IND_Z_01").Detail);
            Assert.AreEqual("Effect details will appear here.", rows.Single(r => r.EntityKey == "req-effect").Detail, "The BE node carries no effect text; none is invented.");      // MT-87: D441 wording
            Assert.AreSame(action, rows.Last(), "The node's existing action row is the last row, untouched.");
            Assert.AreEqual(Cc10Endpoints.StartResearch, rows.Last().Endpoint);
            Assert.IsFalse(rows.Last().ActionEnabled);
            Assert.AreEqual("Tavern Lv.5", rows.Last().DisabledReason);
        }

        [Test]
        public async Task ResearchNodeDetail_GuildNode_ShowsTopThreeAndContribution_AndNoTavernRowWhenNotRequired()
        {
            var def = new Cc10ResearchNodeDefinitionDto
            {
                nodeId = "GUILD_T_01", scope = Cc10ResearchScope.Guild, goldCost = 500, materialsCost = 300, durationMs = 3_600_000,
                requiresTopThreeGuild = true, requiredContributionPoints = 40,
            };
            Cc10FrontierClient client = await ResearchClient(Snap(), def);
            var action = new Cc10Row { EntityKey = "GUILD_T_01", ActionLabel = "Start (guild)", Endpoint = Cc10Endpoints.StartGuildResearch };

            var rows = Cc10ViewModels.BuildResearchNodeDetail(client, action, Cc10ResearchScope.Guild);

            Assert.AreEqual("Guild must be top-3", rows.Single(r => r.EntityKey == "req-top3").Detail);
            Assert.AreEqual("40 pts", rows.Single(r => r.EntityKey == "req-contribution").Detail);
            Assert.IsFalse(rows.Any(r => r.EntityKey == "req-tavern"));
        }

        [Test]
        public async Task ResearchNodeDetail_NodeMissingFromTheCatalog_FailsClosed_OnlyTheExistingActionRow()
        {
            Cc10FrontierClient client = await ResearchClient(Snap());
            var action = new Cc10Row { EntityKey = "IND_UNKNOWN", ActionLabel = "Cancel", Endpoint = Cc10Endpoints.CancelResearch, ActionEnabled = true };

            var rows = Cc10ViewModels.BuildResearchNodeDetail(client, action, Cc10ResearchScope.Individual);

            Assert.AreEqual(1, rows.Count, "No catalog definition -> no invented requirement rows.");
            Assert.AreSame(action, rows[0]);
        }
    }
}
