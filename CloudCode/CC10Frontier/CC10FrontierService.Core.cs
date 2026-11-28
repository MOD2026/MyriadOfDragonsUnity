using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

/// <summary>
/// CC10FrontierService: the server-owned authority for every CC10 beta system (docs/CC10_BETA_AUTHORITY_2026-09-27.md).
/// One command pipeline (<see cref="RunAsync{TDoc}"/>) implements the shared authority rules for ALL systems:
///  - GetServerUtc is the only clock; the client's time is display-only, and a server node that would move a document's
///    clock backwards is rejected (CLOCK_ROLLBACK);
///  - every mutation carries a requestId; a repeated requestId replays the ORIGINAL receipt (idempotency), a requestId
///    reused for a different action is rejected;
///  - stateVersion is the client-visible compare-and-swap value; the store enforces the real CAS, so the first valid
///    commit wins any two-client race and the loser gets CONFLICT and must reload (retrying its original requestId is safe);
///  - settlement is computed on a private copy and committed with ONE document write: all-or-nothing, no partial state;
///  - receipts are unique by (namespace, entity, attempt, reward contract, settlement version) through a permanent index;
///  - OfflineQueued commands are rejected (no offline claims) unless they replay an already-committed requestId;
///  - a per-system emergency-disable generation makes disabled systems read-only.
/// It changes no PlayerProfile/Save/MatchResult contract: Gold/Materials/Stamina amounts leave only as signed receipts.
/// </summary>
public sealed partial class CC10FrontierService
{
    private static readonly Regex SafeToken = new("^[A-Za-z0-9._:+-]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private const int MinRequestIdLength = 8;
    private const int MaxIdLength = 64;

    private readonly ICC10Store _store;
    private readonly ICC10Clock _clock;
    private readonly ICC10Signer _signer;
    private readonly ICC10DisableConfig _disable;
    private readonly CC10RowSet _rows;
    private readonly IBattleAttestationVerifier _attestation;
    private readonly IMinigameVerifier _minigame;
    private readonly ICC10OperatorAuthority _operators;

    public CC10FrontierService(
        ICC10Store store,
        ICC10Clock clock,
        ICC10Signer signer,
        ICC10DisableConfig disable,
        ICC10RowCatalog? rows = null,
        IBattleAttestationVerifier? attestation = null,
        IMinigameVerifier? minigame = null,
        ICC10OperatorAuthority? operators = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _signer = signer ?? throw new ArgumentNullException(nameof(signer));
        _disable = disable ?? throw new ArgumentNullException(nameof(disable));
        _rows = (rows ?? new StaticCC10RowCatalog()).Rows;
        _attestation = attestation ?? new NotConfiguredBattleAttestationVerifier();
        _minigame = minigame ?? new StructuralMinigameVerifier();
        _operators = operators ?? new NotConfiguredCC10OperatorAuthority();

        string? violation = _rows.Validate();
        if (violation != null)
        {
            throw new InvalidOperationException("CC10 row catalog violates the locked authority record: " + violation);
        }
    }

    // ------------------------------------------------------------------------------------------------ pipeline types

    internal sealed class ReceiptSpec
    {
        public string Namespace { get; set; } = string.Empty;
        public string EntityId { get; set; } = string.Empty;
        public string AttemptId { get; set; } = "0";
        public string RewardContract { get; set; } = "none";
        public int SettlementVersion { get; set; } = 1;
        public int GoldCredit { get; set; }
        public int MaterialsCredit { get; set; }
        public int GoldDebit { get; set; }
        public int MaterialsDebit { get; set; }
        public int StaminaDebit { get; set; }

        public string Key => $"{Namespace}|{EntityId}|{AttemptId}|{RewardContract}|{SettlementVersion}";
    }

    internal sealed class Outcome
    {
        public string? Error { get; private set; }
        public bool CommitOnError { get; private set; }
        public bool NoChange { get; private set; }
        public string? AlreadyKey { get; private set; }
        public ReceiptSpec? Spec { get; private set; }
        public Action<CC10CommandResult>? Fill { get; private set; }

        public static Outcome Fail(string error) => new() { Error = error };

        public static Outcome Ok(ReceiptSpec spec, Action<CC10CommandResult>? fill = null) => new() { Spec = spec, Fill = fill };

        /// <summary>Persist a state change (e.g. an anti-cheat strike) AND report the failure to the caller.</summary>
        public static Outcome CommitFail(string error, ReceiptSpec spec, Action<CC10CommandResult>? fill = null) =>
            new() { Error = error, CommitOnError = true, Spec = spec, Fill = fill };

        /// <summary>Success that changes nothing (nothing new to project): no receipt, no version bump.</summary>
        public static Outcome Unchanged(Action<CC10CommandResult>? fill = null) => new() { NoChange = true, Fill = fill };

        public static Outcome Already(string receiptKey) => new() { Error = CC10Errors.AlreadyCommitted, AlreadyKey = receiptKey };
    }

    internal sealed class CommandCtx<TDoc> where TDoc : FrontierDocBase
    {
        public CommandCtx(IExecutionContext context, IGameApiClient api, TDoc doc, long nowMs, CC10RowSet rows, string docKey)
        {
            DocKey = docKey;
            Context = context;
            Api = api;
            Doc = doc;
            NowMs = nowMs;
            DayKey = CC10Time.DayKey(nowMs);
            Rows = rows;
            PlayerId = context.PlayerId!;
            Pseudonym = CC10Hashing.PlayerPseudonym(PlayerId);
        }

        public string DocKey { get; }
        public IExecutionContext Context { get; }
        public IGameApiClient Api { get; }
        public TDoc Doc { get; }
        public long NowMs { get; }
        public string DayKey { get; }
        public CC10RowSet Rows { get; }
        public string PlayerId { get; }
        public string Pseudonym { get; }
    }

    // ------------------------------------------------------------------------------------------------ pipeline

    internal async Task<CC10CommandResult> RunAsync<TDoc>(
        IExecutionContext context,
        IGameApiClient apiClient,
        CC10DocId docId,
        CC10SystemId system,
        string action,
        CC10Request? request,
        Func<CommandCtx<TDoc>, Task<Outcome>> transition) where TDoc : FrontierDocBase, new()
    {
        var result = new CC10CommandResult();
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId))
        {
            return Reject(result, CC10Errors.AuthenticationRequired);
        }

