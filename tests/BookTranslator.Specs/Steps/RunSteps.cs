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
    private readonly FakeLlmClient _llm = context.Llm;
    private RunResult? _result;
    private SettingsDriftException? _drift;
    private bool _refusalChecked;

    // A step that reads what a run did goes through these, so an unexpected refusal fails with the drift itself.
    private RunResult Result => NotRefused(_result)!;
    private List<IReadOnlyList<ChatMessage>> Calls => NotRefused(_llm.Calls);
    private readonly List<RunProgress> _progress = [];
    private readonly List<DateTimeOffset> _reportedAt = [];
    private int _runFrom; // where the reports of the last run or repair start in _progress
    private TimeProvider _clock = TimeProvider.System;

    /// <summary>One paragraph per chapter, so every chapter is one chunk: <c>0001_0001</c>, <c>0002_0001</c>, ...</summary>
    [Given("a book of {int} chunks")]
    public void GivenBook(int chunks)
    {
        Directory.CreateDirectory(context.Paths.SourceFolder);
        EpubWriter.Write(context.Paths.Source(context.Project.SourceFile), "Book", "en", [],
            Enumerable.Range(1, chunks).Select(n => new Chapter([$"Source {n}."])).ToList());
    }

    [Given("a book with chunks of {} words")]
    public void GivenBookOfWords(ListArg words)
    {
        Directory.CreateDirectory(context.Paths.SourceFolder);
        EpubWriter.Write(context.Paths.Source(context.Project.SourceFile), "Book", "en", [],
            words.Items.Select(n => new Chapter([string.Join(' ',
                Enumerable.Repeat("word", int.Parse(n, CultureInfo.InvariantCulture)))])).ToList());
    }

    /// <summary>One chapter of one paragraph, written as given (the other book steps write English words).</summary>
    [Given("a book with the paragraph {}")]
    public void GivenBookParagraph(TextArg paragraph)
    {
        Directory.CreateDirectory(context.Paths.SourceFolder);
        EpubWriter.Write(context.Paths.Source(context.Project.SourceFile), "Book", "en", [],
            [new Chapter([paragraph.Value!])]);
    }

    private int? _titleSeconds;
    private int _timedCalls;

    [Given("every request takes {int} seconds")]
    public void GivenRequestDuration(int seconds)
    {
        var clock = new FakeTimeProvider();
        _clock = clock;
        // the title is the first request of a run that has none; "the title proposal takes" overrides its duration
        _llm.OnEveryCall = () => clock.Advance(TimeSpan.FromSeconds(_timedCalls++ == 0 && _titleSeconds is { } title ? title : seconds));
    }

    /// <summary>Needed to show that the title request, made before the first chunk, is not part of the estimate.</summary>
    [Given("the title proposal takes {int} seconds")]
    public void GivenTitleDuration(int seconds) => _titleSeconds = seconds;

    [Then("the reported progress is {}")]
    public void ThenProgressIs(ListArg expected) =>
        _progress.Select(p => $"{p.Completed}/{p.Total}").Should().Equal(expected.Items);

    /// <summary>The report of the last run or repair that says this many chunks are done.</summary>
    private int ReportAfter(int chunk) => _progress.FindIndex(_runFrom, p => p.Completed == chunk);

    [Then("the remaining time after chunk {int} is {int} seconds")]
    public void ThenRemaining(int chunk, int seconds) =>
        _progress[ReportAfter(chunk)].Remaining.Should().Be(TimeSpan.FromSeconds(seconds));

    /// <summary>New output of the rule: the instant the run expects to be done, from the clock at the report.</summary>
    [Then("the finish time after chunk {int} is {int} seconds after the chunk was done")]
    public void ThenFinish(int chunk, int seconds) =>
        _progress[ReportAfter(chunk)].Finish.Should().Be(_reportedAt[ReportAfter(chunk)] + TimeSpan.FromSeconds(seconds));

    /// <summary>The same check at any report: chunk 0 is the one sent before the first chunk, a chunk already on disk is another.</summary>
    [Then("the report after chunk {int} has no remaining time and no finish time")]
    public void ThenReportEmpty(int chunk)
    {
        _progress[ReportAfter(chunk)].Remaining.Should().BeNull();
        _progress[ReportAfter(chunk)].Finish.Should().BeNull();
    }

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

    [Given("chunk {int} part {int} was translated as {}")]
    public void GivenPartTranslatedAs(int number, int part, LinesArg text) =>
        new ChunkStore(context.Paths.Chunks).Write(new ChunkId(number, part), text.Value);

    [Given("a half-written file for chunk {int}")]
    public void GivenTemp(int number)
    {
        Directory.CreateDirectory(context.Paths.Chunks);
        File.WriteAllText(TempFile(number), "half");
    }

    /// <summary>
    /// The title is the first request of a run that has none, so both phrases answer the same request:
    /// "the model translates the title as" states what the scenario means, "the first model response is" the order.
    /// </summary>
    [Given("the first model response is {}")]
    [Given("the model translates the title as {}")]
    public void GivenFirstAnswer(LinesArg text) => _llm.Behaviours.Enqueue(() => new LlmResult(text.Value, 10, 5));

    private readonly List<string> _notes = [];

    private void Note(RetryNote note) => _notes.Add($"{note.Chunk}: {note.Text}");

    [Then("the last note is {}")]
    public void ThenLastNote(TextArg note) => _notes[^1].Should().Be(note.Value);

    [Then("the repair counts {int} line(s) as not translated")]
    public void ThenRepairFailed(int count) => _repaired!.Failed.Should().Be(count);

    [Then("the notes are {}")]
    public void ThenNotes(ListArg notes) => _notes.Should().Equal(notes.Items);

    private readonly List<RejectedAnswer> _rejected = [];
    private bool _handOverFails;

    private void Rejected(RejectedAnswer answer)
    {
        if (_handOverFails) throw new InvalidOperationException("hand over failed");
        _rejected.Add(answer);
    }

    [Given("handing over a rejected answer fails")]
    public void GivenHandOverFails() => _handOverFails = true;

    [Then("the rejected answers are {}")]
    public void ThenRejected(ListArg answers) => NotRefused(_rejected)
        .Select(a => $"{a.Chunk} attempt {a.Attempt} of {a.Attempts}: {a.Reason}").Should().Equal(answers.Items);

    [Then("rejected answer {int} was asked {} and answered {}")]
    public void ThenRejectedText(int number, LinesArg asked, LinesArg answer)
    {
        _rejected[number - 1].Asked.Should().Be(asked.Value);
        _rejected[number - 1].Answer.Should().Be(answer.Value);
    }

    [When("the book is translated")]
    public async Task WhenTranslated()
    {
        await RunAsync(limit: null);
        context.LastOutput = _result?.Output;
    }

    [When("chunk {int} is translated again")]
    public Task WhenRetranslated(int number) =>
        new TranslationRun(_llm, new RetryPolicy(new SkippingTimeProvider()), _clock).RetranslateAsync(
            context.Plan(), new ChunkId(number, 1), CancellationToken.None,
            Note, Rejected);

    private string? _retranslateRefusal;

    /// <summary>A string table's batches are all in the first "chapter", so a batch is not the book's chunk.</summary>
    [When("batch {int} is translated again")]
    public async Task WhenBatchRetranslated(int number)
    {
        try
        {
            await new TranslationRun(_llm, new RetryPolicy(new SkippingTimeProvider()), _clock).RetranslateAsync(
                context.Plan(), new ChunkId(1, number),
                CancellationToken.None, Note, Rejected);
        }
        catch (InvalidOperationException ex) { _retranslateRefusal = ex.Message; }
    }

    [When("the open lines are translated again")]
    public Task WhenRepaired() => RepairAsync(limit: null);

    private string? _repairRefusal;

    [When("a repair is tried")]
    public Task WhenRepairTried() => TryRepairAsync(limit: null);

    [When("a repair of a trial is tried")]
    public Task WhenTrialRepairTried() => TryRepairAsync(limit: 1);

    [Then("the repair is refused with {}")]
    public void ThenRepairRefused(TextArg reason) => _repairRefusal.Should().Contain(reason.Value);

    [When("run.json is deleted")]
    public void WhenRunDeleted() => File.Delete(context.Paths.RunJson);

    [Then("there is no run.json")]
    public void ThenNoRun() => File.Exists(context.Paths.RunJson).Should().BeFalse();

    private RepairResult? _repaired;

    private async Task RepairAsync(int? limit)
    {
        _runFrom = _progress.Count;
        _repaired = await new TranslationRun(_llm, new RetryPolicy(new SkippingTimeProvider()), _clock).RepairAsync(
            context.Plan(limit), new Collect(_progress, _reportedAt, _clock),
            CancellationToken.None, Note, Rejected);
    }

    private async Task TryRepairAsync(int? limit)
    {
        try { await RepairAsync(limit); }
        catch (InvalidOperationException ex) { _repairRefusal = ex.Message; }
    }

    [Then("translating again is refused with {}")]
    public void ThenRetranslateRefused(TextArg reason) => _retranslateRefusal.Should().Contain(reason.Value);

    [Then("the run warns {} for chunk {int}")]
    public void ThenWarns(TextArg warning, int number) =>
        RunManifest.Load(context.Paths)!.Warnings[new ChunkId(number, 1).ToString()].Should().Be(warning.Value);

    [When("a trial of {int} chunks is run")]
    public Task WhenTrial(int limit) => RunAsync(limit);

    [Then("the model was asked for the chunks {}")]
    public void ThenAskedFor(ListArg numbers) =>
        Calls.Select(call => Enumerable.Range(1, Result.Total)
                .Single(n => call[^1].Content.Contains($"Source {n}.")).ToString(CultureInfo.InvariantCulture))
            .Should().Equal(numbers.Items);

    private Exception? _failure;

    [When("the book is translated and the run fails")]
    public Task WhenTranslationFails() => FailingRunAsync(limit: null);

    [When("a trial of {int} chunks is run and fails")]
    public Task WhenTrialFails(int limit) => FailingRunAsync(limit);

    private async Task FailingRunAsync(int? limit)
    {
        try { await RunAsync(limit); }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException) { _failure = ex; }
    }

    [When("chunk {int} is translated again and it fails")]
    public async Task WhenRetranslationFails(int number)
    {
        try { await WhenRetranslated(number); }
        catch (BadAnswerException ex) { _failure = ex; }
    }

    /// <summary>What an earlier run leaves for a chunk the model could not answer.</summary>
    [Given("chunk {int} kept its source text")]
    public void GivenKept(int number)
    {
        new ChunkStore(context.Paths.Chunks).Write(new ChunkId(number, 1), $"Source {number}.");
        RunManifest.SetWarning(context.Paths, new ChunkId(number, 1),
            "Not translated, the source text is kept: The model's answer was cut off at the length limit.");
    }

    [When("chunk {int} is edited to {}")]
    public void WhenChunkEdited(int number, LinesArg text) => TranslationSources.SaveEdit(
        TranslationSources.Load(context.Project, context.Paths), context.Paths, new ChunkId(number, 1), text.Value);

    [Then("the run needs the model")]
    public void ThenNeedsModel() => TranslationRun.NeedsModel(context.Plan()).Should().BeTrue();

    [Then("the run does not need the model")]
    public void ThenNeedsNoModel() => TranslationRun.NeedsModel(context.Plan()).Should().BeFalse();

    [Then("chunk {int} is stored as {}")]
    public void ThenChunkStored(int number, LinesArg text) =>
        new ChunkStore(context.Paths.Chunks).Read(new ChunkId(number, 1)).ReplaceLineEndings("\n").Should().Be(text.Value);

    [Then("the run failed with {}")]
    public void ThenFailedWith(TextArg message) => _failure!.Message.Should().Contain(message.Value!);

    [Then("request {int} holds {}")]
    public void ThenRequestHolds(int request, TextArg text) =>
        Calls[request - 1].Should().Contain(m => m.Content.Contains(text.Value!));

    [Then("request {int} does not hold {}")]
    public void ThenRequestLacks(int request, TextArg text) =>
        Calls[request - 1].Should().NotContain(m => m.Content.Contains(text.Value!));

    [Then("request {int} allows at most {int} tokens")]
    public void ThenRequestLimit(int request, int tokens) => context.Llm.Limits[request - 1].Should().Be(tokens);

    [Then("batch {int} is stored as {}")]
    public void ThenBatchStoredAs(int number, LinesArg text) =>
        new ChunkStore(context.Paths.Chunks).Read(new ChunkId(1, number)).Should().Be(text.Value);

    [Then("the model was asked {int} time(s)")]
    public void ThenAskedTimes(int times) => Calls.Should().HaveCount(times);

    [Then("there is no half-written file for chunk {int}")]
    public void ThenNoTemp(int number) => File.Exists(TempFile(number)).Should().BeFalse();

    [Then("the output is written")]
    public void ThenOutputWritten()
    {
        File.Exists(Result.Output!.Epub()).Should().BeTrue();
        File.Exists(Result.Output!.Markdown()).Should().BeTrue();
    }

    [Then("the trial folder holds {int} chunks and no output is written")]
    public void ThenTrialFolder(int count)
    {
        Directory.GetFiles(context.Paths.Trial(context.Profile.Id), "*.txt").Should().HaveCount(count);
        Directory.Exists(context.Paths.Output).Should().BeFalse();
        Directory.Exists(context.Paths.Chunks).Should().BeFalse();
    }

    /// <summary>The first request of the run: the text to translate is the title, the language is in the prompt.</summary>
    [Then("the title request asks for {} in {}")]
    public void ThenTitleRequest(TextArg title, TextArg language)
    {
        var request = Calls.First();
        request[^1].Content.Replace("\r\n", "\n").Should().Contain($"{ChatTranslatorPrompt.TextHeader}\n{title.Value}");
        string.Join("\n", request.Select(m => m.Content)).Should().Contain(language.Value);
    }

    [Then("the title note contains {}")]
    public void ThenTitleNote(TextArg text) => Result.TitleNote.Should().Contain(text.Value);

    /// <summary>Every attempt of the retry policy fails, so the title request is given up; the chunks that follow answer.</summary>
    [Given("the title request fails with {}")]
    public void GivenTitleRequestFails(TextArg message)
    {
        for (int i = 0; i < RetryPolicy.Attempts; i++)
            _llm.Behaviours.Enqueue(() => throw new InvalidOperationException(message.Value));
    }

    /// <summary>One failed attempt; the next request, the retry, gets the next queued answer.</summary>
    [Given("the title request fails once with {}")]
    public void GivenTitleRequestFailsOnce(TextArg message) =>
        _llm.Behaviours.Enqueue(() => throw new InvalidOperationException(message.Value));

    [Then("the run counts {int} retry/retries")]
    public void ThenRetries(int retries) => Result.Retries.Should().Be(retries);

    [Then("the run summary is {}")]
    public void ThenSummary(TextArg summary) => Result.Summary.Should().Be(summary.Value);

    [Then("the request for chunk {int} has no previous passage")]
    public void ThenNoPrevious(int chunk) =>
        RequestFor(chunk).Should().NotContain(ChatTranslatorPrompt.PreviousPassageHeader);

    [Then("the request for chunk {int} has the previous passage {}")]
    public void ThenPrevious(int chunk, LinesArg passage)
    {
        RequestFor(chunk).Should().Contain(
            $"{ChatTranslatorPrompt.PreviousPassageHeader}\n{passage.Value}\n\n{ChatTranslatorPrompt.TextHeader}");
    }

    /// <summary>The one request whose text to translate is that chunk of <c>a book of {int} chunks</c>.</summary>
    private string RequestFor(int chunk) => Calls
        .Select(call => call[^1].Content.Replace("\r\n", "\n"))
        .Should().ContainSingle(content => content.Contains($"{ChatTranslatorPrompt.TextHeader}\nSource {chunk}."))
        .Which;

    [Then("the run is refused because {} changed")]
    public void ThenRefused(ListArg fields)
    {
        _drift!.Changed.Should().Equal(fields.Items);
        _refusalChecked = true;
    }

    private bool _yielded;

    [When("the book is translated and a yield is asked before the run")]
    public Task WhenYieldedAtOnce() => RunYieldingAsync(afterRequests: 0);

    [When("the book is translated and a yield is asked during request {int}")]
    public Task WhenYieldedDuring(int request) => RunYieldingAsync(request);

    [Then("the run stepped aside")]
    public void ThenSteppedAside() => _yielded.Should().BeTrue();

    [Then("the chunk folder holds {int} chunks and no output is written")]
    public void ThenChunkFolder(int count)
    {
        Directory.GetFiles(context.Paths.Chunks, "*.txt").Should().HaveCount(count);
        Directory.Exists(context.Paths.Output).Should().BeFalse();
    }

    private async Task RunYieldingAsync(int afterRequests)
    {
        using var yield = new CancellationTokenSource();
        if (afterRequests == 0) yield.Cancel();
        _llm.OnEveryCall = () =>
        {
            if (_llm.Calls.Count == afterRequests) yield.Cancel();
        };
        var run = new TranslationRun(_llm, new RetryPolicy(new SkippingTimeProvider()), _clock);
        try
        {
            await run.ExecuteAsync(context.Plan(), null,
                CancellationToken.None, yield.Token);
        }
        catch (RunYieldedException) { _yielded = true; }
    }

    private async Task RunAsync(int? limit, bool fromScratch = false)
    {
        _runFrom = _progress.Count;
        var run = new TranslationRun(_llm, new RetryPolicy(new SkippingTimeProvider()), _clock);
        try
        {
            _result = await run.ExecuteAsync(
                context.Plan(limit, fromScratch),
                new Collect(_progress, _reportedAt, _clock), CancellationToken.None, notes: Note, rejected: Rejected);
        }
        catch (SettingsDriftException ex) { _drift = ex; }
    }

    private T NotRefused<T>(T value)
    {
        if (!_refusalChecked)
            (_drift?.Changed ?? []).Should().BeEmpty("the run was not expected to be refused for drifted settings");
        return value;
    }

    /// <summary>Unlike <see cref="Progress{T}"/>, reports on the calling thread, so the order is certain.</summary>
    private sealed class Collect(List<RunProgress> list, List<DateTimeOffset> times, TimeProvider clock)
        : IProgress<RunProgress>
    {
        public void Report(RunProgress value)
        {
            list.Add(value);
            times.Add(clock.GetUtcNow());
        }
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
