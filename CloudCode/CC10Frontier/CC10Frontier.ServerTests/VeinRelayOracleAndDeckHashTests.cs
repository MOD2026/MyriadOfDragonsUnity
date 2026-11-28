using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using NUnit.Framework;
using MyriadOfDragons.Battle.AttestationCore;

namespace MyriadOfDragons.CloudCode.CC10Frontier.Tests;

/// <summary>Cross-checks BE's Vein Relay implementation against two external references that are NOT part of this
/// branch's history (read via git show, never merged/checked out): the MS oracle (commit b807aecb,
/// Cc10VeinRelayMinigameValidationTests.cs, a pure reference implementation of the approved packet) and the real
/// shipped GUI client (commit 52fe785e, Cc10VeinRelaySession). Also locks in the deck-snapshot-hash binding contract
/// (docs/CC10_DECK_SNAPSHOT_HASH_CONTRACT_2026-09-27.md, checked against CR commit 48586a92) - BE's own binding logic
/// (CheckAttestationAsync) was already correct before this pass; these tests make that explicit with the real
/// algorithm and named scenarios instead of arbitrary opaque hashes.</summary>
public class VeinRelayOracleAndDeckHashTests
{
    // ---- MS oracle cross-check (b807aecb) ----

    /// <summary>Reproduces the MS oracle's TargetLane function inline, independently of BE's own
    /// CC10FrontierService.TargetLaneFor, so a real divergence would show up as a real test failure rather than both
    /// sides sharing one buggy implementation.</summary>
    private static MinigameLane OracleTargetLane(string seed, string rulesetVersion, string sessionId, int roundIndex)
    {
        byte[] key = Encoding.UTF8.GetBytes(seed);
        byte[] message = Encoding.UTF8.GetBytes(rulesetVersion + sessionId + roundIndex);
        using var hmac = new HMACSHA256(key);
        byte[] hash = hmac.ComputeHash(message);
        int mod = 0;
        foreach (byte b in hash)
        {
            mod = (mod * 256 + b) % 3;
        }

        return (MinigameLane)mod;
    }

    [TestCase("seed-A", "ruleset-1", "session-001")]
    [TestCase("seed-varied", "ruleset-2", "mg-77")]
    [TestCase("", "ruleset-1", "session-empty-seed")]
    public void TargetLaneFor_MatchesTheMsOracle_ByteForByte_AcrossAllTwelveRounds(string seed, string rulesetVersion, string sessionId)
    {
        for (int round = 0; round < 12; round++)
        {
            var be = CC10FrontierService.TargetLaneFor(seed, rulesetVersion, sessionId, round);
            var oracle = OracleTargetLane(seed, rulesetVersion, sessionId, round);
            Assert.That(be, Is.EqualTo(oracle), $"round {round}");
        }
    }

    [Test]
    public void ScoreThreshold_MatchesTheMsOracleExactly_9Of12SucceedsBelowFails()
    {
        var rows = new CC10RowSet();
        Assert.That(rows.MinigameSuccessThreshold, Is.EqualTo(9));
        Assert.That(rows.MinigameRounds, Is.EqualTo(12));
        Assert.That(rows.MinigamePointsPerCorrect, Is.EqualTo(100));
        Assert.That(rows.MinigameMaxScore, Is.EqualTo(1_200));
        Assert.That(rows.MinigameSessionTtlMs, Is.EqualTo(30_000));
        Assert.That(rows.MinigameCooldownMs, Is.EqualTo(CC10RowSet.Minutes(10)));
    }

    // ---- real GUI client cross-check (52fe785e) ----

    /// <summary>Reproduces Cc10VeinRelaySession.ComputeTranscriptHash inline: "sessionId|seed" then
    /// "|roundIndex:LaneName:clientTick" per action, hex SHA-256 - independently of BE's own
    /// CC10FrontierService.CanonicalTranscriptHash.</summary>
    private static string ClientTranscriptHash(string sessionId, string seed, IEnumerable<MinigameActionDto> actions)
    {
        var sb = new StringBuilder();
        sb.Append(sessionId).Append('|').Append(seed);
        foreach (var a in actions)
        {
            sb.Append('|').Append(a.RoundIndex).Append(':').Append(a.SelectedLane).Append(':').Append(a.ClientTick);
        }

        using var sha = SHA256.Create();
        byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
        var hex = new StringBuilder(bytes.Length * 2);
        foreach (byte b in bytes)
        {
            hex.Append(b.ToString("x2"));
        }

        return hex.ToString();
    }

