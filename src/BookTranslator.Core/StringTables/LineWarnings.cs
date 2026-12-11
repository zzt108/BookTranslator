using System.Globalization;
using System.Text.RegularExpressions;
using BookTranslator.Core.Projects;

namespace BookTranslator.Core.StringTables;

/// <summary>What is worth a look in one line of a chunk; <paramref name="Line"/> counts from 1.</summary>
public sealed record LineWarning(int Line, string Text);

/// <summary>The text of a chunk warning: <c>line n: …</c> entries joined with <c>; </c>.</summary>
public static partial class LineWarnings
{
    private const string KeptStart = "source text kept (";
    private const string FormatNote = ", format tokens differ";

    /// <summary>The entry text of a line that was given up on.</summary>
    public static string SourceKept(string? reason) => $"{KeptStart}{reason})";

    /// <summary>The entry text of a line translated from a supporting source.</summary>
    public static string TranslatedVia(SupportingSource source, string? reason, bool formatDiffers) =>
        $"translated via {source.Language} \"{source.File}\" ({Why(reason, formatDiffers)})";

    /// <summary>The entry text of a line that kept a supporting text untranslated.</summary>
    public static string SupportingKept(SupportingSource source, string? reason, bool formatDiffers) =>
        $"{source.Language} text kept from \"{source.File}\" ({Why(reason, formatDiffers)})";

    private static string Why(string? reason, bool formatDiffers) =>
        formatDiffers ? $"{reason}{FormatNote}" : $"{reason}";

    public static bool IsSourceKept(string text) => text.StartsWith(KeptStart, StringComparison.Ordinal);

    public static bool IsSupportingKept(string text) => SupportingKeptEntry().IsMatch(text);

    /// <summary>The line is not translated: it kept its source text or a supporting one.</summary>
    public static bool IsGivenUp(string text) => IsSourceKept(text) || IsSupportingKept(text);

    /// <summary>Why the primary source failed, from the entry of a given-up line.</summary>
    public static string GivenUpReason(string text)
    {
        if (IsSourceKept(text)) return text[KeptStart.Length..^1];
        // the file name holds no quote, so the first quote before a parenthesis ends it
        var reason = text[(text.IndexOf("\" (", StringComparison.Ordinal) + 3)..^1];
        return reason.EndsWith(FormatNote, StringComparison.Ordinal) ? reason[..^FormatNote.Length] : reason;
    }

    /// <summary>The language and file of a "translated via" entry, or null for any other entry.</summary>
    public static (string Language, string File)? ParseTranslatedVia(string text)
    {
        var match = TranslatedViaEntry().Match(text);
        return match.Success ? (match.Groups[1].Value, match.Groups[2].Value) : null;
    }

    /// <summary>Null when there are none.</summary>
    public static string? Format(IEnumerable<LineWarning> entries)
    {
        var parts = entries.Select(e => string.Create(CultureInfo.InvariantCulture, $"line {e.Line}: {e.Text}")).ToList();
        return parts.Count > 0 ? string.Join("; ", parts) : null;
    }

    /// <summary>A <c>; </c> inside an entry, as in a quoted model answer, does not split it.</summary>
    public static IReadOnlyList<LineWarning> Parse(string? warning) =>
        string.IsNullOrEmpty(warning)
            ? []
            : Separator().Split(warning)
                .Select(part => Entry().Match(part))
                .Where(m => m.Success)
                .Select(m => new LineWarning(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), m.Groups[2].Value))
                .ToList();

    /// <summary>The entries of untouched lines stay, those of repaired lines are replaced by the new ones.</summary>
    public static string? Merge(string? old, IReadOnlyCollection<int> repairedLines, IEnumerable<LineWarning> added) =>
        Format(Parse(old).Where(e => !repairedLines.Contains(e.Line)).Concat(added).OrderBy(e => e.Line));

    [GeneratedRegex(@"^[^""(]+ text kept from """)]
    private static partial Regex SupportingKeptEntry();

    [GeneratedRegex(@"^translated via ([^""]+) ""([^""]+)"" \(")]
    private static partial Regex TranslatedViaEntry();

    [GeneratedRegex(@"; (?=line [0-9]{1,9}: )")]
    private static partial Regex Separator();

    [GeneratedRegex(@"^line ([0-9]{1,9}): (.*)$", RegexOptions.Singleline)]
    private static partial Regex Entry();
}
