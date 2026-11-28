using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

// Authenticated transcript reference fetch + signing/verification boundary (temporary Platform/SRE ownership pass,
// 2026-09-27 - no separate platform room exists yet). The real Battle client records its own combat replay
// transcript and pushes it to this trusted store AT PLAY TIME, signed by Platform/SRE's key, keyed by the
// transcript's own content hash - before the player could ever tamper with it. BE's verifier (see
// HeadlessReplayBattleAttestationVerifier) fetches BY THAT HASH REFERENCE rather than trusting anything the client
// resubmits later in its BattleAttestation: an inline client-submitted blob can never be stronger evidence than the
// seed/deck/ruleset binding already provides, since the client could always submit some self-consistent blob+hash
// pair for a transcript it does not actually hold.

/// <summary>One authenticated transcript record as returned by the trusted store: the blob content plus Platform/
/// SRE's signature over it (via the existing <see cref="ICC10Signer"/> "transcript" domain - no new key material,
/// no new signing scheme).</summary>
public sealed class SignedTranscriptRecord
{
    public string Blob { get; set; } = string.Empty;
    public string Signature { get; set; } = string.Empty;
    public long RecordedUtcMs { get; set; }
}

/// <summary>THE BE seam for the authenticated transcript store. Fetch is BY REFERENCE (the transcript's own content
/// hash) - the store, not the client, is the source of truth for what a given hash actually contains. The shipped
/// default (<see cref="NotConfiguredTranscriptBlobStore"/>) always reports "not found", so a missing/misconfigured
/// store can only ever leave an attestation Unverified/retryable, never falsely convict a player.</summary>
public interface ITranscriptBlobStore
{
    Task<SignedTranscriptRecord?> FetchAsync(IExecutionContext context, IGameApiClient apiClient, string transcriptHash);
}

public sealed class NotConfiguredTranscriptBlobStore : ITranscriptBlobStore
{
    public Task<SignedTranscriptRecord?> FetchAsync(IExecutionContext context, IGameApiClient apiClient, string transcriptHash) =>
        Task.FromResult<SignedTranscriptRecord?>(null);
}

/// <summary>Reference-only configuration for the trusted transcript store: an endpoint URL, a bearer token, and a
/// timeout, all READ from Remote Config - never generated, defaulted, or invented here. Same shape/reasoning as
/// <see cref="IHeadlessReplayConfig"/> and <see cref="RemoteConfigCC10SigningKeyProvider"/>; deliberately a SEPARATE
/// interface from the replay-service config because the transcript store and the replay engine are conceptually
/// distinct trusted systems (a content-addressed record store vs. a combat simulator) even if Platform/SRE happens
/// to host them together.</summary>
public interface ITranscriptStoreConfig
{
    Task<HeadlessReplayEndpoint?> GetAsync(IExecutionContext context, IGameApiClient apiClient);
}

public sealed class RemoteConfigTranscriptStoreConfig : ITranscriptStoreConfig
{
    public Task<HeadlessReplayEndpoint?> GetAsync(IExecutionContext context, IGameApiClient apiClient) =>
        // Reference-only: Platform/SRE wires the real Remote Config read (cc10.transcriptStore.endpointUrl/
        // .bearerToken/.timeoutMs) here. Deliberately null so the shipped default stays fail-closed until a real
        // endpoint is configured - no URL or token is ever invented in this repository.
        Task.FromResult<HeadlessReplayEndpoint?>(null);
}

/// <summary>Real production implementation: GETs the transcript record by its content-hash reference from the
/// configured trusted store. Bounded by a real timeout - a slow or hung store must never block settlement
/// indefinitely. Any transport failure, non-success status, or malformed response reports "not found"
/// (<c>null</c>) - only a fetched-and-signature-verified record may ever be trusted, and that verification happens
/// one layer up in <see cref="HeadlessReplayBattleAttestationVerifier"/>, never here.</summary>
public sealed class HttpTranscriptBlobStore : ITranscriptBlobStore
{
    private readonly ITranscriptStoreConfig _config;
    private readonly HttpClient _http;
    private readonly IAttestationAuditLog _audit;

    public HttpTranscriptBlobStore(ITranscriptStoreConfig config, HttpClient? httpClient = null, IAttestationAuditLog? audit = null)
    {
        _config = config;
        _http = httpClient ?? new HttpClient();
        _audit = audit ?? new NoOpAttestationAuditLog();
    }

    public async Task<SignedTranscriptRecord?> FetchAsync(IExecutionContext context, IGameApiClient apiClient, string transcriptHash)
    {
        HeadlessReplayEndpoint? endpoint;
        try
        {
            endpoint = await _config.GetAsync(context, apiClient);
        }
        catch (Exception)
        {
            return null;
        }

        string? configProblem = HeadlessReplayEndpointValidation.Validate(endpoint);
        if (configProblem != null)
        {
            _audit.Record(new AttestationAuditEvent { Kind = AttestationAuditEventKind.ConfigValidationFailed, TranscriptHash = transcriptHash, ReasonCode = "transcriptStore:" + configProblem });
            return null;
        }

        if (string.IsNullOrEmpty(transcriptHash))
        {
            return null;
        }

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(endpoint.TimeoutMs > 0 ? endpoint.TimeoutMs : 5_000));
        try
        {
            string url = endpoint.EndpointUrl.TrimEnd('/') + "/" + Uri.EscapeDataString(transcriptHash);
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (!string.IsNullOrEmpty(endpoint.BearerToken))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", endpoint.BearerToken);
            }

            using HttpResponseMessage response = await _http.SendAsync(request, cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            string body = await response.Content.ReadAsStringAsync();
            var wire = JsonConvert.DeserializeObject<TranscriptWireResponse>(body);
            if (wire == null || string.IsNullOrEmpty(wire.Blob) || string.IsNullOrEmpty(wire.Signature))
            {
                return null;
            }

            return new SignedTranscriptRecord { Blob = wire.Blob, Signature = wire.Signature, RecordedUtcMs = wire.RecordedUtcMs };
        }
        catch (Exception)
        {
            // Timeout, transport failure, or malformed response - an availability problem, never tamper evidence.
            return null;
        }
    }

    private sealed class TranscriptWireResponse
    {
        [JsonProperty("blob")] public string? Blob { get; set; }
        [JsonProperty("signature")] public string? Signature { get; set; }
        [JsonProperty("recordedUtcMs")] public long RecordedUtcMs { get; set; }
    }
}
