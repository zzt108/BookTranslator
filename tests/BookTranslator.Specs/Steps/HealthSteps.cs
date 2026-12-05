using System.Net;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Platform;
using Reqnroll;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class HealthSteps(TempFolder temp)
{
    private sealed class FakeProcess : IRunningProcess
    {
        private readonly TaskCompletionSource<int> _exit = new();
        public Task<int> Exited => _exit.Task;
        public void Exit(int code) => _exit.TrySetResult(code);
        public void Kill() => Exit(-1);
        public void Dispose() { }
    }

    private sealed class FakeLauncher : IProcessLauncher
    {
        public FakeProcess? Process { get; private set; }

        public IRunningProcess Start(string fileName, IReadOnlyList<string> arguments, Action<string> onOutput) =>
            Process = new FakeProcess();
    }

    private readonly FakeLauncher _launcher = new();
    private readonly Queue<HttpStatusCode> _health = new();
    private readonly List<EngineState> _states = [];
    private LlamaServerHost? _host;
    private HttpClient? _client;
    private bool _jobRunning;
    private Exception? _error;

    [Given("the health check answers {}")]
    public void GivenHealth(ListArg codes)
    {
        foreach (var code in codes.Items) _health.Enqueue((HttpStatusCode)int.Parse(code));
    }

    [Given("a job is running")]
    public void GivenJob() => _jobRunning = true;

    [When("the engine is started")]
    public async Task WhenStarted()
    {
        var model = temp.File("model.gguf");
        await File.WriteAllTextAsync(model, "");
        var profile = new ModelProfile("p", "P", new ModelRef(null, null, model),
            new ServerSettings(99, null, 4096, false, null),
            new RequestSettings(0.3, false, PromptStrategyKind.ChatTranslator), false);
        _client = new HttpClient(new StubHttp(_ => StubHttp.Text("", _health.Dequeue())));
        _host = new LlamaServerHost(_launcher, _client,
            new LlamaServerOptions(() => "llama-server.exe", () => temp.Path, () => 8080, temp.File("logs"),
                () => _jobRunning, _ => true),
            new SkippingTimeProvider());
        _host.StatusChanged += status => _states.Add(status.State);
        try { await _host.StartAsync(profile, CancellationToken.None); }
        catch (InvalidOperationException ex) { _error = ex; }
    }

    [When("the server process exits")]
    public void WhenExits()
    {
        _launcher.Process!.Exit(1);
        SpinWait.SpinUntil(() => _host!.Status.State == EngineState.Failed, TimeSpan.FromSeconds(5));
    }

    [Then("the engine states were {}")]
    public void ThenStates(ListArg states) => _states.Select(s => s.ToString()).Should().Equal(states.Items);

    [Then("the start is refused and no process is launched")]
    public void ThenRefused()
    {
        _error.Should().BeOfType<InvalidOperationException>();
        _launcher.Process.Should().BeNull();
        _states.Should().BeEmpty();
    }

    [AfterScenario] // before the container deletes the temp folder, which holds the open log file
    public void StopHost()
    {
        _host?.Dispose();
        _client?.Dispose();
    }
}
