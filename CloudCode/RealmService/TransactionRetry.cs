using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

internal static class TransactionRetry
{
    public static bool IsRetryable(PostgresException exception) => exception.SqlState is "40001" or "40P01";

    public static async Task<RealmMutationResult> RunAsync(Func<Task<RealmMutationResult>> operation, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (PostgresException exception) when (IsRetryable(exception) && attempt < 2)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(20 + Random.Shared.Next(41)), cancellationToken);
            }
            catch (PostgresException exception) when (IsRetryable(exception))
            {
                return new RealmMutationResult { Code = RealmResultCode.StaleVersion };
            }
        }
    }
}
