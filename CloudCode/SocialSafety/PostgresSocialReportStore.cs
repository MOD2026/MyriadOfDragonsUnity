using Npgsql;
using Unity.Services.CloudCode.Apis;
using Unity.Services.CloudCode.Core;

namespace MyriadOfDragons.CloudCode.SocialSafety;

public sealed class PostgresSocialReportStore : ISocialReportStore
{
    private readonly string _connectionString;
    public PostgresSocialReportStore(string connectionString) => _connectionString = connectionString;

    public async Task<ReportResult> SubmitAsync(IExecutionContext context, IGameApiClient apiClient, ReportMessageRequest request, long serverUtcMs)
    {
        await using var db = new NpgsqlConnection(_connectionString); await db.OpenAsync();
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        await using var count = new NpgsqlCommand("SELECT count(*) FROM safety_reports WHERE reporter=$1 AND created_utc >= current_date AND created_utc < current_date + interval '1 day'", db, tx);
        count.Parameters.AddWithValue(context.PlayerId); if ((long)await count.ExecuteScalarAsync() >= 10) return new ReportResult { ErrorCode = "RATE_LIMITED", ClientRequestId = request.ClientRequestId, ServerUtcMs = serverUtcMs, AutomaticPenaltyApplied = false };
        await using var existing = new NpgsqlCommand("SELECT receipt_id FROM safety_reports WHERE reporter=$1 AND request_id=$2", db, tx); existing.Parameters.AddWithValue(context.PlayerId); existing.Parameters.AddWithValue(request.ClientRequestId); var replay = await existing.ExecuteScalarAsync(); if (replay is string receipt) return new ReportResult { Success = true, ClientRequestId = request.ClientRequestId, ReceiptId = receipt, ServerUtcMs = serverUtcMs, AutomaticPenaltyApplied = false };
        string id = Guid.NewGuid().ToString("N"); await using var insert = new NpgsqlCommand("INSERT INTO safety_reports(report_id,reporter,reported,reason,note,status,request_id,receipt_id) VALUES($1,$2,$3,$4,$5,'Queued',$6,$1)", db, tx); insert.Parameters.AddWithValue(id); insert.Parameters.AddWithValue(context.PlayerId); insert.Parameters.AddWithValue(request.ReportedAccountRef); insert.Parameters.AddWithValue(request.Reason.ToString()); insert.Parameters.AddWithValue((object?)request.Note ?? DBNull.Value); insert.Parameters.AddWithValue(request.ClientRequestId); await insert.ExecuteNonQueryAsync(); await tx.CommitAsync(); return new ReportResult { Success = true, ClientRequestId = request.ClientRequestId, ReceiptId = id, ServerUtcMs = serverUtcMs, AutomaticPenaltyApplied = false };
    }
}
