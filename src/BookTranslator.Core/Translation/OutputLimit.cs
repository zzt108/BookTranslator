using BookTranslator.Core.Books;
using BookTranslator.Core.Engine;

namespace BookTranslator.Core.Translation;

/// <summary>
/// The <c>max_tokens</c> of a request, from the text to translate (never the prompt around it). It stops a repetition
/// loop long before the context is full and leaves room for every translation measured so far. An ideograph counts as
/// four characters: its translation is that much longer.
/// </summary>
public static class OutputLimit
{
    public const int Minimum = 256;

    /// <summary>Null when thinking is on: the length of a thinking block cannot be foreseen.</summary>
    public static int? For(string text, RequestSettings settings) =>
        settings.DisableThinking
            ? Math.Max(Minimum, (text.Length + 3 * TextRules.CountIdeographs(text)) * 3 / 2)
            : null;
}
