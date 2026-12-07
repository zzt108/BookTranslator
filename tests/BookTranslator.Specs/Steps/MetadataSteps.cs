using System.Text.Json.Nodes;
using BookTranslator.Core;
using BookTranslator.Core.Books;
using BookTranslator.Core.Projects;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class MetadataSteps(TempFolder temp, RunContext context)
{
    private IReadOnlyList<string>? _authors;
    private string _fieldText = "";

    [When("the authors field text {} is read")]
    public void WhenFieldRead(TextArg text) => _authors = AuthorList.Parse(text.Value);

    [Then("the field gives the authors {}")]
    public void ThenAuthorsAre(OptionalListArg authors)
    {
        if (authors.Items is null) _authors.Should().BeNull();
        else _authors.Should().Equal(authors.Items);
    }

    [When("the authors {} are shown in the field")]
    public void WhenShown(ListArg authors) => _fieldText = AuthorList.Format(authors.Items);

    [Then("the field text is {}")]
    public void ThenFieldText(TextArg text) => _fieldText.Should().Be(text.Value);

    [Given("the project has the authors {}")]
    public void GivenProjectAuthors(ListArg authors) =>
        context.Project = context.Project with { Authors = authors.Items };

    [When("the translated title {} is saved")]
    public void WhenTitleSaved(TextArg title) => Save((metadata, slug) => metadata.SaveTitle(slug, title.Value));

    [When("the authors {} are saved")]
    public void WhenAuthorsSaved(ListArg authors) => Save((metadata, slug) => metadata.SaveAuthors(slug, authors.Items));

    /// <summary>
    /// Stores the scenario's project in its folder first, so the folder name is the slug, and takes over what was
    /// stored afterwards.
    /// </summary>
    private void Save(Func<ProjectMetadata, string, MetadataSaved> save)
    {
        var store = new FileProjectStore(() => Path.GetDirectoryName(context.Paths.Root)!,
            new RecordingFolderRecycler(temp.File("recycle-bin")));
        var slug = Path.GetFileName(context.Paths.Root);
        store.Save(context.Project with { Slug = slug });
        var saved = save(new ProjectMetadata(store), slug);
        context.Project = store.Load(slug)!;
        context.LastOutput = saved.Output;
    }

    [Then("the project translates from {} to {}")]
    public void ThenLanguages(TextArg from, TextArg to) =>
        (context.Project.From, context.Project.To).Should().Be((from.Value!, to.Value!));

    [Then("there is no output folder")]
    public void ThenNoOutputFolder() => Directory.Exists(context.Paths.Output).Should().BeFalse();

    [Given("the project file holds an empty author list")]
    public void GivenFileHoldsNoAuthors()
    {
        Json.Write(context.Paths.ProjectJson, context.Project);
        var json = JsonNode.Parse(File.ReadAllText(context.Paths.ProjectJson))!.AsObject();
        json["authors"] = new JsonArray();
        File.WriteAllText(context.Paths.ProjectJson, json.ToJsonString());
    }

    [When("the project file is read")]
    public void WhenFileRead() => context.Project = Json.Read<TranslationProject>(context.Paths.ProjectJson)!;

    [Then("the project authors are {}")]
    public void ThenProjectAuthors(OptionalListArg authors)
    {
        if (authors.Items is null) context.Project.Authors.Should().BeNull();
        else context.Project.Authors.Should().Equal(authors.Items);
    }
}
