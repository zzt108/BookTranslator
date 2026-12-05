using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BookTranslator;

/// <summary>Talks to any OpenAI-compatible server (llama-server, LM Studio, Ollama /v1 ...).</summary>
public sealed class LlmClient : IDisposable
{
    readonly HttpClient _http;
    readonly string _model;
    readonly double _temperature;

    public LlmClient(string endpoint, string model, double temperature)
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri(endpoint.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromMinutes(30) // one chunk on a slow model can take a while
        };
        _model = model;
        _temperature = temperature;
    }

    public async Task<bool> IsAliveAsync()
    {
        try
        {
            using var resp = await _http.GetAsync("v1/models");
            return resp.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    public async Task<(string Text, int CompletionTokens)> ChatAsync(string system, string user, CancellationToken ct = default)
    {
        var body = new JsonObject
        {
            ["model"] = _model,
            ["temperature"] = _temperature,
            ["stream"] = false,
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = system },
                new JsonObject { ["role"] = "user", ["content"] = user }),
            // Qwen3.x: switch off "thinking" (useless for translation, costs lots of time). Others ignore it.
            ["chat_template_kwargs"] = new JsonObject { ["enable_thinking"] = false }
        };

        using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        using var resp = await _http.PostAsync("v1/chat/completions", content, ct);
        string json = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new HttpRequestException($"HTTP {(int)resp.StatusCode}: {json}");

        var node = JsonNode.Parse(json)!;
        string text = node["choices"]![0]!["message"]!["content"]?.GetValue<string>() ?? "";
        text = Regex.Replace(text, @"<think>.*?</think>", "", RegexOptions.Singleline).Trim();
        int tokens = node["usage"]?["completion_tokens"]?.GetValue<int>() ?? 0;
        return (text, tokens);
    }

    public void Dispose() => _http.Dispose();
}
