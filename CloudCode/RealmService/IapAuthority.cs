using System.Text.Json;
using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public interface IPurchaseVerifier
{
    Task<VerifiedPurchase?> VerifyAsync(string receiptToken, string productId, CancellationToken cancellationToken = default);
    Task<bool> FinishAsync(VerifiedPurchase purchase, string productId, CancellationToken cancellationToken = default) => Task.FromResult(true);
}

public sealed record VerifiedPurchase(string PurchaseToken, string ProductId, int PriceUsdCents, DateTimeOffset PurchasedUtc, bool Refunded = false, string? OrderId = null);

public sealed class UnavailablePurchaseVerifier : IPurchaseVerifier
{
    public Task<VerifiedPurchase?> VerifyAsync(string receiptToken, string productId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<VerifiedPurchase?>(null);
    }
}

public sealed class IapAuthority
{
    private const int RollingCeilingCents = 4999;
    private readonly string connectionString;
    private readonly WalletAuthority wallet;

    public IapAuthority(string connectionString)
    {
        this.connectionString = connectionString;
        wallet = new WalletAuthority(connectionString);
    }

    public async Task<IapMutationResult> RedeemAsync(string accountId, string receiptToken, string productId, string requestId, IPurchaseVerifier verifier, DateTimeOffset serverUtc, CancellationToken cancellationToken = default)
    {
        var catalog = IapCatalog.Get(productId);
        if (catalog is null)
        {
            return IapMutationResult.Rejected("INVALID_PRODUCT");
        }

        var verified = await verifier.VerifyAsync(receiptToken, productId, cancellationToken);
        if (verified is null || verified.Refunded || !string.Equals(verified.ProductId, productId, StringComparison.Ordinal) || verified.PriceUsdCents != catalog.PriceUsdCents)
        {
            return IapMutationResult.Rejected("RECEIPT_INVALID");
        }

        await EnsureSchemaAsync(cancellationToken);
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var transaction = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        var payloadHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(receiptToken + "|" + productId)));
        var existing = await FindReplayAsync(db, transaction, accountId, requestId, verified.PurchaseToken, payloadHash, cancellationToken);
        if (existing?.Code == "CONFLICT")
        {
            await transaction.RollbackAsync(cancellationToken);
            return existing;
        }
        if (existing is not null)
        {
            await transaction.CommitAsync(cancellationToken);
            return existing with { Replayed = true };
        }

        if (catalog.OncePerAccount && await CountAsync(db, transaction, "SELECT count(*) FROM iap_grant WHERE account_id=$1 AND product_id=$2 AND state='Applied'", cancellationToken, accountId, productId) > 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return IapMutationResult.Rejected("ALREADY_CLAIMED");
        }

        var since = serverUtc.UtcDateTime.AddDays(-30);
        var spent = await SumAsync(db, transaction, "SELECT COALESCE(sum(price_usd_cents),0) FROM iap_receipt WHERE account_id=$1 AND state IN ('Validated','Granted') AND purchased_utc >= $2", cancellationToken, accountId, since);
        if (spent + verified.PriceUsdCents > RollingCeilingCents)
        {
            await transaction.RollbackAsync(cancellationToken);
            return IapMutationResult.Rejected("PURCHASE_LIMIT_REACHED");
        }

        var receiptId = Guid.NewGuid().ToString("N");
        var grantId = Guid.NewGuid().ToString("N");
        var grantJson = JsonSerializer.Serialize(new { gems = catalog.Gems, scoutCache = catalog.ScoutCache, energyPotion = catalog.EnergyPotion });
        await using var receipt = new NpgsqlCommand("INSERT INTO iap_receipt(receipt_id,account_id,store,provider_transaction_id,product_id,payload_hash,purchased_utc,price_usd_cents,state,request_id) VALUES($1,$2,'GooglePlay',$3,$4,$5,$6,$7,'Granted',$8)", db, transaction);
        receipt.Parameters.AddWithValue(receiptId);
        receipt.Parameters.AddWithValue(accountId);
        receipt.Parameters.AddWithValue(verified.PurchaseToken);
        receipt.Parameters.AddWithValue(productId);
        receipt.Parameters.AddWithValue(payloadHash);
        receipt.Parameters.AddWithValue(verified.PurchasedUtc.UtcDateTime);
        receipt.Parameters.AddWithValue(verified.PriceUsdCents);
        receipt.Parameters.AddWithValue(requestId);
        await receipt.ExecuteNonQueryAsync(cancellationToken);
        await using var order = new NpgsqlCommand("UPDATE iap_receipt SET order_id=$2 WHERE receipt_id=$1", db, transaction);
        order.Parameters.AddWithValue(receiptId);
        order.Parameters.AddWithValue((object?)verified.OrderId ?? DBNull.Value);
        await order.ExecuteNonQueryAsync(cancellationToken);
        await using var grant = new NpgsqlCommand("INSERT INTO iap_grant(grant_id,receipt_id,account_id,product_id,grant_json) VALUES($1,$2,$3,$4,$5::jsonb)", db, transaction);
        grant.Parameters.AddWithValue(grantId);
        grant.Parameters.AddWithValue(receiptId);
        grant.Parameters.AddWithValue(accountId);
        grant.Parameters.AddWithValue(productId);
        grant.Parameters.AddWithValue(grantJson);
        await grant.ExecuteNonQueryAsync(cancellationToken);
        if (catalog.MonthlyDays > 0)
        {
            await using var subscription = new NpgsqlCommand("INSERT INTO iap_subscription(subscription_id,account_id,product_id,starts_utc,expires_utc,state) VALUES($1,$2,$3,$4,$5,'Active')", db, transaction);
            subscription.Parameters.AddWithValue(Guid.NewGuid().ToString("N"));
            subscription.Parameters.AddWithValue(accountId);
            subscription.Parameters.AddWithValue(productId);
            subscription.Parameters.AddWithValue(serverUtc.UtcDateTime);
            subscription.Parameters.AddWithValue(serverUtc.UtcDateTime.AddDays(catalog.MonthlyDays));
            await subscription.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var walletCreate = new NpgsqlCommand("INSERT INTO wallet_paid(account_id) VALUES($1) ON CONFLICT DO NOTHING", db, transaction);
        walletCreate.Parameters.AddWithValue(accountId);
        await walletCreate.ExecuteNonQueryAsync(cancellationToken);
        await using var walletRow = new NpgsqlCommand("SELECT balance,debt FROM wallet_paid WHERE account_id=$1 FOR UPDATE", db, transaction);
        walletRow.Parameters.AddWithValue(accountId);
        await using var walletReader = await walletRow.ExecuteReaderAsync(cancellationToken);
        await walletReader.ReadAsync(cancellationToken);
        var currentBalance = walletReader.GetInt64(0);
        var currentDebt = walletReader.GetInt64(1);
        await walletReader.CloseAsync();
        if (currentDebt > 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return IapMutationResult.Rejected("DEBT_OUTSTANDING");
        }

        var walletEntryId = Guid.NewGuid().ToString("N");
        if (catalog.Gems > 0)
        {
            await using var walletUpdate = new NpgsqlCommand("UPDATE wallet_paid SET balance=balance+$2,version=version+1 WHERE account_id=$1", db, transaction);
            walletUpdate.Parameters.AddWithValue(accountId);
            walletUpdate.Parameters.AddWithValue(catalog.Gems);
            await walletUpdate.ExecuteNonQueryAsync(cancellationToken);
            await using var walletLedger = new NpgsqlCommand("INSERT INTO wallet_ledger(entry_id,account_id,delta,reason,ref_id,request_id) VALUES($1,$2,$3,$4,$5,$6)", db, transaction);
            walletLedger.Parameters.AddWithValue(walletEntryId);
            walletLedger.Parameters.AddWithValue(accountId);
            walletLedger.Parameters.AddWithValue(catalog.Gems);
            walletLedger.Parameters.AddWithValue("iap:" + productId);
            walletLedger.Parameters.AddWithValue(receiptId);
            walletLedger.Parameters.AddWithValue(requestId);
            await walletLedger.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        var finishSucceeded = await verifier.FinishAsync(verified, productId, cancellationToken);
        if (!finishSucceeded)
        {
            await QueueAcknowledgeRetryAsync(accountId, receiptId, verified, productId, serverUtc, cancellationToken);
        }
        return new IapMutationResult("Success", receiptId, currentBalance + catalog.Gems, false, finishSucceeded ? null : "ACK_PENDING");
    }

    public async Task<int> RetryPendingFinishesAsync(IPurchaseVerifier verifier, DateTimeOffset serverUtc, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        var rows = new List<(string ReceiptId, string Token, string ProductId)>();
        await using (var command = new NpgsqlCommand("SELECT receipt_id,purchase_token,product_id FROM iap_ack_retry WHERE next_attempt_utc <= $1 ORDER BY next_attempt_utc LIMIT 100", db))
        {
            command.Parameters.AddWithValue(serverUtc.UtcDateTime);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken)) rows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
        }
        var completed = 0;
        foreach (var row in rows)
        {
            var purchase = new VerifiedPurchase(row.Token, row.ProductId, 0, serverUtc);
            if (await verifier.FinishAsync(purchase, row.ProductId, cancellationToken))
            {
                await using var delete = new NpgsqlCommand("DELETE FROM iap_ack_retry WHERE receipt_id=$1", db);
                delete.Parameters.AddWithValue(row.ReceiptId);
                await delete.ExecuteNonQueryAsync(cancellationToken);
                completed++;
            }
            else
            {
                await using var delay = new NpgsqlCommand("UPDATE iap_ack_retry SET attempts=attempts+1,next_attempt_utc=$2 WHERE receipt_id=$1", db);
                delay.Parameters.AddWithValue(row.ReceiptId);
                delay.Parameters.AddWithValue(serverUtc.UtcDateTime.AddMinutes(5));
                await delay.ExecuteNonQueryAsync(cancellationToken);
            }
        }
        return completed;
    }

    public async Task<int> ProcessVoidedPurchasesAsync(IReadOnlyList<GoogleVoidedPurchase> voidedPurchases, CancellationToken cancellationToken = default)
    {
        var reversed = 0;
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        foreach (var voided in voidedPurchases)
        {
            await using var command = new NpgsqlCommand("SELECT account_id,receipt_id FROM iap_receipt WHERE order_id=$1 OR provider_transaction_id=$2", db);
            command.Parameters.AddWithValue((object?)voided.OrderId ?? DBNull.Value);
            command.Parameters.AddWithValue((object?)voided.PurchaseToken ?? DBNull.Value);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                continue;
            }
            var accountId = reader.GetString(0);
            var receiptId = reader.GetString(1);
            await reader.CloseAsync();
            var result = await RevokeAsync(accountId, receiptId, cancellationToken);
            if (result.Code == "Success" && !result.Replayed) reversed++;
        }
        return reversed;
    }

    private async Task QueueAcknowledgeRetryAsync(string accountId, string receiptId, VerifiedPurchase purchase, string productId, DateTimeOffset serverUtc, CancellationToken cancellationToken)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("INSERT INTO iap_ack_retry(receipt_id,account_id,purchase_token,product_id,next_attempt_utc) VALUES($1,$2,$3,$4,$5) ON CONFLICT(receipt_id) DO NOTHING", db);
        command.Parameters.AddWithValue(receiptId);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(purchase.PurchaseToken);
        command.Parameters.AddWithValue(productId);
        command.Parameters.AddWithValue(serverUtc.UtcDateTime);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IapMutationResult> RevokeAsync(string accountId, string receiptId, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT product_id,grant_json,state FROM iap_grant WHERE account_id=$1 AND receipt_id=$2", db);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(receiptId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return IapMutationResult.Rejected("NOT_FOUND");
        }

        var productId = reader.GetString(0);
        var grant = reader.GetFieldValue<JsonDocument>(1).RootElement;
        var state = reader.GetString(2);
        await reader.CloseAsync();
        if (state == "Reversed")
        {
            return new IapMutationResult("Success", receiptId, null, true, "REFUND_ALREADY_APPLIED");
        }

        var gems = grant.TryGetProperty("gems", out var value) ? value.GetInt64() : 0;
        await using var transaction = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        await using var update = new NpgsqlCommand("UPDATE iap_grant SET state='Reversed',reversed_utc=now() WHERE account_id=$1 AND receipt_id=$2 AND state<>'Reversed'", db, transaction);
        update.Parameters.AddWithValue(accountId);
        update.Parameters.AddWithValue(receiptId);
        if (await update.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new IapMutationResult("Success", receiptId, null, true, "REFUND_ALREADY_APPLIED");
        }

        await transaction.CommitAsync(cancellationToken);
        var walletResult = await wallet.RevokeAmountOnRefundAsync(accountId, receiptId, gems, cancellationToken);
        return new IapMutationResult(walletResult.Code, receiptId, walletResult.Balance.PaidBalance, false, null);
    }

    public async Task<IapMutationResult> ClaimMonthlyAsync(string accountId, string requestId, DateTimeOffset serverUtc, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var transaction = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        await using var subscription = new NpgsqlCommand("SELECT subscription_id,expires_utc,last_claim_day,state FROM iap_subscription WHERE account_id=$1 AND product_id='monthly_gem_ledger' FOR UPDATE", db, transaction);
        subscription.Parameters.AddWithValue(accountId);
        await using var reader = await subscription.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            return IapMutationResult.Rejected("NOT_SUBSCRIBED");
        }

        var subscriptionId = reader.GetString(0);
        var expires = reader.GetDateTime(1);
        var lastClaim = reader.IsDBNull(2) ? (DateTime?)null : reader.GetDateTime(2);
        var state = reader.GetString(3);
        await reader.CloseAsync();
        if (state != "Active" || expires <= serverUtc.UtcDateTime)
        {
            await transaction.RollbackAsync(cancellationToken);
            return IapMutationResult.Rejected("EXPIRED");
        }

        if (lastClaim?.Date == serverUtc.UtcDateTime.Date)
        {
            await transaction.RollbackAsync(cancellationToken);
            return IapMutationResult.Rejected("ALREADY_CLAIMED");
        }

        await using var walletCreate = new NpgsqlCommand("INSERT INTO wallet_paid(account_id) VALUES($1) ON CONFLICT DO NOTHING", db, transaction);
        walletCreate.Parameters.AddWithValue(accountId);
        await walletCreate.ExecuteNonQueryAsync(cancellationToken);
        await using var wallet = new NpgsqlCommand("SELECT balance,debt FROM wallet_paid WHERE account_id=$1 FOR UPDATE", db, transaction);
        wallet.Parameters.AddWithValue(accountId);
        await using var walletReader = await wallet.ExecuteReaderAsync(cancellationToken);
        await walletReader.ReadAsync(cancellationToken);
        var balance = walletReader.GetInt64(0);
        var debt = walletReader.GetInt64(1);
        await walletReader.CloseAsync();
        if (debt > 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return IapMutationResult.Rejected("DEBT_OUTSTANDING");
        }

        var entryId = Guid.NewGuid().ToString("N");
        await using var updateWallet = new NpgsqlCommand("UPDATE wallet_paid SET balance=balance+50,version=version+1 WHERE account_id=$1", db, transaction);
        updateWallet.Parameters.AddWithValue(accountId);
        await updateWallet.ExecuteNonQueryAsync(cancellationToken);
        await using var ledger = new NpgsqlCommand("INSERT INTO wallet_ledger(entry_id,account_id,delta,reason,ref_id,request_id) VALUES($1,$2,50,'ledger_claim',$3,$4)", db, transaction);
        ledger.Parameters.AddWithValue(entryId);
        ledger.Parameters.AddWithValue(accountId);
        ledger.Parameters.AddWithValue(subscriptionId);
        ledger.Parameters.AddWithValue(requestId);
        await ledger.ExecuteNonQueryAsync(cancellationToken);
        await using var claim = new NpgsqlCommand("UPDATE iap_subscription SET last_claim_day=$2,state_version=state_version+1 WHERE subscription_id=$1", db, transaction);
        claim.Parameters.AddWithValue(subscriptionId);
        claim.Parameters.AddWithValue(serverUtc.UtcDateTime.Date);
        await claim.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new IapMutationResult("Success", entryId, balance + 50, false, null);
    }

    private async Task EnsureSchemaAsync(CancellationToken cancellationToken)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var iapSchema = new NpgsqlCommand("ALTER TABLE iap_receipt ADD COLUMN IF NOT EXISTS order_id text NULL; CREATE INDEX IF NOT EXISTS iap_receipt_order_id ON iap_receipt(order_id); CREATE TABLE IF NOT EXISTS iap_ack_retry(receipt_id text PRIMARY KEY,account_id text NOT NULL,purchase_token text NOT NULL,product_id text NOT NULL,next_attempt_utc timestamptz NOT NULL,attempts integer NOT NULL DEFAULT 0,created_utc timestamptz NOT NULL DEFAULT now())", db);
        await iapSchema.ExecuteNonQueryAsync(cancellationToken);
        await using var drop = new NpgsqlCommand("ALTER TABLE wallet_ledger DROP CONSTRAINT IF EXISTS wallet_ledger_reason_check", db);
        await drop.ExecuteNonQueryAsync(cancellationToken);
        await using var add = new NpgsqlCommand("ALTER TABLE wallet_ledger ADD CONSTRAINT wallet_ledger_reason_check CHECK(reason IN ('iap_grant','bundle_grant','ledger_claim','spend','refund_revoke') OR reason LIKE 'iap:%')", db);
        await add.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<IapMutationResult?> FindReplayAsync(NpgsqlConnection db, NpgsqlTransaction transaction, string accountId, string requestId, string purchaseToken, string payloadHash, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT receipt_id,payload_hash,request_id FROM iap_receipt WHERE account_id=$1 AND (request_id=$2 OR provider_transaction_id=$3) FOR UPDATE", db, transaction);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(requestId);
        command.Parameters.AddWithValue(purchaseToken);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var receipt = reader.GetString(0);
        var storedHash = reader.GetString(1);
        var storedRequestId = reader.GetString(2);
        await reader.CloseAsync();
        return storedRequestId == requestId && !string.Equals(storedHash, payloadHash, StringComparison.Ordinal)
            ? IapMutationResult.Rejected("CONFLICT")
            : new IapMutationResult("Success", receipt, null, true, null);
    }

    private static async Task<long> SumAsync(NpgsqlConnection db, NpgsqlTransaction transaction, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = new NpgsqlCommand(sql, db, transaction);
        for (var index = 0; index < values.Length; index++) command.Parameters.AddWithValue(values[index]);
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task<long> CountAsync(NpgsqlConnection db, NpgsqlTransaction transaction, string sql, CancellationToken cancellationToken, params object[] values)
    {
        return await SumAsync(db, transaction, sql, cancellationToken, values);
    }
}

