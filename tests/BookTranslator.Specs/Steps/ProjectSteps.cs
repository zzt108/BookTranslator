using BookTranslator.Core.Projects;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class ProjectSteps
{
    private readonly HashSet<string> _existing = [];
    private string _slug = "";

    [Given("the existing projects {}")]
    public void GivenExisting(ListArg slugs) => _existing.UnionWith(slugs.Items);

    [When("a project name is made for the file {}")]
    public void WhenSlugMade(TextArg fileName) => _slug = ProjectSlug.Create(fileName.Value!, _existing.Contains);

    [Then("the project name is {}")]
    public void ThenSlugIs(TextArg expected) => _slug.Should().Be(expected.Value);
}
