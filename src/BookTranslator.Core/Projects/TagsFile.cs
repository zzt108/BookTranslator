namespace BookTranslator.Core.Projects;

/// <summary>A project's <c>tags.json</c>: a JSON array of strings. No file means no tags.</summary>
public static class TagsFile
{
    /// <summary>
    /// The tags, cleaned and deduplicated, in display order; none for a missing or broken file. An entry over the
    /// length limit is kept (the limit guards input only).
    /// </summary>
    public static IReadOnlyList<string> Read(ProjectPaths paths) =>
        ProjectTags.Normalize(Json.Read<List<string?>>(paths.Tags) ?? []);

    /// <summary>
    /// Writes the tags atomically; an empty list deletes the file. Refused for a project that does not exist, so a
    /// save racing a delete never leaves a folder behind.
    /// </summary>
    public static void Write(ProjectPaths paths, IReadOnlyList<string> tags)
    {
        if (!File.Exists(paths.ProjectJson)) throw new InvalidOperationException("Project not found.");
        if (tags.Count == 0) File.Delete(paths.Tags);
        else Json.Write(paths.Tags, tags);
    }
}
