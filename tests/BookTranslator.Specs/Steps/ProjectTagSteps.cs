using BookTranslator.Core.Projects;
using Microsoft.Extensions.Logging.Abstractions;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

/// <summary>A project's tags through <c>ProjectService</c>, the way the tag editor meets them.</summary>
[Binding]
public sealed class ProjectTagSteps(TempFolder temp, FakeProjectJobs jobs, Refusal refusal, ListedProjects listed)
{
    // Regex bindings: with {} the shorter filter phrases would also match the longer ones.
    private const string Tags = @"(""[^""]*""(?:, ""[^""]*"")*|\(none\))";
    private const string Name = @"(""[^""]*""|\(null\))";

    private FileProjectStore Store => TestStores.Projects(temp);

    private ProjectService Service => new(Store, new FakeProfileStore(() => []), jobs, NullLogger<ProjectService>.Instance);

    [Given("the project {} has the tags {}")]
    public void GivenTags(TextArg slug, ListArg tags)
    {
        foreach (var tag in tags.Items) Service.AddTag(slug.Value!, tag);
    }

    /// <summary>Raw content, for a hand-edited or broken file ("the file {} holds {}" would match this phrase too).</summary>
    [Given("the tags file of the project {} holds {}")]
    public void GivenTagsFileHolds(TextArg slug, TextArg content) =>
        File.WriteAllText(Store.PathsFor(slug.Value!).Tags, content.Value);

    /// <summary>A <see cref="TitleArg"/>, so <c>(n characters)</c> generates a tag of n times "x".</summary>
    [When("a tag {} is added to the project {}")]
    public void WhenAdded(TitleArg tag, TextArg slug) => Attempt(() => Service.AddTag(slug.Value!, tag.Value));

    [When("the tag {} is removed from the project {}")]
    public void WhenRemoved(TextArg tag, TextArg slug) => Attempt(() => Service.RemoveTag(slug.Value!, tag.Value));

    [Then("the project {} has the tags {}")]
    public void ThenTags(TextArg slug, ListArg tags) => Service.Tags(slug.Value!).Should().Equal(tags.Items);

    [When("^the projects are filtered by the tags " + Tags + "$")]
    public void WhenFilteredByTags(ListArg tags) => Filter(new TagSelection(tags.Items, false), null);

    [When("^the projects are filtered by the tags " + Tags + " and the name " + Name + "$")]
    public void WhenFilteredByTagsAndName(ListArg tags, TextArg name) =>
        Filter(new TagSelection(tags.Items, false), name.Value);

    [When("^the projects are filtered by untagged$")]
    public void WhenFilteredByUntagged() => Filter(new TagSelection([], true), null);

    [When("^the projects are filtered by untagged and the tags " + Tags + "$")]
    public void WhenFilteredByUntaggedAndTags(ListArg tags) => Filter(new TagSelection(tags.Items, true), null);

    [When("^the projects are filtered by untagged and the name " + Name + "$")]
    public void WhenFilteredByUntaggedAndName(TextArg name) => Filter(new TagSelection([], true), name.Value);

    /// <summary>"Untagged (n)" is listed only when some project has no tags.</summary>
    [Then("the tag chips are {}")]
    public void ThenChips(ListArg chips)
    {
        var (tagChips, untagged) = ProjectTags.Chips(Service.TagsBySlug(Store.List()).Values);
        var shown = tagChips.Select(c => $"{c.Text} ({c.Count})").ToList();
        if (untagged > 0) shown.Add($"Untagged ({untagged})");
        shown.Should().Equal(chips.Items);
    }

    /// <summary>The page's order: the tag filter first, then the name filter and the sort.</summary>
    private void Filter(TagSelection selection, string? name)
    {
        var projects = Store.List();
        var tags = Service.TagsBySlug(projects);
        listed.Shown = ProjectListView.Apply(TagFilter.Apply(projects, selection, slug => tags[slug]),
            ProjectSort.Default, name);
    }

    private void Attempt(Action change) =>
        refusal.Attempt(change, typeof(ArgumentException), typeof(InvalidOperationException));
}
