using BookTranslator.Core.Engine;

namespace BookTranslator.Core.Translation;

public sealed record LlmResult(string Text, int CompletionTokens, double? TokensPerSecond);

public interface ILlmClient
{
    Task<bool> IsReadyAsync(CancellationToken ct);
    /// <param name="maxTokens">The longest answer allowed, see <see cref="OutputLimit"/>; null for no limit.</param>
    Task<LlmResult> ChatAsync(IReadOnlyList<ChatMessage> messages, RequestSettings settings, int? maxTokens,
                              CancellationToken ct);
}
