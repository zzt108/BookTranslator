namespace BookTranslator.Core.Projects;

/// <summary>The rules of a project's tags. Pure: no I/O.</summary>
public static class ProjectTags
{
    public const int MaxLength = 40;

    /// <summary>Tags are equal ignoring case, culture-free; accents count ("Lelek" and "Lélek" are two tags).</summary>
    public static StringComparer Equality { get; } = StringComparer.OrdinalIgnoreCase;

    /// <summary>The trimmed tag; null for null, empty or whitespace. Never throws (URL values, file entries).</summary>
    public static string? Clean(string? tag)
    {
        var trimmed = tag?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    /// <summary>Refuses a tag over <see cref="MaxLength"/> characters. For input from the tag editor only.</summary>
    public static void Validate(string? tag)
    {
        if ((Clean(tag)?.Length ?? 0) > MaxLength)
            throw new ArgumentException($"A tag can have at most {MaxLength} characters.");
    }

    /// <summary>
    /// The tags with <paramref name="tag"/> added, in display order. A blank tag or one already there (ignoring case)
    /// changes nothing; the first spelling stays.
    /// </summary>
    public static IReadOnlyList<string> Add(IReadOnlyList<string> tags, string? tag)
    {
        var clean = Clean(tag);
        return Ordered(clean is null || tags.Contains(clean, Equality) ? tags : [.. tags, clean]);
    }

    /// <summary>The tags without the one that equals <paramref name="tag"/> ignoring case, in display order.</summary>
    public static IReadOnlyList<string> Remove(IReadOnlyList<string> tags, string? tag)
    {
        var clean = Clean(tag);
        return Ordered(clean is null ? tags : tags.Where(t => !Equality.Equals(t, clean)));
    }

    /// <summary>Cleaned and deduplicated (first spelling stays), in display order; for entries read from a file.</summary>
    public static IReadOnlyList<string> Normalize(IEnumerable<string?> entries) =>
        entries.Aggregate((IReadOnlyList<string>)[], Add);

    /// <summary>
    /// One chip per tag in use (tags that differ only in case are one chip), with the number of projects that have it,
    /// in display order, and the number of projects without tags. A chip shows the spelling most projects use; ties go
    /// to the ordinally smaller spelling.
    /// </summary>
    public static (IReadOnlyList<TagChip> Chips, int Untagged) Chips(IEnumerable<IReadOnlyList<string>> tagsPerProject)
    {
        var all = tagsPerProject.ToList();
        var chips = all
            .SelectMany(tags => tags)
            .GroupBy(tag => tag, Equality)
            .Select(group => new TagChip(Spelling(group), group.Count()))
            .OrderBy(chip => chip.Text, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(chip => chip.Text, StringComparer.Ordinal)
            .ToList();
        return (chips, all.Count(tags => tags.Count == 0));
    }

    private static string Spelling(IEnumerable<string> spellings) =>
        spellings
            .GroupBy(s => s, StringComparer.Ordinal)
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .First().Key;

    /// <summary>Alphabetical ignoring case (current culture), then ordinal, so the order is stable.</summary>
    public static IReadOnlyList<string> Ordered(IEnumerable<string> tags) =>
        tags.OrderBy(t => t, StringComparer.CurrentCultureIgnoreCase).ThenBy(t => t, StringComparer.Ordinal).ToList();
}

/// <summary>One chip of the Projects tab: a tag in use and the number of projects that have it.</summary>
public sealed record TagChip(string Text, int Count);

/// <summary>
/// The tags chosen on the Projects tab, or "Untagged". The two are exclusive: with <see cref="Untagged"/> the tags are
/// dropped. Tags are cleaned (blank values dropped, case doubles merged), so any URL value is safe here.
/// </summary>
public sealed record TagSelection
{
    public static TagSelection None { get; } = new([], false);

    public TagSelection(IEnumerable<string?>? tags, bool untagged)
    {
        Untagged = untagged;
        Tags = untagged ? [] : ProjectTags.Normalize(tags ?? []);
    }

    public IReadOnlyList<string> Tags { get; }

    public bool Untagged { get; }
}

/// <summary>Narrows the project list by a <see cref="TagSelection"/>. Pure: no I/O.</summary>
public static class TagFilter
{
    /// <summary>
    /// The projects that have every selected tag (ignoring case); with "Untagged" only the projects without tags;
    /// nothing selected keeps all. The order of <paramref name="projects"/> is kept.
    /// </summary>
    public static IReadOnlyList<TranslationProject> Apply(IEnumerable<TranslationProject> projects,
        TagSelection selection, Func<string, IReadOnlyList<string>> tagsOf) =>
        projects.Where(p => Keeps(tagsOf(p.Slug), selection)).ToList();

    private static bool Keeps(IReadOnlyList<string> tags, TagSelection selection) =>
        selection.Untagged
            ? tags.Count == 0
            : selection.Tags.All(selected => tags.Contains(selected, ProjectTags.Equality));
}
