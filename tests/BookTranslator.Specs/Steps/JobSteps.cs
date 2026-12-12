using System.Globalization;
using BookTranslator.Core.Books;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Jobs;
using BookTranslator.Core.Projects;
using BookTranslator.Core.Translation;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

/// <summary>
/// The real <c>JobService</c> with its loop on a background task, over the scenario's projects and the fake model.
/// The loop starts with the first step that needs it and is stopped after the scenario. Steps wait for an observable
/// state, with a timeout, never for a fixed time. The books are named <c>"book"</c> (the scenario's own project) and
/// <c>"second"</c>.
/// </summary>
[Binding]
public sealed class JobSteps(RunContext context, TempFolder temp)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero));
    private readonly CancellationTokenSource _stop = new();
    private readonly ManualResetEventSlim _reached = new();
    private readonly ManualResetEventSlim _release = new();
    private readonly List<JobOutcome> _outcomes = [];
    private readonly FakeLlamaServerHost _host = new();
    private readonly List<Action> _onRequest = [];
    private TranslationProject? _second;
    private JobService? _jobs;
    private Task? _loop;
    private Task? _exit;
    private int _pausedAtEnd;

    /// <summary>The project folder is the scenario's folder, so its name is the slug.</summary>
    private string Slug => Path.GetFileName(context.Paths.Root);

    private string ProjectsRoot => Path.GetDirectoryName(context.Paths.Root)!;

    private string SlugOf(TextArg book) => book.Value == "book" ? Slug : book.Value!;

    private JobService Jobs => _jobs ??= Start();

    private JobService Start()
    {
        var store = new FileProjectStore(() => ProjectsRoot, new RecordingFolderRecycler(temp.File("recycle-bin")));
        store.Save(context.Project with { Slug = Slug, ProfileId = context.Profile.Id });
        if (context.Glossary is not null) File.WriteAllText(context.Paths.Glossary, context.Glossary);
        if (_second is not null) store.Save(_second with { ProfileId = context.Profile.Id });
        var service = new JobService(store, new FakeProfileStore(() => [context.Profile]), _host,
            new TranslationRun(context.Llm, new RetryPolicy(new SkippingTimeProvider()), TimeProvider.System),
            new NoSleepBlocker(),
            new JobOptions(temp.File("queue.json"), temp.File("rejected"), () => context.Reader, () => false),
            new JobGate(), _clock, NullLogger<JobService>.Instance);
        service.Changes.Subscribe(() => RecordOutcome(service));
        _loop = Task.Run(() => service.RunAsync(_stop.Token));
        return service;
    }

    /// <summary>Every end of a job is kept: the service itself remembers only the last one.</summary>
    private void RecordOutcome(JobService service)
    {
        var outcome = service.LastOutcome;
        lock (_outcomes)
            if (outcome is not null && (_outcomes.Count == 0 || !ReferenceEquals(_outcomes[^1], outcome)))
                _outcomes.Add(outcome);
    }

    [AfterScenario]
    public async Task StopTheLoop()
    {
        _release.Set();
        try
        {
            if (_loop is null) return;
            await _stop.CancelAsync();
            await _loop.WaitAsync(Timeout);
            if (_exit is not null) await _exit.WaitAsync(Timeout);
        }
        finally
        {
            _stop.Dispose();
            _reached.Dispose();
            _release.Dispose();
        }
    }

    private static void WaitFor(Func<bool> condition, string what) =>
        SpinWait.SpinUntil(condition, Timeout).Should().BeTrue($"the scenario waits for {what}");

    private JobOutcome OutcomeOf(TextArg book, JobKind kind = JobKind.Full)
    {
        var slug = SlugOf(book);
        WaitFor(() => { lock (_outcomes) return _outcomes.Any(o => o.Slug == slug && o.Kind == kind); },
            $"the end of the {kind} job of {book.Value}");
        lock (_outcomes) return _outcomes.First(o => o.Slug == slug && o.Kind == kind);
    }

    [Given("a second book of {int} chunks")]
    public void GivenSecondBook(int chunks)
    {
        _second = context.Project with { Slug = "second", Title = "Second" };
        var paths = new ProjectPaths(Path.Combine(ProjectsRoot, "second"));
        Directory.CreateDirectory(paths.SourceFolder);
        EpubWriter.Write(paths.Source(_second.SourceFile), "Second", "en", [],
            Enumerable.Range(1, chunks).Select(n => new Chapter([$"Second {n}."])).ToList());
    }

    /// <summary>Every attempt of the retry policy fails, so the request is given up and the run fails.</summary>
    [Given("the next request fails with {}")]
    public void GivenRequestFails(TextArg message)
    {
        for (int i = 0; i < RetryPolicy.Attempts; i++)
            context.Llm.Behaviours.Enqueue(() => throw new InvalidOperationException(message.Value));
    }

    /// <summary>The model's hook runs before each answer; a scenario may need several.</summary>
    private void OnRequest(Action hook)
    {
        _onRequest.Add(hook);
        context.Llm.OnEveryCall = () => _onRequest.ForEach(h => h());
    }

    [Given("the model holds request {int} until it is released")]
    public void GivenHolds(int request) => OnRequest(() =>
    {
        if (context.Llm.Calls.Count != request) return;
        _reached.Set();
        _release.Wait(Timeout);
    });

    /// <summary>The engine goes away: this request and the retries of it fail, and the host reports the failure.</summary>
    [Given("the engine fails at request {int}")]
    public void GivenEngineFails(int request) => OnRequest(() =>
    {
        var call = context.Llm.Calls.Count;
        if (call < request || call >= request + RetryPolicy.Attempts) return;
        _host.Set(new EngineStatus(EngineState.Failed, context.Profile.Id,
            new EngineFailure(EngineFailureKind.Unknown, "The engine went away.", null)));
        throw new InvalidOperationException("The engine went away.");
    });

    [Given("the engine never gets ready")]
    public void GivenEngineNeverReady() =>
        _host.StartFailure = new EngineFailure(EngineFailureKind.Unknown, "The server stopped.", "Look at the log.");

    [Then("the engine was started {int} time(s)")]
    public void ThenEngineStarts(int times) => _host.Starts.Should().Be(times);

    [When("request {int} is under way")]
    public void WhenUnderWay(int request)
    {
        Jobs.Should().NotBeNull();
        WaitFor(() => _reached.IsSet, $"request {request}");
    }

    [When("the held request is released")]
    public void WhenReleased() => _release.Set();

    [When("{} is queued")]
    public void WhenQueued(TextArg book) => Attempt(() => Jobs.AddToQueue(SlugOf(book)));

    [When("the user pauses the job queue")]
    public void WhenQueuePaused() => Jobs.PauseQueue();

    /// <summary>The run no longer asks for a stop after its last chunk: the output is written and the job succeeds.</summary>
    [When("the user pauses the job queue as the last chunk is done")]
    public void WhenPausedAtTheEnd() => Jobs.Changes.Subscribe(() =>
    {
        if (Jobs.Current?.Progress is { Total: > 0 } progress && progress.Completed == progress.Total
            && Interlocked.Exchange(ref _pausedAtEnd, 1) == 0)
            Jobs.PauseQueue();
    });

    [When("the user removes {} from the job queue")]
    public void WhenRemoved(TextArg book) => Jobs.RemoveFromQueue(SlugOf(book));

    [When("a trial of {int} chunk(s) of {} is asked")]
    public void WhenTrialAsked(int chunks, TextArg book) =>
        Attempt(() => Jobs.StartTrial(SlugOf(book), context.Profile.Id, chunks));

    [When("the user stops the trial")]
    public void WhenTrialStopped() => Jobs.Stop();

    private Exception? _refusal;

    private void Attempt(Action request)
    {
        try { request(); }
        catch (Exception ex) when (ex is InvalidOperationException or SettingsDriftException) { _refusal = ex; }
    }

    [Then("the request is refused with {}")]
    public void ThenRefused(TextArg message)
    {
        _refusal.Should().NotBeNull();
        _refusal!.Message.Should().Be(message.Value);
    }

    [Then("the request is refused for the changed settings {}")]
    public void ThenRefusedForChangedSettings(ListArg changed)
    {
        _refusal.Should().BeOfType<SettingsDriftException>();
        ((SettingsDriftException)_refusal!).Changed.Should().Equal(changed.Items);
    }

    [When("a trial of {int} chunk(s) of {} is asked with the profile {}")]
    public void WhenTrialWithProfileAsked(int chunks, TextArg book, TextArg profile) =>
        Attempt(() => Jobs.StartTrial(SlugOf(book), profile.Value!, chunks));

    [When("a retranslation of chunk {int} of {} is asked")]
    public void WhenRetranslationAsked(int chunk, TextArg book) =>
        Attempt(() => Jobs.Retranslate(SlugOf(book), new ChunkId(chunk, 1)));

    [When("a repair of {} is asked")]
    public void WhenRepairAsked(TextArg book) => Attempt(() => Jobs.Repair(SlugOf(book)));

    [When("the settings of the run of {} are restored")]
    public void WhenRestored(TextArg book) => Attempt(() => Jobs.RestoreSettings(SlugOf(book)));

    [When("the run of {} is reset")]
    public void WhenReset(TextArg book) => Attempt(() => Jobs.ResetRun(SlugOf(book)));

    [Then("the trial of {} ends with {}")]
    public void ThenTrialEndsWith(TextArg book, TextArg message) =>
        OutcomeOf(book, JobKind.Trial).Message.Should().Be(message.Value);

    [Then("the retranslation of {} ends with {}")]
    public void ThenRetranslationEndsWith(TextArg book, TextArg message) =>
        OutcomeOf(book, JobKind.Retranslate).Message.Should().Be(message.Value);

    [Then("the repair of {} ends with {}")]
    public void ThenRepairEndsWith(TextArg book, TextArg message) =>
        OutcomeOf(book, JobKind.Repair).Message.Should().Be(message.Value);

    [When("the user schedules {} for {}")]
    public void WhenScheduled(TextArg book, TextArg time) => Jobs.Schedule(SlugOf(book), At(time.Value!));

    // Time cells are quoted "2026-12-09 10:00", UTC implied (as in the queue's steps).
    private static DateTimeOffset At(string value) =>
        new(DateTime.ParseExact(value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), TimeSpan.Zero);

    [Then("the exit question is {}")]
    public void ThenExitQuestion(TextArg question) => InEnglish(() => Jobs.ExitQuestion).Should().Be(question.Value);

    /// <summary>The weekday and the time are written in the local zone and the current culture: both pinned here.</summary>
    [Then("the exit question announces the start time {}")]
    public void ThenExitQuestionAnnounces(TextArg time) =>
        InEnglish(() => Jobs.ExitQuestion).Should().Be(
            $"The queue waits to start at {At(time.Value!).LocalDateTime.ToString("ddd HH:mm", CultureInfo.GetCultureInfo("en-US"))}. Exit anyway?");

    private static T InEnglish<T>(Func<T> read)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        try { return read(); }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [When("the app exits")]
    public void WhenExits() => _exit = Jobs.CancelAndWaitAsync();

    [Then("the full run of {} succeeds and its entry is done")]
    public void ThenDone(TextArg book)
    {
        var outcome = OutcomeOf(book);
        outcome.Succeeded.Should().BeTrue(outcome.Message);
        Jobs.Queue.Entries.Should().NotContain(e => e.Slug == SlugOf(book));
    }

    [Then("the job of {} ends with {}")]
    public void ThenEndsWith(TextArg book, TextArg message) => OutcomeOf(book).Message.Should().Be(message.Value);

    [Then("the job of {} leaves its entry failed with {}")]
    public void ThenFailed(TextArg book, TextArg message)
    {
        OutcomeOf(book);
        Jobs.Queue.Entries.Should().Contain(new QueueEntry(SlugOf(book), QueueEntryState.Failed, message.Value));
    }

    [Then("the job of {} leaves its entry waiting at the head and the job queue paused")]
    public void ThenWaitingPaused(TextArg book)
    {
        OutcomeOf(book);
        Jobs.Queue.Entries.Should().StartWith(new QueueEntry(SlugOf(book), QueueEntryState.Waiting));
        Jobs.Queue.Paused.Should().BeTrue();
    }

    [Then("the job queue is paused")]
    public void ThenQueuePaused() => Jobs.Queue.Paused.Should().BeTrue();

    [Then("the job queue has no entry of {}")]
    public void ThenNoEntry(TextArg book) => Jobs.Queue.Entries.Should().NotContain(e => e.Slug == SlugOf(book));
}
