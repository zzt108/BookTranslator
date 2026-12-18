using System.Globalization;
using System.Text.RegularExpressions;

namespace BookTranslator.Core.Books;

/// <summary>The title of a source book, from its metadata and its file name.</summary>
public static partial class SourceTitle
{
    public static string Resolve(string? declared, string path)
    {
        var title = Regex.Replace(declared ?? "", @"\s+", " ").Trim();
        var fileName = Path.GetFileNameWithoutExtension(path);
        if (title.Length == 0 || IsPlaceholder(title) || ToolTitle().IsMatch(title)) title = fileName;
        var first = FirstPart(title);
        // The cut can leave a stand-in behind ("Untitled -- Author", "<a long sentence> -- Author"), so check once more.
        if (first is not null && (IsPlaceholder(first) || IsLongWithoutSeparator(first))) first = FirstPart(fileName);
        return first ?? fileName;
    }

    /// <summary>A title this long has a separator, or it is a sentence that was put into the title field by mistake.</summary>
    private const int MaxPlainTitleLength = 80;

    private static bool IsLongWithoutSeparator(string title) =>
        new StringInfo(title).LengthInTextElements >= MaxPlainTitleLength && !TitleSeparator().IsMatch(title);

    /// <summary>A catalogue-style title joins title, author, year and the like by " -- ": only the first part is the title.</summary>
    private static string? FirstPart(string title) =>
        title.Split(" -- ", StringSplitOptions.TrimEntries).FirstOrDefault(part => part.Length > 0);

    /// <summary>True when the whole title is a stand-in written by the tool that made the file.</summary>
    public static bool IsPlaceholder(string title) => Placeholder().IsMatch(title.Trim());

    [GeneratedRegex(@"^(untitled( document|[- ]\d+)?|unknown|no title|title|document)\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Placeholder();

    /// <summary>The tool name is never part of a title ("Microsoft Word - Memo"); the file name stands in.</summary>
    [GeneratedRegex(@"^Microsoft Word - ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ToolTitle();

    /// <summary>A colon (also full-width), a dash with a space on both sides, or an opening bracket: a real title's subtitle or series.</summary>
    [GeneratedRegex(@"[:：(\[（]|\s[-–—]\s", RegexOptions.CultureInvariant)]
    private static partial Regex TitleSeparator();
}
