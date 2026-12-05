using BookTranslator.Core.Engine;

namespace BookTranslator.Core.Translation;

public sealed record LlmResult(string Text, int CompletionTokens, double? TokensPerSecond);

public interface ILlmClient
{
    Task<bool> IsReadyAsync(CancellationToken ct);
    Task<LlmResult> ChatAsync(IReadOnlyList<ChatMessage> messages, RequestSettings settings, CancellationToken ct);
}
