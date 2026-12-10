using System.Text;
using System.Text.Json.Nodes;
using BookTranslator.Core.Engine;

namespace BookTranslator.Core.Translation;

/// <summary>The answer hit the length limit (`max_tokens` or the context size).</summary>
public sealed class ResponseCutOffException()
    : BadAnswerException("The model's answer was cut off at the length limit.");

/// <summary>Talks to any OpenAI-compatible server (llama-server, LM Studio, Ollama /v1 ...).</summary>
public sealed class LlmClient(IHttpClientFactory httpFactory, Func<Uri> baseAddress) : ILlmClient
{
    public const string HttpClientName = "llm";

    public async Task<bool> IsReadyAsync(CancellationToken ct)
    {
        try
        {
            using var http = CreateClient();
            using var response = await http.GetAsync("v1/models", ct);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException) { return false; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return false; } // timeout
    }

    public async Task<LlmResult> ChatAsync(IReadOnlyList<ChatMessage> messages, RequestSettings settings, int? maxTokens,
                                           CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["model"] = "local",
            ["temperature"] = settings.Temperature,
            ["stream"] = false,
            ["messages"] = new JsonArray(messages
                .Select(m => (JsonNode)new JsonObject { ["role"] = m.Role, ["content"] = m.Content })
                .ToArray()),
        };
        // Qwen3.x: "thinking" is useless for translation and costs lots of time. Others ignore the switch.
        if (settings.DisableThinking)
            body["chat_template_kwargs"] = new JsonObject { ["enable_thinking"] = false };
        if (maxTokens is int limit) body["max_tokens"] = limit;

        using var http = CreateClient();
        using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        using var response = await http.PostAsync("v1/chat/completions", content, ct);
        var json = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"HTTP {(int)response.StatusCode}: {json}", null, response.StatusCode);

        var node = JsonNode.Parse(json);
        var choice = node?["choices"]?[0];
        var message = choice?["message"]
                      ?? throw new InvalidDataException("The model server sent an unexpected response.");
        // Half a chunk must not pass for a translation.
        if (choice["finish_reason"]?.GetValue<string>() == "length")
            throw new ResponseCutOffException();
        return new LlmResult(
            message["content"]?.GetValue<string>() ?? "",
            node!["usage"]?["completion_tokens"]?.GetValue<int>() ?? 0,
            node["timings"]?["predicted_per_second"]?.GetValue<double>());
    }

    private HttpClient CreateClient()
    {
        var http = httpFactory.CreateClient(HttpClientName);
        http.BaseAddress = baseAddress();
        http.Timeout = TimeSpan.FromMinutes(30); // one chunk on a slow model can take a while
        return http;
    }
}
