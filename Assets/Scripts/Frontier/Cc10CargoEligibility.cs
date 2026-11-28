using System;

namespace MyriadOfDragons.Frontier
{
    /// <summary>Mirror of BE 9ec86a37 CargoEligibilityState (Cc10GuildCargoAuthorityContracts.cs).</summary>
    public static class Cc10CargoEligibilityState
    {
        public const string Unknown = "Unknown";
        public const string Eligible = "Eligible";
        public const string Ineligible = "Ineligible";
        public const string Locked = "Locked";
        public const string Expired = "Expired";
        public const string Disabled = "Disabled";
    }

    /// <summary>Mirror of BE FrontierParticipantLockState.</summary>
    public static class Cc10ParticipantLockState
    {
        public const string Unknown = "Unknown";
        public const string Available = "Available";
        public const string Held = "Held";
        public const string Expired = "Expired";
        public const string Released = "Released";
    }

    /// <summary>Mirror of BE CargoArmyEligibilitySnapshotDto. The army and formation named here are the SERVER's:
    /// nothing in the client invents or defaults either id.</summary>
    [Serializable]
    public class Cc10CargoArmyEligibilitySnapshotDto
    {
        public string cargoId = string.Empty;
        public string armyId = string.Empty;
        public string formationId = string.Empty;
        public string state = Cc10CargoEligibilityState.Unknown;
        public string reasonCode;
        public string catalogVersion = string.Empty;
        public long snapshotUtcMs;
        public long stateVersion;
        public long disableGeneration;
    }

    /// <summary>Mirror of BE CargoParticipantLockDto: request identity (lockId/owner), expiry and CAS version.</summary>
    [Serializable]
    public class Cc10CargoParticipantLockDto
    {
        public string lockId = string.Empty;
        public string ownerAccountId = string.Empty;
        public string cargoId = string.Empty;
        public string armyId = string.Empty;
        public string formationId = string.Empty;
        public string state = Cc10ParticipantLockState.Unknown;
        public long expiresUtcMs;
        public long stateVersion;
    }

    /// <summary>Mirror of BE CargoParticipantLockResultDto (0cff9858): the DATA inside the lock envelope.</summary>
    [Serializable]
    public class Cc10CargoLockResultData
    {
        public Cc10CargoParticipantLockDto @lock;
        public string receiptId;
        public string requestId;
        public long serverUtcMs;
        public long stateVersion;
        public long disableGeneration;
    }

    /// <summary>Mirror of BE MonetizationErrorDto (reason is a BE enum string: None, AuthenticationRequired, InvalidRequest,
    /// RequestConflict, CasConflict, StorageUnavailable, CapabilityUnavailable).</summary>
    [Serializable]
    public class Cc10BeErrorDto
    {
        public string reason;
        public string code;
        public bool retryable;
    }

    /// <summary>BE MonetizationResultState strings, exactly as 0cff9858 serializes them.</summary>
    public static class Cc10BeState
    {
        public const string Success = "Success";
        public const string Empty = "Empty";
        public const string Unavailable = "Unavailable";
        public const string Invalid = "Invalid";
        public const string Conflict = "Conflict";
        public const string Replay = "Replay";
        public const string Disabled = "Disabled";
        public const string Expired = "Expired";
        public const string Refunded = "Refunded";
        public const string StorageUnavailable = "StorageUnavailable";
    }

    /// <summary>BE MonetizationResult&lt;CargoArmyEligibilitySnapshotDto&gt;: state, errorCode, unavailableReason, error, data.</summary>
    [Serializable]
    public class Cc10CargoEligibilityEnvelope
    {
        public string state;
        public string errorCode;
        public string unavailableReason;
        public Cc10BeErrorDto error;
        public Cc10CargoArmyEligibilitySnapshotDto data;
    }

    /// <summary>BE MonetizationResult&lt;CargoParticipantLockResultDto&gt;.</summary>
    [Serializable]
    public class Cc10CargoLockEnvelope
    {
        public string state;
        public string errorCode;
        public string unavailableReason;
        public Cc10BeErrorDto error;
        public Cc10CargoLockResultData data;
    }

    /// <summary>Where the Cargo wire goes: BE module "Frontier" (NOT the CC10Frontier module the rest of the shell uses).</summary>
    public static class Cc10CargoWire
    {
        public const string Module = "Frontier";
        public const string GetEligibility = "GetCargoArmyEligibility";
        public const string AcquireLock = "AcquireCargoParticipantLock";

