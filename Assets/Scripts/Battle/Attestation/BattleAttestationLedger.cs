using System.Collections.Generic;

namespace MyriadOfDragons.Battle
{
    public enum BattleAttestationSubmitStatus
    {
        /// <summary>Verified and committed; a receipt was issued.</summary>
        Accepted,
        /// <summary>The same request (or an identical attestation) was already committed; the ORIGINAL receipt is returned.</summary>
        AlreadyCommitted,
        /// <summary>A different attestation for the same mission/encounter/attempt is already committed (first valid commit wins).</summary>
        Conflict,
        /// <summary>The attestation failed verification; nothing was committed, so a corrected retry is still possible.</summary>
        Rejected,
    }

    public sealed class BattleAttestationReceipt
    {
        public readonly string ReceiptId;
        public readonly string RequestId;
        public readonly string MissionId, EncounterId, BattleAttemptId;
        /// <summary>What made this attestation unique - the two hashes plus outcome, since BE's wire contract carries no
        /// single envelope hash (see BattleAttestation.ToCc10Dto's own comment).</summary>
        public readonly string Fingerprint;
        public readonly Cc10BattleOutcome Outcome;

        public BattleAttestationReceipt(string receiptId, string requestId, BattleAttestation a)
        {
            ReceiptId = receiptId;
            RequestId = requestId;
            MissionId = a.MissionId;
            EncounterId = a.EncounterId;
            BattleAttemptId = a.BattleAttemptId;
            Fingerprint = Fingerprint_(a);
            Outcome = a.Outcome == BattleAttestationOutcome.Victory ? Cc10BattleOutcome.Victory : Cc10BattleOutcome.Loss;
        }

        internal static string Fingerprint_(BattleAttestation a) => a.MatchResultHash + "\u001f" + a.ReplayTranscriptHash + "\u001f" + a.Outcome;
    }

    public readonly struct BattleAttestationSubmitResult
    {
        public readonly BattleAttestationSubmitStatus Status;
        public readonly BattleAttestationReceipt Receipt;
        public readonly BattleAttestationVerification Verification;

        public BattleAttestationSubmitResult(BattleAttestationSubmitStatus status, BattleAttestationReceipt receipt, BattleAttestationVerification verification)
        {
            Status = status;
            Receipt = receipt;
            Verification = verification;
        }
    }

    /// <summary>
    /// The idempotent commit for an ALREADY-VERIFIED attestation (BattleAttestationVerification.IsValid). Receipts are
    /// unique per (mission, encounter, attempt); a request id retried after a reconnect returns the original receipt
    /// rather than committing twice; a different attestation for an attempt that is already committed is a Conflict.
    /// This is a same-process test double, not the production ledger: BE's real request/receipt store is
    /// CC10FrontierState/CC10Frontier.Store (commit 3c4e5816's CC10FrontierService), which this class does not
    /// reimplement - it exists only so the Battle-owned verifier's contract (idempotency + conflict rules) can be
    /// exercised without that server project.
    /// </summary>
    public sealed class BattleAttestationLedger
    {
        private readonly Dictionary<string, BattleAttestationReceipt> _byAttempt = new Dictionary<string, BattleAttestationReceipt>();
        private readonly Dictionary<string, BattleAttestationReceipt> _byRequest = new Dictionary<string, BattleAttestationReceipt>();
        private int _next = 1;

        public int CommittedCount => _byAttempt.Count;

        private static string AttemptKey(BattleAttestation a) => a.MissionId + "\u001f" + a.EncounterId + "\u001f" + a.BattleAttemptId;

        /// <summary>Commits an attestation the caller has ALREADY verified (verification). A non-valid verification commits nothing.</summary>
        public BattleAttestationSubmitResult Submit(string requestId, BattleAttestation attestation, BattleAttestationVerification verification)
        {
            if (string.IsNullOrWhiteSpace(requestId) || attestation == null)
                return new BattleAttestationSubmitResult(BattleAttestationSubmitStatus.Rejected, null,
                    new BattleAttestationVerification(BattleAttestationVerdict.Invalid, "missing request id or attestation"));

            // Reconnect retry: the original request id always replays the original receipt, whatever changed since.
            if (_byRequest.TryGetValue(requestId, out BattleAttestationReceipt sameRequest))
                return new BattleAttestationSubmitResult(BattleAttestationSubmitStatus.AlreadyCommitted, sameRequest, new BattleAttestationVerification(BattleAttestationVerdict.Valid));

            if (!verification.IsValid)
                return new BattleAttestationSubmitResult(BattleAttestationSubmitStatus.Rejected, null, verification);

            string key = AttemptKey(attestation);
            if (_byAttempt.TryGetValue(key, out BattleAttestationReceipt existing))
            {
                bool identical = existing.Fingerprint == BattleAttestationReceipt.Fingerprint_(attestation);
                if (identical) _byRequest[requestId] = existing; // duplicate under a new request id: same receipt
                return new BattleAttestationSubmitResult(identical ? BattleAttestationSubmitStatus.AlreadyCommitted : BattleAttestationSubmitStatus.Conflict,
                    existing, new BattleAttestationVerification(BattleAttestationVerdict.Valid));
            }

            var receipt = new BattleAttestationReceipt("battle-att-" + (_next++), requestId, attestation);
            _byAttempt[key] = receipt;
            _byRequest[requestId] = receipt;
            return new BattleAttestationSubmitResult(BattleAttestationSubmitStatus.Accepted, receipt, verification);
        }
    }
}
