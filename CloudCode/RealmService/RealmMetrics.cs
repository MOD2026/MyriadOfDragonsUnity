using System.Threading;

namespace MyriadOfDragons.CloudCode.RealmService;

public static class RealmMetrics
{
    private static long requests;
    private static long clientErrors;
    private static long serverErrors;
    private static long rateLimited;
    private static long poolInUse;

    public static void Record(int statusCode)
    {
        Interlocked.Increment(ref requests);
        if (statusCode >= 400 && statusCode < 500) Interlocked.Increment(ref clientErrors);
        if (statusCode >= 500) Interlocked.Increment(ref serverErrors);
        if (statusCode == StatusCodes.Status429TooManyRequests) Interlocked.Increment(ref rateLimited);
    }

    public static void SetPoolInUse(long value) => Interlocked.Exchange(ref poolInUse, value);

    public static string Snapshot() => string.Join("\n", new[]
    {
        $"realm_requests_total {Interlocked.Read(ref requests)}",
        $"realm_client_errors_total {Interlocked.Read(ref clientErrors)}",
        $"realm_server_errors_total {Interlocked.Read(ref serverErrors)}",
        $"realm_rate_limited_total {Interlocked.Read(ref rateLimited)}",
        $"realm_pool_in_use {Interlocked.Read(ref poolInUse)}"
    }) + "\n";
}
