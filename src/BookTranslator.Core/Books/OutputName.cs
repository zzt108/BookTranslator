using System.Text;
using System.Text.RegularExpressions;

namespace BookTranslator.Core.Books;

/// <summary>The file name (without extension) of the output: <c>hu - A hobbit (The Hobbit)</c>.</summary>
public static class OutputName
{
    /// <summary>The cap for short folders.</summary>
    public const int MaxLength = 150;

    /// <summary>The longest full path the output builder writes, the temporary file included.</summary>
    public const int MaxFullPath = 240;

    /// <summary>The floor: a name is never cut below this, however long the folder.</summary>
    public const int MinLength = 30;

    // The Markdown is written to "<stem>.md.tmp" and then moved: the longest name the builder ever creates.
    private static readonly string LongestSuffix = ".md" + AtomicFile.TempExtension;

    // The characters Windows refuses in a file name; fixed here so the result does not depend on the OS running it.
    private static readonly char[] Invalid = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    /// <summary>
    /// The stem limit for files written into <paramref name="folder"/>: the full path of the longest file stays within
    /// <see cref="MaxFullPath"/>, the limit is at most <see cref="MaxLength"/> and at least <see cref="MinLength"/>.
    /// Pure string arithmetic: the folder need not exist.
    /// </summary>
    public static int MaxLengthFor(string folder)
    {
        var room = MaxFullPath - Path.GetFullPath(folder).Length - 1 - LongestSuffix.Length;
        return Math.Max(MinLength, Math.Min(MaxLength, room));
    }

    /// <summary>
    /// <c>&lt;code&gt; - &lt;translated&gt; (&lt;original&gt;)</c>, safe as a file name, at most <paramref name="maxLength"/> characters.
    /// The part in brackets is left out when there is no translated title or it equals the original.
    /// <paramref name="fallbackTitle"/> stands in for an original title that is empty after cleaning.
    /// </summary>
    public static string Stem(string languageCode, string? translatedTitle, string originalTitle, string fallbackTitle = "",
        int maxLength = MaxLength)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, MinLength);
        var original = Clean(originalTitle);
        if (original.Length == 0) original = Clean(fallbackTitle);
        var translated = Clean(translatedTitle);

        var prefix = $"{languageCode} - ";
        var main = translated.Length > 0 ? translated : original;
        bool brackets = translated.Length > 0 && original.Length > 0
                        && !translated.Equals(original, StringComparison.OrdinalIgnoreCase);
        var stem = brackets ? $"{prefix}{main} ({original})" : prefix + main;
        if (stem.Length <= maxLength) return stem.TrimEnd();

        // Too long: the original in brackets goes first, then the title itself is cut.
        stem = prefix + main;
        return stem.Length <= maxLength ? stem.TrimEnd() : prefix + Cut(main, maxLength - prefix.Length);
    }

    /// <summary>
    /// The source file name with the From language's name, as a whole word, replaced by the To language's name;
    /// without it <c>&lt;code&gt; - &lt;name&gt;.xml</c>. Never cut: the mod loads only its expected names, so a too
    /// long path is only reported.
    /// </summary>
    public static (string FileName, string? PathNote) ForStringTable(string sourceFileName, string from, string to,
                                                                    string folder)
    {
        var stem = Path.GetFileNameWithoutExtension(sourceFileName);
        var language = new Regex($@"\b{Regex.Escape(from.Trim())}\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var name = (language.IsMatch(stem)
            ? language.Replace(stem, _ => to.Trim())
            : $"{LanguageCodes.For(to)} - {stem}") + ".xml";

        var length = Path.GetFullPath(Path.Combine(folder, name)).Length + AtomicFile.TempExtension.Length;
        return (name, length <= MaxFullPath
            ? null
            : $"The output folder is too long: the full path of the output is {length} characters, over {MaxFullPath}; "
              + "the game or other programs may not open it. Move the projects root to a shorter folder.");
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
