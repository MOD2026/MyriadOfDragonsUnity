using System.Net.Http.Json;
using System.Text.Json;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.Realm;

public sealed class RealmModule
{
    private readonly IRealmIapClient client;
    public RealmModule() : this(CreateClient()) { }
    public RealmModule(IRealmIapClient client) { this.client = client; }

    [CloudCodeFunction("IapRedeem")]
    public Task<RealmIapReply> IapRedeem(IExecutionContext context, IGameApiClient apiClient, RealmIapRedeemRequest request, CancellationToken cancellationToken = default)
    {
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId)) return Task.FromResult(new RealmIapReply("AuthenticationRequired"));
        if (request == null || string.IsNullOrWhiteSpace(request.RequestId) || string.IsNullOrWhiteSpace(request.ProductId) || string.IsNullOrWhiteSpace(request.PurchaseToken ?? request.ReceiptToken)) return Task.FromResult(new RealmIapReply("Invalid"));
        return client.RedeemAsync(context.PlayerId, request, cancellationToken);
    }

    [CloudCodeFunction("IapRefundNotice")]
    public Task<RealmIapReply> IapRefundNotice(IExecutionContext context, IGameApiClient apiClient, RealmIapRefundRequest request, CancellationToken cancellationToken = default)
    {
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId)) return Task.FromResult(new RealmIapReply("AuthenticationRequired"));
        if (request == null || string.IsNullOrWhiteSpace(request.RequestId) || string.IsNullOrWhiteSpace(request.ReceiptId)) return Task.FromResult(new RealmIapReply("Invalid"));
        return client.RefundNoticeAsync(context.PlayerId, request, cancellationToken);
    }

    private static IRealmIapClient CreateClient()
    {
        var serviceUrl = Environment.GetEnvironmentVariable("REALM_SERVICE_URL");
        var serviceKey = Environment.GetEnvironmentVariable("REALM_SERVICE_KEY");
        return string.IsNullOrWhiteSpace(serviceUrl) || string.IsNullOrWhiteSpace(serviceKey) ? new UnavailableRealmIapClient() : new HttpRealmIapClient(serviceUrl, serviceKey);
    }
}

public sealed class HttpRealmIapClient : IRealmIapClient
{
    private readonly HttpClient http;
    private readonly string baseUrl;
    private readonly string serviceKey;
    public HttpRealmIapClient(string baseUrl, string serviceKey, HttpClient? http = null) { this.baseUrl = baseUrl.TrimEnd('/'); this.serviceKey = serviceKey; this.http = http ?? new HttpClient(); }
    public Task<RealmIapReply> RedeemAsync(string accountId, RealmIapRedeemRequest request, CancellationToken cancellationToken) => SendAsync("/v1/iap/redeem", accountId, request, cancellationToken);
    public Task<RealmIapReply> RefundNoticeAsync(string accountId, RealmIapRefundRequest request, CancellationToken cancellationToken) => SendAsync("/v1/iap/refund", accountId, request, cancellationToken);
    private async Task<RealmIapReply> SendAsync(string route, string accountId, object request, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, baseUrl + route) { Content = JsonContent.Create(request, options: new JsonSerializerOptions(JsonSerializerDefaults.Web)) };
        message.Headers.Add("X-Service-Key", serviceKey);
        message.Headers.Add("X-Account-Id", accountId);
        using var response = await http.SendAsync(message, cancellationToken);
        if (!response.IsSuccessStatusCode) return new RealmIapReply(response.StatusCode == System.Net.HttpStatusCode.Unauthorized ? "AuthenticationRequired" : "Unavailable");
        return await response.Content.ReadFromJsonAsync<RealmIapReply>(cancellationToken: cancellationToken) ?? new RealmIapReply("Unavailable");
    }
}
