using System.Text.RegularExpressions;

namespace BookTranslator.Core.Books;

/// <summary>The title of a source book, from its metadata and its file name.</summary>
public static partial class SourceTitle
{
    public static string Resolve(string? declared, string path)
    {
        var title = Regex.Replace(declared ?? "", @"\s+", " ").Trim();
        var fileName = Path.GetFileNameWithoutExtension(path);
        if (title.Length == 0 || IsPlaceholder(title)) title = fileName;
        var first = FirstPart(title);
        // The cut can leave a placeholder behind ("Untitled -- Author"), so check once more.
        if (first is not null && IsPlaceholder(first)) first = FirstPart(fileName);
        return first ?? fileName;
    }

    /// <summary>A catalogue-style title joins title, author, year and the like by " -- ": only the first part is the title.</summary>
    private static string? FirstPart(string title) =>
        title.Split(" -- ", StringSplitOptions.TrimEntries).FirstOrDefault(part => part.Length > 0);

    /// <summary>True when the whole title is a stand-in written by the tool that made the file.</summary>
    public static bool IsPlaceholder(string title) => Placeholder().IsMatch(title.Trim());

    [GeneratedRegex(@"^(untitled( document|[- ]\d+)?|unknown|no title|title|document)\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Placeholder();
}
