using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed record WalletBalanceResult(long PaidBalance, long Debt);
public sealed record WalletMutationResult(string Code, string? ReceiptId, bool Replayed, WalletBalanceResult Balance);
public sealed record WalletReceiptLookupResult(bool Found, string Code, string? ReceiptId, WalletBalanceResult Balance);

public sealed class WalletAuthority
{
    private readonly string connectionString;

    public WalletAuthority(string connectionString) => this.connectionString = connectionString;

    public Task<WalletMutationResult> CreditPaidAsync(string accountId, long amount, string reason, string referenceId, string requestId, CancellationToken cancellationToken = default) => MutateAsync(accountId, amount, reason, referenceId, requestId, false, cancellationToken);

    public Task<WalletMutationResult> SpendPaidAsync(string accountId, long amount, string reason, string requestId, CancellationToken cancellationToken = default) => MutateAsync(accountId, -amount, reason, requestId, requestId, true, cancellationToken);

    public Task<WalletMutationResult> RevokeOnRefundAsync(string accountId, string receiptId, CancellationToken cancellationToken = default) => MutateAsync(accountId, -1, "refund_revoke", receiptId, "refund:" + receiptId, true, cancellationToken);

    public Task<WalletMutationResult> RevokeAmountOnRefundAsync(string accountId, string receiptId, long amount, CancellationToken cancellationToken = default) => MutateAsync(accountId, -amount, "refund_revoke", receiptId, "refund:" + receiptId, true, cancellationToken);

    public async Task<WalletBalanceResult> GetWalletBalanceAsync(string accountId, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT balance,debt FROM wallet_paid WHERE account_id=$1", db);
        command.Parameters.AddWithValue(accountId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? new WalletBalanceResult(reader.GetInt64(0), reader.GetInt64(1)) : new WalletBalanceResult(0, 0);
    }

    public async Task<WalletReceiptLookupResult> LookupReceiptAsync(string accountId, string requestId, CancellationToken cancellationToken = default)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT l.entry_id,w.balance,w.debt FROM wallet_ledger l JOIN wallet_paid w ON w.account_id=l.account_id WHERE l.account_id=$1 AND l.request_id=$2", db);
        command.Parameters.AddWithValue(accountId);
        command.Parameters.AddWithValue(requestId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) return new WalletReceiptLookupResult(false, "NotFound", null, new WalletBalanceResult(0, 0));
        return new WalletReceiptLookupResult(true, "Found", reader.GetString(0), new WalletBalanceResult(reader.GetInt64(1), reader.GetInt64(2)));
    }

    private async Task<WalletMutationResult> MutateAsync(string accountId, long delta, string reason, string referenceId, string requestId, bool rejectDebt, CancellationToken cancellationToken)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(cancellationToken);
        await using var transaction = await db.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        await using var create = new NpgsqlCommand("INSERT INTO wallet_paid(account_id) VALUES($1) ON CONFLICT DO NOTHING", db, transaction);
        create.Parameters.AddWithValue(accountId);
        await create.ExecuteNonQueryAsync(cancellationToken);
        await using var wallet = new NpgsqlCommand("SELECT balance,debt FROM wallet_paid WHERE account_id=$1 FOR UPDATE", db, transaction);
        wallet.Parameters.AddWithValue(accountId);
        await using var walletReader = await wallet.ExecuteReaderAsync(cancellationToken);
        await walletReader.ReadAsync(cancellationToken);
        var current = walletReader.GetInt64(0);
        var debt = walletReader.GetInt64(1);
        await walletReader.CloseAsync();
        await using var replay = new NpgsqlCommand("SELECT entry_id,delta FROM wallet_ledger WHERE account_id=$1 AND request_id=$2", db, transaction);
        replay.Parameters.AddWithValue(accountId);
        replay.Parameters.AddWithValue(requestId);
        await using var replayReader = await replay.ExecuteReaderAsync(cancellationToken);
        if (await replayReader.ReadAsync(cancellationToken))
        {
            var receipt = replayReader.GetString(0);
            await replayReader.CloseAsync();
            await transaction.CommitAsync(cancellationToken);
            return new WalletMutationResult("Success", receipt, true, new WalletBalanceResult(current, debt));
        }

        await replayReader.CloseAsync();

        if (rejectDebt && debt > 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new WalletMutationResult("DebtOutstanding", null, false, new WalletBalanceResult(current, debt));
        }

        if (delta < 0 && current < -delta)
        {
            var nextDebt = reason == "refund_revoke" ? debt + (-delta - current) : debt;
            if (reason == "refund_revoke")
            {
                await using var debtCommand = new NpgsqlCommand("UPDATE wallet_paid SET balance=0,debt=$2,version=version+1 WHERE account_id=$1", db, transaction);
                debtCommand.Parameters.AddWithValue(accountId);
                debtCommand.Parameters.AddWithValue(nextDebt);
                await debtCommand.ExecuteNonQueryAsync(cancellationToken);
                await using var debtEntry = new NpgsqlCommand("INSERT INTO wallet_ledger(entry_id,account_id,delta,reason,ref_id,request_id) VALUES($1,$2,$3,$4,$5,$6) ON CONFLICT DO NOTHING", db, transaction);
                debtEntry.Parameters.AddWithValue(Guid.NewGuid().ToString("N"));
                debtEntry.Parameters.AddWithValue(accountId);
                debtEntry.Parameters.AddWithValue(delta);
                debtEntry.Parameters.AddWithValue(reason);
                debtEntry.Parameters.AddWithValue(referenceId);
                debtEntry.Parameters.AddWithValue(requestId);
                await debtEntry.ExecuteNonQueryAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new WalletMutationResult("Success", referenceId, false, new WalletBalanceResult(0, nextDebt));
            }

            await transaction.RollbackAsync(cancellationToken);
            return new WalletMutationResult("InsufficientPaid", null, false, new WalletBalanceResult(current, debt));
        }

        var entryId = Guid.NewGuid().ToString("N");
        await using var update = new NpgsqlCommand("UPDATE wallet_paid SET balance=balance+$2,version=version+1 WHERE account_id=$1", db, transaction);
        update.Parameters.AddWithValue(accountId);
        update.Parameters.AddWithValue(delta);
        await update.ExecuteNonQueryAsync(cancellationToken);
        await using var entry = new NpgsqlCommand("INSERT INTO wallet_ledger(entry_id,account_id,delta,reason,ref_id,request_id) VALUES($1,$2,$3,$4,$5,$6) ON CONFLICT DO NOTHING", db, transaction);
        entry.Parameters.AddWithValue(entryId);
        entry.Parameters.AddWithValue(accountId);
        entry.Parameters.AddWithValue(delta);
        entry.Parameters.AddWithValue(reason);
        entry.Parameters.AddWithValue(referenceId);
        entry.Parameters.AddWithValue(requestId);
        await entry.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new WalletMutationResult("Success", entryId, false, new WalletBalanceResult(current + delta, debt));
    }
}
