namespace MyriadOfDragons.CloudCode.Realm;

public sealed class RealmIapRedeemRequest
{
    public RealmIapRedeemRequest(string receiptToken, string? purchaseToken, string productId, string? orderId, string? packageName, string requestId) { ReceiptToken = receiptToken; PurchaseToken = purchaseToken; ProductId = productId; OrderId = orderId; PackageName = packageName; RequestId = requestId; }
    public string ReceiptToken { get; }
    public string? PurchaseToken { get; }
    public string ProductId { get; }
    public string? OrderId { get; }
    public string? PackageName { get; }
    public string RequestId { get; }
}

public sealed class RealmIapRefundRequest
{
    public RealmIapRefundRequest(string receiptId, string requestId) { ReceiptId = receiptId; RequestId = requestId; }
    public string ReceiptId { get; }
    public string RequestId { get; }
}

public sealed class RealmIapReply
{
    public RealmIapReply(string code, string? receiptId = null, long? paidBalance = null, bool replayed = false, string? detail = null) { Code = code; ReceiptId = receiptId; PaidBalance = paidBalance; Replayed = replayed; Detail = detail; }
    public string Code { get; }
    public string? ReceiptId { get; }
    public long? PaidBalance { get; }
    public bool Replayed { get; }
    public string? Detail { get; }
}

public interface IRealmIapClient
{
    Task<RealmIapReply> RedeemAsync(string accountId, RealmIapRedeemRequest request, CancellationToken cancellationToken);
    Task<RealmIapReply> RefundNoticeAsync(string accountId, RealmIapRefundRequest request, CancellationToken cancellationToken);
}

public sealed class UnavailableRealmIapClient : IRealmIapClient
{
    public Task<RealmIapReply> RedeemAsync(string accountId, RealmIapRedeemRequest request, CancellationToken cancellationToken) => Task.FromResult(new RealmIapReply("Unavailable", null, null, false, "REALM_SERVICE_UNAVAILABLE"));
    public Task<RealmIapReply> RefundNoticeAsync(string accountId, RealmIapRefundRequest request, CancellationToken cancellationToken) => Task.FromResult(new RealmIapReply("Unavailable", null, null, false, "REALM_SERVICE_UNAVAILABLE"));
}