        /// <summary>The only module/endpoint pairs the production Frontier gateway will route. Anything else is refused.</summary>
        public static bool IsPermittedRoute(string module, string endpoint) =>
            module == Module && (endpoint == GetEligibility || endpoint == AcquireLock);
    }

    /// <summary>Seam for calling an endpoint of a NAMED Cloud Code module. The implementation wraps the request dictionary
    /// as the function's "request" argument. None is configured in the app yet, so Cargo stays unavailable (fail-closed).</summary>
    public interface ICc10ModuleGateway
    {
        System.Threading.Tasks.Task<T> CallModuleAsync<T>(string module, string endpoint,
            System.Collections.Generic.Dictionary<string, object> request, System.Threading.CancellationToken cancellationToken) where T : class;
    }

    /// <summary>BE error codes the Cargo authority is known to emit (9437ce32 local authority). Used only to pick copy.</summary>
    public static class Cc10CargoErrors
    {
        public const string ParticipantLocked = "PARTICIPANT_LOCKED";
        public const string StaleStateVersion = "STALE_STATE_VERSION";
        public const string RequestPayloadMismatch = "REQUEST_PAYLOAD_MISMATCH";
        public const string DisableGenerationMismatch = "DISABLE_GENERATION_MISMATCH";
        public const string CargoNotEligible = "CARGO_NOT_ELIGIBLE";
    }

    public sealed class Cc10CargoReadOutcome
    {
        public bool Accepted;
        public string Message = string.Empty;
    }

    public sealed class Cc10CargoLockOutcome
    {
        public Cc10Outcome Outcome;
        public string Message = string.Empty;
        public Cc10CargoParticipantLockDto Lock;
    }

    /// <summary>What the Cargo panel says about the participant lock, derived only from the server's lock record.</summary>
    public enum Cc10CargoLockView { None, Processing, HeldByYou, HeldByOther, Expired, Released, Available, Unknown }

    public readonly struct Cc10CargoLockProjection
    {
        public readonly Cc10CargoLockView View;
        public readonly string Text;
        public Cc10CargoLockProjection(Cc10CargoLockView view, string text) { View = view; Text = text; }
    }

    public static class Cc10CargoLockProjector
    {
        public const string ProcessingText = "Locking your selection...";

        /// <param name="remainingText">Formatted time left on a held lock (server clock), supplied by the caller.</param>
        public static Cc10CargoLockProjection Describe(Cc10CargoParticipantLockDto l, bool processing, long nowUtcMs, string callerAccountId, string remainingText)
        {
            if (processing) return new Cc10CargoLockProjection(Cc10CargoLockView.Processing, ProcessingText);
            if (l == null) return new Cc10CargoLockProjection(Cc10CargoLockView.None, string.Empty);
            switch (l.state)
            {
                case Cc10ParticipantLockState.Held:
                    if (l.expiresUtcMs <= nowUtcMs) return new Cc10CargoLockProjection(Cc10CargoLockView.Expired, "That lock has expired.");
                    bool mine = !string.IsNullOrEmpty(callerAccountId) && l.ownerAccountId == callerAccountId;
                    return mine
                        ? new Cc10CargoLockProjection(Cc10CargoLockView.HeldByYou, "Locked for you - expires in " + remainingText + ".")
                        : new Cc10CargoLockProjection(Cc10CargoLockView.HeldByOther, "Locked by another run.");
                case Cc10ParticipantLockState.Expired: return new Cc10CargoLockProjection(Cc10CargoLockView.Expired, "That lock has expired.");
                case Cc10ParticipantLockState.Released: return new Cc10CargoLockProjection(Cc10CargoLockView.Released, "That lock was released.");
                case Cc10ParticipantLockState.Available: return new Cc10CargoLockProjection(Cc10CargoLockView.Available, "No lock is held.");
                default: return new Cc10CargoLockProjection(Cc10CargoLockView.Unknown, "Lock state is unknown right now.");
            }
        }
    }

    public enum Cc10CargoGate { Allowed, Missing, Stale, Ineligible, Locked, Expired, Unavailable }

