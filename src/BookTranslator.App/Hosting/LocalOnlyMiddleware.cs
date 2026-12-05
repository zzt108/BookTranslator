namespace BookTranslator.App.Hosting;

/// <summary>
/// Refuses requests that come from another web page open in the same browser: they carry a foreign Origin.
/// This protects the SignalR hub; other machines are kept out by the loopback binding and host filtering.
/// </summary>
public sealed class LocalOnlyMiddleware(RequestDelegate next, int port)
{
    private readonly string[] _origins = [$"http://127.0.0.1:{port}", $"http://localhost:{port}"];

    public Task InvokeAsync(HttpContext context)
    {
        var origin = context.Request.Headers.Origin;
        if (origin.Count > 0 && !_origins.Contains(origin.ToString(), StringComparer.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }
        return next(context);
    }
}
