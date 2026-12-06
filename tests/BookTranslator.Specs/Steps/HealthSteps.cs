using System.Globalization;
using System.Net;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Platform;
using Microsoft.Extensions.Time.Testing;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class HealthSteps(TempFolder temp)
{
    private sealed class FakeProcess : IRunningProcess
    {
        private readonly TaskCompletionSource<int> _exit = new();
        public bool ExitsLate { get; init; } // a kill is not followed by the exit until the step says so
        public Task<int> Exited => _exit.Task;
        public void Exit(int code) => _exit.TrySetResult(code);
        public void Kill() { if (!ExitsLate) Exit(-1); }
        public void Dispose() { }
    }

    private sealed class FakeLauncher : IProcessLauncher
    {
        public bool FirstExitsLate { get; set; }
        public FakeProcess? First { get; private set; }
        public FakeProcess? Process { get; private set; }
        /// <summary>A server that was killed but has not exited yet still holds the port.</summary>
        public bool HoldsPort => First is { ExitsLate: true, Exited.IsCompleted: false };
        public int Launches { get; private set; }
        public Action<string>? Output { get; private set; }
        /// <summary>Runs inside <see cref="Start"/>, where a stop can arrive before the process is returned.</summary>
        public Action? DuringStart { get; set; }
        public bool Fails { get; set; }
        public List<FakeProcess> Started { get; } = [];

        public IRunningProcess Start(string fileName, IReadOnlyList<string> arguments, Action<string> onOutput)
        {
            Launches++;
            Output = onOutput;
            var hook = DuringStart;
            DuringStart = null;
            hook?.Invoke();
            if (Fails) throw new System.ComponentModel.Win32Exception("The file cannot be run.");
            Process = new FakeProcess { ExitsLate = FirstExitsLate && Launches == 1 };
            First ??= Process;
            Started.Add(Process);
            return Process;
        }
    }

    private readonly FakeLauncher _launcher = new();
    private readonly Queue<HttpStatusCode> _health = new();
    private readonly List<EngineState> _states = [];
    private LlamaServerHost? _host;
    private HttpClient? _client;
    private bool _jobRunning;
    private Exception? _error;
    private int _contextSize = 4096;
    private double _temperature = 0.3;
    private string? _extraArgs;
    private EngineState? _stateBeforeExit;
    private int _launchesBeforeExit;
    private bool _portTaken;
    private HttpStatusCode? _always;
    private SkippingTimeProvider? _clock;

    [Given("the health check answers {}")]
    public void GivenHealth(ListArg codes)
    {
        foreach (var code in codes.Items) _health.Enqueue((HttpStatusCode)int.Parse(code));
    }

    [Given("the health check always answers {}")]
    public void GivenAlways(TextArg code) => _always = (HttpStatusCode)int.Parse(code.Value!, CultureInfo.InvariantCulture);

    [Given("the server cannot be launched")]
    public void GivenCannotLaunch() => _launcher.Fails = true;

    [Then("no launched server is still running")]
    public void ThenNoneRunning() =>
        _launcher.Started.Should().NotBeEmpty().And.OnlyContain(process => process.Exited.IsCompleted);

    [Given("the engine port is taken")]
    public void GivenPortTaken() => _portTaken = true;

    [Then("the engine failed with {word}")]
    public void ThenFailed(string kind)
    {
        _host!.Status.State.Should().Be(EngineState.Failed);
        _host.Status.Failure!.Kind.Should().Be(Enum.Parse<EngineFailureKind>(kind));
    }

    [Then("{int} minutes were waited for the server")]
    public void ThenWaited(int minutes) =>
        _clock!.Waited.Should().BeCloseTo(TimeSpan.FromMinutes(minutes), TimeSpan.FromSeconds(2));

    [Given("the profile of the started engine has the extra arguments {}")]
    public void GivenExtraArguments(TextArg arguments) => _extraArgs = arguments.Value;

    [Then("the failure says {}")]
    public void ThenSays(TextArg text) => _host!.Status.Failure!.Message.Should().Contain(text.Value);

    [Then("the failure suggests {}")]
    public void ThenSuggests(TextArg suggestion) => _host!.Status.Failure!.Suggestion.Should().Be(suggestion.Value);

    [Given("a job is running")]
    public void GivenJob() => _jobRunning = true;

    [When("the engine is started")]
    [When("the engine is started again")]
    public async Task WhenStarted()
    {
        var host = Host(_clock ??= new SkippingTimeProvider());
        try { await host.StartAsync(Profile(), CancellationToken.None); }
        catch (InvalidOperationException ex) { _error = ex; }
    }

    [When("the engine is started twice at the same time")]
    public async Task WhenStartedTwice()
    {
        var time = new FakeTimeProvider(); // stands still, so the first start is still loading at the second
        var host = Host(time);
        var first = host.StartAsync(Profile(), CancellationToken.None);
        var second = host.StartAsync(Profile(), CancellationToken.None);
        try { await Pass(time, Task.WhenAll(first, second)); }
        catch (InvalidOperationException ex) { _error = ex; }
        _error.Should().BeNull();
    }

    [When("the engine is stopped while it loads")]
    public async Task WhenStoppedWhileLoading()
    {
        var time = new FakeTimeProvider();
        var host = Host(time);
        var start = host.StartAsync(Profile(), CancellationToken.None);
        await Pass(time, Task.WhenAll(host.StopAsync(CancellationToken.None), start));
    }

    [Given("the first server process exits late")]
    public void GivenExitsLate() => _launcher.FirstExitsLate = true;

    [When("the engine is stopped while a second start waits")]
    public async Task WhenStoppedWhileStartWaits()
    {
        var time = new FakeTimeProvider();
        var host = Host(time);
        var first = host.StartAsync(Profile(), CancellationToken.None);
        var second = host.StartAsync(Profile(), CancellationToken.None);
        await Pass(time, Task.WhenAll(host.StopAsync(CancellationToken.None), first, second));
    }

    [When("the engine is stopped and started again before the old server has exited")]
    public async Task WhenRestartedDuringStop()
    {
        var host = Host(_clock!);
        var stop = host.StopAsync(CancellationToken.None);
        var start = host.StartAsync(Profile(), CancellationToken.None);
        _launchesBeforeExit = _launcher.Launches;
        _stateBeforeExit = host.Status.State;
        _launcher.First!.Exit(-1);
        await Task.WhenAll(stop, start).WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Then("the number of servers launched before the old server had exited is {int}")]
    public void ThenLaunchesBeforeExit(int count) => _launchesBeforeExit.Should().Be(count);

    [Then("the engine was {} until the old server had exited")]
    public void ThenStateBeforeExit(TextArg state) => _stateBeforeExit.ToString().Should().Be(state.Value);

    [When("the engine is stopped while its server is being launched")]
    public async Task WhenStoppedWhileLaunching()
    {
        var host = Host(_clock ??= new SkippingTimeProvider());
        Task? stop = null;
        _launcher.DuringStart = () => stop = host.StopAsync(CancellationToken.None);
        var start = host.StartAsync(Profile(), CancellationToken.None);
        stop.Should().NotBeNull("the stop is asked inside the launch");
        await Task.WhenAll(start, stop!).WaitAsync(TimeSpan.FromSeconds(5));
    }

    [When("the engine is stopped while its server is being launched, and started again before the old server has exited")]
    public async Task WhenRestartedDuringLaunch()
    {
        var host = Host(_clock ??= new SkippingTimeProvider());
        Task? stop = null;
        _launcher.DuringStart = () => stop = host.StopAsync(CancellationToken.None);
        var first = host.StartAsync(Profile(), CancellationToken.None);
        stop.Should().NotBeNull("the stop is asked inside the launch");
        await first.WaitAsync(TimeSpan.FromSeconds(5));
        var second = host.StartAsync(Profile(), CancellationToken.None);
        _launchesBeforeExit = _launcher.Launches;
        _stateBeforeExit = host.Status.State;
        _launcher.First!.Exit(-1);
        await Task.WhenAll(stop!, second).WaitAsync(TimeSpan.FromSeconds(5));
    }

    /// <summary>Lets fake seconds pass until the work is done; fails instead of hanging.</summary>
    private static async Task Pass(FakeTimeProvider time, Task work)
    {
        for (int i = 0; i < 1000 && !work.IsCompleted; i++)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            await Task.WhenAny(work, Task.Delay(5));
        }
        work.IsCompleted.Should().BeTrue("the engine calls should have ended");
        await work;
    }

    [When("the profile's context size changes to {int}")]
    public void WhenContextChanges(int size) => _contextSize = size;

    [When("the profile's temperature changes to {double}")]
    public void WhenTemperatureChanges(double temperature) => _temperature = temperature;

    [Then("the number of launched servers is {int}")]
    public void ThenLaunches(int count) => _launcher.Launches.Should().Be(count);

    /// <summary>A new but equal record each time, as the profile store gives one.</summary>
    private ModelProfile Profile()
    {
        var model = temp.File("model.gguf");
        if (!File.Exists(model)) File.WriteAllText(model, "");
        return new ModelProfile("p", "P", new ModelRef(null, null, model),
            new ServerSettings(99, null, _contextSize, false, _extraArgs),
            new RequestSettings(_temperature, false, PromptStrategyKind.ChatTranslator), false);
    }

    /// <summary>One host per scenario; the first call decides its clock.</summary>
    private LlamaServerHost Host(TimeProvider time)
    {
        if (_host is not null) return _host;
        int asked = 0;
        _client = new HttpClient(new StubHttp(_ => _always is { } code
            // The limit only keeps a broken load time-out from polling for ever.
            ? ++asked < 2000 ? StubHttp.Text("", code) : throw new InvalidOperationException("The start never gave up.")
            : StubHttp.Text("", _health.Dequeue())));
        _host = new LlamaServerHost(_launcher, _client,
            new LlamaServerOptions(() => "llama-server.exe", () => temp.Path, () => 8080, temp.File("logs"),
                () => _jobRunning, _ => !_portTaken && !_launcher.HoldsPort),
            time);
        _host.StatusChanged += status => _states.Add(status.State);
        return _host;
    }

    [When("the server process exits")]
    public void WhenExits()
    {
        _launcher.Process!.Exit(1);
        SpinWait.SpinUntil(() => _host!.Status.State == EngineState.Failed, TimeSpan.FromSeconds(5));
    }

    [Then("the engine states were {}")]
    public void ThenStates(ListArg states)
    {
        _error.Should().BeNull();
        _states.Select(s => s.ToString()).Should().Equal(states.Items);
    }

    [Then("the start is refused and no process is launched")]
    public void ThenRefused()
    {
        _error.Should().BeOfType<InvalidOperationException>();
        _launcher.Process.Should().BeNull();
        _states.Should().BeEmpty();
    }

    [When("the engine is stopped")]
    public Task WhenStopped() => _host!.StopAsync(CancellationToken.None);

    [When("the server writes the line {}")]
    public void WhenWrites(TextArg line) => _launcher.Output!(line.Value!);

    [Then("the log view ends with {}")]
    public void ThenLogView(TextArg line) => _host!.RecentLog[^1].Should().Be(line.Value);

    [Then("the day's log file ends with {}")]
    public void ThenLogFile(TextArg line)
    {
        var file = Directory.GetFiles(temp.File("logs"), "llama-server-*.log").Should().ContainSingle().Which;
        // The fake clock of the host starts at 2000-01-01 UTC, so the day does not depend on the wall clock.
        Path.GetFileName(file).Should().Be("llama-server-20000101.log");
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); // still open for writing
        using var reader = new StreamReader(stream);
        reader.ReadToEnd().ReplaceLineEndings("\n").TrimEnd().Split('\n')[^1].Should().Be(line.Value);
    }

    [AfterScenario] // before the container deletes the temp folder, which holds the open log file
    public void StopHost()
    {
        _host?.Dispose();
        _client?.Dispose();
    }
}
