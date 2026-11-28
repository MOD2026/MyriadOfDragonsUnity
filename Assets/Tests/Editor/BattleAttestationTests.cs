using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Integrates the Battle-owned attestation adapter (469fcce2) against BE's authoritative CC10 contract
    /// (CloudCode/CC10Frontier/CC10Contracts.cs, commit 3c4e5816): Cc10BattleAttestationDto's exact field shape
    /// (opaque string EncounterSeed, Victory/Loss outcome, no envelope hash) and Cc10BattleAttestationVerifier's
    /// bound-field check mirroring CC10FrontierService.CheckAttestationAsync, followed by a real replay on the
    /// production BattleController. These tests drive REAL matches and prove: deterministic replay, tampering,
    /// invalid results, transcript mismatch, and unchanged MatchResult.
    /// </summary>
    public class BattleAttestationTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private CardDatabase _db;

        [SetUp]
        public void SetUp()
        {
            var go = new GameObject("AttestationCardDatabase");
            _spawned.Add(go);
            _db = go.AddComponent<CardDatabase>();
            _db.Initialize();
            _db = CardDatabase.Instance;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private BattleController NewController()
        {
            var go = new GameObject("AttestationController");
            _spawned.Add(go);
            return go.AddComponent<BattleController>();
        }

        private System.Func<string, Card> Resolver => id => _db.AllCards.FirstOrDefault(c => c.Id == id);

        private static BattleController.MatchEconomy Economy() => new BattleController.MatchEconomy(20, 10, 30);

        private List<Card> Deck(int offset) => _db.AllCards.Skip(offset).Take(12).ToList();

        /// <summary>Plays one whole recorded match through the real controller: deal, deploy both sides, confirm, tick to the end
        /// (casting a spell whenever one is legal).</summary>
        private (BattleReplayTranscript transcript, MatchResult result) RunRecordedMatch(int seed, int playerDeckOffset = 0, int enemyDeckOffset = 20)
        {
            BattleController controller = NewController();
            MatchResult? result = null;
            controller.OnMatchCompleted += r => result = r;
            var rec = new BattleTranscriptRecorder(controller, Deck(playerDeckOffset), Deck(enemyDeckOffset), Economy(), Economy(), seed);
            rec.DealOpeningHands();
            foreach (Card card in controller.PlayerState.Hand.ToList())
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    if (rec.PlayerPlayCard(card, lane)) break;
            foreach (Card card in controller.EnemyState.Hand.ToList())
                foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    if (rec.EnemyPlayCard(card, lane)) break;
            Assert.IsTrue(rec.ConfirmFormation(), "Setup: something must be deployed to start combat.");
            int guard = 0;
            while (controller.Phase == BattlePhase.Combat && guard++ < BattleController.MaxCombatTicks)
            {
                for (int s = 0; s < controller.Spellbook.Count; s++) if (rec.CastSpell(s, Lane.Front)) break;
                rec.Tick();
            }
            Assert.IsTrue(result.HasValue, "Setup: the recorded match must resolve.");
            return (rec.Transcript, result.Value);
        }

        private BattleAttestation Attest(BattleReplayTranscript t, MatchResult r, string attempt = "attempt-1") =>
            BattleAttestation.Create("mission-1", "encounter-1", attempt, t, r);

        /// <summary>The server-issued binding a real mission record would carry for `a` - what BE's CheckAttestationAsync
        /// compares an incoming attestation against.</summary>
        private static Cc10ExpectedBinding BindingFor(BattleAttestation a) =>
            new Cc10ExpectedBinding(a.MissionId, a.EncounterId, a.EncounterSeed.ToString(CultureInfo.InvariantCulture), a.DeckSnapshotHash, a.RulesetVersion);

        private BattleAttestationVerification VerifyFresh(BattleAttestation a, Cc10ExpectedBinding expected, BattleReplayTranscript t, MatchResult claimed) =>
            Cc10BattleAttestationVerifier.Verify(a.ToCc10Dto(), expected, t, claimed, NewController(), Resolver);

        private BattleAttestationVerification VerifyFreshBound(BattleAttestation a, BattleReplayTranscript t, MatchResult claimed) =>
            VerifyFresh(a, BindingFor(a), t, claimed);

        // ---------------- deterministic replay ----------------

        [Test]
        public void Replay_OfTheSameTranscript_ReproducesTheSameMatchResult_OnIndependentControllers()
        {
            var (t, result) = RunRecordedMatch(seed: 424242);
            string expected = BattleAttestationHasher.MatchResultHash(result);
            for (int i = 0; i < 2; i++)
            {
                BattleReplayOutcome replay = BattleReplayRunner.Replay(t, NewController(), Resolver);
                Assert.IsTrue(replay.Completed, replay.Error);
                Assert.AreEqual(expected, BattleAttestationHasher.MatchResultHash(replay.Result), "Replay must reproduce the recorded result byte for byte.");
            }
        }

        [Test]
        public void Cc10Dto_MatchesBEsExactWireShape()
        {
            var (t, r) = RunRecordedMatch(7);
            BattleAttestation a = Attest(t, r);
            Cc10BattleAttestationDto dto = a.ToCc10Dto();

            Assert.AreEqual(a.MissionId, dto.MissionId);
            Assert.AreEqual(a.EncounterId, dto.EncounterId);
            Assert.AreEqual(a.BattleAttemptId, dto.BattleAttemptId);
            Assert.AreEqual(a.EncounterSeed.ToString(CultureInfo.InvariantCulture), dto.EncounterSeed, "EncounterSeed is BE's opaque string field, not an int.");
            Assert.AreEqual(a.DeckSnapshotHash, dto.DeckSnapshotHash);
            Assert.AreEqual(a.RulesetVersion, dto.RulesetVersion);
            Assert.AreEqual(a.MatchResultHash, dto.MatchResultHash);
            Assert.AreEqual(a.ReplayTranscriptHash, dto.ReplayTranscriptHash);
            Assert.AreEqual(r.IsVictory ? Cc10BattleOutcome.Victory : Cc10BattleOutcome.Loss, dto.Outcome);
            // BE's BattleAttestation (CC10Contracts.cs, 3c4e5816) has exactly these 9 fields - no envelope hash.
            string[] expectedFields = { "MissionId", "EncounterId", "BattleAttemptId", "EncounterSeed", "DeckSnapshotHash", "RulesetVersion", "MatchResultHash", "ReplayTranscriptHash", "Outcome" };
            string[] actualFields = typeof(Cc10BattleAttestationDto).GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => f.Name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEquivalent(expectedFields, actualFields);
        }

        [Test]
        public void ValidAttestation_BoundToItsRealMission_VerifiesByReplay()
        {
            var (t, r) = RunRecordedMatch(1001);
            BattleAttestationVerification v = VerifyFreshBound(Attest(t, r), t, r);
            Assert.AreEqual(BattleAttestationVerdict.Valid, v.Verdict, v.Detail);
        }

        // ---------------- tampering ----------------

        [Test]
        public void TamperingWithAnyBoundField_IsInvalid_BeforeAnyReplay()
        {
            var (t, r) = RunRecordedMatch(2002);
            BattleAttestation a = Attest(t, r);
            Cc10ExpectedBinding real = BindingFor(a);

            // The server's own record disagrees with each field of the submitted attestation, one at a time - exactly
            // BE's CheckAttestationAsync "bound" predicate.
            var mismatches = new[]
            {
                new Cc10ExpectedBinding("mission-x", real.EncounterId, real.EncounterSeed, real.DeckSnapshotHash, real.RulesetVersion),
                new Cc10ExpectedBinding(real.MissionId, "encounter-x", real.EncounterSeed, real.DeckSnapshotHash, real.RulesetVersion),
                new Cc10ExpectedBinding(real.MissionId, real.EncounterId, "999999", real.DeckSnapshotHash, real.RulesetVersion),
                new Cc10ExpectedBinding(real.MissionId, real.EncounterId, real.EncounterSeed, "00", real.RulesetVersion),
                new Cc10ExpectedBinding(real.MissionId, real.EncounterId, real.EncounterSeed, real.DeckSnapshotHash, "MOS-0.0/other"),
            };
            foreach (Cc10ExpectedBinding mismatch in mismatches)
                Assert.AreEqual(BattleAttestationVerdict.Invalid, VerifyFresh(a, mismatch, t, r).Verdict);
        }

        [Test]
        public void MalformedHashesOrOutcome_AreInvalid()
        {
            var (t, r) = RunRecordedMatch(2100);
            BattleAttestation a = Attest(t, r);
            Cc10ExpectedBinding real = BindingFor(a);

            Cc10BattleAttestationDto badResultHash = a.ToCc10Dto();
            badResultHash.MatchResultHash = "not-hex";
            Assert.AreEqual(BattleAttestationVerdict.Invalid, Cc10BattleAttestationVerifier.Verify(badResultHash, real, t, r, NewController(), Resolver).Verdict);

            Cc10BattleAttestationDto badReplayHash = a.ToCc10Dto();
            badReplayHash.ReplayTranscriptHash = "00";
            Assert.AreEqual(BattleAttestationVerdict.Invalid, Cc10BattleAttestationVerifier.Verify(badReplayHash, real, t, r, NewController(), Resolver).Verdict);

            Cc10BattleAttestationDto wrongOutcome = a.ToCc10Dto();
            wrongOutcome.Outcome = wrongOutcome.Outcome == Cc10BattleOutcome.Victory ? Cc10BattleOutcome.Loss : Cc10BattleOutcome.Victory;
            Assert.AreEqual(BattleAttestationVerdict.Invalid, Cc10BattleAttestationVerifier.Verify(wrongOutcome, real, t, r, NewController(), Resolver).Verdict);
        }

        [Test]
        public void MismatchedTranscript_IsCaught_EvenWhenTheHashesAreRecomputedAroundIt()
        {
            var (t, r) = RunRecordedMatch(3003);
            BattleAttestation honest = Attest(t, r);

            // 1. Present a DIFFERENT transcript than the one the attestation's ReplayTranscriptHash names: hash mismatch,
            // caught before any replay runs.
            BattleReplayTranscript edited = Clone(t);
            edited.Actions.RemoveAt(edited.Actions.Count - 1);
            Assert.AreEqual(BattleAttestationVerdict.Invalid, VerifyFreshBound(honest, edited, r).Verdict);

            // 2. The attacker recomputes every hash around the edited transcript so it looks internally consistent: only
            // the replay (not any hash check) can catch that it does not actually produce the claimed result.
            BattleAttestation rebuilt = Attest(edited, r);
            BattleAttestationVerdict verdict = VerifyFreshBound(rebuilt, edited, r).Verdict;
            Assert.That(verdict, Is.EqualTo(BattleAttestationVerdict.Invalid).Or.EqualTo(BattleAttestationVerdict.Unavailable),
                "A consistent-looking but false transcript must never verify as Valid.");

            // 3. A claimed result edited to a bigger margin, with every hash recomputed to match: replay diverges from it.
            var lied = new MatchResult(r.IsVictory, r.TicksTaken, r.PlayerHealthRemaining, r.PlayerMaxHealth,
                System.Math.Max(0, r.EnemyHealthRemaining - 1), r.EnemyMaxHealth, r.OutcomeReason);
            if (BattleAttestationHasher.MatchResultHash(lied) != BattleAttestationHasher.MatchResultHash(r))
                Assert.AreEqual(BattleAttestationVerdict.Invalid, VerifyFreshBound(Attest(t, lied), t, lied).Verdict);
        }

        // ---------------- transcript retrieval by reference ----------------

        [Test]
        public void VerifyByReference_FetchesTheCorrectBlobByHash_AndVerifies()
        {
            var (t, r) = RunRecordedMatch(10001);
            BattleAttestation a = Attest(t, r);
            var store = new Dictionary<string, string> { [t.Hash()] = BattleReplayTranscriptSerializer.ToJson(t) };
            BattleAttestationVerification v = Cc10BattleAttestationVerifier.VerifyByReference(
                a.ToCc10Dto(), BindingFor(a), key => store.TryGetValue(key, out string blob) ? blob : null, r, NewController(), Resolver);
            Assert.AreEqual(BattleAttestationVerdict.Valid, v.Verdict, v.Detail);
        }

        [Test]
        public void TranscriptSerializer_RoundTrips_TheExactCanonicalHash()
        {
            var (t, _) = RunRecordedMatch(10002);
            string blob = BattleReplayTranscriptSerializer.ToJson(t);
            BattleReplayTranscript back = BattleReplayTranscriptSerializer.FromJson(blob);
            Assert.IsNotNull(back);
            Assert.AreEqual(t.Hash(), back.Hash(), "Serialize/deserialize must not change what the transcript hashes to.");
        }

        [Test]
        public void VerifyByReference_FailsClosed_WhenTheKeyIsMissing_NotFoundOrTheStoreThrows()
        {
            var (t, r) = RunRecordedMatch(10003);
            BattleAttestation a = Attest(t, r);
            Cc10BattleAttestationDto dto = a.ToCc10Dto();
            Cc10ExpectedBinding expected = BindingFor(a);

            BattleAttestationVerification missing = Cc10BattleAttestationVerifier.VerifyByReference(dto, expected, _ => null, r, NewController(), Resolver);
            Assert.AreEqual(BattleAttestationVerdict.Unavailable, missing.Verdict, "A missing key must never verify as Valid.");

            BattleAttestationVerification throwing = Cc10BattleAttestationVerifier.VerifyByReference(dto, expected,
                _ => throw new System.InvalidOperationException("store outage"), r, NewController(), Resolver);
            Assert.AreEqual(BattleAttestationVerdict.Unavailable, throwing.Verdict, "A store outage must fail closed, not throw out of the verifier.");

            BattleAttestationVerification corrupt = Cc10BattleAttestationVerifier.VerifyByReference(dto, expected, _ => "not a real transcript blob", r, NewController(), Resolver);
            Assert.AreEqual(BattleAttestationVerdict.Unavailable, corrupt.Verdict, "A corrupt/foreign blob must fail closed, not crash or verify.");
        }

        [Test]
        public void VerifyByReference_RejectsAWrongTranscriptServedForTheReferencedHash()
        {
            var (t1, r1) = RunRecordedMatch(10004, 0, 20);
            var (t2, _) = RunRecordedMatch(10005, 4, 24);
            BattleAttestation a = Attest(t1, r1); // claims t1's hash...
            // ...but the store serves t2's blob for that key (a substitution/tamper at the storage layer).
            BattleAttestationVerification v = Cc10BattleAttestationVerifier.VerifyByReference(
                a.ToCc10Dto(), BindingFor(a), _ => BattleReplayTranscriptSerializer.ToJson(t2), r1, NewController(), Resolver);
            Assert.AreEqual(BattleAttestationVerdict.Invalid, v.Verdict, "Serving a transcript that does not hash to the claimed key must be caught.");
        }

        [Test]
        public void VerifyByReference_CatchesAReplayMismatch_EvenWithTheGenuineBlob()
        {
            var (t, r) = RunRecordedMatch(10006);
            BattleAttestation a = Attest(t, r);
            var lied = new MatchResult(r.IsVictory, r.TicksTaken, r.PlayerHealthRemaining, r.PlayerMaxHealth,
                System.Math.Max(0, r.EnemyHealthRemaining - 1), r.EnemyMaxHealth, r.OutcomeReason);
            if (BattleAttestationHasher.MatchResultHash(lied) == BattleAttestationHasher.MatchResultHash(r)) return; // no distinguishable claim to make
            BattleAttestation lyingAttestation = Attest(t, lied);
            BattleAttestationVerification v = Cc10BattleAttestationVerifier.VerifyByReference(
                lyingAttestation.ToCc10Dto(), BindingFor(lyingAttestation), _ => BattleReplayTranscriptSerializer.ToJson(t), lied, NewController(), Resolver);
            Assert.AreEqual(BattleAttestationVerdict.Invalid, v.Verdict, "The genuine transcript replays to the TRUE result, not the falsely claimed one.");
        }

        // ---------------- invalid results ----------------

        [Test]
        public void ImplausibleResults_AreRejected_BeforeAnyReplay()
        {
            var (t, r) = RunRecordedMatch(4004);
            var bad = new[]
            {
                new MatchResult(true, -1, 10, 30, 0, 30, ""),
                new MatchResult(true, BattleController.MaxCombatTicks + 5, 10, 30, 0, 30, ""),
                new MatchResult(true, 3, 31, 30, 0, 30, ""),
                new MatchResult(true, 3, 10, 30, -1, 30, ""),
                new MatchResult(true, 3, 10, 30, 12, 30, ""),   // victory with the enemy Avatar standing and no tick-cap reason
                new MatchResult(false, 3, 10, 30, 0, 30, ""),   // defeat although only the enemy Avatar fell
                new MatchResult(true, 3, 10, 0, 0, 30, ""),     // non-positive max health
            };
            foreach (MatchResult claimed in bad)
            {
                Assert.IsNotNull(Cc10BattleAttestationVerifier.ValidateResult(claimed), "Setup: the fixture result must be implausible.");
                BattleAttestationVerification v = VerifyFreshBound(Attest(t, claimed), t, claimed);
                Assert.AreEqual(BattleAttestationVerdict.Invalid, v.Verdict, v.Detail);
            }
            Assert.IsNull(Cc10BattleAttestationVerifier.ValidateResult(r), "The honest result is plausible.");
        }

        [Test]
        public void MissingAttestation_IsInvalid()
        {
            var (t, r) = RunRecordedMatch(5005);
            BattleAttestation a = Attest(t, r);
            Assert.AreEqual(BattleAttestationVerdict.Invalid, Cc10BattleAttestationVerifier.Verify(null, BindingFor(a), t, r, NewController(), Resolver).Verdict);
        }

        // ---------------- duplicate submission and reconnect retry (ledger, kept as a test double per the handoff) ----------------

        [Test]
        public void DuplicateSubmission_ReplaysTheOriginalReceipt_AndNeverCommitsTwice()
        {
            var (t, r) = RunRecordedMatch(6006);
            BattleAttestation a = Attest(t, r);
            BattleAttestationVerification ok = VerifyFreshBound(a, t, r);
            var ledger = new BattleAttestationLedger();

            BattleAttestationSubmitResult first = ledger.Submit("req-1", a, ok);
            Assert.AreEqual(BattleAttestationSubmitStatus.Accepted, first.Status);
            BattleAttestationSubmitResult sameRequest = ledger.Submit("req-1", a, ok);
            Assert.AreEqual(BattleAttestationSubmitStatus.AlreadyCommitted, sameRequest.Status);
            Assert.AreSame(first.Receipt, sameRequest.Receipt);
            BattleAttestationSubmitResult newRequestSameAttestation = ledger.Submit("req-2", a, ok);
            Assert.AreEqual(BattleAttestationSubmitStatus.AlreadyCommitted, newRequestSameAttestation.Status);
            Assert.AreEqual(first.Receipt.ReceiptId, newRequestSameAttestation.Receipt.ReceiptId);
            Assert.AreEqual(1, ledger.CommittedCount);
        }

        [Test]
        public void CompetingAttestation_ForTheSameAttempt_IsAConflict_FirstValidCommitWins()
        {
            var (t1, r1) = RunRecordedMatch(7007, 0, 20);
            var (t2, r2) = RunRecordedMatch(7008, 4, 24);
            BattleAttestation a1 = Attest(t1, r1, "attempt-shared");
            BattleAttestation a2 = Attest(t2, r2, "attempt-shared");
            Assert.AreNotEqual(a1.MatchResultHash + a1.ReplayTranscriptHash, a2.MatchResultHash + a2.ReplayTranscriptHash, "Setup: two different matches.");
            var ledger = new BattleAttestationLedger();
            BattleAttestationVerification v1 = VerifyFreshBound(a1, t1, r1);
            Assert.IsTrue(v1.IsValid, v1.Detail);
            Assert.AreEqual(BattleAttestationSubmitStatus.Accepted, ledger.Submit("req-a", a1, v1).Status);
            BattleAttestationVerification v2 = VerifyFreshBound(a2, t2, r2);
            Assert.IsTrue(v2.IsValid, "Setup: the second honest match must itself verify. " + v2.Detail);
            BattleAttestationSubmitResult second = ledger.Submit("req-b", a2, v2);
            Assert.AreEqual(BattleAttestationSubmitStatus.Conflict, second.Status);
            Assert.AreEqual(1, ledger.CommittedCount);
        }

        [Test]
        public void ReconnectRetry_AfterARejection_CommitsNothing_ThenAcceptsTheCorrectedRetry_AndReplaysTheReceipt()
        {
            var (t, r) = RunRecordedMatch(8008);
            BattleAttestation good = Attest(t, r);
            Cc10ExpectedBinding wrongBinding = new Cc10ExpectedBinding("mission-x", good.EncounterId, good.EncounterSeed.ToString(CultureInfo.InvariantCulture), good.DeckSnapshotHash, good.RulesetVersion);
            var ledger = new BattleAttestationLedger();

            BattleAttestationSubmitResult rejected = ledger.Submit("req-1", good, VerifyFresh(good, wrongBinding, t, r));
            Assert.AreEqual(BattleAttestationSubmitStatus.Rejected, rejected.Status);
            Assert.AreEqual(0, ledger.CommittedCount, "A rejected submission commits nothing.");

            // The client reconnects and submits under a fresh request id, this time against the real binding.
            BattleAttestationSubmitResult accepted = ledger.Submit("req-2", good, VerifyFreshBound(good, t, r));
            Assert.AreEqual(BattleAttestationSubmitStatus.Accepted, accepted.Status);

            // A later reconnect retries the ORIGINAL committed request id: it gets the original receipt back.
            BattleAttestationSubmitResult retry = ledger.Submit("req-2", good, VerifyFreshBound(good, t, r));
            Assert.AreEqual(BattleAttestationSubmitStatus.AlreadyCommitted, retry.Status);
            Assert.AreSame(accepted.Receipt, retry.Receipt);
            Assert.AreEqual(1, ledger.CommittedCount);
        }

        // ---------------- BE seam parity (27c7070f: CC10FrontierModule(IBattleAttestationVerifier)) ----------------

        [Test]
        public void SeamMapping_MirrorsBEsExactVerdictNames()
        {
            string[] beNames = { "Valid", "Invalid", "Unverified" };
            string[] mirrorNames = System.Enum.GetNames(typeof(Cc10SeamAttestationVerdict));
            CollectionAssert.AreEqual(beNames, mirrorNames, "The local mirror must use BE's own AttestationVerdict names, not invented ones.");
        }

        [Test]
        public void SeamVerify_ValidAttestation_MapsToBEsValid_MissionMaySettle()
        {
            var (t, r) = RunRecordedMatch(11001);
            BattleAttestation a = Attest(t, r);
            var store = new Dictionary<string, string> { [t.Hash()] = BattleReplayTranscriptSerializer.ToJson(t) };
            Cc10SeamAttestationVerdict v = Cc10AttestationSeamMapping.VerifyForSeam(
                a.ToCc10Dto(), BindingFor(a), key => store.TryGetValue(key, out string blob) ? blob : null, r, NewController(), Resolver);
            Assert.AreEqual(Cc10SeamAttestationVerdict.Valid, v, "Valid is the only verdict under which BE settles the mission/cargo.");
        }

        [Test]
        public void SeamVerify_TamperedAttestation_MapsToBEsInvalid_TheStrikeCase()
        {
            var (t, r) = RunRecordedMatch(11002);
            BattleAttestation a = Attest(t, r);
            var store = new Dictionary<string, string> { [t.Hash()] = BattleReplayTranscriptSerializer.ToJson(t) };
            // Wrong binding = exactly what CheckAttestationAsync's own "bound" predicate rejects before ever calling the verifier -
            // this proves the Invalid path this verifier owns (the replay/hash half) still reaches Invalid, matching BE's Strike() case.
            Cc10ExpectedBinding wrongSeed = new Cc10ExpectedBinding(a.MissionId, a.EncounterId, "not-the-real-seed", a.DeckSnapshotHash, a.RulesetVersion);
            Cc10SeamAttestationVerdict v = Cc10AttestationSeamMapping.VerifyForSeam(
                a.ToCc10Dto(), wrongSeed, key => store.TryGetValue(key, out string blob) ? blob : null, r, NewController(), Resolver);
            Assert.AreEqual(Cc10SeamAttestationVerdict.Invalid, v, "A tampered/mismatched attestation must map to BE's Invalid (persisted strike), never Valid.");
        }

        [Test]
        public void SeamVerify_MissingTranscript_MapsToBEsUnverified_RetryableNeverAStrike()
        {
            var (t, r) = RunRecordedMatch(11003);
            BattleAttestation a = Attest(t, r);
            Cc10SeamAttestationVerdict v = Cc10AttestationSeamMapping.VerifyForSeam(
                a.ToCc10Dto(), BindingFor(a), _ => null, r, NewController(), Resolver);
            Assert.AreEqual(Cc10SeamAttestationVerdict.Unverified, v,
                "A missing/unreachable transcript must map to BE's Unverified: fails closed, retryable, and (per CC10FrontierService.Missions.cs) never a strike.");
        }

        // ---------------- MatchResult unchanged ----------------

        [Test]
        public void MatchResult_ShapeIsUnchanged_AndTheRecorderDoesNotAlterTheOutcome()
        {
            string[] expected = { "EnemyHealthRemaining", "EnemyMaxHealth", "IsVictory", "OutcomeReason", "PlayerHealthRemaining", "PlayerMaxHealth", "TicksTaken" };
            string[] fields = typeof(MatchResult).GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => f.Name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(expected, fields, "MatchResult is frozen: attestation adds no field to it.");

            // Same seed, same recorded hands and actions, run WITHOUT the recorder: identical MatchResult.
            var (t, recordedResult) = RunRecordedMatch(9009);
            BattleController plain = NewController();
            MatchResult? plainResult = null;
            plain.OnMatchCompleted += r => plainResult = r;
            List<Card> pd = t.PlayerDeckIds.Select(id => Resolver(id)).ToList();
            List<Card> ed = t.EnemyDeckIds.Select(id => Resolver(id)).ToList();
            plain.StartMatch(pd, ed, Economy(), Economy(), 1, null, null, null, t.RngSeed);
            plain.DealFormationHand(plain.PlayerState);
            plain.DealFormationHand(plain.EnemyState);
            plain.PlayerState.Hand.Clear(); plain.PlayerState.Hand.AddRange(t.PlayerOpeningHandIds.Select(id => pd.First(c => c.Id == id)));
            plain.EnemyState.Hand.Clear(); plain.EnemyState.Hand.AddRange(t.EnemyOpeningHandIds.Select(id => ed.First(c => c.Id == id)));
            bool confirmed = false;
            foreach (BattleReplayAction a in t.Actions)
            {
                if (a.Kind != BattleReplayActionKind.PlayerPlayCard && a.Kind != BattleReplayActionKind.EnemyPlayCard && !confirmed) { plain.ConfirmFormation(); confirmed = true; }
                switch (a.Kind)
                {
                    case BattleReplayActionKind.PlayerPlayCard: plain.TryPlayCard(plain.PlayerState, plain.PlayerState.Hand.First(c => c.Id == a.CardId), a.Lane); break;
                    case BattleReplayActionKind.EnemyPlayCard: plain.TryPlayCard(plain.EnemyState, plain.EnemyState.Hand.First(c => c.Id == a.CardId), a.Lane); break;
                    case BattleReplayActionKind.CastSpell: plain.TryCastSpell(a.SpellIndex, a.Lane, out _); break;
                    case BattleReplayActionKind.Reinforce: plain.TryDeployReinforcement(plain.PlayerState.Hand.First(c => c.Id == a.CardId), a.Lane); break;
                    case BattleReplayActionKind.AdvanceTick: plain.AdvanceCombatTick(); break;
                }
            }
            Assert.IsTrue(plainResult.HasValue);
            Assert.AreEqual(BattleAttestationHasher.MatchResultHash(recordedResult), BattleAttestationHasher.MatchResultHash(plainResult.Value),
                "Recording must not change the match outcome.");
        }

        private static BattleReplayTranscript Clone(BattleReplayTranscript t)
        {
            var c = new BattleReplayTranscript
            {
                RngSeed = t.RngSeed,
                PlayerResourceCap = t.PlayerResourceCap, PlayerTurn1Resource = t.PlayerTurn1Resource, PlayerStartingAvatarHealth = t.PlayerStartingAvatarHealth,
                EnemyResourceCap = t.EnemyResourceCap, EnemyTurn1Resource = t.EnemyTurn1Resource, EnemyStartingAvatarHealth = t.EnemyStartingAvatarHealth,
                AvatarLevel = t.AvatarLevel, MirroredEnemySpells = t.MirroredEnemySpells,
                EquippedSpellIds = new List<string>(t.EquippedSpellIds),
                PlayerDeckIds = new List<string>(t.PlayerDeckIds), EnemyDeckIds = new List<string>(t.EnemyDeckIds),
                PlayerOpeningHandIds = new List<string>(t.PlayerOpeningHandIds), EnemyOpeningHandIds = new List<string>(t.EnemyOpeningHandIds),
            };
            c.Actions.AddRange(t.Actions);
            return c;
        }
    }
}
