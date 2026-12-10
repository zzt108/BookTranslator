using System.Text.RegularExpressions;
using BookTranslator.App.Hosting;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Translation;

namespace BookTranslator.App.Services;

/// <summary>Debug stand-in (<c>"fakeModel": true</c> in settings.json): marks the source text as translated.</summary>
public sealed class DebugLlmClient : ILlmClient
{
    public Task<bool> IsReadyAsync(CancellationToken ct) => Task.FromResult(true);

    public async Task<LlmResult> ChatAsync(IReadOnlyList<ChatMessage> messages, RequestSettings settings, int? maxTokens,
                                           CancellationToken ct)
    {
        await Task.Delay(500, ct);
        var content = messages[^1].Content.Replace("\r", "");
        var marker = content.LastIndexOf("ext to translate:\n", StringComparison.OrdinalIgnoreCase);
        var source = marker < 0 ? content : content[(marker + "ext to translate:\n".Length)..];
        return new LlmResult(Fake(source), source.Length / 4, 42);
    }

    /// <summary>Numbered lines are answered line by line, a book's text paragraph by paragraph.</summary>
    private static string Fake(string source)
    {
        var lines = source.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return lines.Length > 0 && lines.All(l => NumberedLine.IsMatch(l))
            ? string.Join('\n', lines.Select(l => NumberedLine.Replace(l, "$1[fake] ")))
            : string.Join("\n\n", ResponseCleaner.SplitParagraphs(source).Select(p => "[fake] " + p));
    }

    private static readonly Regex NumberedLine = new(@"^(\[\d+\] )");
}

/// <summary>Picks the real client or the debug stand-in at each call, as the setting says.</summary>
public sealed class SwitchingLlmClient(ILlmClient real, ILlmClient fake, SettingsStore settings) : ILlmClient
{
    private ILlmClient Current => settings.Current.FakeModel ? fake : real;

    public Task<bool> IsReadyAsync(CancellationToken ct) => Current.IsReadyAsync(ct);

    public Task<LlmResult> ChatAsync(IReadOnlyList<ChatMessage> messages, RequestSettings request, int? maxTokens,
                                     CancellationToken ct) =>
        Current.ChatAsync(messages, request, maxTokens, ct);
}
