using BookTranslator.Core.Translation;
using Reqnroll;

namespace BookTranslator.Specs.Steps;

/// <summary>The chunks a project's source is cut into, the label chunks of its table of contents among them.</summary>
[Binding]
public sealed class TocChunkingSteps(RunContext context)
{
    private BookSource? _book;

    [When("the book is cut into chunks")]
    public void WhenCut() => _book = BookSource.Load(context.Project, context.Paths);

    [Then("the label chunks are {}")]
    public void ThenLabelChunksAre(ListArg expected) =>
        _book!.Chunks.Where(c => c.Id.Chapter > _book.Book.Chapters.Count).Select(c => c.Text)
            .Should().Equal(expected.Items);
}
