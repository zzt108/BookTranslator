namespace BookTranslator.Core.Projects;

/// <summary>The folder layout of one project (spec §2).</summary>
public sealed class ProjectPaths(string root)
{
    public string Root { get; } = root;
    public string ProjectJson => Path.Combine(Root, "project.json");
    public string SourceFolder => Path.Combine(Root, "source");
    public string Glossary => Path.Combine(Root, "glossary.txt");
    public string SourceMarkdown => Path.Combine(Root, "source.md");
    public string Chunks => Path.Combine(Root, "chunks");
    public string RunJson => Path.Combine(Root, "run.json");
    public string Output => Path.Combine(Root, "output");
    public string Archive => Path.Combine(Root, "archive");

    public string Source(string fileName) => Path.Combine(SourceFolder, fileName);

    public string Trial(string profileId) => Path.Combine(Root, "trials", profileId);

    public string OutputFile(string sourceFile, string languageCode, string extension) =>
        Path.Combine(Output, $"{Path.GetFileNameWithoutExtension(sourceFile)}.{languageCode}.{extension}");
}
