namespace BookTranslator.Core;

/// <summary>
/// One API request with a time limit of its own: the shared client has none, because downloads run for hours.
/// </summary>
internal static class ApiRequest
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <exception cref="TimeoutException">No answer in time (a cancellation by the caller stays one).</exception>
    public static async Task<HttpResponseMessage> SendAsync(
        HttpClient http, HttpRequestMessage request, TimeProvider time, CancellationToken ct)
    {
        using var limit = new CancellationTokenSource(Timeout, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, limit.Token);
        try
        {
            return await http.SendAsync(request, linked.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException($"No answer within {Timeout.TotalSeconds:F0} seconds.");
        }
    }
}
