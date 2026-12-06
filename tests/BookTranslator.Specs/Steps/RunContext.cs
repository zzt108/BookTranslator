using BookTranslator.Core.Engine;
using BookTranslator.Core.Projects;

namespace BookTranslator.Specs.Steps;

/// <summary>
/// The project, profile and glossary the Run scenarios work with. The project has a translated title, so a run
/// asks the model for chunks only; the title scenarios start with "the project has no translated title".
/// </summary>
public sealed class RunContext(TempFolder temp)
{
    public ProjectPaths Paths { get; } = new(temp.Path);

    public TranslationProject Project { get; set; } = new()
    {
        Slug = "book", Title = "Book", SourceFile = "book.epub", TranslatedTitle = "Könyv",
    };

    public ModelProfile Profile { get; set; } = new(
        "test", "Test", new ModelRef("repo", "model.gguf", null),
        new ServerSettings(99, 40, 16384, true, null),
        new RequestSettings(0.3, true, PromptStrategyKind.ChatTranslator), false);

    public string? Glossary { get; set; }
}
