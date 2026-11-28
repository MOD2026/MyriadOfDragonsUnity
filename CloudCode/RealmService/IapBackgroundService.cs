using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

public interface IServerUtcClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemServerUtcClock : IServerUtcClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

public interface IIapJobLock
{
    Task<bool> TryRunAsync(string lockName, Func<CancellationToken, Task> action, CancellationToken cancellationToken);
}

public interface IGoogleVoidedPurchaseSource
{
    Task<IReadOnlyList<GoogleVoidedPurchase>> GetVoidedPurchasesAsync(DateTimeOffset startUtc, CancellationToken cancellationToken = default);
}

public interface IIapJobJitter
{
    TimeSpan Apply(TimeSpan interval);
}

public sealed class DefaultIapJobJitter : IIapJobJitter
{
    private readonly Random random = Random.Shared;

    public TimeSpan Apply(TimeSpan interval)
    {
        var spread = Math.Max(1, interval.TotalSeconds * 0.1);
        return interval.Add(TimeSpan.FromSeconds((random.NextDouble() * 2 - 1) * spread));
    }
}

public sealed class PostgresIapJobLock : IIapJobLock
{
    private readonly string connectionString;

    public PostgresIapJobLock(string connectionString)
    {
        this.connectionString = connectionString;
    }

    public async Task<bool> TryRunAsync(string lockName, Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var acquire = new NpgsqlCommand("SELECT pg_try_advisory_lock(hashtext($1))", connection);
        acquire.Parameters.AddWithValue(lockName);
        if (!Convert.ToBoolean(await acquire.ExecuteScalarAsync(cancellationToken)))
        {
            return false;
        }

        try
        {
            await action(cancellationToken);
            return true;
        }
        finally
        {
            await using var release = new NpgsqlCommand("SELECT pg_advisory_unlock(hashtext($1))", connection);
            release.Parameters.AddWithValue(lockName);
            await release.ExecuteScalarAsync(CancellationToken.None);
        }
    }
}

public sealed record IapJobRunnerOptions(int RetryIntervalSeconds, int VoidIntervalSeconds)
{
    public static IapJobRunnerOptions From(IConfiguration configuration)
    {
        return new IapJobRunnerOptions(
            Read(configuration, "REALM_IAP_RETRY_SECONDS", 300),
            Read(configuration, "REALM_IAP_VOID_SECONDS", 3600));
    }

    private static int Read(IConfiguration configuration, string key, int fallback)
    {
        return int.TryParse(configuration[key] ?? Environment.GetEnvironmentVariable(key), out var value) && value > 0
            ? value
            : fallback;
    }
}

public sealed class IapJobRunner
{
    private readonly IapJobRunnerOptions options;
    private readonly IServerUtcClock clock;
    private readonly IIapJobLock jobLock;
    private readonly IIapJobJitter jitter;
    private readonly Func<DateTimeOffset, CancellationToken, Task<int>> retryPendingFinishes;
    private readonly Func<DateTimeOffset, CancellationToken, Task<int>> processVoidedPurchases;
    private DateTimeOffset? nextRetryUtc;
    private DateTimeOffset? nextVoidUtc;

    public IapJobRunner(IapJobRunnerOptions options, IServerUtcClock clock, IIapJobLock jobLock, Func<DateTimeOffset, CancellationToken, Task<int>> retryPendingFinishes, Func<DateTimeOffset, CancellationToken, Task<int>> processVoidedPurchases, IIapJobJitter? jitter = null)
    {
        this.options = options;
        this.clock = clock;
        this.jobLock = jobLock;
        this.jitter = jitter ?? new DefaultIapJobJitter();
        this.retryPendingFinishes = retryPendingFinishes;
        this.processVoidedPurchases = processVoidedPurchases;
    }

    public async Task TickAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        if (nextRetryUtc is null || now >= nextRetryUtc)
        {
            nextRetryUtc = now.Add(jitter.Apply(TimeSpan.FromSeconds(options.RetryIntervalSeconds)));
            await jobLock.TryRunAsync("realm:iap:retry", _ => retryPendingFinishes(now, cancellationToken), cancellationToken);
        }

        if (nextVoidUtc is null || now >= nextVoidUtc)
        {
            nextVoidUtc = now.Add(jitter.Apply(TimeSpan.FromSeconds(options.VoidIntervalSeconds)));
            await jobLock.TryRunAsync("realm:iap:void", _ => processVoidedPurchases(now, cancellationToken), cancellationToken);
        }
    }
}

public sealed class IapBackgroundService : BackgroundService
{
    private readonly IapJobRunner runner;
    private readonly TimeSpan pollInterval;

    public IapBackgroundService(IapJobRunner runner, IConfiguration configuration)
    {
        this.runner = runner;
        pollInterval = TimeSpan.FromSeconds(Math.Clamp(IapJobRunnerOptions.From(configuration).RetryIntervalSeconds / 10, 1, 30));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await runner.TickAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"IAP background tick failed closed: {exception.GetType().Name}");
            }

            await Task.Delay(pollInterval, stoppingToken);
        }
    }
}
