using BookTranslator.Core.Translation;

namespace BookTranslator.Core.Projects;

/// <summary><paramref name="Output"/> is null when no output was written.</summary>
public sealed record MetadataSaved(TranslationProject Project, OutputFiles? Output);

/// <summary>
/// Changes one metadata field of the stored project and writes the output again when there already is one. The stored
/// project is loaded, so unsaved edits of a page do not slip in with the field. The caller makes sure that no job of
/// the project runs and that no other output write is under way.
/// </summary>
public sealed class ProjectMetadata(IProjectStore store)
{
    public MetadataSaved SaveTitle(string slug, string? translatedTitle) =>
        Save(slug, p => p.WithTitle(translatedTitle));

    public MetadataSaved SaveAuthors(string slug, IReadOnlyList<string>? authors) =>
        Save(slug, p => p.WithAuthors(authors));

    private MetadataSaved Save(string slug, Func<TranslationProject, TranslationProject> change)
    {
        var project = change(store.Load(slug) ?? throw new InvalidOperationException($"Project not found: {slug}"));
        store.Save(project);
        var paths = store.PathsFor(slug);
        // Without an output folder the source is not even read.
        var source = Directory.Exists(paths.Output) ? TranslationSources.Load(project, paths) : null;
        var output = source is not null && source.HasOutput(paths)
            ? source.WriteOutput(project, paths, new ChunkStore(paths.Chunks))
            : null;
        return new MetadataSaved(project, output);
    }
}
