using System.Net;

namespace BookTranslator.Specs.Steps;

/// <summary>A server that takes the request and never answers.</summary>
public sealed class SilentHttp : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        // The real-time limit only keeps a broken time-out from hanging the test run.
        await Task.Delay(TimeSpan.FromSeconds(10), ct);
        throw new HttpRequestException("The request was never cancelled.");
    }
}

/// <summary>Answers HTTP requests from a function and remembers them.</summary>
public sealed class StubHttp(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Requests.Add(request);
        return Task.FromResult(respond(request));
    }

    public static HttpResponseMessage Text(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body) };
}
