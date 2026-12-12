using BookTranslator.Core.Projects;
using BookTranslator.Core.StringTables;
using BookTranslator.Core.Translation;
using Microsoft.Extensions.Logging.Abstractions;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

/// <summary>The refusals and limits of <c>ProjectService</c>, the way the project pages meet them.</summary>
[Binding]
public sealed class ProjectServiceSteps(TempFolder temp, FakeProjectJobs jobs)
{
    private Exception? _refusal;
    private bool _saved;
    private TranslationProject? _expected; // the settings a save asked for, read back when the change is saved

    private FileProjectStore Store => new(() => temp.File("projects"), new RecordingFolderRecycler(temp.File("bin")));

    private ProjectService Service => new(Store, new FakeProfileStore(() => []), jobs, NullLogger<ProjectService>.Instance);

    [Given("a job runs for the project {}")]
    public void GivenJobRuns(TextArg slug) => jobs.Busy.Add(slug.Value!);

    [When("the settings of the project {} are saved")]
    public void WhenSettingsSaved(TextArg slug) => SaveSettings(Store.Load(slug.Value!)!);

    [When("the settings of the project {} are saved with {int} words per chunk")]
    public void WhenChunkWordsSaved(TextArg slug, int words) =>
        SaveSettings(Store.Load(slug.Value!)! with { ChunkWords = words });

    [When("the settings of the project {} are saved with {int} pages per chapter")]
    public void WhenPagesSaved(TextArg slug, int pages) =>
        SaveSettings(Store.Load(slug.Value!)! with { PdfPagesPerChapter = pages });

    private void SaveSettings(TranslationProject project)
    {
        _expected = project;
        Attempt(() => Service.Save(project));
    }

    [When("the glossary of the project {} is saved")]
    public void WhenGlossarySaved(TextArg slug) => Attempt(() => Service.SaveGlossary(slug.Value!, "Hobbit = Hobbit"));

    [When("the output of the project {} is rebuilt")]
    public async Task WhenOutputRebuilt(TextArg slug) =>
        await AttemptAsync(() => Service.RebuildOutputAsync(Store.Load(slug.Value!)!));

    [When("the project {} is deleted from its page")]
    public async Task WhenDeleted(TextArg slug) => await AttemptAsync(() => Service.DeleteAsync(slug.Value!));

    [When("a supporting source is added to the project {}")]
    public async Task WhenSupportingAdded(TextArg slug) => await AttemptAsync(() =>
        Service.AddSupportingAsync(slug.Value!, "Notes.epub", "en", new MemoryStream(), CancellationToken.None));

    [When("a supporting source is removed from the project {}")]
    public void WhenSupportingRemoved(TextArg slug) => Attempt(() => Service.RemoveSupporting(slug.Value!, "0000"));

    [When("a supporting source is moved up in the project {}")]
    public void WhenSupportingMoved(TextArg slug) => Attempt(() => Service.MoveSupporting(slug.Value!, "0000", up: true));

    [When("a translation of the project {} is saved")]
    public void WhenTranslationSaved(TextArg slug) => Attempt(() => Service.SaveTranslation(slug.Value!,
        new ReviewItem(new ChunkId(1, 1), "Hello", null, null, false), "Szia"));

    [When("a line of the project {} is saved")]
    public async Task WhenLineSaved(TextArg slug) =>
        await AttemptAsync(() => Service.SaveLineAsync(slug.Value!, new ChunkId(1, 1), 1, "Szia"));

    [When("the title of the project {} is saved by the project page")]
    public async Task WhenTitleSaved(TextArg slug) =>
        await AttemptAsync(() => Service.SaveTitleAsync(slug.Value!, "A Hobbit"));

    [When("the authors of the project {} are saved by the project page")]
    public async Task WhenAuthorsSaved(TextArg slug) =>
        await AttemptAsync(() => Service.SaveAuthorsAsync(slug.Value!, ["Tolkien"]));

    private static SuspectLine Suspect(TextArg source, TextArg translation) =>
        new(new ChunkId(1, 1), 1, "reason", source.Value!, translation.Value!, false, false);

    [When("the suspect line {} translated as {} of the project {} is accepted")]
    public void WhenAccepted(TextArg source, TextArg translation, TextArg slug) =>
        Attempt(() => Service.Accept(slug.Value!, Suspect(source, translation)));

    [When("the acceptance of the suspect line {} translated as {} of the project {} is undone")]
    public void WhenUndone(TextArg source, TextArg translation, TextArg slug) =>
        Attempt(() => Service.Undo(slug.Value!, Suspect(source, translation)));

    [Then("the change is refused with {}")]
    public void ThenRefused(TextArg message)
    {
        _refusal.Should().NotBeNull();
        _refusal!.Message.Should().Be(message.Value);
    }

    [Then("the change is saved")]
    public void ThenSaved()
    {
        _refusal.Should().BeNull();
        _saved.Should().BeTrue();
        if (_expected is null) return;
        var stored = Store.Load(_expected.Slug)!;
        stored.ChunkWords.Should().Be(_expected.ChunkWords);
        stored.PdfPagesPerChapter.Should().Be(_expected.PdfPagesPerChapter);
    }

    [Then("the project {} is forgotten by the job queue")]
    public void ThenForgotten(TextArg slug) => jobs.Forgotten.Should().Equal(slug.Value!);

    [Then("the project {} is not forgotten by the job queue")]
    public void ThenNotForgotten(TextArg slug) => jobs.Forgotten.Should().NotContain(slug.Value!);

    [Then("the line {} is accepted as {} in the project {}")]
    public void ThenAccepted(TextArg source, TextArg translation, TextArg slug) =>
        AcceptedLines.Load(Store.PathsFor(slug.Value!)).Contains(source.Value!, translation.Value!).Should().BeTrue();

    [Then("the line {} is not accepted in the project {}")]
    public void ThenNotAccepted(TextArg source, TextArg slug) =>
        AcceptedLines.Load(Store.PathsFor(slug.Value!)).Contains(source.Value!, "Szia").Should().BeFalse();

    private void Attempt(Action change) => AttemptAsync(() =>
    {
        change();
        return Task.CompletedTask;
    }).GetAwaiter().GetResult();

    private async Task AttemptAsync(Func<Task> change)
    {
        try
        {
            await change();
            _saved = true;
        }
        catch (InvalidOperationException ex) { _refusal = ex; }
    }
}
