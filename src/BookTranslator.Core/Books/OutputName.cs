using System.Text;

namespace BookTranslator.Core.Books;

/// <summary>The file name (without extension) of the output: <c>hu - A hobbit (The Hobbit)</c>.</summary>
public static class OutputName
{
    public const int MaxLength = 150;

    // The characters Windows refuses in a file name; fixed here so the result does not depend on the OS running it.
    private static readonly char[] Invalid = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    /// <summary>
    /// <c>&lt;code&gt; - &lt;translated&gt; (&lt;original&gt;)</c>, safe as a file name, at most <see cref="MaxLength"/> characters.
    /// The part in brackets is left out when there is no translated title or it equals the original.
    /// <paramref name="fallbackTitle"/> stands in for an original title that is empty after cleaning.
    /// </summary>
    public static string Stem(string languageCode, string? translatedTitle, string originalTitle, string fallbackTitle = "")
    {
        var original = Clean(originalTitle);
        if (original.Length == 0) original = Clean(fallbackTitle);
        var translated = Clean(translatedTitle);

        var prefix = $"{languageCode} - ";
        var main = translated.Length > 0 ? translated : original;
        bool brackets = translated.Length > 0 && original.Length > 0
                        && !translated.Equals(original, StringComparison.OrdinalIgnoreCase);
        var stem = brackets ? $"{prefix}{main} ({original})" : prefix + main;
        if (stem.Length <= MaxLength) return stem.TrimEnd();

        // Too long: the original in brackets goes first, then the title itself is cut.
        stem = prefix + main;
        return stem.Length <= MaxLength ? stem.TrimEnd() : prefix + Cut(main, MaxLength - prefix.Length);
    }

    /// <summary>Edge space, runs of whitespace, invalid characters and trailing dots removed.</summary>
    private static string Clean(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return "";
        var sb = new StringBuilder(title.Length);
        foreach (var c in title)
        {
            if (char.IsWhiteSpace(c)) sb.Append(' ');
            else if (!char.IsControl(c) && Array.IndexOf(Invalid, c) < 0) sb.Append(c);
        }
        var parts = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', parts).TrimEnd('.', ' ');
    }

    /// <summary>Cuts on a whitespace boundary when there is one, never inside a surrogate pair.</summary>
    private static string Cut(string text, int length)
    {
        var cut = text[..length];
        if (char.IsHighSurrogate(cut[^1])) cut = cut[..^1];
        var space = cut.LastIndexOf(' ');
        if (space > 0 && length < text.Length && text[length] != ' ') cut = cut[..space];
        return cut.TrimEnd('.', ' ');
    }
}
