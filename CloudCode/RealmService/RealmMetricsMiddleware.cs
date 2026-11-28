namespace MyriadOfDragons.CloudCode.RealmService;

public sealed class RealmMetricsMiddleware
{
    private readonly RequestDelegate next;

    public RealmMetricsMiddleware(RequestDelegate next) => this.next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        finally
        {
            RealmMetrics.Record(context.Response.StatusCode);
        }
    }
}
