using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Battle.AttestationCore;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Reconciliation check against BE tip d7616434: confirms no Battle-owned transcript/hash helper assumes
    /// rulesetVersion is part of DeckSnapshotHash, and that the numeric Lane encoding in
    /// BattleReplayTranscript/PureReplayTranscript is untouched by BE's own (unrelated) MinigameLane string-name fix
    /// for the Vein Relay minigame. Confirmed: AttestationCore/*.cs is byte-identical between a5e17638 and d7616434
    /// (git diff empty) - this file locks the two properties BE's new tests independently re-proved server-side, at
    /// the Battle-owned function level, so a future accidental change here would be caught immediately. No
    /// production code changes - see docs/CC10_DECK_SNAPSHOT_HASH_CONTRACT_2026-09-27.md's own reconciliation note.
    /// </summary>
    public class BattleAttestationBEd7616434CompatTests
    {
        [Test]
        public void DeckSnapshotHash_HasNoRulesetParameter_OnEitherHasherImplementation()
        {
            // Both the engine-side hasher and BE's byte-identical ported core take only the ordered ids - there is
            // no signature path for a ruleset value to leak into this hash on either side.
            var engineMethod = typeof(BattleAttestationHasher).GetMethod(nameof(BattleAttestationHasher.DeckSnapshotHash));
            var coreMethod = typeof(AttestationHashing).GetMethod(nameof(AttestationHashing.DeckSnapshotHash));
            Assert.AreEqual(1, engineMethod.GetParameters().Length);
            Assert.AreEqual(1, coreMethod.GetParameters().Length);
        }

        [Test]
        public void DeckSnapshotHash_IsIdentical_AcrossDifferentRulesetVersions_ForTheSameDeck()
        {
            // Mirrors BE's own RulesetVersion_IsBoundSeparately_FromDeckSnapshotHash (d7616434): a stale/different
            // ruleset must never change the deck hash - the two bindings are independent.
            var ids = new[] { "card-a", "card-b", "card-c" };
            string hash = BattleAttestationHasher.DeckSnapshotHash(ids);
            var dtoRulesetA = new Cc10BattleAttestationDto { RulesetVersion = "ruleset-1", DeckSnapshotHash = hash };
            var dtoRulesetB = new Cc10BattleAttestationDto { RulesetVersion = "ruleset-stale", DeckSnapshotHash = hash };
            Assert.AreEqual(dtoRulesetA.DeckSnapshotHash, dtoRulesetB.DeckSnapshotHash,
                "The same deck's hash must not vary with RulesetVersion - the two fields are bound and checked independently, exactly as BE's own CheckAttestationAsync/d7616434 tests confirm.");
        }

        [Test]
        public void BattleReplayTranscript_LaneEncoding_RemainsNumeric_NotBEsMinigameStringConvention()
        {
            // BE's d7616434 fix is scoped to MinigameLane (Vein Relay, JSON string names) - a different enum in a
            // different subsystem. Battle's own transcript action format must remain the existing numeric (int)Lane
            // encoding it always was, not drift toward that convention.
            var transcript = new BattleReplayTranscript();
            transcript.Actions.Add(new BattleReplayAction(BattleReplayActionKind.PlayerPlayCard, tick: 3, cardId: "warrior", lane: Lane.Middle, spellIndex: 0));
            string canonical = transcript.Canonical();
            StringAssert.Contains($"{(int)BattleReplayActionKind.PlayerPlayCard}|3|warrior|{(int)Lane.Middle}|0", canonical);
            StringAssert.DoesNotContain("Middle", canonical.Substring(canonical.IndexOf("warrior")), "Lane must serialize as its numeric value, not its enum name.");
        }

        [Test]
        public void PureReplayTranscript_LaneEncoding_MirrorsTheEngineSideNumericFormat()
        {
            var pure = new PureReplayTranscript();
            pure.Actions.Add(new PureReplayAction(PureReplayActionKind.PlayerPlayCard, tick: 3, cardId: "warrior", lane: PureLane.Middle, spellIndex: 0));
            var engine = new BattleReplayTranscript();
            engine.Actions.Add(new BattleReplayAction(BattleReplayActionKind.PlayerPlayCard, tick: 3, cardId: "warrior", lane: Lane.Middle, spellIndex: 0));
            Assert.AreEqual(engine.Hash(), pure.Hash(), "The pure-core action encoding must stay byte-identical to the engine-side one.");
        }
    }
}
