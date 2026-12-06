namespace BookTranslator.Core.Projects;

public interface IProjectStore
{
    Task<TranslationProject> CreateAsync(string fileName, Stream content, CancellationToken ct);
    TranslationProject? Load(string slug);
    void Save(TranslationProject project);
    IReadOnlyList<TranslationProject> List();
    ProjectPaths PathsFor(string slug);
}

/// <summary>One folder per project under the projects root.</summary>
public sealed class FileProjectStore(Func<string> projectsRoot) : IProjectStore
{
    private static readonly string[] Extensions = [".epub", ".pdf"];

    public async Task<TranslationProject> CreateAsync(string fileName, Stream content, CancellationToken ct)
    {
        var safeName = SanitizeFileName(fileName);
        var slug = ProjectSlug.Create(safeName, s => Directory.Exists(Path.Combine(projectsRoot(), s)));
        var paths = PathsFor(slug);
        Directory.CreateDirectory(paths.SourceFolder);
        try
        {
            await using (var target = File.Create(paths.Source(safeName)))
                await content.CopyToAsync(target, ct);
        }
        catch
        {
            Directory.Delete(paths.Root, recursive: true); // a half-uploaded project is useless
            throw;
        }

        var project = new TranslationProject
        {
            Slug = slug,
            Title = Path.GetFileNameWithoutExtension(safeName),
            SourceFile = safeName,
        };
        Save(project);
        return project;
    }

    /// <summary>The folder name wins over the stored one: a folder copied by hand must not write into the original.</summary>
    public TranslationProject? Load(string slug) =>
        ProjectSlug.IsValid(slug) && Json.Read<TranslationProject>(PathsFor(slug).ProjectJson) is { } project
            ? project with { Slug = slug }
            : null;

    public void Save(TranslationProject project) => Json.Write(PathsFor(project.Slug).ProjectJson, project);

    public IReadOnlyList<TranslationProject> List()
    {
        if (!Directory.Exists(projectsRoot())) return [];
        return Directory.EnumerateDirectories(projectsRoot())
            .Select(folder => Load(Path.GetFileName(folder)))
            .OfType<TranslationProject>()
            .OrderBy(p => p.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public ProjectPaths PathsFor(string slug) =>
        ProjectSlug.IsValid(slug)
            ? new ProjectPaths(Path.Combine(projectsRoot(), slug))
            : throw new ArgumentException($"Invalid project name: {slug}", nameof(slug));

    /// <summary>The browser's file name is data: no folder part and no invalid characters survive.</summary>
    private static string SanitizeFileName(string fileName)
    {
        var name = fileName[(fileName.LastIndexOfAny(['/', '\\']) + 1)..];
        name = string.Concat(name.Split(Path.GetInvalidFileNameChars())).Trim().TrimStart('.');
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (!Extensions.Contains(extension))
            throw new NotSupportedException("Unsupported format (only .epub and .pdf).");
        var stem = Path.GetFileNameWithoutExtension(name);
        if (stem.Length > 100) stem = stem[..100];
        return (stem.Length == 0 ? "book" : stem) + extension;
    }
}
