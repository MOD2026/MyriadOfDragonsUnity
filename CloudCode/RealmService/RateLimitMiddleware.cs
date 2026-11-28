using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed class RateLimitMiddleware
{
    private static readonly HashSet<string> ReadOnlyRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        "/v1/realm/GrantUnacked",
        "/v1/realm/MailInbox",
        "/v1/realm/GuildGetMine",
        "/v1/realm/GuildList",
        "/v1/realm/AccountDeletionStatus",
        "/v1/account/delete/status",
        "/v1/worldmap/state",
        "/v1/worldmap/overview",
        "/v1/worldmap/tile",
        "/v1/worldmap/chunks",
        "/v1/mail/inbox"
    };

    private static readonly HashSet<string> StrictRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        "/v1/realm/GuildDonate",
        "/v1/guild/donate",
        "/v1/realm/GuildStorePurchase",
        "/v1/guild/store/purchase",
        "/v1/realm/WorldMarchClaim",
        "/v1/worldmap/march/claim",
        "/v1/mail/send",
        "/v1/realm/SafetyReport",
        "/v1/safety/report"
    };

    private readonly RequestDelegate next;
    private readonly ConcurrentDictionary<string, Bucket> buckets = new(StringComparer.Ordinal);

    public RateLimitMiddleware(RequestDelegate next)
    {
        this.next = next;
    }

    public async Task InvokeAsync(HttpContext context, IConfiguration configuration)
    {
        if (context.Request.Method.Equals("POST", StringComparison.OrdinalIgnoreCase))
        {
            var accountId = context.Request.Headers["X-Account-Id"].FirstOrDefault() ?? "anonymous";
            var path = context.Request.Path.Value ?? "/";
            var strict = StrictRoutes.Contains(path);
            var mapRead = !strict && ReadOnlyRoutes.Contains(path) && path.StartsWith("/v1/worldmap/", StringComparison.OrdinalIgnoreCase);
            var capacity = ReadPositive(configuration, strict ? "REALM_STRICT_RATE_LIMIT_CAPACITY" : mapRead ? "REALM_MAP_READ_RATE_LIMIT_CAPACITY" : "REALM_RATE_LIMIT_CAPACITY", strict ? 10 : mapRead ? 120 : 60);
            var perMinute = ReadPositive(configuration, strict ? "REALM_STRICT_RATE_LIMIT_PER_MINUTE" : mapRead ? "REALM_MAP_READ_RATE_LIMIT_PER_MINUTE" : "REALM_RATE_LIMIT_PER_MINUTE", strict ? 10 : mapRead ? 120 : 60);
            var bucket = buckets.GetOrAdd(accountId + "\u001f" + path, _ => new Bucket(capacity, perMinute));
            var result = bucket.TryConsume(capacity, perMinute);
            if (!result.Allowed)
            {
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(JsonSerializer.Serialize(new
                {
                    errorCode = "RATE_LIMITED",
                    retryAfterSeconds = result.RetryAfterSeconds
                }));
                return;
            }
        }

        await next(context);
    }

    private static double ReadPositive(IConfiguration configuration, string key, double fallback)
    {
        var raw = configuration[key] ?? Environment.GetEnvironmentVariable(key);
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0 ? value : fallback;
    }

    private sealed class Bucket
    {
        private readonly object gate = new();
        private double tokens;
        private long lastTick;

        public Bucket(double capacity, double perMinute)
        {
            tokens = capacity;
            lastTick = Environment.TickCount64;
        }

        public (bool Allowed, int RetryAfterSeconds) TryConsume(double capacity, double perMinute)
        {
            lock (gate)
            {
                var now = Environment.TickCount64;
                var elapsedSeconds = Math.Max(0, now - lastTick) / 1000d;
                tokens = Math.Min(capacity, tokens + elapsedSeconds * perMinute / 60d);
                lastTick = now;
                if (tokens >= 1d)
                {
                    tokens -= 1d;
                    return (true, 0);
                }

                var retry = Math.Max(1, (int)Math.Ceiling((1d - tokens) * 60d / perMinute));
                return (false, retry);
            }
        }
    }
}
