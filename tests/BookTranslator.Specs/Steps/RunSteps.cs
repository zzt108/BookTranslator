using System.Globalization;
using Microsoft.Extensions.Time.Testing;
using BookTranslator.Core.Books;
using BookTranslator.Core.Translation;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class RunSteps(RunContext context)
{
    private readonly FakeLlmClient _llm = new();
    private RunResult? _result;
    private SettingsDriftException? _drift;
    private readonly List<RunProgress> _progress = [];
    private TimeProvider _clock = TimeProvider.System;

    /// <summary>One paragraph per chapter, so every chapter is one chunk: <c>0001_0001</c>, <c>0002_0001</c>, ...</summary>
    [Given("a book of {int} chunks")]
    public void GivenBook(int chunks)
    {
        Directory.CreateDirectory(context.Paths.SourceFolder);
        EpubWriter.Write(context.Paths.Source(context.Project.SourceFile), "Book", "en",
            Enumerable.Range(1, chunks).Select(n => new Chapter([$"Source {n}."])).ToList());
    }

    [Given("a book with chunks of {} words")]
    public void GivenBookOfWords(ListArg words)
    {
        Directory.CreateDirectory(context.Paths.SourceFolder);
        EpubWriter.Write(context.Paths.Source(context.Project.SourceFile), "Book", "en",
            words.Items.Select(n => new Chapter([string.Join(' ',
                Enumerable.Repeat("word", int.Parse(n, CultureInfo.InvariantCulture)))])).ToList());
    }

    [Given("every request takes {int} seconds")]
    public void GivenRequestDuration(int seconds)
    {
        var clock = new FakeTimeProvider();
        _clock = clock;
        _llm.OnEveryCall = () => clock.Advance(TimeSpan.FromSeconds(seconds));
    }

    [Then("the reported progress is {}")]
    public void ThenProgressIs(ListArg expected) =>
        _progress.Select(p => $"{p.Completed}/{p.Total}").Should().Equal(expected.Items);

    [Then("the remaining time after chunk {int} is {int} seconds")]
    public void ThenRemaining(int chunk, int seconds) =>
        _progress.Single(p => p.Completed == chunk).Remaining.Should().Be(TimeSpan.FromSeconds(seconds));

    [Given("the chunks {} are already translated")]
    public void GivenTranslated(ListArg numbers) => WriteChunks(context.Paths.Chunks, numbers);

    [Given("the trial chunks {} are already translated")]
    public void GivenTrialTranslated(ListArg numbers) =>
        WriteChunks(context.Paths.Trial(context.Profile.Id), numbers);

    /// <summary>OneDrive marks the folders it syncs as read-only.</summary>
    [Given("the trial folder is read-only")]
    public void GivenTrialReadOnly() =>
        new DirectoryInfo(context.Paths.Trial(context.Profile.Id)).Attributes |= FileAttributes.ReadOnly;

    [When("the trial of {int} chunks is run again from scratch")]
    public Task WhenTrialAgain(int limit) => RunAsync(limit, fromScratch: true);

    [Given("chunk {int} was translated as {}")]
    public void GivenTranslatedAs(int number, LinesArg text) =>
        new ChunkStore(context.Paths.Chunks).Write(new ChunkId(number, 1), text.Value);

    [Given("a half-written file for chunk {int}")]
    public void GivenTemp(int number)
    {
        Directory.CreateDirectory(context.Paths.Chunks);
        File.WriteAllText(TempFile(number), "half");
    }

    [Given("the first model response is {}")]
    public void GivenFirstAnswer(LinesArg text) => _llm.Behaviours.Enqueue(() => new LlmResult(text.Value, 10, 5));

    [When("the book is translated")]
    public Task WhenTranslated() => RunAsync(limit: null);

    [When("chunk {int} is translated again")]
    public Task WhenRetranslated(int number) =>
        new TranslationRun(_llm, new RetryPolicy(new SkippingTimeProvider()), _clock).RetranslateAsync(
            new RunPlan(context.Project, context.Paths, context.Profile), new ChunkId(number, 1), CancellationToken.None);

    [Then("the run warns {} for chunk {int}")]
    public void ThenWarns(TextArg warning, int number) =>
        RunManifest.Load(context.Paths)!.Warnings[new ChunkId(number, 1).ToString()].Should().Be(warning.Value);

    [When("a trial of {int} chunks is run")]
    public Task WhenTrial(int limit) => RunAsync(limit);

    [Then("the model was asked for the chunks {}")]
    public void ThenAskedFor(ListArg numbers) =>
        _llm.Calls.Select(call => Enumerable.Range(1, _result!.Total)
                .Single(n => call[^1].Content.Contains($"Source {n}.")).ToString(CultureInfo.InvariantCulture))
            .Should().Equal(numbers.Items);

    [Then("the model was asked {int} time(s)")]
    public void ThenAskedTimes(int times) => _llm.Calls.Should().HaveCount(times);

    [Then("there is no half-written file for chunk {int}")]
    public void ThenNoTemp(int number) => File.Exists(TempFile(number)).Should().BeFalse();

    [Then("the output is written")]
    public void ThenOutputWritten()
    {
        File.Exists(_result!.Output!.Epub).Should().BeTrue();
        File.Exists(_result.Output.Markdown).Should().BeTrue();
    }

    [Then("the trial folder holds {int} chunks and no output is written")]
    public void ThenTrialFolder(int count)
    {
        Directory.GetFiles(context.Paths.Trial(context.Profile.Id), "*.txt").Should().HaveCount(count);
        Directory.Exists(context.Paths.Output).Should().BeFalse();
        Directory.Exists(context.Paths.Chunks).Should().BeFalse();
    }

    [Then("the run summary is {}")]
    public void ThenSummary(TextArg summary) => _result!.Summary.Should().Be(summary.Value);

    [Then("request {int} has no previous passage")]
    public void ThenNoPrevious(int call) =>
        _llm.Calls[call - 1][^1].Content.Should().NotContain(ChatTranslatorPrompt.PreviousPassageHeader);

    [Then("request {int} has the previous passage {}")]
    public void ThenPrevious(int call, LinesArg passage)
    {
        var content = _llm.Calls[call - 1][^1].Content.Replace("\r\n", "\n");
        content.Should().Contain(
            $"{ChatTranslatorPrompt.PreviousPassageHeader}\n{passage.Value}\n\n{ChatTranslatorPrompt.TextHeader}");
    }

    [Then("the run is refused because {} changed")]
    public void ThenRefused(ListArg fields) => _drift!.Changed.Should().Equal(fields.Items);

    private async Task RunAsync(int? limit, bool fromScratch = false)
    {
        var run = new TranslationRun(_llm, new RetryPolicy(new SkippingTimeProvider()), _clock);
        try
        {
            _result = await run.ExecuteAsync(
                new RunPlan(context.Project, context.Paths, context.Profile, limit, fromScratch),
                new Collect(_progress), CancellationToken.None);
        }
        catch (SettingsDriftException ex) { _drift = ex; }
    }

    /// <summary>Unlike <see cref="Progress{T}"/>, reports on the calling thread, so the order is certain.</summary>
    private sealed class Collect(List<RunProgress> list) : IProgress<RunProgress>
    {
        public void Report(RunProgress value) => list.Add(value);
    }

    private string TempFile(int number) =>
        Path.Combine(context.Paths.Chunks, new ChunkId(number, 1).FileName + ".tmp");

    private static void WriteChunks(string folder, ListArg numbers)
    {
        var store = new ChunkStore(folder);
        foreach (var n in numbers.Items)
            store.Write(new ChunkId(int.Parse(n, CultureInfo.InvariantCulture), 1), $"Done {n}.");
    }
}