public sealed record IapMutationResult(string Code, string? ReceiptId, long? PaidBalance, bool Replayed, string? Detail)
{
    public static IapMutationResult Rejected(string code) => new(code, null, null, false, null);
}

internal sealed record IapCatalogRow(string ProductId, int PriceUsdCents, long Gems, long ScoutCache, long EnergyPotion, int MonthlyDays, bool OncePerAccount);

internal static class IapCatalog
{
    private static readonly IReadOnlyDictionary<string, IapCatalogRow> Rows = new Dictionary<string, IapCatalogRow>(StringComparer.Ordinal)
    {
        ["gems_150"] = new("gems_150", 99, 150, 0, 0, 0, false),
        ["gems_750"] = new("gems_750", 499, 750, 0, 0, 0, false),
        ["gems_1500"] = new("gems_1500", 999, 1500, 0, 0, 0, false),
        ["gems_3000"] = new("gems_3000", 1999, 3000, 0, 0, 0, false),
        ["gems_7500"] = new("gems_7500", 4999, 7500, 0, 0, 0, false),
        ["monthly_gem_ledger"] = new("monthly_gem_ledger", 999, 0, 0, 0, 30, false),
        ["first_muster_bundle"] = new("first_muster_bundle", 999, 670, 1, 1, 0, true)
    };

    public static IapCatalogRow? Get(string productId) => Rows.TryGetValue(productId, out var row) ? row : null;
}