    public readonly struct Cc10CargoGateVerdict
    {
        public readonly Cc10CargoGate Gate;
        public readonly string Message;
        public Cc10CargoGateVerdict(Cc10CargoGate gate, string message) { Gate = gate; Message = message; }
        public bool Allowed => Gate == Cc10CargoGate.Allowed;
    }

    /// <summary>Pure decision for "may this cargo/army/formation selection be confirmed". Everything is read from the
    /// server's eligibility snapshot and participant lock; a missing, mismatched, ineligible, locked or expired answer
    /// fails closed with a plain message. No army id, formation, reward, cost or currency is ever produced here.</summary>
    public static class Cc10CargoEligibilityGate
    {
        public const string ChooseArmy = "Choose an army and formation first.";
        public const string EligibilityUnavailable = "Army eligibility opens later.";
        public const string Stale = "Army eligibility is out of date. Refresh and choose again.";
        public const string Ineligible = "That army cannot run this cargo.";
        public const string Locked = "That army is already committed to another run.";
        public const string Expired = "That selection has expired. Choose again.";
        public const string ServiceUnavailable = "Cargo eligibility can't be checked right now. Try again shortly.";
        public const string LockUnconfirmed = "The cargo lock could not be confirmed. Nothing was committed.";

        /// <param name="callerAccountId">The authenticated caller's account id when the host knows it; null when it
        /// does not, in which case a held lock can never be proven to be the caller's own.</param>
        public static Cc10CargoGateVerdict Evaluate(
            string cargoId, string armyId, string formationId,
            Cc10CargoArmyEligibilitySnapshotDto snapshot, Cc10CargoParticipantLockDto heldLock,
            long nowUtcMs, string callerAccountId)
        {
            if (string.IsNullOrWhiteSpace(cargoId) || string.IsNullOrWhiteSpace(armyId) || string.IsNullOrWhiteSpace(formationId))
                return V(Cc10CargoGate.Missing, ChooseArmy);
            if (snapshot == null)
                return V(Cc10CargoGate.Missing, EligibilityUnavailable);

            if (!string.Equals(snapshot.cargoId, cargoId, StringComparison.Ordinal)
                || !string.Equals(snapshot.armyId, armyId, StringComparison.Ordinal)
                || !string.Equals(snapshot.formationId, formationId, StringComparison.Ordinal))
                return V(Cc10CargoGate.Stale, Stale);

            switch (snapshot.state)
            {
                case Cc10CargoEligibilityState.Eligible: break;
                case Cc10CargoEligibilityState.Ineligible: return V(Cc10CargoGate.Ineligible, Ineligible);
                case Cc10CargoEligibilityState.Locked: return V(Cc10CargoGate.Locked, Locked);
                case Cc10CargoEligibilityState.Expired: return V(Cc10CargoGate.Expired, Expired);
                case Cc10CargoEligibilityState.Disabled: return V(Cc10CargoGate.Unavailable, ServiceUnavailable);
                default: return V(Cc10CargoGate.Unavailable, EligibilityUnavailable);
            }

            if (heldLock != null)
            {
                if (!string.Equals(heldLock.cargoId, cargoId, StringComparison.Ordinal)
                    || !string.Equals(heldLock.armyId, armyId, StringComparison.Ordinal)
                    || !string.Equals(heldLock.formationId, formationId, StringComparison.Ordinal))
                    return V(Cc10CargoGate.Stale, Stale);

                if (heldLock.state == Cc10ParticipantLockState.Held)
                {
                    if (heldLock.expiresUtcMs <= nowUtcMs) return V(Cc10CargoGate.Expired, Expired);
                    bool ownIt = !string.IsNullOrEmpty(callerAccountId)
                        && string.Equals(heldLock.ownerAccountId, callerAccountId, StringComparison.Ordinal);
                    if (!ownIt) return V(Cc10CargoGate.Locked, Locked);
                }
                else if (heldLock.state == Cc10ParticipantLockState.Expired) return V(Cc10CargoGate.Expired, Expired);
                else if (heldLock.state != Cc10ParticipantLockState.Available && heldLock.state != Cc10ParticipantLockState.Released)
                    return V(Cc10CargoGate.Unavailable, ServiceUnavailable); // an unrecognised lock state is never treated as free
            }

            return V(Cc10CargoGate.Allowed, string.Empty);
        }

        private static Cc10CargoGateVerdict V(Cc10CargoGate g, string m) => new Cc10CargoGateVerdict(g, m);
    }
}