        long now = _clock.UtcNowMs;
        Stamp(result, now);

        if (request == null)
        {
            return Reject(result, CC10Errors.InvalidRequest);
        }

        if (!IsValidRequestId(request.RequestId))
        {
            return Reject(result, CC10Errors.InvalidRequestId);
        }

        string requestId = request.RequestId!;

        var disable = await _disable.LoadAsync(context, apiClient);
        if (disable == null)
        {
            return Reject(result, CC10Errors.AuthorityUnavailable);
        }

        result.AuthorityGeneration = disable.Generation;
        if (disable.IsDisabled(system))
        {
            return Reject(result, CC10Errors.SystemDisabled);
        }

        if (request.ExpectedAuthorityGeneration.HasValue && request.ExpectedAuthorityGeneration.Value != disable.Generation)
        {
            return Reject(result, CC10Errors.AuthorityStale);
        }

        TDoc doc;
        try
        {
            doc = await _store.LoadAsync<TDoc>(context, apiClient, docId);
        }
        catch (CC10StorageException exception)
        {
            return Reject(result, exception.ErrorCode);
        }

        result.StateVersion = doc.StateVersion;

        var known = doc.RequestLedger.Find(r => r.RequestId == requestId);
        if (known != null)
        {
            if (known.Action != action)
            {
                return Reject(result, CC10Errors.RequestIdReused);
            }

            return Replay(result, doc, known);
        }

        if (request.OfflineQueued)
        {
            return Reject(result, CC10Errors.OfflineClaimRejected);
        }

        if (request.ExpectedStateVersion.HasValue && request.ExpectedStateVersion.Value != doc.StateVersion)
        {
            return Reject(result, CC10Errors.Conflict);
        }

        if (now + _rows.ClockBackwardToleranceMs < doc.LastServerUtcMs)
        {
            return Reject(result, CC10Errors.ClockRollback);
        }

        long effectiveNow = Math.Max(now, doc.LastServerUtcMs);
        Stamp(result, effectiveNow);

        TDoc work = Clone(doc);
        var ctx = new CommandCtx<TDoc>(context, apiClient, work, effectiveNow, _rows, docId.Key);
        Outcome outcome = await transition(ctx);

        if (outcome.NoChange)
        {
            result.Success = true;
            outcome.Fill?.Invoke(result);
            return result;
        }

        if (outcome.AlreadyKey != null)
        {
            var original = FindReceiptByKey(doc, outcome.AlreadyKey);
            result.Receipt = original;
            return Reject(result, CC10Errors.AlreadyCommitted);
        }

