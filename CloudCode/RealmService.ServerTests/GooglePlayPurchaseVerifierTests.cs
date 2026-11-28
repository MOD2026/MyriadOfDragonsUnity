using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using NUnit.Framework;
using MyriadOfDragons.CloudCode.RealmService;

namespace MyriadOfDragons.CloudCode.RealmService.Tests;

[TestFixture]
public sealed class GooglePlayPurchaseVerifierTests
{
    [Test]
    public async Task MissingSecretFailsClosedWithoutNetworkCall()
    {
        var handler = new RecordingHandler();
        using var client = new HttpClient(handler);
        var verifier = new GooglePlayPurchaseVerifier(client, "com.myriadofdragons", "{}");
        Assert.That(await verifier.VerifyAsync("token", "gems_150"), Is.Null);
        Assert.That(handler.Requests, Is.Empty);
    }

    [Test]
    public async Task SuccessfulVerificationUsesFixedGoogleHostsAndRejectsWrongProduct()
    {
        using var rsa = RSA.Create(2048);
        var json = JsonSerializer.Serialize(new { client_email = "realm@example.iam.gserviceaccount.com", private_key = rsa.ExportRSAPrivateKeyPem() });
        var handler = new RecordingHandler(request => request.RequestUri!.Host == "oauth2.googleapis.com"
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "access-token", expires_in = 3600 }) }
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { productId = "gems_150", orderId = "order-1", purchaseTimeMillis = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), purchaseState = 0, acknowledgementState = 1, consumptionState = 0, priceUsdCents = 99 }) });
        using var client = new HttpClient(handler);
        var verifier = new GooglePlayPurchaseVerifier(client, "com.myriadofdragons", json);
        var verified = await verifier.VerifyAsync("token", "gems_150");
        var wrong = await verifier.VerifyAsync("token", "gems_750");
        Assert.That(verified?.OrderId, Is.EqualTo("order-1"));
        Assert.That(wrong, Is.Null);
        Assert.That(handler.Requests[0].RequestUri!.Host, Is.EqualTo("oauth2.googleapis.com"));
        Assert.That(handler.Requests.Any(x => x.RequestUri!.Host == "androidpublisher.googleapis.com" && x.RequestUri!.AbsolutePath.Contains("/applications/com.myriadofdragons/")), Is.True);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage>? responder;
        public List<HttpRequestMessage> Requests { get; } = new();
        public RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage>? responder = null) => this.responder = responder;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(responder?.Invoke(request) ?? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }
}
