using System.Globalization;

namespace BookTranslator.Core.Projects;

public enum ProjectSortKey { Name, Created }

/// <summary>How the project list is ordered; <see cref="Descending"/> reverses only the chosen key.</summary>
public sealed record ProjectSort(ProjectSortKey Key, bool Descending)
{
    public static ProjectSort Default { get; } = new(ProjectSortKey.Name, false);
}

/// <summary>Filters and orders a list of projects for display. Pure: no I/O.</summary>
public static class ProjectListView
{
    /// <summary>
    /// The projects whose title contains the trimmed <paramref name="filter"/> (ignoring case and accents, invariant
    /// culture; blank or null = all), ordered by <paramref name="sort"/>. Ties are broken by title ascending, then
    /// slug, in both directions.
    /// </summary>
    public static IReadOnlyList<TranslationProject> Apply(
        IEnumerable<TranslationProject> projects, ProjectSort sort, string? filter)
    {
        var text = filter?.Trim() ?? "";
        var shown = text.Length == 0 ? projects : projects.Where(p => Matches(p.Title, text));

        var byName = StringComparer.CurrentCultureIgnoreCase;
        IOrderedEnumerable<TranslationProject> ordered = (sort.Key, sort.Descending) switch
        {
            (ProjectSortKey.Name, false) => shown.OrderBy(p => p.Title, byName),
            (ProjectSortKey.Name, true) => shown.OrderByDescending(p => p.Title, byName),
            (_, false) => shown.OrderBy(p => p.CreatedAt ?? DateTimeOffset.MinValue),
            _ => shown.OrderByDescending(p => p.CreatedAt ?? DateTimeOffset.MinValue),
        };
        return ordered
            .ThenBy(p => p.Title, byName)
            .ThenBy(p => p.Slug, StringComparer.Ordinal)
            .ToList();
    }

    private static bool Matches(string title, string text) =>
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(
            title, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