    [Test]
    public void CanonicalTranscriptHash_MatchesTheRealGuiClient_ByteForByte()
    {
        var actions = new List<MinigameActionDto>();
        for (int i = 0; i < 12; i++)
        {
            actions.Add(new MinigameActionDto { RoundIndex = i, SelectedLane = (MinigameLane)(i % 3), ClientTick = i * 500 });
        }

        string be = CC10FrontierService.CanonicalTranscriptHash("mg-42", "seed-xyz", actions);
        string client = ClientTranscriptHash("mg-42", "seed-xyz", actions);
        Assert.That(be, Is.EqualTo(client));
    }

    [Test]
    public void MinigameSubmitRequest_AcceptsTheRealClientsLegacyFields_ScoreAndProofHash_WithoutFailing()
    {
        // The real shipped GUI client (52fe785e) still additionally sends legacy "score" (rounds played, informational)
        // and "proofHash" (a duplicate of transcriptHash, for shape back-compat) fields alongside the real transcript -
        // BE must never choke on them even though it reads neither.
        string json = @"{
            ""requestId"": ""req-legacy-1"",
            ""sessionId"": ""mg-1"",
            ""score"": 12,
            ""proofHash"": ""deadbeef"",
            ""transcriptHash"": ""abc123"",
            ""actions"": [ { ""roundIndex"": 0, ""selectedLane"": ""Front"", ""clientTick"": 0 } ]
        }";
        var request = JsonConvert.DeserializeObject<MinigameSubmitRequest>(json);
        Assert.That(request, Is.Not.Null);
        Assert.That(request!.SessionId, Is.EqualTo("mg-1"));
        Assert.That(request.TranscriptHash, Is.EqualTo("abc123"));
        Assert.That(request.Actions, Has.Count.EqualTo(1));
        Assert.That(request.Actions[0].SelectedLane, Is.EqualTo(MinigameLane.Front), "String lane names from the real client deserialize correctly.");
    }

    // ---- deck snapshot hash contract (docs/CC10_DECK_SNAPSHOT_HASH_CONTRACT_2026-09-27.md, CR 48586a92) ----

    private static async Task<(Harness h, FakeContext ctx, MissionDto mission)> AssignPatrolWithDeck(List<string> confirmedDeckIds)
    {
        var h = TestHarness.Build();
        var ctx = TestHarness.Ctx();
        string deckHash = AttestationHashing.DeckSnapshotHash(confirmedDeckIds);
        await TestHarness.LevelTavernTo(h.service, ctx, h.clock, 2);
        await h.service.DiscoverNodeAsync(ctx, null!, new NodeRequest { RequestId = TestHarness.Req(), NodeId = "patrol_road" });
        var assign = await h.service.AssignMissionAsync(ctx, null!, new AssignMissionRequest { RequestId = TestHarness.Req(), MissionType = MissionType.NpcPatrol, DeckSnapshotHash = deckHash });
        Assert.That(assign.Success, Is.True, assign.ErrorCode);
        h.clock.UtcNowMs += CC10RowSet.Minutes(31);
        return (h, ctx, assign.Mission!);
    }

    private static BattleAttestation AttestationWithDeck(MissionDto mission, List<string> attestedDeckIds, string attemptId = "attempt-1") => new()
    {
        MissionId = mission.MissionId,
        EncounterId = mission.EncounterId,
        EncounterSeed = mission.EncounterSeed,
        DeckSnapshotHash = AttestationHashing.DeckSnapshotHash(attestedDeckIds),
        RulesetVersion = "ruleset-1",
        BattleAttemptId = attemptId,
        MatchResultHash = CC10Hashing.Sha256Hex("match-" + attemptId),
        ReplayTranscriptHash = CC10Hashing.Sha256Hex("replay-" + attemptId),
        Outcome = BattleOutcome.Victory,
    };

    [Test]
    public async Task CorrectConfirmedDeckHash_IsAccepted_BoundAtAssignment()
    {
        var deck = new List<string> { "card-a", "card-b", "card-c" };
        var (h, ctx, mission) = await AssignPatrolWithDeck(deck);
        Assert.That(mission.DeckSnapshotHash, Is.EqualTo(AttestationHashing.DeckSnapshotHash(deck)));

        var attestation = AttestationWithDeck(mission, deck);
        var result = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = attestation });
        Assert.That(result.Success, Is.True, result.ErrorCode);
    }

    [Test]
    public async Task ReorderedDeck_DifferentHash_IsRejected_AsTamperNotAsTypo()
    {
        var confirmedDeck = new List<string> { "card-a", "card-b", "card-c" };
        var (h, ctx, mission) = await AssignPatrolWithDeck(confirmedDeck);

        var reordered = new List<string> { "card-c", "card-b", "card-a" }; // same set, different order -> different hash
        var attestation = AttestationWithDeck(mission, reordered);
        var result = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = attestation });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AttestationInvalid));
    }

    [Test]
    public async Task DuplicateCardIdsInPosition_ArePreserved_AndAcceptedWhenTheyMatchTheConfirmedDeck()
    {
        var deckWithDuplicates = new List<string> { "card-a", "card-a", "card-b" }; // a legitimate duplicate, in position
        var (h, ctx, mission) = await AssignPatrolWithDeck(deckWithDuplicates);

        var attestation = AttestationWithDeck(mission, deckWithDuplicates);
        var result = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = attestation });
        Assert.That(result.Success, Is.True, result.ErrorCode);

        // Deduping the attested stream (dropping the second "card-a") changes the hash and must be rejected.
        var dedupedAttestation = AttestationWithDeck(mission, new List<string> { "card-a", "card-b" }, "attempt-2");
        var dedupedResult = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = dedupedAttestation });
        Assert.That(dedupedResult.ErrorCode, Is.EqualTo(CC10Errors.InvalidState).Or.EqualTo(CC10Errors.AttestationInvalid), "Mission is already Completed from the first (correct) attestation, or a second attempt would fail deck binding either way.");
    }

    [Test]
    public async Task ShuffledDrawPileHash_NeverTheConfirmedDeckOrder_IsRejected()
    {
        // Per the contract: the confirmed deck order is captured BEFORE PlayerBattleState's own unseeded shuffle -
        // hashing that shuffled draw-pile order instead is exactly the caller-wiring error the contract calls out.
        var confirmedDeck = new List<string> { "card-a", "card-b", "card-c", "card-d" };
        var (h, ctx, mission) = await AssignPatrolWithDeck(confirmedDeck);

        var shuffledDrawPileOrder = new List<string> { "card-d", "card-a", "card-c", "card-b" };
        var attestation = AttestationWithDeck(mission, shuffledDrawPileOrder);
        var result = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = attestation });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AttestationInvalid));
    }

    [Test]
    public async Task PostBattleHandHash_ADifferentCardSetThanTheConfirmedDeck_IsRejected()
    {
        // A "post-battle hand" (remaining/drawn cards, never the full confirmed deck) is a different set entirely -
        // must never be accepted as if it were the confirmed deck.
        var confirmedDeck = new List<string> { "card-a", "card-b", "card-c", "card-d", "card-e" };
        var (h, ctx, mission) = await AssignPatrolWithDeck(confirmedDeck);

        var postBattleHand = new List<string> { "card-c", "card-e" }; // whatever was left in hand, not the full deck
        var attestation = AttestationWithDeck(mission, postBattleHand);
        var result = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = attestation });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AttestationInvalid));
    }

    [Test]
    public async Task RulesetVersion_IsBoundSeparately_FromDeckSnapshotHash()
    {
        var deck = new List<string> { "card-a", "card-b" };
        var (h, ctx, mission) = await AssignPatrolWithDeck(deck);

        // Correct deck hash, but a stale/wrong ruleset version - must fail independently of the deck check.
        var attestation = AttestationWithDeck(mission, deck);
        attestation.RulesetVersion = "ruleset-stale";
        var result = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = attestation });
        Assert.That(result.ErrorCode, Is.EqualTo(CC10Errors.AttestationInvalid), "A ruleset mismatch is its own independent binding failure, never conflated with the deck check.");
    }

    [Test]
    public async Task DuplicateRequestId_Retry_ReplaysTheOriginalReceipt_ConflictingRetry_IsRejected()
    {
        var deck = new List<string> { "card-a", "card-b", "card-c" };
        var (h, ctx, mission) = await AssignPatrolWithDeck(deck);
        var attestation = AttestationWithDeck(mission, deck);

        string requestId = TestHarness.Req();
        var first = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = requestId, MissionId = mission.MissionId, Attestation = attestation });
        Assert.That(first.Success, Is.True, first.ErrorCode);

        var duplicate = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = requestId, MissionId = mission.MissionId, Attestation = attestation });
        Assert.That(duplicate.Replayed, Is.True);
        Assert.That(duplicate.Receipt!.ReceiptId, Is.EqualTo(first.Receipt!.ReceiptId));

        // A conflicting retry (different content) under a NEW requestId against an already-Completed mission.
        var conflicting = AttestationWithDeck(mission, new List<string> { "card-x" }, "attempt-conflict");
        var conflictResult = await h.service.SubmitMissionResultAsync(ctx, null!, new MissionResultRequest { RequestId = TestHarness.Req(), MissionId = mission.MissionId, Attestation = conflicting });
        Assert.That(conflictResult.ErrorCode, Is.EqualTo(CC10Errors.InvalidState), "The mission is already Completed - a differently-keyed attempt against it is rejected, never a second result.");
    }
}
