using System.Net;
using System.Net.Http;
using System.Text.Json;
using NUnit.Framework;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;
using MyriadOfDragons.CloudCode.Realm;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[TestFixture]
public sealed class RealmIapModuleTests
{
    [Test]
    public async Task RedeemUsesAuthenticatedAccountAndReturnsGrant()
    {
        var client = new FakeIapClient(new RealmIapReply("Success", "receipt-1", 150));
        var result = await new RealmModule(client).IapRedeem(new Context("player-a"), null!, Request(), CancellationToken.None);
        Assert.That(result.Code, Is.EqualTo("Success"));
        Assert.That(client.AccountId, Is.EqualTo("player-a"));
    }

    [Test]
    public async Task ReplayReturnsOriginalReceipt()
    {
        var client = new FakeIapClient(new RealmIapReply("Success", "receipt-1", 150, true));
        var result = await new RealmModule(client).IapRedeem(new Context("player-a"), null!, Request(), CancellationToken.None);
        Assert.That(result.Replayed, Is.True);
        Assert.That(result.ReceiptId, Is.EqualTo("receipt-1"));
    }

    [Test]
    public async Task BadTokenAndUnknownProductRemainRejectedByUpstream()
    {
        var client = new FakeIapClient(new RealmIapReply("Invalid", null, null, false, "RECEIPT_INVALID"));
        var result = await new RealmModule(client).IapRedeem(new Context("player-a"), null!, Request("bad-token", "unknown"), CancellationToken.None);
        Assert.That(result.Code, Is.EqualTo("Invalid"));
        Assert.That(client.CallCount, Is.EqualTo(1));
    }

    [Test]
    public async Task MissingContextAccountIsRejectedBeforeUpstream()
    {
        var client = new FakeIapClient(new RealmIapReply("Success", "should-not-exist"));
        var result = await new RealmModule(client).IapRedeem(new Context(null), null!, Request(), CancellationToken.None);
        Assert.That(result.Code, Is.EqualTo("AuthenticationRequired"));
        Assert.That(client.CallCount, Is.EqualTo(0));
    }

    [Test]
    public async Task UpstreamHttpFailureFailsClosedWithoutGrant()
    {
        using var http = new HttpClient(new FailureHandler());
        var client = new HttpRealmIapClient("https://realm.test", "service-key", http);
        var result = await new RealmModule(client).IapRedeem(new Context("player-a"), null!, Request(), CancellationToken.None);
        Assert.That(result.Code, Is.EqualTo("Unavailable"));
        Assert.That(result.ReceiptId, Is.Null);
    }

    [Test]
    public async Task RefundNoticeUsesAuthenticatedBoundary()
    {
        var client = new FakeIapClient(new RealmIapReply("Success", "receipt-1", 0));
        var result = await new RealmModule(client).IapRefundNotice(new Context("player-a"), null!, new RealmIapRefundRequest("receipt-1", "refund-1"), CancellationToken.None);
        Assert.That(result.Code, Is.EqualTo("Success"));
        Assert.That(client.AccountId, Is.EqualTo("player-a"));
    }

    [Test]
    public void RedeemRequestDoesNotCarryAccountId()
    {
        var json = JsonSerializer.Serialize(Request());
        Assert.That(json, Does.Not.Contain("accountId"));
        Assert.That(json, Does.Not.Contain("player-a"));
    }

    [Test]
    public void RedeemWireUsesRegisteredFunctionAndLowerCamelFields()
    {
        var method = typeof(RealmModule).GetMethod(nameof(RealmModule.IapRedeem));
        var attribute = method?.GetCustomAttributes(typeof(CloudCodeFunctionAttribute), false).SingleOrDefault() as CloudCodeFunctionAttribute;
        Assert.That(attribute?.Name, Is.EqualTo("IapRedeem"));

        var json = JsonSerializer.Serialize(Request(), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.That(json, Does.Contain("\"receiptToken\""));
        Assert.That(json, Does.Contain("\"productId\""));
        Assert.That(json, Does.Contain("\"requestId\""));
        Assert.That(json, Does.Not.Contain("\"ReceiptToken\""));
        Assert.That(json, Does.Not.Contain("accountId"));

        var roundTrip = JsonSerializer.Deserialize<RealmIapRedeemRequest>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.That(roundTrip?.ReceiptToken, Is.EqualTo("token"));
        Assert.That(roundTrip?.ProductId, Is.EqualTo("gems_150"));
        Assert.That(roundTrip?.RequestId, Is.EqualTo("request-1"));
    }

    private static RealmIapRedeemRequest Request(string token = "token", string product = "gems_150") => new(token, token, product, "order-1", "com.example.game", "request-1");

    private sealed class FakeIapClient : IRealmIapClient
    {
        private readonly RealmIapReply reply;
        public FakeIapClient(RealmIapReply reply) => this.reply = reply;
        public string? AccountId { get; private set; }
        public int CallCount { get; private set; }
        public Task<RealmIapReply> RedeemAsync(string accountId, RealmIapRedeemRequest request, CancellationToken cancellationToken) { AccountId = accountId; CallCount++; return Task.FromResult(reply); }
        public Task<RealmIapReply> RefundNoticeAsync(string accountId, RealmIapRefundRequest request, CancellationToken cancellationToken) { AccountId = accountId; CallCount++; return Task.FromResult(reply); }
    }

    private sealed class FailureHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
    }

    private sealed class Context : IExecutionContext
    {
        public Context(string? playerId) => PlayerId = playerId!;
        public string ProjectId => "project"; public string PlayerId { get; } public string EnvironmentId => "environment"; public string EnvironmentName => "nonprod-validation"; public string AccessToken => "token"; public string ServiceToken => "service"; public string UserId => null!; public string Issuer => null!; public string AnalyticsUserId => null!; public string UnityInstallationId => null!; public string CorrelationId => null!; public string ScopeId => null!; public int CallDepth => 0; public ISession Session => null!;
    }
}
