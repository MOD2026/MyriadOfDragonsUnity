using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Cards;

namespace MyriadOfDragons.Battle
{
    /// <summary>
    /// THE canonical wiring point for CC10 mission assignment/attestation, per
    /// docs/CC10_DECK_SNAPSHOT_HASH_CONTRACT_2026-09-27.md (checked against BE commit a5e17638): whatever assigns a
    /// CC10 mission (AssignMissionRequest.DeckSnapshotHash) must compute it by calling
    /// <see cref="ForConfirmedDeck"/> with the player's CONFIRMED deck at that moment - the same deck argument order
    /// that will later be passed to StartMatch/BattleTranscriptRecorder - never from PlayerBattleState's own
    /// (unseeded, internally shuffled) draw pile, and never from whatever remains in hand once the match ends.
    ///
    /// This is the single source of truth both call sites (mission assignment, before combat; and the finished
    /// attestation, via BattleAttestation.Create -> BattleReplayTranscript.PlayerDeckIds) must agree on -
    /// MatchesTranscript proves they do for a given recorded match.
    /// </summary>
    public static class BattleAttestationDeckSnapshot
    {
        /// <summary>The hash to submit at CC10 mission assignment time, from the player's confirmed deck (in its
        /// confirmed order, e.g. PlayerProfile.activeDeckCardIds resolved to Card objects) - BEFORE StartMatch runs
        /// and BEFORE PlayerBattleState shuffles its own draw pile.</summary>
        public static string ForConfirmedDeck(IReadOnlyList<Card> confirmedDeck) =>
            ForConfirmedDeckIds((confirmedDeck ?? Array.Empty<Card>()).Select(c => c.Id).ToList());

        /// <summary>Same as ForConfirmedDeck, for a caller that already holds the confirmed deck as ids (e.g. a saved
        /// PlayerProfile.activeDeckCardIds list) rather than resolved Card objects.</summary>
        public static string ForConfirmedDeckIds(IReadOnlyList<string> confirmedDeckIds) =>
            BattleAttestationHasher.DeckSnapshotHash(confirmedDeckIds ?? Array.Empty<string>());

        /// <summary>True only if an assignment-time hash (from ForConfirmedDeck/ForConfirmedDeckIds, computed before
        /// the match started) equals the hash the FINISHED attestation actually carries for this transcript
        /// (BattleReplayTranscript.PlayerDeckIds, exactly what BattleAttestation.Create hashes). A mismatch means the
        /// deck that was assigned is not the deck that was actually played - either a genuine substitution, or a
        /// caller wiring error (e.g. hashing the shuffled draw pile or the post-battle hand instead of the confirmed
        /// deck argument).</summary>
        public static bool MatchesTranscript(string assignmentTimeDeckSnapshotHash, BattleReplayTranscript transcript) =>
            transcript != null
            && string.Equals(assignmentTimeDeckSnapshotHash, BattleAttestationHasher.DeckSnapshotHash(transcript.PlayerDeckIds), StringComparison.Ordinal);
    }
}
