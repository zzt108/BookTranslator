using System.Globalization;
using System.Text.RegularExpressions;

namespace BookTranslator.Core.Books;

/// <summary>
/// The footnote convention of the chunk text: <c>[^n]</c> is a reference, a paragraph <c>[^n] text</c> is the note.
/// </summary>
public static partial class FootnoteMarks
{
    public static string Mark(int number) => $"[^{number.ToString(CultureInfo.InvariantCulture)}]";

    /// <summary>The number of every mark in the text, a leading note mark included.</summary>
    public static IReadOnlyList<int> Find(string text) =>
        Any().Matches(text).Select(Number).ToList();

    /// <summary>n for a note paragraph <c>[^n] text</c>, otherwise null.</summary>
    public static int? NoteNumber(string paragraph) =>
        Note().Match(paragraph) is { Success: true } match ? Number(match) : null;

    public static string Remove(string text) => Any().Replace(text, "");

    private static int Number(Match match) => int.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"\[\^([0-9]{1,9})\]")]
    private static partial Regex Any();

    [GeneratedRegex(@"^\[\^([0-9]{1,9})\] ")]
    private static partial Regex Note();
}
