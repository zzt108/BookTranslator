using System.Text.RegularExpressions;

namespace BookTranslator.Core.Translation;

public sealed class EmptyResponseException() : BadAnswerException("The model returned an empty response.");

/// <summary>Turns a model response into paragraphs.</summary>
public static partial class ResponseCleaner
{
    [GeneratedRegex(@"<think>.*?(</think>|\z)", RegexOptions.Singleline)]
    private static partial Regex Thinking();

    [GeneratedRegex(@"\n\s*\n")]
    private static partial Regex BlankLine();

    public static string StripThinking(string response) => Thinking().Replace(response, "");

    public static IReadOnlyList<string> Clean(string response)
    {
        var paragraphs = SplitParagraphs(StripThinking(response));
        return paragraphs.Count > 0 ? paragraphs : throw new EmptyResponseException();
    }

    public static IReadOnlyList<string> SplitParagraphs(string text) =>
        BlankLine().Split(text.Replace("\r", ""))
            .Select(p => p.Trim())
            .Where(p => p.Length > 0)
            .ToList();
}

/// <summary>A merged or split paragraph is worth a look, not a retry.</summary>
public static class ParagraphCountCheck
{
    public static string? Check(int sourceCount, int responseCount) =>
        sourceCount == responseCount ? null : $"Paragraph count {responseCount}/{sourceCount}";
}
