using BookTranslator.Core.Projects;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class ProjectSteps(TempFolder temp)
{
    private Exception? _refusal;

    private FileProjectStore Store => new(() => temp.File("projects"));

    [Given("the file {} was uploaded")]
    [When("the file {} is uploaded")]
    public async Task WhenUploaded(TextArg fileName)
    {
        try { await Store.CreateAsync(fileName.Value!, new MemoryStream([1, 2, 3]), CancellationToken.None); }
        catch (NotSupportedException ex) { _refusal = ex; }
    }

    [Then("the project {} keeps the book as {}")]
    public void ThenStoredAs(TextArg slug, TextArg stored)
    {
        Store.Load(slug.Value!)!.SourceFile.Should().Be(stored.Value);
        Directory.GetFiles(Store.PathsFor(slug.Value!).SourceFolder).Select(Path.GetFileName)
            .Should().Equal(stored.Value);
    }

    [Then("the upload is refused and there is no project")]
    public void ThenUploadRefused()
    {
        _refusal.Should().NotBeNull();
        Store.List().Should().BeEmpty();
    }

    [Given("the project folder {} is copied to {}")]
    public void GivenCopied(TextArg from, TextArg to)
    {
        var source = temp.File("projects", from.Value!);
        var target = temp.File("projects", to.Value!);
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }

    [When("the project {} is loaded")]
    public void WhenLoaded(TextArg slug) => _slug = Store.Load(slug.Value!)!.Slug;

    private readonly HashSet<string> _existing = [];
    private string _slug = "";

    [Given("the existing projects {}")]
    public void GivenExisting(ListArg slugs) => _existing.UnionWith(slugs.Items);

    [When("a project name is made for the file {}")]
    public void WhenSlugMade(TextArg fileName) => _slug = ProjectSlug.Create(fileName.Value!, _existing.Contains);

    [Then("the project name is {}")]
    public void ThenSlugIs(TextArg expected) => _slug.Should().Be(expected.Value);
}
