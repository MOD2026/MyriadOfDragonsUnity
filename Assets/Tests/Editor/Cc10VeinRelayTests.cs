using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MyriadOfDragons.Frontier;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>Vein Relay, the sole approved beta minigame (CC10_BETA_MINIGAME_MECHANICS_SUPERSEDING_2026-09-27.md).
    /// Pure logic only - three-lane vocabulary, 12-round transcript recording, and the deterministic transcript hash
    /// verified field-by-field and byte-for-byte against BE's own real, published contract (latest tip d7616434).
    /// None of this ever derives a target lane, decides correctness, or computes an authoritative score - that
    /// absence is itself the thing under test throughout, and the real submit payload has no field for either.</summary>
    public class Cc10VeinRelayTests
    {
        /// <summary>Test-only cross-check helper, not part of the real contract (WH's authoritative
        /// CC10_FRONTIER_CONTRACT_EXPORT_2026-09-27/Cc10Contracts.cs carries no such method) - BE:
        /// public enum MinigameLane { Front = 0, Middle = 1, Back = 2 }. Used only for the
        /// TargetLaneFor oracle cross-check below; the real submit payload and transcript hash both
        /// use the lane's string name, never this int.</summary>
        private static int ToWireInt(string lane)
        {
            if (lane == Cc10MinigameLane.Front) return 0;
            if (lane == Cc10MinigameLane.Middle) return 1;
            if (lane == Cc10MinigameLane.Back) return 2;
            return -1;
        }

        [Test]
        public void Lanes_AreExactlyTheApprovedThreeLaneVocabulary()
        {
            CollectionAssert.AreEqual(new[] { "Front", "Middle", "Back" }, Cc10VeinRelaySession.Lanes);
            Assert.IsTrue(Cc10VeinRelaySession.IsKnownLane("Front"));
            Assert.IsTrue(Cc10VeinRelaySession.IsKnownLane("Middle"));
            Assert.IsTrue(Cc10VeinRelaySession.IsKnownLane("Back"));
            Assert.IsFalse(Cc10VeinRelaySession.IsKnownLane("Left"));
            Assert.IsFalse(Cc10VeinRelaySession.IsKnownLane(null));
        }

        [Test]
        public void LaneWireInts_MatchBEsOwnMinigameLaneEnum_FrontZero_MiddleOne_BackTwo()
        {
            // BE: public enum MinigameLane { Front = 0, Middle = 1, Back = 2 } - used only for the
            // TargetLaneFor oracle cross-check below; the real submit payload and transcript hash
            // both use the lane's string name, never this int.
            Assert.AreEqual(0, ToWireInt("Front"));
            Assert.AreEqual(1, ToWireInt("Middle"));
            Assert.AreEqual(2, ToWireInt("Back"));
            Assert.AreEqual(-1, ToWireInt("Sideways"));
        }

        [Test]
        public void ApprovedConstants_MatchThePacket()
        {
            Assert.AreEqual(12, Cc10VeinRelaySession.RoundCount);
            Assert.AreEqual(9, Cc10VeinRelaySession.SuccessThreshold);
            Assert.AreEqual(30f, Cc10VeinRelaySession.SessionDurationSeconds);
            Assert.AreEqual(600f, Cc10VeinRelaySession.RetryCooldownSeconds);
            Assert.AreEqual(30, Cc10Rules.MinigameSessionSeconds);
            Assert.AreEqual(12, Cc10Rules.MinigameRounds);
            Assert.AreEqual(9, Cc10Rules.MinigameSuccessThreshold);
            Assert.AreEqual(100, Cc10Rules.MinigamePointsPerCorrect);
            Assert.AreEqual(1_200, Cc10Rules.MinigameMaxScore);
        }

        [Test]
        public void SelectLane_RecordsRealInputInOrder_RoundIndexIsPositional()
        {
            var s = new Cc10VeinRelaySession("sess1", "seed1", "rv1");
            Assert.IsFalse(s.IsComplete);
            Assert.IsTrue(s.SelectLane("Front", 100));
            Assert.IsTrue(s.SelectLane("Back", 250));
            Assert.AreEqual(2, s.CurrentRound);
            Assert.AreEqual(0, s.Actions[0].RoundIndex);
            Assert.AreEqual("Front", s.Actions[0].SelectedLane);
            Assert.AreEqual(100, s.Actions[0].ClientTick);
            Assert.AreEqual(1, s.Actions[1].RoundIndex);
            Assert.AreEqual("Back", s.Actions[1].SelectedLane);
        }

        [Test]
        public void SelectLane_RejectsAnUnknownLane_WithoutAdvancingTheRound()
        {
            var s = new Cc10VeinRelaySession("sess1", "seed1", "rv1");
            Assert.IsFalse(s.SelectLane("Sideways", 0));
            Assert.AreEqual(0, s.CurrentRound);
            Assert.AreEqual(0, s.Actions.Count);
        }

        [Test]
        public void SelectLane_StopsAcceptingInputOnceAllTwelveRoundsAreRecorded_StrictOrderZeroToEleven()
        {
            var s = new Cc10VeinRelaySession("sess1", "seed1", "rv1");
            for (int i = 0; i < 12; i++)
            {
                Assert.IsTrue(s.SelectLane("Front", i));
                Assert.AreEqual(i, s.Actions[i].RoundIndex, "Strict round order 0-11 - there is no API to insert out of order.");
            }
            Assert.IsTrue(s.IsComplete);
            Assert.IsFalse(s.SelectLane("Front", 999), "A 13th input must never be accepted.");
            Assert.AreEqual(12, s.CurrentRound);
        }

        // ---- BE d7616434's exact canonical transcript hash: "sessionId|seed" then
        // "|roundIndex:LaneName:clientTick" per action - no rulesetVersion, lane by name. ----

        [Test]
        public void TranscriptHash_MatchesBEsOwnCanonicalForm_Byte_For_Byte()
        {
            var s = new Cc10VeinRelaySession("sess1", "seedZ", "rv1");
            s.SelectLane("Front", 10);
            s.SelectLane("Back", 20);
            string canonical = "sess1|seedZ|0:Front:10|1:Back:20";
            Assert.AreEqual(Sha256Hex(canonical), s.ComputeTranscriptHash());
        }

        /// <summary>MS urgent finding (a962e536, pinned at GUI bcc072d4): the GUI hash at that commit
        /// still built "sessionId|rulesetVersion|seed|round,laneInt,tick;..." (BE 6e93d10d's now-
        /// superseded format) while BE's real current CanonicalTranscriptHash (d7616434) is
        /// "sessionId|seed|round:LaneName:tick|...". A concrete, full 12/12 BE vector, computed
        /// independently here (never by calling production code), proving the GUI hash equals BE's
        /// expected hash byte-for-byte, and that the obsolete format genuinely disagrees.</summary>
        [Test]
        public void TranscriptHash_TwelveRoundBEVector_MatchesExactly_AndTheObsoleteFormatDisagrees()
        {
            const string sessionId = "sess-be-vector-12";
            const string seed = "titan-vein-seed-42";
            const string rulesetVersion = "rv1";
            string[] lanes = { "Front", "Middle", "Back", "Back", "Front", "Middle", "Middle", "Back", "Front", "Front", "Middle", "Back" };
            long[] ticks = { 0, 812, 1600, 2431, 3199, 4020, 4855, 5602, 6390, 7211, 8003, 8790 };

            var s = new Cc10VeinRelaySession(sessionId, seed, rulesetVersion);
            for (int i = 0; i < 12; i++) Assert.IsTrue(s.SelectLane(lanes[i], ticks[i]));
            Assert.IsTrue(s.IsComplete);

            // BE's real CanonicalTranscriptHash(sessionId, seed, actions), reproduced independently:
            // "sessionId|seed" then "|roundIndex:LaneName:clientTick" per action, in order.
            var be = new StringBuilder();
            be.Append(sessionId).Append('|').Append(seed);
            for (int i = 0; i < 12; i++) be.Append('|').Append(i).Append(':').Append(lanes[i]).Append(':').Append(ticks[i]);
            string beExpectedHash = Sha256Hex(be.ToString());

            Assert.AreEqual(beExpectedHash, s.ComputeTranscriptHash(), "The GUI hash must equal BE's real expected hash for this exact 12-action stream.");

            // The obsolete GUI format found at bcc072d4 ("sessionId|rulesetVersion|seed" then
            // "|roundIndex,laneInt,clientTick" joined with ';'), for the SAME stream, built
            // independently here - must disagree, proving BE would genuinely reject it.
            var obsolete = new StringBuilder();
            obsolete.Append(sessionId).Append('|').Append(rulesetVersion).Append('|').Append(seed).Append('|');
            obsolete.Append(string.Join(";", System.Linq.Enumerable.Range(0, 12)
                .Select(i => i + "," + ToWireInt(lanes[i]) + "," + ticks[i])));
            string obsoleteHash = Sha256Hex(obsolete.ToString());

            Assert.AreNotEqual(beExpectedHash, obsoleteHash, "The obsolete pre-d7616434 format must disagree with BE's real expected hash.");
            Assert.AreNotEqual(obsoleteHash, s.ComputeTranscriptHash(), "The current GUI implementation must NOT reproduce the obsolete format.");
        }

        [Test]
        public void TranscriptHash_IsDeterministic_ForTheIdenticalRealTranscript()
        {
            var a = new Cc10VeinRelaySession("sess1", "seedZ", "rv1");
            var b = new Cc10VeinRelaySession("sess1", "seedZ", "rv1");
            string[] lanes = { "Front", "Middle", "Back", "Front", "Middle", "Back", "Front", "Middle", "Back", "Front", "Middle", "Back" };
            for (int i = 0; i < 12; i++) { a.SelectLane(lanes[i], i * 10); b.SelectLane(lanes[i], i * 10); }
            string hashA = a.ComputeTranscriptHash();
            string hashB = b.ComputeTranscriptHash();
            Assert.AreEqual(hashA, hashB, "Same session id, seed, and ordered actions must hash identically - two identical replays (packet §7.1).");
            Assert.AreEqual(64, hashA.Length);
            StringAssert.IsMatch("^[0-9a-f]{64}$", hashA);
        }

        [Test]
        public void TranscriptHash_ChangesWithAnyRealDifference_SessionSeedOrOrder_NeverWithRulesetVersion()
        {
            var baseline = new Cc10VeinRelaySession("sess1", "seed1", "rv1");
            baseline.SelectLane("Front", 1); baseline.SelectLane("Middle", 2); baseline.SelectLane("Back", 3);
            string baselineHash = baseline.ComputeTranscriptHash();

            var differentSession = new Cc10VeinRelaySession("sess2", "seed1", "rv1");
            differentSession.SelectLane("Front", 1); differentSession.SelectLane("Middle", 2); differentSession.SelectLane("Back", 3);
            Assert.AreNotEqual(baselineHash, differentSession.ComputeTranscriptHash(), "A changed session id must change the hash.");

            var differentSeed = new Cc10VeinRelaySession("sess1", "seed2", "rv1");
            differentSeed.SelectLane("Front", 1); differentSeed.SelectLane("Middle", 2); differentSeed.SelectLane("Back", 3);
            Assert.AreNotEqual(baselineHash, differentSeed.ComputeTranscriptHash(), "A changed seed must change the hash.");

            var differentOrder = new Cc10VeinRelaySession("sess1", "seed1", "rv1");
            differentOrder.SelectLane("Back", 1); differentOrder.SelectLane("Middle", 2); differentOrder.SelectLane("Front", 3);
            Assert.AreNotEqual(baselineHash, differentOrder.ComputeTranscriptHash(), "A changed action order must change the hash (out-of-order tampering must be detectable).");

            // BE d7616434 deliberately excludes rulesetVersion from the hash (it's independently
            // server-bound per session, never a client-supplied value the hash needs to protect).
            var differentRuleset = new Cc10VeinRelaySession("sess1", "seed1", "rv2");
            differentRuleset.SelectLane("Front", 1); differentRuleset.SelectLane("Middle", 2); differentRuleset.SelectLane("Back", 3);
            Assert.AreEqual(baselineHash, differentRuleset.ComputeTranscriptHash(), "rulesetVersion must NOT affect the transcript hash.");
        }

        [Test]
        public void TranscriptHash_AlteredLaneOrTick_IsDetectablyDifferent_ServerWouldRejectIt()
        {
            // The client cannot itself reject a tampered stream (BE alone verifies), but it can and
            // must produce a genuinely different hash for genuinely different input - that is what
            // lets BE's own recomputation catch a changed lane, tick, or an already-changed hash.
            var real = new Cc10VeinRelaySession("sess1", "seedX", "rv1");
            for (int i = 0; i < 12; i++) real.SelectLane(Cc10VeinRelaySession.Lanes[i % 3], i * 100);
            string realHash = real.ComputeTranscriptHash();

            var alteredLane = new Cc10VeinRelaySession("sess1", "seedX", "rv1");
            for (int i = 0; i < 12; i++) alteredLane.SelectLane(i == 5 ? "Front" : Cc10VeinRelaySession.Lanes[i % 3], i * 100);
            Assert.AreNotEqual(realHash, alteredLane.ComputeTranscriptHash(), "A single altered lane selection must change the hash.");

            var alteredTick = new Cc10VeinRelaySession("sess1", "seedX", "rv1");
            for (int i = 0; i < 12; i++) alteredTick.SelectLane(Cc10VeinRelaySession.Lanes[i % 3], i == 5 ? 999_999L : i * 100);
            Assert.AreNotEqual(realHash, alteredTick.ComputeTranscriptHash(), "A single altered clientTick must change the hash.");
        }

        [Test]
        public void BuildSubmitPayload_MatchesTheRealWireShapeExactly_SessionIdActionsTranscriptHashOnly()
        {
            // Verified field-by-field against BE's real MinigameSubmitRequest: SessionId,
            // Actions (List<MinigameActionDto{RoundIndex,SelectedLane,ClientTick}>), TranscriptHash.
            // No score field exists on the real request - it must never be sent, and rulesetVersion
            // is never submitted either (display-only, read from the session DTO).
            var s = new Cc10VeinRelaySession("sess1", "seedQ", "rv1");
            s.SelectLane("Front", 10);
            s.SelectLane("Middle", 20);
            Dictionary<string, object> payload = s.BuildSubmitPayload();

            CollectionAssert.AreEquivalent(new[] { "sessionId", "actions", "transcriptHash" }, payload.Keys);
            Assert.AreEqual("sess1", payload["sessionId"]);
            var actions = (List<object>)payload["actions"];
            Assert.AreEqual(2, actions.Count);
            var first = (Dictionary<string, object>)actions[0];
            CollectionAssert.AreEquivalent(new[] { "roundIndex", "selectedLane", "clientTick" }, first.Keys);
            Assert.AreEqual(0, first["roundIndex"]);
            Assert.AreEqual("Front", first["selectedLane"]);
            Assert.AreEqual(10L, first["clientTick"]);
            Assert.AreEqual(s.ComputeTranscriptHash(), payload["transcriptHash"]);
        }

        [Test]
        public void BuildSubmitPayload_NeverContainsAScoreVerdictOrRulesetVersion()
        {
            // The things this class must never produce: a claimed score, a claim about whether the
            // session succeeded (both belong to BE alone - packet §2, Verified state), or
            // rulesetVersion (display-only, never part of the wire submission).
            var s = new Cc10VeinRelaySession("sess1", "seedQ", "rv1");
            for (int i = 0; i < 12; i++) s.SelectLane(Cc10VeinRelaySession.Lanes[i % 3], i);
            Dictionary<string, object> payload = s.BuildSubmitPayload();
            var keys = payload.Keys.ToList();
            foreach (string forbidden in new[] { "score", "success", "verified", "correctSelections", "proofHash", "verdict", "rulesetVersion" })
                CollectionAssert.DoesNotContain(keys, forbidden);
        }

        // ---- TargetLaneFor oracle cross-check (BE d7616434: full 32-byte HMAC-SHA256, Horner mod 3) ----
        // This client never derives target lanes itself - these are cross-checks only, proving the
        // GUI-side reasoning about what BE decides matches BE's own real algorithm, never wiring it
        // into production behavior.

        private enum OracleLane { Front, Middle, Back }

        /// <summary>Byte-for-byte reimplementation of BE's real, current TargetLaneFor (d7616434):
        /// the FULL 32-byte HMAC digest reduced mod 3 via Horner's method - not a truncated 8-byte
        /// prefix (the earlier, now-superseded pass's incorrect guess).</summary>
        private static OracleLane TargetLaneFor_FullHornerOracle(string seed, string rulesetVersion, string sessionId, int round)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(seed));
            byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(rulesetVersion + sessionId + round));
            int mod = 0;
            foreach (byte b in hash) mod = (mod * 256 + b) % 3;
            return (OracleLane)mod;
        }

        /// <summary>The superseded 8-byte-prefix big-endian formula the prior pass wrongly implemented
        /// as its own understanding of the packet - kept here only to prove it now diverges from BE's
        /// real algorithm for at least one real seed, confirming this pass's correction actually matters.</summary>
        private static OracleLane TargetLaneFor_Superseded8BytePrefixOracle(string seed, string rulesetVersion, string sessionId, int round)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(seed));
            byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(rulesetVersion + sessionId + round.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            ulong value = 0;
            for (int i = 0; i < 8; i++) value = (value << 8) | hash[i];
            return (OracleLane)(int)(value % 3);
        }

        [Test]
        public void TargetLaneOracle_FullHornerReduction_IsDeterministic_AcrossThreeRealSeedCombinations()
        {
            (string seed, string ruleset, string sessionId)[] combos =
            {
                ("seedAlpha", "rv1", "sessA"),
                ("seedBeta-2026", "rv2026.1", "sess-central-realm-7"),
                ("titan-vein-seed", "rv1", "sessZ"),
            };
            foreach (var (seed, ruleset, sessionId) in combos)
            {
                var first = new OracleLane[12];
                var second = new OracleLane[12];
                for (int i = 0; i < 12; i++)
                {
                    first[i] = TargetLaneFor_FullHornerOracle(seed, ruleset, sessionId, i);
                    second[i] = TargetLaneFor_FullHornerOracle(seed, ruleset, sessionId, i);
                }
                CollectionAssert.AreEqual(first, second, seed + "/" + sessionId + ": identical inputs must reproduce the identical target sequence.");
            }
        }

        [Test]
        public void TargetLaneOracle_FullHornerReduction_DivergesFromTheSupersededEightByteFormula_ForARealSeed()
        {
            // Proves the correction actually matters: find a real (seed, ruleset, sessionId, round)
            // where the full-32-byte Horner reduction and the superseded 8-byte-prefix formula
            // disagree - confirming this pass is not a no-op relative to the earlier, wrong pass.
            bool foundDivergence = false;
            foreach (string seed in new[] { "seedAlpha", "seedBeta-2026", "titan-vein-seed", "s1", "s2", "s3", "s4", "s5" })
            {
                for (int round = 0; round < 12 && !foundDivergence; round++)
                {
                    OracleLane full = TargetLaneFor_FullHornerOracle(seed, "rv1", "sessDivergeCheck", round);
                    OracleLane truncated = TargetLaneFor_Superseded8BytePrefixOracle(seed, "rv1", "sessDivergeCheck", round);
                    if (full != truncated) foundDivergence = true;
                }
                if (foundDivergence) break;
            }
            Assert.IsTrue(foundDivergence, "At least one real seed must exist where the two formulas disagree, or the correction would be meaningless.");
        }

        [Test]
        public void ValidNineOfTwelveSubmission_Works_ClientNeverComputesTheVerdictItself()
        {
            // Build a real 12-action stream where the oracle (BE's own real algorithm) says exactly
            // 9 are correct and 3 are deliberately wrong - proving a genuinely valid 9/12 stream
            // round-trips through this client's real payload/hash pipeline untouched, while the
            // client itself never computes or asserts the 9/12 verdict (BuildSubmitPayload_
            // NeverContainsAScoreVerdictOrRulesetVersion above already locks that down structurally).
            const string seed = "seedNine"; const string ruleset = "rv1"; const string sessionId = "sess-nine";
            var session = new Cc10VeinRelaySession(sessionId, seed, ruleset);
            int correct = 0;
            for (int round = 0; round < 12; round++)
            {
                OracleLane target = TargetLaneFor_FullHornerOracle(seed, ruleset, sessionId, round);
                bool shouldBeCorrect = correct < 9;
                OracleLane chosen = shouldBeCorrect ? target : (OracleLane)(((int)target + 1) % 3);
                if (shouldBeCorrect) correct++;
                session.SelectLane(chosen.ToString(), round * 50L);
            }
            Assert.AreEqual(9, correct, "Setup: exactly 9 of 12 selections match the oracle's own target.");
            Assert.IsTrue(session.IsComplete);

            Dictionary<string, object> payload = session.BuildSubmitPayload();
            var actions = (List<object>)payload["actions"];
            Assert.AreEqual(12, actions.Count);
            Assert.AreEqual(payload["transcriptHash"], session.ComputeTranscriptHash(), "The submitted hash is the real hash of the real stream - nothing else.");
        }

        private static string Sha256Hex(string s)
        {
            using var sha = SHA256.Create();
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
            return string.Concat(bytes.Select(b => b.ToString("x2")));
        }
    }
}
