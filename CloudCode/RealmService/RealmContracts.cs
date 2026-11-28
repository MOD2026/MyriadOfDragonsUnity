namespace MyriadOfDragons.CloudCode.RealmService;
public sealed class PlaceOrRelocateRequest { public string AccountId {get;set;}=""; public string? CurrentLocationId {get;set;} public string TargetLocationId {get;set;}=""; public string CatalogVersion {get;set;}=""; public long ExpectedMapVersion {get;set;} public long ExpectedOccupancyVersion {get;set;} public long ExpectedCellVersion {get;set;} public long ExpectedBaseVersion {get;set;} public string RequestId {get;set;}=""; public string PayloadHash {get;set;}=""; }
public sealed class RealmReceipt { public string ReceiptId {get;set;}=""; public bool Replayed {get;set;} }
public enum RealmResultCode { Success,Conflict,Occupied,StaleVersion,CooldownActive,Unavailable,StorageFailure,EmergencyDisabled,Locked,Expired,AlreadyClaimed }
public sealed class RealmMutationResult { public RealmResultCode Code {get;set;} public RealmReceipt? Receipt {get;set;} public long MapVersion {get;set;} public long OccupancyVersion {get;set;} public string? AttachmentKind {get;set;} public long? AttachmentAmount {get;set;} }
public interface IRealmAuthority { Task<RealmMutationResult> PlaceOrRelocateBaseAsync(PlaceOrRelocateRequest request,CancellationToken cancellationToken=default); Task<RealmMutationResult> AllocateEnclaveAsync(string guildId,string requestId,CancellationToken cancellationToken=default); Task<RealmMutationResult> AcceptHotspotAsync(string accountId,string hotspotId,string requestId,CancellationToken cancellationToken=default); Task<RealmMutationResult> AcquireMarchLockAsync(string accountId,string cargoId,string requestId,DateTimeOffset expiresUtc,CancellationToken cancellationToken=default); }
public sealed record ProgressionSnapshot(int? AvatarLevel, int? BarracksLevel, int? AcademyFrontierLogisticsLevel, int? VipTier);
public interface IProgressionRead
{
    Task<int?> GetAvatarLevelAsync(string accountId, CancellationToken cancellationToken = default);
    Task<int?> GetBarracksLevelAsync(string accountId, CancellationToken cancellationToken = default);
    Task<int?> GetAcademyFrontierLogisticsLevelAsync(string accountId, CancellationToken cancellationToken = default);
    Task<int?> GetVipTierAsync(string accountId, CancellationToken cancellationToken = default);
    async Task<ProgressionSnapshot> GetSnapshotAsync(string accountId, CancellationToken cancellationToken = default) => new(
        await GetAvatarLevelAsync(accountId, cancellationToken),
        await GetBarracksLevelAsync(accountId, cancellationToken),
        await GetAcademyFrontierLogisticsLevelAsync(accountId, cancellationToken),
        await GetVipTierAsync(accountId, cancellationToken));
}
public sealed class EnvironmentProgressionRead : IProgressionRead
{
    public async Task<ProgressionSnapshot> GetSnapshotAsync(string accountId, CancellationToken cancellationToken = default) => new(
        await GetAvatarLevelAsync(accountId, cancellationToken),
        await GetBarracksLevelAsync(accountId, cancellationToken),
        await GetAcademyFrontierLogisticsLevelAsync(accountId, cancellationToken),
        await GetVipTierAsync(accountId, cancellationToken));
    public Task<int?> GetAvatarLevelAsync(string accountId, CancellationToken cancellationToken = default) => ReadAsync("REALM_TEST_AVATAR_LEVEL");
    public Task<int?> GetBarracksLevelAsync(string accountId, CancellationToken cancellationToken = default) => ReadAsync("REALM_TEST_BARRACKS_LEVEL");
    public Task<int?> GetAcademyFrontierLogisticsLevelAsync(string accountId, CancellationToken cancellationToken = default) => ReadAsync("REALM_TEST_FRONTIER_LOGISTICS_LEVEL");
    public Task<int?> GetVipTierAsync(string accountId, CancellationToken cancellationToken = default) => ReadAsync("REALM_TEST_VIP_TIER");
    private static Task<int?> ReadAsync(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return Task.FromResult(int.TryParse(value, out var parsed) ? (int?)parsed : null);
    }
}
public sealed class EnclaveAllocationRequest { public string GuildId {get;set;}=""; public string RequestId {get;set;}=""; public string SelectedPlotId {get;set;}=""; public string PayloadHash {get;set;}=""; }
public sealed class HotspotAcceptRequest { public string AccountId {get;set;}=""; public string HotspotId {get;set;}=""; public string MissionType {get;set;}=""; public string RequestId {get;set;}=""; public string PayloadHash {get;set;}=""; }
public sealed class MarchLockRequest { public string AccountId {get;set;}=""; public string CargoId {get;set;}=""; public string RequestId {get;set;}=""; public string PayloadHash {get;set;}=""; public string[] CardIds {get;set;}=Array.Empty<string>(); public int FrontierActionCost {get;set;} public string HotspotId {get;set;}=""; public int MarchSlot {get;set;} }
public sealed record WorldMapMarchLifecycleRequest(string CargoId, string RequestId, int Slot, string LocationId);
