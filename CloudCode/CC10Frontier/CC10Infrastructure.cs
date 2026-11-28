using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

public enum CC10DocKind { Player, Guild, Board, Season }

public sealed class CC10DocId
{
    public CC10DocId(CC10DocKind kind, string key)
    {
        Kind = kind;
        Key = key;
    }

    public CC10DocKind Kind { get; }
    public string Key { get; }
}

public sealed class CC10StorageException : Exception
{
    public CC10StorageException(string errorCode, Exception? inner = null)
        : base("CC10 storage failed.", inner)
    {
        ErrorCode = errorCode;
    }

    public string ErrorCode { get; }
}

/// <summary>Document store with compare-and-swap. LoadAsync returns the document (a fresh one when absent) with
/// <see cref="FrontierDocBase.VersionToken"/> set; SaveAsync writes it back ONLY if the stored version still matches that
/// token, otherwise throws CONFLICT (first valid compare-and-swap wins). A document is the atomic unit: one save is
/// all-or-nothing, which is how settlement stays atomic.</summary>
public interface ICC10Store
{
    Task<T> LoadAsync<T>(IExecutionContext context, IGameApiClient apiClient, CC10DocId id) where T : FrontierDocBase, new();
    Task SaveAsync<T>(IExecutionContext context, IGameApiClient apiClient, CC10DocId id, T doc) where T : FrontierDocBase;
}

/// <summary>GetServerUtc() is the ONLY clock authority (authority rule 3).</summary>
public interface ICC10Clock
{
    long UtcNowMs { get; }
}

public sealed class SystemCC10Clock : ICC10Clock
{
    public long UtcNowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
}

public static class CC10Time
{
    private const long DayMs = 86_400_000L;
    private const long WeekMs = 7 * DayMs;

    // Unix epoch (1970-01-01T00:00:00Z) is a Thursday - the 4th day of a Monday-based week (Mon=0..Sun=6), so it
    // sits 3 days after the preceding Monday. Shifting every timestamp forward by that offset before taking it
    // modulo a week aligns "week start" to Monday 00:00 UTC instead of to the epoch itself.
    private const long MondayEpochShiftMs = 3 * DayMs;

    public static string DayKey(long utcMs) =>
        DateTimeOffset.FromUnixTimeMilliseconds(utcMs).UtcDateTime.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static long DayStartMs(long utcMs) => utcMs - (utcMs % 86_400_000L);

    /// <summary>The most recent Monday 00:00 UTC at or before <paramref name="utcMs"/> - the packet's required
    /// 7-day UTC season/territory-window boundary (§9: "reset Monday 00:00 UTC").</summary>
    public static long WeekStartUtcMs(long utcMs) => utcMs - ((utcMs + MondayEpochShiftMs) % WeekMs);

    public static long WeekEndUtcMs(long utcMs) => WeekStartUtcMs(utcMs) + WeekMs;

    /// <summary>Stable identifier for the UTC week containing <paramref name="utcMs"/>, keyed by its Monday date -
    /// used as both the territory WindowId and the automatic ranking SeasonId, so both systems reset in lockstep.</summary>
    public static string WeekKey(long utcMs) =>
        DateTimeOffset.FromUnixTimeMilliseconds(WeekStartUtcMs(utcMs)).UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

/// <summary>Receipt/membership signing (Platform/SRE owns the key). Returns null when no key is configured, so the
/// service fails closed with SIGNING_NOT_CONFIGURED instead of issuing unsigned receipts.</summary>
public interface ICC10Signer
{
    Task<string?> SignAsync(IExecutionContext context, IGameApiClient apiClient, string domain, string payload);
    Task<bool> VerifyAsync(IExecutionContext context, IGameApiClient apiClient, string domain, string payload, string signature);
}

public sealed class HmacCC10Signer : ICC10Signer
{
    private readonly byte[] _key;

    public HmacCC10Signer(byte[] key)
    {
        _key = key ?? throw new ArgumentNullException(nameof(key));
    }

    public Task<string?> SignAsync(IExecutionContext context, IGameApiClient apiClient, string domain, string payload) =>
        Task.FromResult<string?>(Compute(domain, payload));

    public Task<bool> VerifyAsync(IExecutionContext context, IGameApiClient apiClient, string domain, string payload, string signature) =>
        Task.FromResult(!string.IsNullOrEmpty(signature) && CryptographicEquals(Compute(domain, payload), signature));

