using BookTranslator.Core.Projects;

namespace BookTranslator.Core.Translation;

/// <summary>The glossary file of a project.</summary>
public static class GlossaryFile
{
    /// <summary>Null when the file is missing.</summary>
    public static string? Read(ProjectPaths paths) =>
        File.Exists(paths.Glossary) ? AtomicFile.ReadAllText(paths.Glossary) : null;

    public static void Write(ProjectPaths paths, string text) => AtomicFile.WriteAllText(paths.Glossary, text);
}
