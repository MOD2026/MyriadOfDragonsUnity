using Npgsql;

namespace MyriadOfDragons.CloudCode.RealmService;

/// <summary>
/// Turns "the database connection pool / server is saturated" into 503 + Retry-After instead of an unhandled exception
/// (HTTP 500 plus a stack trace per request). Every other exception still propagates unchanged.
/// </summary>
public sealed class DatabaseOverloadMiddleware
{
    private readonly RequestDelegate next;

    public DatabaseOverloadMiddleware(RequestDelegate next)
    {
        this.next = next;
    }

    public async Task InvokeAsync(HttpContext context, ILogger<DatabaseOverloadMiddleware> logger)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception) when (IsOverload(exception) && !context.Response.HasStarted)
        {
            logger.LogWarning("Database saturated for {Path}: {Reason}", context.Request.Path.Value, exception is PostgresException pg ? pg.SqlState + " " + pg.MessageText : exception.InnerException?.GetType().Name ?? exception.GetType().Name);
            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            context.Response.Headers["Retry-After"] = "2";
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync("{\"errorCode\":\"AUTHORITY_UNAVAILABLE\",\"retryAfterSeconds\":2}");
        }
    }

    internal static bool IsOverload(Exception exception) => exception switch
    {
        // Npgsql wraps the pool-wait TimeoutException in an NpgsqlException.
        NpgsqlException { InnerException: TimeoutException } => true,
        // 53300 too_many_connections; 57P03 cannot_connect_now
        PostgresException { SqlState: "53300" or "57P03" } => true,
        _ => false
    };
}
