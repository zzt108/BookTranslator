using BookTranslator.Core.Engine;

namespace BookTranslator.Core.Translation;

public sealed record TranslationRequest(string Source, string? PreviousTranslated, string From, string To, string? Glossary);

public sealed record ChatMessage(string Role, string Content);

public interface IPromptStrategy
{
    PromptStrategyKind Kind { get; }
    IReadOnlyList<ChatMessage> Build(TranslationRequest request);
}

/// <summary>The one place that maps a profile's prompt kind to its strategy: a new model family is added here.</summary>
public static class PromptStrategies
{
    public static IPromptStrategy For(PromptStrategyKind kind) => kind switch
    {
        PromptStrategyKind.ChatTranslator => new ChatTranslatorPrompt(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown prompt strategy."),
    };
}
