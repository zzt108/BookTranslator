using BookTranslator.Core;
using BookTranslator.Core.Projects;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class TitleSteps(RunContext context)
{
    [Given("the project translates from {} to {}")]
    public void GivenLanguages(TextArg from, TextArg to) =>
        context.Project = context.Project with { From = from.Value!, To = to.Value! };

    [Given("the project has the translated title {}")]
    public void GivenTitle(TextArg title) => context.Project = context.Project with { TranslatedTitle = title.Value };

    [Given("the project has no translated title")]
    public void GivenNoTitle() => context.Project = context.Project with { TranslatedTitle = null };

    /// <summary>Read from project.json: what a run saved, not what the test's project object holds.</summary>
    [Then("the saved translated title is {}")]
    public void ThenSavedTitleIs(TextArg title) =>
        (Json.Read<TranslationProject>(context.Paths.ProjectJson)?.TranslatedTitle).Should().Be(title.Value);

    [When("the languages are set to {} and {}")]
    public void WhenLanguagesSet(TextArg from, TextArg to) =>
        context.Project = context.Project.WithLanguages(from.Value!, to.Value!);

    [Then("the translated title is {}")]
    public void ThenTitleIs(TextArg title) => context.Project.TranslatedTitle.Should().Be(title.Value);
}