    private string Compute(string domain, string payload)
    {
        using var hmac = new HMACSHA256(_key);
        byte[] mac = hmac.ComputeHash(Encoding.UTF8.GetBytes(domain + "\n" + payload));
        return BitConverter.ToString(mac).Replace("-", string.Empty).ToLowerInvariant();
    }

    private static bool CryptographicEquals(string a, string b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        int diff = 0;
        for (int i = 0; i < a.Length; i++)
        {
            diff |= a[i] ^ b[i];
        }

        return diff == 0;
    }
}

public sealed class NotConfiguredCC10Signer : ICC10Signer
{
    public Task<string?> SignAsync(IExecutionContext context, IGameApiClient apiClient, string domain, string payload) =>
        Task.FromResult<string?>(null);

    public Task<bool> VerifyAsync(IExecutionContext context, IGameApiClient apiClient, string domain, string payload, string signature) =>
        Task.FromResult(false);
}

/// <summary>One named signing key. KeyMaterial is opaque bytes supplied entirely by whoever loads the ring (Platform/SRE's
/// real secret store) - this type never generates, defaults, or hardcodes key material.</summary>
public sealed class CC10SigningKey
{
    public CC10SigningKey(string keyId, byte[] keyMaterial, long? expiresAtUtcMs = null)
    {
        KeyId = keyId ?? throw new ArgumentNullException(nameof(keyId));
        KeyMaterial = keyMaterial ?? throw new ArgumentNullException(nameof(keyMaterial));
        ExpiresAtUtcMs = expiresAtUtcMs;
    }

    public string KeyId { get; }
    public byte[] KeyMaterial { get; }

    /// <summary>Null = never expires (the common case for an active or still-in-grace-period retired key).
    /// Platform/SRE sets this to end a retired key's verification grace window on a schedule, rather than having to
    /// synchronously remove it from the ring the instant rotation happens - both a still-present, non-expired
    /// previous key AND the current key verify during the overlap; an expired key does not, even if it is still
    /// physically present in the ring.</summary>
    public long? ExpiresAtUtcMs { get; }

    public bool IsExpiredAt(long nowUtcMs) => ExpiresAtUtcMs.HasValue && nowUtcMs >= ExpiresAtUtcMs.Value;
}

/// <summary>A rotation-ready key set: sign with <see cref="CurrentKeyId"/>, verify against ANY key still present (so a
/// signature made just before a rotation still verifies during the overlap window). Removing a retired key from
/// Keys - not this module's job - ends its verification grace period.</summary>
public sealed class CC10SigningKeyRing
{
    public CC10SigningKeyRing(string currentKeyId, IReadOnlyList<CC10SigningKey> keys)
    {
        CurrentKeyId = currentKeyId ?? throw new ArgumentNullException(nameof(currentKeyId));
        Keys = keys ?? throw new ArgumentNullException(nameof(keys));
    }

    public string CurrentKeyId { get; }
    public IReadOnlyList<CC10SigningKey> Keys { get; }

    public CC10SigningKey? Find(string keyId) => Keys.FirstOrDefault(k => k.KeyId == keyId);
    public CC10SigningKey? Current => Find(CurrentKeyId);
}

/// <summary>Loads the current signing key ring from an external, Platform/SRE-owned source. Returns null when
/// unavailable/not configured/malformed - the caller (RotatingHmacCC10Signer) then fails closed. No key material is
/// ever invented, defaulted, or hardcoded by this module.</summary>
public interface ICC10SigningKeyProvider
{
    Task<CC10SigningKeyRing?> LoadAsync(IExecutionContext context, IGameApiClient apiClient);
}

public sealed class NotConfiguredCC10SigningKeyProvider : ICC10SigningKeyProvider
{
    public Task<CC10SigningKeyRing?> LoadAsync(IExecutionContext context, IGameApiClient apiClient) => Task.FromResult<CC10SigningKeyRing?>(null);
}

/// <summary>Reads the key ring from Remote Config (external, Platform/SRE-owned): "cc10.signingKeyIds" (comma-separated
/// key ids), "cc10.signingKeyCurrentId" (which of those is used to SIGN new receipts), and one
/// "cc10.signingKeyMaterial.&lt;keyId&gt;" hex-encoded value per key id. This is a key REFERENCE mechanism, not a
/// secret store - the actual key material still lives entirely in Remote Config/Platform-SRE's real secret
/// management, never generated or defaulted here. Any missing/malformed piece -> null (fail closed).</summary>
public sealed class RemoteConfigCC10SigningKeyProvider : ICC10SigningKeyProvider
{
    public const string KeyIdsKey = "cc10.signingKeyIds";
    public const string CurrentKeyIdKey = "cc10.signingKeyCurrentId";
    public const string KeyMaterialKeyPrefix = "cc10.signingKeyMaterial.";
    public const string KeyExpiryKeyPrefix = "cc10.signingKeyExpiresAtUtcMs.";

