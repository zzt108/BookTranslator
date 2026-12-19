using BookTranslator.Core.Projects;

namespace BookTranslator.Specs.Steps;

/// <summary>The project list a scenario last asked for (sorted, filtered), shared by the steps that build and check it.</summary>
public sealed class ListedProjects
{
    public IReadOnlyList<TranslationProject> Shown { get; set; } = [];
}
