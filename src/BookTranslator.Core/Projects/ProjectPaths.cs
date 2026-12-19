namespace BookTranslator.Core.Projects;

/// <summary>The folder layout of one project (spec §2).</summary>
public sealed class ProjectPaths(string root)
{
    public string Root { get; } = root;
    public string ProjectJson => Path.Combine(Root, "project.json");
    public string SourceFolder => Path.Combine(Root, "source");
    public string Glossary => Path.Combine(Root, "glossary.txt");
    public string Tags => Path.Combine(Root, "tags.json");
    public string SourceMarkdown => Path.Combine(Root, "source.md");
    public string Chunks => Path.Combine(Root, "chunks");
    public string RunJson => Path.Combine(Root, "run.json");
    public string AcceptedJson => Path.Combine(Root, "accepted.json");
    public string Output => Path.Combine(Root, "output");
    public string Archive => Path.Combine(Root, "archive");

    public string Source(string fileName) => Path.Combine(SourceFolder, fileName);

    /// <summary>A folder per content, so two files with the same name never collide.</summary>
    public string Supporting(SupportingSource source) =>
        Path.Combine(SourceFolder, "supporting", source.Sha256[..12], source.File);

    /// <summary>The folder that holds one sub-folder per profile's trial.</summary>
    public string Trials => Path.Combine(Root, "trials");

    public string Trial(string profileId) => Path.Combine(Trials, profileId);

    /// <summary>An output file; <paramref name="stem"/> comes from <c>OutputName.Stem</c>.</summary>
    public string OutputFile(string stem, string extension) => Path.Combine(Output, $"{stem}.{extension}");
}