    public async Task<CC10SigningKeyRing?> LoadAsync(IExecutionContext context, IGameApiClient apiClient)
    {
        try
        {
            var index = await RemoteConfigCC10Reader.ReadAsync(context, apiClient, new List<string> { KeyIdsKey, CurrentKeyIdKey });
            if (!index.TryGetValue(KeyIdsKey, out object? idsRaw) || !index.TryGetValue(CurrentKeyIdKey, out object? currentRaw))
            {
                return null;
            }

            string[] keyIds = (Convert.ToString(idsRaw, CultureInfo.InvariantCulture) ?? string.Empty)
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(id => id.Trim()).ToArray();
            string currentKeyId = (Convert.ToString(currentRaw, CultureInfo.InvariantCulture) ?? string.Empty).Trim();
            if (keyIds.Length == 0 || string.IsNullOrEmpty(currentKeyId) || !keyIds.Contains(currentKeyId))
            {
                return null;
            }

            var materialKeys = keyIds.Select(id => KeyMaterialKeyPrefix + id).ToList();
            var expiryKeys = keyIds.Select(id => KeyExpiryKeyPrefix + id).ToList();
            var materials = await RemoteConfigCC10Reader.ReadAsync(context, apiClient, materialKeys);
            var expiries = await RemoteConfigCC10Reader.ReadAsync(context, apiClient, expiryKeys);
            var keys = new List<CC10SigningKey>();
            foreach (string id in keyIds)
            {
                if (!materials.TryGetValue(KeyMaterialKeyPrefix + id, out object? hexRaw))
                {
                    return null;
                }

                // Any well-formed even-length hex string is accepted - key length is Platform/SRE's choice, not fixed here.
                string? hex = Convert.ToString(hexRaw, CultureInfo.InvariantCulture);
                byte[]? bytes = TryParseHex(hex);
                if (bytes == null || bytes.Length == 0)
                {
                    return null;
                }

                // Optional per-key expiry (ends a retired key's verification grace window on a schedule) - absent
                // means "never expires", the same as every key before this pass supported.
                long? expiresAtUtcMs = null;
                if (expiries.TryGetValue(KeyExpiryKeyPrefix + id, out object? expiryRaw) && expiryRaw != null
                    && long.TryParse(Convert.ToString(expiryRaw, CultureInfo.InvariantCulture), out long parsedExpiry))
                {
                    expiresAtUtcMs = parsedExpiry;
                }

                keys.Add(new CC10SigningKey(id, bytes, expiresAtUtcMs));
            }

            return new CC10SigningKeyRing(currentKeyId, keys);
        }
        catch
        {
            return null;
        }
    }

