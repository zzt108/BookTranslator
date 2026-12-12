using BookTranslator.Core.Engine;
using BookTranslator.Core.Languages;
using BookTranslator.Core.Projects;
using BookTranslator.Core.Translation;

namespace BookTranslator.Specs.Steps;

/// <summary>
/// The project, profile and glossary the Run scenarios work with. The project has a translated title, so a run
/// asks the model for chunks only; the title scenarios start with "the project has no translated title".
/// </summary>
public sealed class RunContext(TempFolder temp)
{
    public const string DefaultSourceFile = "book.epub";

    private const string DefaultProfileId = "test";

    public ProjectPaths Paths { get; set; } = new(temp.Path);

    public TranslationProject Project { get; set; } = new()
    {
        Slug = "book", Title = "Book", SourceFile = DefaultSourceFile, TranslatedTitle = "Könyv",
        ProfileId = DefaultProfileId,
    };

    public ModelProfile Profile { get; set; } = new(
        DefaultProfileId, "Test", new ModelRef("repo", "model.gguf", null),
        new ServerSettings(99, 40, 16384, true, null),
        new RequestSettings(0.3, true, PromptStrategyKind.ChatTranslator), false);

    public string? Glossary { get; set; }

    /// <summary>The languages of the user.</summary>
    public UserLanguages Reader { get; set; } = UserLanguages.Empty;

    public RunPlan Plan(int? limit = null, bool fromScratch = false) =>
        new(Project, Paths, Profile, limit, fromScratch, Reader);

    /// <summary>
    /// Stores the project and its glossary where a store reads them: the project folder is the scenario's folder,
    /// so its name is the slug.
    /// </summary>
    public FileProjectStore StoreProject()
    {
        var store = new FileProjectStore(() => System.IO.Path.GetDirectoryName(Paths.Root)!,
            new RecordingFolderRecycler(temp.File("recycle-bin")));
        store.Save(Project with { Slug = System.IO.Path.GetFileName(Paths.Root) });
        if (Glossary is not null) File.WriteAllText(Paths.Glossary, Glossary);
        return store;
    }

    /// <summary>The model of the scenario, shared by the run steps and the string table steps.</summary>
    public FakeLlmClient Llm { get; } = new();

    /// <summary>The files written last, by <c>the book is translated</c> or <c>the output is rebuilt</c>.</summary>
    public OutputFiles? LastOutput { get; set; }
}

public static class OutputFilesExtensions
{
    public static string Epub(this OutputFiles output) => output.Files.Single(f => f.EndsWith(".epub", StringComparison.Ordinal));

    public static string Markdown(this OutputFiles output) => output.Files.Single(f => f.EndsWith(".md", StringComparison.Ordinal));
}
