using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed class GooglePlayPurchaseVerifier : IPurchaseVerifier, IGoogleVoidedPurchaseSource
{
    private const string PublisherBase = "https://androidpublisher.googleapis.com/androidpublisher/v3/applications/";
    private const string TokenEndpoint = "https://oauth2.googleapis.com/token";
    private const string Scope = "https://www.googleapis.com/auth/androidpublisher";
    private readonly HttpClient client;
    private readonly string packageName;
    private readonly string serviceAccountJson;
    private readonly SemaphoreSlim tokenGate = new(1, 1);
    private string? accessToken;
    private DateTimeOffset accessTokenExpiry;

    public GooglePlayPurchaseVerifier(HttpClient client, string packageName, string serviceAccountJson)
    {
        this.client = client;
        this.packageName = packageName;
        this.serviceAccountJson = serviceAccountJson;
    }

    public async Task<VerifiedPurchase?> VerifyAsync(string receiptToken, string productId, CancellationToken cancellationToken = default)
    {
        var token = await GetAccessTokenAsync(cancellationToken);
        if (token is null) return null;
        var url = PublisherBase + Uri.EscapeDataString(packageName) + "/purchases/products/" + Uri.EscapeDataString(productId) + "/tokens/" + Uri.EscapeDataString(receiptToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            accessToken = null;
            token = await GetAccessTokenAsync(cancellationToken, true);
            if (token is null) return null;
            using var retry = new HttpRequestMessage(HttpMethod.Get, url);
            retry.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var retryResponse = await client.SendAsync(retry, cancellationToken);
            return await ParsePurchaseAsync(retryResponse, productId, receiptToken, cancellationToken);
        }
        return await ParsePurchaseAsync(response, productId, receiptToken, cancellationToken);
    }

    public async Task<bool> FinishAsync(VerifiedPurchase purchase, string productId, CancellationToken cancellationToken = default)
    {
        var token = await GetAccessTokenAsync(cancellationToken);
        if (token is null) return false;
        var action = productId == "first_muster_bundle" ? ":acknowledge" : ":consume";
        var url = PublisherBase + Uri.EscapeDataString(packageName) + "/purchases/products/" + Uri.EscapeDataString(productId) + "/tokens/" + Uri.EscapeDataString(purchase.PurchaseToken) + action;
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request, cancellationToken);
        return response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.Conflict;
    }

    public async Task<IReadOnlyList<GoogleVoidedPurchase>> GetVoidedPurchasesAsync(DateTimeOffset startUtc, CancellationToken cancellationToken = default)
    {
        var token = await GetAccessTokenAsync(cancellationToken);
        if (token is null) return Array.Empty<GoogleVoidedPurchase>();
        var url = PublisherBase + Uri.EscapeDataString(packageName) + "/purchases/voidedpurchases?startTimeMillis=" + startUtc.ToUnixTimeMilliseconds();
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) return Array.Empty<GoogleVoidedPurchase>();
        var payload = await response.Content.ReadFromJsonAsync<GoogleVoidedPurchasesResponse>(cancellationToken: cancellationToken);
        return payload?.VoidedPurchases ?? Array.Empty<GoogleVoidedPurchase>();
    }

    private async Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken, bool forceRefresh = false)
    {
        if (!forceRefresh && accessToken is not null && accessTokenExpiry > DateTimeOffset.UtcNow.AddMinutes(1)) return accessToken;
        await tokenGate.WaitAsync(cancellationToken);
        try
        {
            if (!forceRefresh && accessToken is not null && accessTokenExpiry > DateTimeOffset.UtcNow.AddMinutes(1)) return accessToken;
            using var document = JsonDocument.Parse(serviceAccountJson);
            var root = document.RootElement;
            var email = root.GetProperty("client_email").GetString();
            var privateKey = root.GetProperty("private_key").GetString();
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(privateKey)) return null;
            var now = DateTimeOffset.UtcNow;
            using var rsa = RSA.Create();
            rsa.ImportFromPem(privateKey);
            var header = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "JWT" }));
            var payload = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new { iss = email, scope = Scope, aud = TokenEndpoint, iat = now.ToUnixTimeSeconds(), exp = now.AddMinutes(55).ToUnixTimeSeconds() }));
            var unsigned = header + "." + payload;
            var signature = Base64Url(rsa.SignData(Encoding.UTF8.GetBytes(unsigned), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
            using var request = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint);
            request.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer", ["assertion"] = unsigned + "." + signature });
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) return null;
            var tokenResponse = await response.Content.ReadFromJsonAsync<GoogleTokenResponse>(cancellationToken: cancellationToken);
            if (tokenResponse is null || string.IsNullOrWhiteSpace(tokenResponse.AccessToken)) return null;
            accessToken = tokenResponse.AccessToken;
            accessTokenExpiry = now.AddSeconds(Math.Max(60, tokenResponse.ExpiresIn));
            return accessToken;
        }
        catch (Exception ex) when (ex is JsonException or CryptographicException or KeyNotFoundException or FormatException)
        {
            return null;
        }
        finally { tokenGate.Release(); }
    }

    private static async Task<VerifiedPurchase?> ParsePurchaseAsync(HttpResponseMessage response, string productId, string receiptToken, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode) return null;
        var purchase = await response.Content.ReadFromJsonAsync<GooglePurchaseResponse>(cancellationToken: cancellationToken);
        if (purchase is null || purchase.PurchaseState != 0 || !string.Equals(purchase.ProductId, productId, StringComparison.Ordinal) || string.IsNullOrWhiteSpace(purchase.OrderId)) return null;
        return new VerifiedPurchase(receiptToken, purchase.ProductId!, purchase.PriceUsdCents, DateTimeOffset.FromUnixTimeMilliseconds(purchase.PurchaseTimeMillis), false, purchase.OrderId);
    }

    private static string Base64Url(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

public sealed record GoogleTokenResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("expires_in")] int ExpiresIn);

public sealed record GooglePurchaseResponse(
    [property: JsonPropertyName("productId")] string? ProductId,
    [property: JsonPropertyName("orderId")] string? OrderId,
    [property: JsonPropertyName("purchaseTimeMillis")] long PurchaseTimeMillis,
    [property: JsonPropertyName("purchaseState")] int PurchaseState,
    [property: JsonPropertyName("acknowledgementState")] int AcknowledgementState,
    [property: JsonPropertyName("consumptionState")] int ConsumptionState,
    [property: JsonPropertyName("priceUsdCents")] int PriceUsdCents);

public sealed record GoogleVoidedPurchasesResponse([property: JsonPropertyName("voidedPurchases")] IReadOnlyList<GoogleVoidedPurchase>? VoidedPurchases);
public sealed record GoogleVoidedPurchase([property: JsonPropertyName("orderId")] string? OrderId, [property: JsonPropertyName("purchaseToken")] string? PurchaseToken, [property: JsonPropertyName("voidedTimeMillis")] long VoidedTimeMillis);
