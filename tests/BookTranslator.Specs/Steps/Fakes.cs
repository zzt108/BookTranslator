using BookTranslator.Core.Engine;
using BookTranslator.Core.Jobs;
using BookTranslator.Core.Monitoring;
using BookTranslator.Core.Platform;
using BookTranslator.Core.Translation;
using Microsoft.Extensions.Time.Testing;

namespace BookTranslator.Specs.Steps;

/// <summary>A clock whose timers fire at once: it advances to each requested delay and adds the delays up.</summary>
public sealed class SkippingTimeProvider : FakeTimeProvider
{
    public TimeSpan Waited { get; private set; }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        if (dueTime > TimeSpan.Zero)
        {
            Waited += dueTime;
            ThreadPool.QueueUserWorkItem(_ => Advance(dueTime));
        }
        return timer;
    }
}

/// <summary>Records its calls; answers with the queued behaviours, then with "T&lt;call number&gt;".</summary>
public sealed class FakeLlmClient : ILlmClient
{
    public List<IReadOnlyList<ChatMessage>> Calls { get; } = [];
    /// <summary>The <c>maxTokens</c> of each call, in the order of <see cref="Calls"/>.</summary>
    public List<int?> Limits { get; } = [];
    public Queue<Func<LlmResult>> Behaviours { get; } = new();
    public Action? OnEveryCall { get; set; }

    /// <summary>The answer once the queue is empty.</summary>
    public Func<IReadOnlyList<ChatMessage>, LlmResult>? Default { get; set; }

    public Task<bool> IsReadyAsync(CancellationToken ct) => Task.FromResult(true);

    /// <summary>Answers a numbered-lines request line by line: <c>[n] hu text</c>.</summary>
    public static LlmResult Numbered(IReadOnlyList<ChatMessage> messages) => new(string.Join('\n',
        messages[^1].Content.Split('\n').Skip(1).Select(line => line.Insert(line.IndexOf(' ') + 1, "hu "))), 10, 5);

    public Task<LlmResult> ChatAsync(IReadOnlyList<ChatMessage> messages, RequestSettings settings, int? maxTokens,
                                     CancellationToken ct)
    {
        Calls.Add(messages);
        Limits.Add(maxTokens);
        OnEveryCall?.Invoke();
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(Behaviours.Count > 0
            ? Behaviours.Dequeue()()
            : Default?.Invoke(messages) ?? new LlmResult($"T{Calls.Count}", 10, 5));
    }
}

/// <summary>Records the folders it was given and moves them into a folder of its own, as the Recycle Bin would.</summary>
public sealed class RecordingFolderRecycler(string binFolder) : IFolderRecycler
{
    public List<string> Recycled { get; } = [];

    public void Recycle(string folder)
    {
        Recycled.Add(folder);
        Directory.CreateDirectory(binFolder);
        Directory.Move(folder, Path.Combine(binFolder, Path.GetFileName(folder)));
    }
}

/// <summary>The profiles of a scenario, held in memory.</summary>
public sealed class FakeProfileStore(Func<IEnumerable<ModelProfile>> profiles) : IProfileStore
{
    public IReadOnlyList<ModelProfile> All() => [.. profiles()];

    public ModelProfile? Get(string id) => profiles().FirstOrDefault(p => p.Id == id);

    public void Save(ModelProfile profile) => throw new NotSupportedException();

    public void Delete(string id) => throw new NotSupportedException();

    public ModelProfile Clone(string id) => throw new NotSupportedException();
}

/// <summary>The jobs of a scenario: busy with the projects the scenario names, and a record of the forgotten ones.</summary>
public sealed class FakeProjectJobs : IProjectJobs
{
    public HashSet<string> Busy { get; } = [];

    public List<string> Forgotten { get; } = [];

    public bool IsBusyWith(string slug) => Busy.Contains(slug);

    public void Forget(string slug) => Forgotten.Add(slug);
}

/// <summary>
/// An engine that starts at once for the scenario's profile, or fails to start, and that can be made to fail. The
/// scenarios count its starts.
/// </summary>
public sealed class FakeLlamaServerHost : ILlamaServerHost
{
    public EngineStatus Status { get; private set; } = new(EngineState.Stopped, null, null);

    public event Action<EngineStatus>? StatusChanged;

    public IReadOnlyList<string> RecentLog => [];

    public int Starts { get; private set; }

    /// <summary>When set, every start ends in this failure instead of a ready engine.</summary>
    public EngineFailure? StartFailure { get; set; }

    /// <summary>When set, the first start waits until it is cancelled, as a slow model load does.</summary>
    public bool HoldFirstStart { get; set; }

    public bool IsReadyWith(ModelProfile profile) => Status is { State: EngineState.Ready } && Status.ProfileId == profile.Id;

    public Task StartAsync(ModelProfile profile, CancellationToken ct)
    {
        if (IsReadyWith(profile)) return Task.CompletedTask;
        Starts++;
        // never completes: it only ends in the cancellation of its token
        if (HoldFirstStart && Starts == 1) return Task.Delay(Timeout.Infinite, ct);
        Set(StartFailure is null
            ? new EngineStatus(EngineState.Ready, profile.Id, null)
            : new EngineStatus(EngineState.Failed, profile.Id, StartFailure));
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken ct)
    {
        Set(new EngineStatus(EngineState.Stopped, null, null));
        return Task.CompletedTask;
    }

    public void Set(EngineStatus status)
    {
        Status = status;
        StatusChanged?.Invoke(status);
    }
}

/// <summary>A sleep blocker that blocks nothing.</summary>
public sealed class NoSleepBlocker : ISleepBlocker
{
    public IDisposable Block(string reason) => new Nothing();

    private sealed class Nothing : IDisposable
    {
        public void Dispose() { }
    }
}

/// <summary>A machine without an NVIDIA GPU.</summary>
public sealed class FakeGpuQuery : IGpuQuery
{
    public Task<GpuSnapshot?> SnapshotAsync(CancellationToken ct) => Task.FromResult<GpuSnapshot?>(null);

    public Task<Version?> DriverCudaVersionAsync(CancellationToken ct) => Task.FromResult<Version?>(null);
}

/// <summary>The installed builds of a scenario, held in memory.</summary>
public sealed class FakeEngineSelection : IEngineSelection
{
    public string? ActiveBuild { get; private set; }

    public string? PreviousBuild { get; private set; }

    public string? ExternalServerPath { get; private set; }

    public void SetBuilds(string? active, string? previous) => (ActiveBuild, PreviousBuild) = (active, previous);

    public void SetExternalServer(string? path) => ExternalServerPath = path;
}
