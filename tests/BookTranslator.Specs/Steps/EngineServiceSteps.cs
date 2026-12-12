using BookTranslator.Core.Engine;
using BookTranslator.Core.Jobs;
using BookTranslator.Core.Downloads;
using Microsoft.Extensions.Logging.Abstractions;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

/// <summary>The engine page's refusals and messages: the real <c>EngineService</c> over a fake engine host.</summary>
[Binding]
public sealed class EngineServiceSteps(RunContext context, TempFolder temp)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly FakeLlamaServerHost _host = new();
    private readonly HoldingHttp _http = new();
    private readonly JobGate _gate = new();
    private IDisposable? _insideJob;
    private EngineService? _service;
    private HttpClient? _client;
    private Exception? _refusal;

    /// <summary>The scenario's profile with a model that is in a repository of a model hub.</summary>
    private ModelProfile Downloadable => context.Profile with { Model = new ModelRef("owner/model", "model.gguf", null) };

    private EngineService Service => _service ??= Create();

    private EngineService Create()
    {
        var client = _client = new HttpClient(_http);
        return new EngineService(_host,
            new EngineInstaller(new ResumableDownloader(client), new FakeEngineSelection(), temp.File("engine")),
            new LlamaReleaseResolver(client), new HuggingFaceCatalog(client), new ResumableDownloader(client),
            new FakeGpuQuery(), new FakeProfileStore(() => [context.Profile]), context.Llm,
            new EngineOptions(() => temp.File("models")),
            _gate, TimeProvider.System, NullLogger<EngineService>.Instance);
    }

    [AfterScenario]
    public void CleanUp()
    {
        _service?.CancelActivity();
        if (_service is not null && _service.Activity is { Running: true })
            SpinWait.SpinUntil(() => _service.Activity is not { Running: true }, Timeout);
        _insideJob?.Dispose();
        _service?.Dispose();
        _client?.Dispose();
    }

    private static void WaitFor(Func<bool> condition, string what) =>
        SpinWait.SpinUntil(condition, Timeout).Should().BeTrue($"the scenario waits for {what}");

    [Given("the engine is ready")]
    public void GivenReady() => _host.Set(new EngineStatus(EngineState.Ready, context.Profile.Id, null));

    /// <summary>
    /// The job's own flow is the only one the gate lets through, so it is entered on another flow than the scenario's:
    /// the page that asks is not inside the job.
    /// </summary>
    [Given("a job is using the engine")]
    public void GivenJobUsesEngine() => _insideJob = Task.Run(_gate.Enter).GetAwaiter().GetResult();

    [Given("a model download is under way")]
    public void GivenDownloadUnderWay()
    {
        Service.DownloadModel(Downloadable);
        WaitFor(() => _http.Requests > 0, "the download to ask the server");
    }

    [When("another model download is started")]
    public void WhenAnotherDownload() => Attempt(() => Service.DownloadModel(Downloadable));

    [When("the engine is installed")]
    public void WhenInstalled() => Attempt(() => Service.Install(
        new EnginePlan(new EngineBuild("b1", "b1", []), new CudaSelection("cpu", [], "no GPU"), "")));

    [When("the builds are switched")]
    public void WhenSwitched() => Attempt(Service.Rollback);

    [When("the engine is started in the background")]
    public void WhenStartedInBackground() => Attempt(() => Service.StartInBackground(context.Profile.Id));

    [When("a test translation is asked")]
    public async Task WhenTestTranslation()
    {
        try { await Service.TestTranslationAsync("hu", CancellationToken.None); }
        catch (InvalidOperationException ex) { _refusal = ex; }
    }

    [When("the running download is cancelled")]
    public void WhenCancelled() => Service.CancelActivity();

    private void Attempt(Action action)
    {
        try { action(); }
        catch (InvalidOperationException ex) { _refusal = ex; }
    }

    [Then("the engine page refuses with {}")]
    public void ThenRefused(TextArg message)
    {
        _refusal.Should().NotBeNull();
        _refusal!.Message.Should().Be(message.Value);
    }

    [Then("the activity says {}")]
    public void ThenActivitySays(TextArg message)
    {
        WaitFor(() => Service.Activity is { Running: false }, "the activity to end");
        Service.Activity!.Message.Should().Be(message.Value);
    }

    /// <summary>A server that takes the request and holds it until it is cancelled.</summary>
    private sealed class HoldingHttp : HttpMessageHandler
    {
        private int _requests;

        public int Requests => Volatile.Read(ref _requests);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref _requests);
            // The real-time limit only keeps a broken cancel from hanging the test run.
            await Task.Delay(Timeout, ct);
            throw new HttpRequestException("The request was never cancelled.");
        }
    }
}
