using BookTranslator.Core.Books;

namespace BookTranslator.Core.Translation;

/// <summary>A translated chunk should hold the same footnote marks as its source. It warns; it never retries.</summary>
public static class FootnoteMarkCheck
{
    public static string? Check(string source, string translation)
    {
        var expected = Count(source);
        var actual = Count(translation);
        var findings = expected.Keys.Union(actual.Keys).Order()
            .Select(number => Finding(number, expected.GetValueOrDefault(number), actual.GetValueOrDefault(number)))
            .Where(finding => finding is not null)
            .ToList();
        return findings.Count == 0 ? null : "Footnote marks: " + string.Join(", ", findings);
    }

    /// <summary>The warnings of a chunk as one text; null when there is none.</summary>
    public static string? Join(params string?[] warnings)
    {
        var present = warnings.Where(w => w is not null).ToList();
        return present.Count == 0 ? null : string.Join("; ", present);
    }

    private static Dictionary<int, int> Count(string text) =>
        FootnoteMarks.Find(text).CountBy(number => number).ToDictionary();

    private static string? Finding(int number, int expected, int actual)
    {
        var mark = FootnoteMarks.Mark(number);
        if (actual == expected) return null;
        if (actual < expected) return $"missing {mark}";
        if (expected == 0) return $"extra {mark}";
        return actual == 2 ? $"{mark} twice" : string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{mark} {actual} times");
    }
}
