using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyriadOfDragons.CloudCode.Monetization;

public enum Cc10MinigameSessionState { Unknown, Created, Active, Submitted, Verified, Rejected, Expired, Disabled }
public enum Cc10CargoCustodyState { Unknown, Accepted, Scouting, Active, Delivered, Claimed, Intercepted, Abandoned, Expired, Failed, Disabled }

public sealed class MinigameSessionCreateRequest
{
    public string AccountId { get; init; } = string.Empty;
    public string ActivityId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public long ExpectedStateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class MinigameSessionDto
{
    public string SessionId { get; init; } = string.Empty;
    public string AccountId { get; init; } = string.Empty;
    public string ActivityId { get; init; } = string.Empty;
    public string ServerSeedId { get; init; } = string.Empty;
    public Cc10MinigameSessionState State { get; init; }
    public long CreatedUtcMs { get; init; }
    public long ExpiresUtcMs { get; init; }
    public long ServerUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class MinigameTranscriptSubmission
{
    public string AccountId { get; init; } = string.Empty;
    public string SessionId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public string TranscriptHash { get; init; } = string.Empty;
    public string ResultHash { get; init; } = string.Empty;
    public long ExpectedStateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class MinigameVerificationResultDto
{
    public bool Verified { get; init; }
    public string SessionId { get; init; } = string.Empty;
    public Cc10MinigameSessionState State { get; init; }
    public string? RejectionCode { get; init; }
    public string? ReceiptId { get; init; }
    public string? RequestId { get; init; }
    public long ServerUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class CargoParticipantSnapshotDto
{
    public string AvatarId { get; init; } = string.Empty;
    public string FormationId { get; init; } = string.Empty;
    public string ArmySnapshotHash { get; init; } = string.Empty;
    public string EligibilitySnapshotHash { get; init; } = string.Empty;
    public long CapturedUtcMs { get; init; }
}

public sealed class CargoCustodyDto
{
    public string CargoId { get; init; } = string.Empty;
    public string AccountId { get; init; } = string.Empty;
    public string MissionId { get; init; } = string.Empty;
    public Cc10CargoCustodyState State { get; init; }
    public CargoParticipantSnapshotDto? Participant { get; init; }
    public long AcceptedUtcMs { get; init; }
    public long ExpiryUtcMs { get; init; }
    public long ServerUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class CargoCustodyRequest
{
    public string AccountId { get; init; } = string.Empty;
    public string CargoId { get; init; } = string.Empty;
    public string MissionId { get; init; } = string.Empty;
    public CargoParticipantSnapshotDto? Participant { get; init; }
    public string RequestId { get; init; } = string.Empty;
    public long ExpectedStateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class CargoBattleAttestationBindingDto
{
    public string CargoId { get; init; } = string.Empty;
    public string BattleAttemptId { get; init; } = string.Empty;
    public string EncounterId { get; init; } = string.Empty;
    public string EncounterSeed { get; init; } = string.Empty;
    public string DeckSnapshotHash { get; init; } = string.Empty;
    public string RulesetVersion { get; init; } = string.Empty;
    public string MatchResultHash { get; init; } = string.Empty;
    public string ReplayTranscriptHash { get; init; } = string.Empty;
    public string Outcome { get; init; } = string.Empty;
}

public sealed class CargoSettlementRequest
{
    public string AccountId { get; init; } = string.Empty;
    public string CargoId { get; init; } = string.Empty;
    public CargoBattleAttestationBindingDto? Attestation { get; init; }
    public string RequestId { get; init; } = string.Empty;
    public long ExpectedStateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public sealed class CargoSettlementResultDto
{
    public bool Success { get; init; }
    public CargoCustodyDto? Cargo { get; init; }
    public string? RejectionCode { get; init; }
    public string? ReceiptId { get; init; }
    public string? RequestId { get; init; }
    public long ServerUtcMs { get; init; }
    public long StateVersion { get; init; }
    public long DisableGeneration { get; init; }
}

public interface IMinigameAuthority
{
    Task<MonetizationResult<MinigameSessionDto>> CreateSessionAsync(MinigameSessionCreateRequest request, CancellationToken cancellationToken);
    Task<MonetizationResult<MinigameVerificationResultDto>> SubmitTranscriptAsync(MinigameTranscriptSubmission request, CancellationToken cancellationToken);
}

public interface ICargoAuthority
{
    Task<MonetizationResult<CargoCustodyDto>> AcceptAsync(CargoCustodyRequest request, CancellationToken cancellationToken);
    Task<MonetizationResult<CargoSettlementResultDto>> SettleAsync(CargoSettlementRequest request, CancellationToken cancellationToken);
}
