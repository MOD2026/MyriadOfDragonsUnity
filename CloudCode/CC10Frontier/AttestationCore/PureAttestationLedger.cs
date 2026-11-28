using System.Collections.Generic;

namespace MyriadOfDragons.Battle.AttestationCore
{
    public enum AttestationSubmitStatus
    {
        Accepted,
        AlreadyCommitted,
        Conflict,
        Rejected,
    }

    public sealed class AttestationReceipt
    {
        public readonly string ReceiptId;
        public readonly string RequestId;
        public readonly string MissionId, EncounterId, BattleAttemptId;
        public readonly string Fingerprint;
        public readonly PureBattleOutcome Outcome;

        public AttestationReceipt(string receiptId, string requestId, PureBattleAttestationDto dto)
        {
            ReceiptId = receiptId;
            RequestId = requestId;
            MissionId = dto.MissionId;
            EncounterId = dto.EncounterId;
            BattleAttemptId = dto.BattleAttemptId;
            Fingerprint = Fingerprint_(dto);
            Outcome = dto.Outcome;
        }

        internal static string Fingerprint_(PureBattleAttestationDto dto) => dto.MatchResultHash + "\u001f" + dto.ReplayTranscriptHash + "\u001f" + dto.Outcome;
    }

    public readonly struct AttestationSubmitResult
    {
        public readonly AttestationSubmitStatus Status;
        public readonly AttestationReceipt Receipt;
        public readonly AttestationVerification Verification;

        public AttestationSubmitResult(AttestationSubmitStatus status, AttestationReceipt receipt, AttestationVerification verification)
        {
            Status = status;
            Receipt = receipt;
            Verification = verification;
        }
    }

    /// <summary>
    /// Engine-independent idempotent commit for an ALREADY-VERIFIED attestation (AttestationVerification.IsValid).
    /// Same contract as the Unity-side BattleAttestationLedger, expressed purely so BE's real request-ledger
    /// (CC10FrontierState) can be reasoned about and tested without any Unity dependency: a retried request id always
    /// replays the original receipt; an identical attestation under a new request id returns the same receipt; a
    /// different attestation for an already-committed attempt is a Conflict. This is a test double, not the
    /// production ledger - it grants no reward and mutates no CC10 state of its own.
    /// </summary>
    public sealed class PureAttestationLedger
    {
        private readonly Dictionary<string, AttestationReceipt> _byAttempt = new Dictionary<string, AttestationReceipt>();
        private readonly Dictionary<string, AttestationReceipt> _byRequest = new Dictionary<string, AttestationReceipt>();
        private int _next = 1;

        public int CommittedCount => _byAttempt.Count;

        private static string AttemptKey(PureBattleAttestationDto dto) => dto.MissionId + "\u001f" + dto.EncounterId + "\u001f" + dto.BattleAttemptId;

        public AttestationSubmitResult Submit(string requestId, PureBattleAttestationDto dto, AttestationVerification verification)
        {
            if (string.IsNullOrEmpty(requestId) || dto == null)
                return new AttestationSubmitResult(AttestationSubmitStatus.Rejected, null,
                    new AttestationVerification(PureAttestationVerdict.Invalid, "missing request id or attestation"));

            if (_byRequest.TryGetValue(requestId, out AttestationReceipt sameRequest))
                return new AttestationSubmitResult(AttestationSubmitStatus.AlreadyCommitted, sameRequest, new AttestationVerification(PureAttestationVerdict.Valid));

            if (!verification.IsValid)
                return new AttestationSubmitResult(AttestationSubmitStatus.Rejected, null, verification);

            string key = AttemptKey(dto);
            if (_byAttempt.TryGetValue(key, out AttestationReceipt existing))
            {
                bool identical = existing.Fingerprint == AttestationReceipt.Fingerprint_(dto);
                if (identical) _byRequest[requestId] = existing;
                return new AttestationSubmitResult(identical ? AttestationSubmitStatus.AlreadyCommitted : AttestationSubmitStatus.Conflict,
                    existing, new AttestationVerification(PureAttestationVerdict.Valid));
            }

            var receipt = new AttestationReceipt("battle-att-" + (_next++), requestId, dto);
            _byAttempt[key] = receipt;
            _byRequest[requestId] = receipt;
            return new AttestationSubmitResult(AttestationSubmitStatus.Accepted, receipt, verification);
        }
    }
}
