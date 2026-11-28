using System.Text.Json;

namespace MyriadOfDragons.CloudCode.RealmService;

public sealed class RequestBodyLimitMiddleware
{
    private const long DefaultLimitBytes = 64 * 1024;
    private readonly RequestDelegate next;

    public RequestBodyLimitMiddleware(RequestDelegate next)
    {
        this.next = next;
    }

    public async Task InvokeAsync(HttpContext context, IConfiguration configuration)
    {
        var limit = ResolveLimit(context.Request.Path, configuration);
        if (context.Request.ContentLength is > 0 and var contentLength && contentLength > limit)
        {
            await WriteTooLargeAsync(context, limit);
            return;
        }

        if (context.Request.ContentLength is null or > 0)
        {
            context.Request.EnableBuffering();
            var buffer = new byte[8192];
            var total = 0L;
            int read;
            while ((read = await context.Request.Body.ReadAsync(buffer.AsMemory(0, buffer.Length), context.RequestAborted)) > 0)
            {
                total += read;
                if (total > limit)
                {
                    await WriteTooLargeAsync(context, limit);
                    return;
                }
            }
            context.Request.Body.Position = 0;
        }

        await next(context);
    }

    private static long ResolveLimit(PathString path, IConfiguration configuration)
    {
        var routeKey = path.Value?.Trim('/').Replace('/', '_').Replace('-', '_').ToUpperInvariant();
        var routeValue = string.IsNullOrWhiteSpace(routeKey) ? null : configuration[$"REALM_MAX_BODY_BYTES_{routeKey}"] ?? Environment.GetEnvironmentVariable($"REALM_MAX_BODY_BYTES_{routeKey}");
        var configured = routeValue ?? configuration["REALM_MAX_BODY_BYTES"] ?? Environment.GetEnvironmentVariable("REALM_MAX_BODY_BYTES");
        return long.TryParse(configured, out var value) && value > 0 ? value : DefaultLimitBytes;
    }

    private static async Task WriteTooLargeAsync(HttpContext context, long limit)
    {
        context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(new { errorCode = "REQUEST_BODY_TOO_LARGE", maxBytes = limit }));
    }
}
