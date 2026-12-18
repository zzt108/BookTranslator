using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BookTranslator.Core.Projects;

/// <summary>The folder name and URL part of a project, made from the uploaded file name.</summary>
public static partial class ProjectSlug
{
    private const int MaxLength = 60;

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex Valid();

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex Separators();

    /// <summary>Device names Windows refuses as folder names.</summary>
    [GeneratedRegex("^(con|prn|aux|nul|com[0-9]|lpt[0-9])$")]
    private static partial Regex Reserved();

    public static bool IsValid(string slug) => Valid().IsMatch(slug) && !Reserved().IsMatch(slug);

    /// <summary>The slug of an uploaded file: the folder part and the extension are removed first.</summary>
    public static string Create(string fileName, Func<string, bool> exists) =>
        FromText(Path.GetFileNameWithoutExtension(fileName), exists);

    /// <summary>The slug of free text such as a title: dots and slashes are separators, not an extension or a folder.</summary>
    public static string FromText(string text, Func<string, bool> exists)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var letters = new string(decomposed
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray()).ToLowerInvariant();
        var slug = Separators().Replace(letters, "-").Trim('-');
        if (slug.Length > MaxLength) slug = slug[..MaxLength].TrimEnd('-');
        if (slug.Length == 0) slug = "book";
        if (Reserved().IsMatch(slug)) slug += "-book";

        var candidate = slug;
        for (int n = 2; exists(candidate); n++) candidate = $"{slug}-{n}";
        return candidate;
    }
}