        if (outcome.Error != null && !outcome.CommitOnError)
        {
            return Reject(result, outcome.Error);
        }

        ReceiptSpec spec = outcome.Spec ?? throw new InvalidOperationException("A committing outcome must carry a receipt spec.");
        string key = spec.Key;
        if (doc.ReceiptIndex.ContainsKey(key))
        {
            result.Receipt = FindReceiptByKey(doc, key);
            return Reject(result, CC10Errors.AlreadyCommitted);
        }

        var receipt = new CC10Receipt
        {
            ReceiptId = "r_" + CC10Hashing.Sha256Hex(context.PlayerId + "|" + docId.Key + "|" + key).Substring(0, 32),
            Key = key,
            RequestId = requestId,
            Action = action,
            Namespace = spec.Namespace,
            EntityId = spec.EntityId,
            AttemptId = spec.AttemptId,
            RewardContract = spec.RewardContract,
            SettlementVersion = spec.SettlementVersion,
            ServerUtcMs = effectiveNow,
            StateVersionAfter = doc.StateVersion + 1,
            GoldCredit = spec.GoldCredit,
            MaterialsCredit = spec.MaterialsCredit,
            GoldDebit = spec.GoldDebit,
            MaterialsDebit = spec.MaterialsDebit,
            StaminaDebit = spec.StaminaDebit,
        };

        string? signature = await _signer.SignAsync(context, apiClient, "receipt", CanonicalReceipt(context.PlayerId, receipt));
        if (signature == null)
        {
            return Reject(result, CC10Errors.SigningNotConfigured);
        }

        receipt.Signature = signature;

        work.StateVersion = doc.StateVersion + 1;
        work.LastServerUtcMs = effectiveNow;
        work.Receipts.Add(receipt);
        if (work.Receipts.Count > FrontierDocBase.MaxStoredReceipts)
        {
            work.Receipts.RemoveRange(0, work.Receipts.Count - FrontierDocBase.MaxStoredReceipts);
        }

        work.ReceiptIndex[key] = receipt.ReceiptId;
        work.RequestLedger.Add(new RequestRecord { RequestId = requestId, Action = action, ReceiptKey = key, ReceiptId = receipt.ReceiptId });
        if (work.RequestLedger.Count > FrontierDocBase.MaxRequestLedger)
        {
            work.RequestLedger.RemoveRange(0, work.RequestLedger.Count - FrontierDocBase.MaxRequestLedger);
        }

        try
        {
            await _store.SaveAsync(context, apiClient, docId, work);
        }
        catch (CC10StorageException exception) when (exception.ErrorCode == CC10Errors.Conflict)
        {
            // First valid compare-and-swap won. If the winner was OUR requestId (a racing duplicate), replay it; otherwise
            // report the conflict with the fresh version so the client reloads authoritative state.
            try
            {
                TDoc fresh = await _store.LoadAsync<TDoc>(context, apiClient, docId);
                var raced = fresh.RequestLedger.Find(r => r.RequestId == requestId && r.Action == action);
                result.StateVersion = fresh.StateVersion;
                if (raced != null)
                {
                    return Replay(result, fresh, raced);
                }
            }
            catch (CC10StorageException)
            {
                return Reject(result, CC10Errors.StorageUnavailable);
            }

            return Reject(result, CC10Errors.Conflict);
        }
        catch (CC10StorageException exception)
        {
            return Reject(result, exception.ErrorCode);
        }

