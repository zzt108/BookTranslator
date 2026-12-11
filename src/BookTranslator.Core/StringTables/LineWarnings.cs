using System.Globalization;
using System.Text.RegularExpressions;

namespace BookTranslator.Core.StringTables;

/// <summary>What is worth a look in one line of a chunk; <paramref name="Line"/> counts from 1.</summary>
public sealed record LineWarning(int Line, string Text);

/// <summary>The text of a chunk warning: <c>line n: …</c> entries joined with <c>; </c>.</summary>
public static partial class LineWarnings
{
    private const string KeptStart = "source text kept (";

    /// <summary>The entry text of a line that was given up on.</summary>
    public static string SourceKept(string? reason) => $"{KeptStart}{reason})";

    public static bool IsSourceKept(string text) => text.StartsWith(KeptStart, StringComparison.Ordinal);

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

    [GeneratedRegex(@"; (?=line [0-9]{1,9}: )")]
    private static partial Regex Separator();

    [GeneratedRegex(@"^line ([0-9]{1,9}): (.*)$", RegexOptions.Singleline)]
    private static partial Regex Entry();
}
