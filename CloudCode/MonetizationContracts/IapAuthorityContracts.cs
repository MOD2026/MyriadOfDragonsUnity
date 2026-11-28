namespace MyriadOfDragons.CloudCode.Monetization;

public enum IapAuthorityState { Unavailable, Invalid, Conflict, Validated, AlreadyCommitted, Refunded, Revoked }
public enum IapProductKind { GemPack, MonthlyGemLedger, FirstMusterBundle }
public sealed class IapProductDefinition
{
    public string ProductId { get; init; } = "";
    public IapProductKind Kind { get; init; }
    public int PriceUsdCents { get; init; }
    public int GemGrant { get; init; }
    public int DailyGemGrant { get; init; }
    public int DurationDays { get; init; }
    public bool OncePerAccount { get; init; }
    public string GrantDescription { get; init; } = "";
}
public static class ApprovedIapCatalog
{
    public const int RollingCeilingUsdCents = 4999;
    public static IReadOnlyList<IapProductDefinition> Products { get; } = new[]
    {
        new IapProductDefinition { ProductId="gems_150", Kind=IapProductKind.GemPack, PriceUsdCents=99, GemGrant=150, GrantDescription="150 Gems" },
        new IapProductDefinition { ProductId="gems_750", Kind=IapProductKind.GemPack, PriceUsdCents=499, GemGrant=750, GrantDescription="750 Gems" },
        new IapProductDefinition { ProductId="gems_1500", Kind=IapProductKind.GemPack, PriceUsdCents=999, GemGrant=1500, GrantDescription="1,500 Gems" },
        new IapProductDefinition { ProductId="gems_3000", Kind=IapProductKind.GemPack, PriceUsdCents=1999, GemGrant=3000, GrantDescription="3,000 Gems" },
        new IapProductDefinition { ProductId="gems_7500", Kind=IapProductKind.GemPack, PriceUsdCents=4999, GemGrant=7500, GrantDescription="7,500 Gems" },
        new IapProductDefinition { ProductId="monthly_gem_ledger", Kind=IapProductKind.MonthlyGemLedger, PriceUsdCents=999, DailyGemGrant=50, DurationDays=30, GrantDescription="50 Gems per server day for 30 days" },
        new IapProductDefinition { ProductId="first_muster_bundle", Kind=IapProductKind.FirstMusterBundle, PriceUsdCents=999, GemGrant=670, OncePerAccount=true, GrantDescription="1 Scout Cache, 670 Gems, 1 Energy Potion" }
    };
}
public sealed class IapValidatedReceipt
{
    public string Store { get; init; } = "";
    public string ProviderTransactionId { get; init; } = "";
    public string ProductId { get; init; } = "";
    public long PurchasedUtcMs { get; init; }
    public int PriceUsdCents { get; init; }
    public bool Refunded { get; init; }
    public bool Revoked { get; init; }
}
public interface IIapReceiptValidator
{
    Task<IapValidatedReceipt?> ValidateAsync(IapValidationRequest request, CancellationToken cancellationToken = default);
}
public sealed class FakeIapReceiptValidator : IIapReceiptValidator
{
    private readonly IReadOnlyDictionary<string, IapValidatedReceipt> receipts;
    public FakeIapReceiptValidator(IReadOnlyDictionary<string, IapValidatedReceipt> receipts) => this.receipts = receipts;
    public Task<IapValidatedReceipt?> ValidateAsync(IapValidationRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(request?.ProviderTransactionId is not null && receipts.TryGetValue(request.ProviderTransactionId, out var value) ? value : null);
}
public sealed class IapValidationRequest
{
    public string? RequestId { get; set; }
    public string? Store { get; set; }
    public string? ProductId { get; set; }
    public string? ProviderTransactionId { get; set; }
    public string? ReceiptPayload { get; set; }
}
public sealed class IapValidationResult
{
    public IapAuthorityState State { get; set; } = IapAuthorityState.Unavailable;
    public string ErrorCode { get; set; } = "AUTHORITY_UNAVAILABLE";
    public string? RequestId { get; set; }
    public string? ReceiptId { get; set; }
    public long ServerUtcMs { get; set; }
    public bool GrantApplied { get; set; }
}
public interface IIapReceiptAuthority
{
    Task<IapValidationResult> ValidateAndGrantAsync(string authenticatedAccountId, IapValidationRequest request, CancellationToken cancellationToken = default);
    Task<IapValidationResult> ReconcileRefundAsync(string authenticatedAccountId, string providerTransactionId, CancellationToken cancellationToken = default);
}
public sealed class UnavailableIapReceiptAuthority : IIapReceiptAuthority
{
    public Task<IapValidationResult> ValidateAndGrantAsync(string account, IapValidationRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(new IapValidationResult { RequestId = request?.RequestId });
    public Task<IapValidationResult> ReconcileRefundAsync(string account, string transaction, CancellationToken cancellationToken = default) =>
        Task.FromResult(new IapValidationResult());
}