        result.StateVersion = work.StateVersion;
        result.Receipt = receipt;
        result.Success = outcome.Error == null;
        result.ErrorCode = outcome.Error;
        outcome.Fill?.Invoke(result);
        return result;
    }

    // ------------------------------------------------------------------------------------------------ helpers

    private void Stamp(CC10ResultBase result, long now)
    {
        result.ServerUtcMs = now;
        result.UtcDayKey = CC10Time.DayKey(now);
    }

    private static T Reject<T>(T result, string errorCode) where T : CC10ResultBase
    {
        result.Success = false;
        result.ErrorCode = errorCode;
        return result;
    }

    private static CC10CommandResult Replay<TDoc>(CC10CommandResult result, TDoc doc, RequestRecord record) where TDoc : FrontierDocBase
    {
        result.Success = true;
        result.Replayed = true;
        result.StateVersion = doc.StateVersion;
        result.Receipt = doc.Receipts.Find(r => r.ReceiptId == record.ReceiptId)
                         ?? new CC10Receipt { ReceiptId = record.ReceiptId, Key = record.ReceiptKey, RequestId = record.RequestId, Action = record.Action };
        return result;
    }

    private static CC10Receipt? FindReceiptByKey(FrontierDocBase doc, string key)
    {
        if (!doc.ReceiptIndex.TryGetValue(key, out string? receiptId))
        {
            return null;
        }

        return doc.Receipts.Find(r => r.ReceiptId == receiptId) ?? new CC10Receipt { ReceiptId = receiptId, Key = key };
    }

    internal static string CanonicalReceipt(string playerId, CC10Receipt r) =>
        string.Join("|", playerId, r.ReceiptId, r.Key, r.RequestId, r.Action, r.ServerUtcMs, r.StateVersionAfter,
            r.GoldCredit, r.MaterialsCredit, r.GoldDebit, r.MaterialsDebit, r.StaminaDebit);

    private static bool IsValidRequestId(string? requestId) =>
        !string.IsNullOrEmpty(requestId) && requestId!.Length >= MinRequestIdLength && requestId.Length <= MaxIdLength && SafeToken.IsMatch(requestId);

    private static bool IsSafeId(string? value) =>
        !string.IsNullOrEmpty(value) && value!.Length <= MaxIdLength && SafeToken.IsMatch(value);

    internal static T Clone<T>(T doc) where T : FrontierDocBase, new()
    {
        T copy = JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(doc)) ?? new T();
        copy.VersionToken = doc.VersionToken;
        return copy;
    }

    private static CC10DocId PlayerDoc(IExecutionContext context) => new(CC10DocKind.Player, context.PlayerId!);

    private static CC10DocId GuildDoc(string guildId) => new(CC10DocKind.Guild, guildId);

    private static readonly CC10DocId BoardDocId = new(CC10DocKind.Board, "board");
    private static readonly CC10DocId ContestBoardDocId = new(CC10DocKind.Board, "contest-board");
    private static readonly CC10DocId SeasonDocId = new(CC10DocKind.Season, "season");

    private static void Journal(PlayerFrontierState s, long now, string kind, string entityId, string receiptId)
    {
        s.Journal.Add(new JournalEntryDto { ServerUtcMs = now, Kind = kind, EntityId = entityId, ReceiptId = receiptId });
        if (s.Journal.Count > PlayerFrontierState.MaxJournal)
        {
            s.Journal.RemoveRange(0, s.Journal.Count - PlayerFrontierState.MaxJournal);
        }
    }

    /// <summary>Emit a server-attested ranking event into the document's outbox (same atomic commit as the settlement).
    /// <paramref name="points"/> defaults to the standard 1-point-per-eligible-claim rate; Vein Relay's own claim
    /// passes its real verified score instead (0-1200), since that track uses max-replace, not addition, at
    /// projection time.</summary>
    private void EmitRankingEvent(FrontierDocBase doc, RankingScope scope, string kind, string subjectPseudonym, string sourceKey, long now, int? points = null)
    {
        doc.RankingOutbox.Add(new RankingEvent
        {
            Seq = doc.NextRankingSeq,
            EventId = "e_" + CC10Hashing.Sha256Hex(kind + "|" + subjectPseudonym + "|" + sourceKey).Substring(0, 32),
            Scope = scope,
            Kind = kind,
            SubjectPseudonym = subjectPseudonym,
            Points = points ?? _rows.RankingPointsPerEvent,
            SourceReceiptId = sourceKey,
            ServerUtcMs = now,
        });
        doc.NextRankingSeq++;
    }

    // ------------------------------------------------------------------------------------------------ read endpoints

    /// <summary>GetServerUtc(): server clock, UTC day key and the emergency-disable authority generation. Never mutates.</summary>
    public async Task<ServerUtcResult> GetServerUtcAsync(IExecutionContext context, IGameApiClient apiClient)
    {
        var result = new ServerUtcResult();
        if (context == null || string.IsNullOrWhiteSpace(context.PlayerId))
        {
            return Reject(result, CC10Errors.AuthenticationRequired);
        }

        Stamp(result, _clock.UtcNowMs);
        var disable = await _disable.LoadAsync(context, apiClient);
        if (disable == null)
        {
            return Reject(result, CC10Errors.AuthorityUnavailable);
        }

        result.AuthorityGeneration = disable.Generation;
        result.Success = true;
        return result;
    }
}