    private static byte[]? TryParseHex(string? hex)
    {
        if (string.IsNullOrEmpty(hex) || hex!.Length % 2 != 0)
        {
            return null;
        }

        try
        {
            byte[] bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            }

            return bytes;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

/// <summary>Rotation-ready signer: signs with the ring's CURRENT key (embedding the key id in the signature so a
/// verifier never has to guess which key made it), verifies against ANY key still present in a freshly-loaded ring (so
/// a signature made just before a rotation still verifies during the overlap window). The ring is reloaded on every
/// call (Cloud Code invocations are stateless) - if it is ever unavailable, both Sign and Verify fail closed.</summary>
public sealed class RotatingHmacCC10Signer : ICC10Signer
{
    private readonly ICC10SigningKeyProvider _keys;
    private readonly ICC10Clock? _clock;

    /// <summary>The <paramref name="clock"/> is optional (server UTC authority for the current-key/expired-key
    /// checks below) purely for backward construction compatibility with call sites that predate expiry support;
    /// omitting it disables expiry enforcement entirely (a key never expires), so every real production wiring
    /// SHOULD pass one.</summary>
    public RotatingHmacCC10Signer(ICC10SigningKeyProvider keys, ICC10Clock? clock = null)
    {
        _keys = keys ?? throw new ArgumentNullException(nameof(keys));
        _clock = clock;
    }

    public async Task<string?> SignAsync(IExecutionContext context, IGameApiClient apiClient, string domain, string payload)
    {
        var ring = await _keys.LoadAsync(context, apiClient);
        var current = ring?.Current;
        if (current == null || (_clock != null && current.IsExpiredAt(_clock.UtcNowMs)))
        {
            // Signing with an expired "current" key is a Platform/SRE configuration error (the ring should have
            // rotated CurrentKeyId already) - fail closed exactly like no key being configured at all, never sign
            // with a key past its own stated expiry.
            return null;
        }

        return current.KeyId + ":" + Compute(current.KeyMaterial, domain, payload);
    }

    public async Task<bool> VerifyAsync(IExecutionContext context, IGameApiClient apiClient, string domain, string payload, string signature)
    {
        var ring = await _keys.LoadAsync(context, apiClient);
        if (ring == null || string.IsNullOrEmpty(signature))
        {
            return false;
        }

        int separator = signature.IndexOf(':');
        if (separator <= 0)
        {
            return false;
        }

        var key = ring.Find(signature.Substring(0, separator));
        // Overlapping active/previous key validation: ANY key still present in the ring verifies (the active key AND
        // every previous key that has not been explicitly retired) - EXCEPT one whose own ExpiresAtUtcMs has passed,
        // which fails verification even though it is still physically present, ending its grace period on schedule.
        if (key == null || (_clock != null && key.IsExpiredAt(_clock.UtcNowMs)))
        {
            return false;
        }

        string expected = key.KeyId + ":" + Compute(key.KeyMaterial, domain, payload);
        return CryptographicEquals(expected, signature);
    }

    private static string Compute(byte[] keyMaterial, string domain, string payload)
    {
        using var hmac = new HMACSHA256(keyMaterial);
        byte[] mac = hmac.ComputeHash(Encoding.UTF8.GetBytes(domain + "\n" + payload));
        return BitConverter.ToString(mac).Replace("-", string.Empty).ToLowerInvariant();
    }

    private static bool CryptographicEquals(string a, string b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        int diff = 0;
        for (int i = 0; i < a.Length; i++)
        {
            diff |= a[i] ^ b[i];
        }

        return diff == 0;
    }
}

/// <summary>Valid = attestation verified, mission/cargo may settle. Invalid = a well-formed but wrong/tampered
/// attestation - counts as an anti-cheat strike (CC10FrontierService.Missions.cs's Strike()). Unverified = the
/// verifier itself could not reach a verdict (not configured, transient failure) - fails closed, retryable, NEVER a
/// strike (the client did nothing wrong).</summary>
public enum AttestationVerdict { Valid, Invalid, Unverified }

/// <summary>
/// THE BE SEAM FOR CR (docs/CC10_BETA_AUTHORITY_2026-09-27.md rule 4: "server verifies attestation around frozen
/// MatchResult"; docs/CC10_ROOM_DISPATCH_MAP_2026-09-27.md Prompt 2). CR's adapter implements this interface and
/// passes an instance to <see cref="CC10FrontierModule(IBattleAttestationVerifier)"/> - nothing else in this module
/// needs to change. The service (CC10FrontierService.Missions.cs's CheckAttestationAsync) has ALREADY done every
/// check that does not require replaying the match before calling this: missionId/encounterId/encounterSeed/
/// deckSnapshotHash/rulesetVersion binding, result/replay hash format, battleAttemptId reuse. What is left for a real
/// implementation to check is exactly the part only Battle can verify:
///  - re-simulate (or otherwise cryptographically verify) the encounter from <see cref="BattleAttestation.EncounterSeed"/>
///    and <see cref="BattleAttestation.DeckSnapshotHash"/> under <paramref name="expectedRulesetVersion"/>, and confirm
///    the real result equals <see cref="BattleAttestation.MatchResultHash"/>/<see cref="BattleAttestation.ReplayTranscriptHash"/>;
///  - confirm the real outcome matches <see cref="BattleAttestation.Outcome"/>;
///  - return Valid only if every check above passes, Invalid if the replay disagrees with the claimed
///    result/hash/outcome (a real tamper), or Unverified on any failure of the verifier ITSELF (never guess Valid).
/// The Battle engine is Unity C#, so a Cloud Code-native replay verifier does not exist yet: the shipped default
/// fails closed (always Unverified) and no mission or cargo encounter can settle until CR wires a real one in - see
/// CC10Frontier.ServerTests/BattleAttestationSeamTests.cs for the exact fail-closed guarantees this preserves.
/// </summary>
public interface IBattleAttestationVerifier
{
    Task<AttestationVerdict> VerifyAsync(IExecutionContext context, IGameApiClient apiClient, BattleAttestation attestation, string expectedRulesetVersion);
}

public sealed class NotConfiguredBattleAttestationVerifier : IBattleAttestationVerifier
{
    public Task<AttestationVerdict> VerifyAsync(IExecutionContext context, IGameApiClient apiClient, BattleAttestation attestation, string expectedRulesetVersion) =>
        Task.FromResult(AttestationVerdict.Unverified);
}

public interface IMinigameVerifier
{
    Task<bool> VerifyAsync(IExecutionContext context, IGameApiClient apiClient, MinigameSessionDto session, int score, string proofHash);
}

/// <summary>Structural verifier: proof must be a 64-hex hash. A game-specific replay verifier replaces it when the
/// minigame exists; the result can never gate progression regardless.</summary>
public sealed class StructuralMinigameVerifier : IMinigameVerifier
{
    public Task<bool> VerifyAsync(IExecutionContext context, IGameApiClient apiClient, MinigameSessionDto session, int score, string proofHash) =>
        Task.FromResult(CC10Hashing.IsHex64(proofHash));
}

/// <summary>Unavailable = the authority SOURCE itself could not be read/is not configured - retryable, never treated as
/// "not an operator" (a real operator must not be silently locked out by a transient config outage, and the shipped
/// no-operator default must not be confused with a deliberate, loaded, empty allowlist). NotOperator = the source
/// loaded fine and the caller is genuinely not on it. Operator = the caller is a named operator.</summary>
public enum OperatorAuthorityResult { Unavailable, NotOperator, Operator }

public interface ICC10OperatorAuthority
{
    Task<OperatorAuthorityResult> CheckAsync(IExecutionContext context, IGameApiClient apiClient);
}

/// <summary>Fails closed: season create/accept/freeze/publish/archive, and contest resolution, need a named operator
/// identity from Platform/SRE. No operator identity is invented here - Unavailable, always.</summary>
public sealed class NotConfiguredCC10OperatorAuthority : ICC10OperatorAuthority
{
    public Task<OperatorAuthorityResult> CheckAsync(IExecutionContext context, IGameApiClient apiClient) =>
        Task.FromResult(OperatorAuthorityResult.Unavailable);
}

/// <summary>Reads a comma-separated player-id allowlist from Remote Config (external, Platform/SRE-owned - no id is
/// invented here). A read/parse failure or a missing/blank key is Unavailable (the source could not be determined),
/// never silently treated as "empty allowlist, nobody is an operator".</summary>
public sealed class RemoteConfigCC10OperatorAuthority : ICC10OperatorAuthority
{
    public const string OperatorsKey = "cc10.operatorPlayerIds";

    public async Task<OperatorAuthorityResult> CheckAsync(IExecutionContext context, IGameApiClient apiClient)
    {
        try
        {
            var settings = await RemoteConfigCC10Reader.ReadAsync(context, apiClient, new List<string> { OperatorsKey });
            if (!settings.TryGetValue(OperatorsKey, out object? raw) || raw == null || string.IsNullOrWhiteSpace(Convert.ToString(raw, CultureInfo.InvariantCulture)))
            {
                return OperatorAuthorityResult.Unavailable;
            }

            string[] ids = Convert.ToString(raw, CultureInfo.InvariantCulture)!.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            return ids.Any(id => string.Equals(id.Trim(), context.PlayerId, StringComparison.Ordinal))
                ? OperatorAuthorityResult.Operator
                : OperatorAuthorityResult.NotOperator;
        }
        catch
        {
            return OperatorAuthorityResult.Unavailable;
        }
    }
}

/// <summary>Emergency-disable generation (authority rule 8). Disabled systems are READ-ONLY and reject every new
/// mutation without changing state. A load failure returns null: the service then rejects mutations (fail closed).</summary>
public sealed class CC10DisableState
{
    public long Generation { get; set; }
    public bool AllDisabled { get; set; }
    public HashSet<CC10SystemId> Disabled { get; set; } = new();

    public bool IsDisabled(CC10SystemId system) => AllDisabled || Disabled.Contains(system);
}

public interface ICC10DisableConfig
{
    Task<CC10DisableState?> LoadAsync(IExecutionContext context, IGameApiClient apiClient);
}

public sealed class RemoteConfigCC10DisableConfig : ICC10DisableConfig
{
    public const string GenerationKey = "cc10.authorityGeneration";
    public const string DisabledKey = "cc10.disabled";

    public async Task<CC10DisableState?> LoadAsync(IExecutionContext context, IGameApiClient apiClient)
    {
        try
        {
            var settings = await RemoteConfigCC10Reader.ReadAsync(context, apiClient, new List<string> { GenerationKey, DisabledKey });
            var state = new CC10DisableState();
            if (settings.TryGetValue(GenerationKey, out object? generation) && generation != null
                && long.TryParse(Convert.ToString(generation, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out long g))
            {
                state.Generation = g;
            }

            if (settings.TryGetValue(DisabledKey, out object? disabled) && disabled != null)
            {
                foreach (string token in Convert.ToString(disabled, CultureInfo.InvariantCulture)!.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string name = token.Trim();
                    if (string.Equals(name, "all", StringComparison.OrdinalIgnoreCase))
                    {
                        state.AllDisabled = true;
                    }
                    else if (Enum.TryParse(name, true, out CC10SystemId system))
                    {
                        state.Disabled.Add(system);
                    }
                }
            }

            return state;
        }
        catch
        {
            return null;
        }
    }
}

internal static class RemoteConfigCC10Reader
{
    public static async Task<IReadOnlyDictionary<string, object>> ReadAsync(IExecutionContext context, IGameApiClient apiClient, List<string> keys)
    {
        var response = await apiClient.RemoteConfigSettings.AssignSettingsGetAsync(
            context,
            context.AccessToken ?? throw new InvalidOperationException("Missing authenticated access token."),
            context.ProjectId ?? throw new InvalidOperationException("Missing project context."),
            context.EnvironmentId,
            null,
            keys,
            null,
            CancellationToken.None);
        return response.Data.Configs.Settings;
    }
}

public static class CC10Hashing
{
    public static string Sha256Hex(string value)
    {
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", string.Empty).ToLowerInvariant();
    }

    public static string Pseudonym(string prefix, string id) => prefix + Sha256Hex(id).Substring(0, 32);

    public static string PlayerPseudonym(string playerId) => Pseudonym("p_", playerId);

    public static string GuildPseudonym(string guildId) => Pseudonym("g_", guildId);

    /// <summary>The number of entries in the client's own fixed color palette - server picks an INDEX into it
    /// (never an RGB/hex value), so the actual colors stay entirely client-owned art direction while the
    /// assignment itself is still fully server-authoritative and deterministic (the same guild always gets the
    /// same index, never client-invented or randomly re-picked per read).</summary>
    public const int GuildColorPaletteSize = 12;

    /// <summary>Deterministic guild color-palette index (0..GuildColorPaletteSize-1), derived from the guild's own
    /// pseudonym - stable for the lifetime of the guild, never client-chosen, never re-derived from anything a
    /// client could influence (guild NAME, tag, etc. are never inputs here, only the already-pseudonymous id).</summary>
    public static int GuildColorKey(string guildPseudonym)
    {
        string hex = Sha256Hex(guildPseudonym).Substring(0, 8);
        long value = long.Parse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
        return (int)(value % GuildColorPaletteSize);
    }

    public static bool IsHex64(string? value)
    {
        if (value == null || value.Length != 64)
        {
            return false;
        }

        foreach (char c in value)
        {
            bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!hex)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Deterministic server-side seed: the client can neither choose nor predict it before assignment.</summary>
    public static string Seed(string playerId, string entityId, long attempt, long serverUtcMs) =>
        Sha256Hex($"seed|{playerId}|{entityId}|{attempt}|{serverUtcMs}");

    /// <summary>The documented deterministic transform from a server-issued opaque EncounterSeed hash to the actual
    /// numeric RNG seed the Battle engine must use for that encounter - the same "first 8 hex chars as a number"
    /// convention CC10RowSet.NpcPoolFor already uses for its own deterministic pick, applied here so BE's real
    /// EncounterSeed format (a hex-64 hash, never a bare int) can be checked against CR's ported AttestationCore's
    /// PureReplayTranscript.RngSeed (a plain int) without either side inventing a second, undocumented seed. Any
    /// production Battle client/headless replay service on the other side of this integration MUST derive its
    /// RngSeed the same way, or every attestation will show a genuine (and correct) seed mismatch as Invalid.</summary>
    public static int DeriveRngSeed(string encounterSeedHash)
    {
        string hex = encounterSeedHash.Length >= 8 ? encounterSeedHash.Substring(0, 8) : encounterSeedHash.PadLeft(8, '0');
        long value = long.Parse(hex, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
        return unchecked((int)value);
    }
}
