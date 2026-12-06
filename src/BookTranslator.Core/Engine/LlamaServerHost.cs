using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using BookTranslator.Core.Platform;

namespace BookTranslator.Core.Engine;

public enum EngineState { NotInstalled, Stopped, Starting, Loading, Ready, Stopping, Failed }

public sealed record EngineStatus(EngineState State, string? ProfileId, EngineFailure? Failure);

public interface ILlamaServerHost
{
    EngineStatus Status { get; }
    event Action<EngineStatus>? StatusChanged;

    /// <summary>The last lines of the server output.</summary>
    IReadOnlyList<string> RecentLog { get; }

    /// <summary>
    /// True when the ready server was started for this profile with the same model and server settings. The name
    /// and the request settings do not count: they do not change the running server.
    /// </summary>
    bool IsReadyWith(ModelProfile profile);

    /// <summary>
    /// Returns when the server is ready or has failed (see <see cref="Status"/>).
    /// A running server of another profile, model or server settings is stopped first.
    /// </summary>
    Task StartAsync(ModelProfile profile, CancellationToken ct);

    Task StopAsync(CancellationToken ct);
}

public sealed record LlamaServerOptions(
    Func<string?> ServerPath, Func<string> ModelsRoot, Func<int> Port, string LogFolder, Func<bool> IsJobRunning,
    Func<int, bool>? IsPortFree = null);

public sealed class LlamaServerHost(
    IProcessLauncher launcher, HttpClient health, LlamaServerOptions options, TimeProvider time)
    : ILlamaServerHost, IDisposable
{
    public const int LogCapacity = 5000;
    private const int DiagnosisLines = 50;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan LoadTimeout = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan HealthTimeout = TimeSpan.FromSeconds(5);

    private sealed class Session(ModelProfile profile)
    {
        public ModelProfile Profile { get; } = profile;
        public IRunningProcess? Process { get; set; }
        /// <summary>Completed when launcher.Start has returned or thrown; null when no process was started.</summary>
        public TaskCompletionSource<IRunningProcess?> Launched { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Queue<string> Tail { get; } = new();
        public bool Ended { get; set; } // guarded by _logLock
    }

    private readonly Lock _state = new();
    private readonly Lock _logLock = new();
    /// <summary>Held over a whole start (stop, launch, wait) and over a stop.</summary>
    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    private int _stopRequests; // guarded by _state: a stop also cancels the starts that came before it
    private readonly Queue<string> _log = new();
    private StreamWriter? _logFile;
    private string? _logFileName;
    private Session? _session;
    private Task _ending = Task.CompletedTask; // guarded by _state: the end of the last ended server
    private EngineStatus _status = new(EngineState.Stopped, null, null);

    public EngineStatus Status
    {
        get { lock (_state) return _status; }
    }

    public event Action<EngineStatus>? StatusChanged;

    public IReadOnlyList<string> RecentLog
    {
        get { lock (_logLock) return _log.ToArray(); }
    }

    public async Task StartAsync(ModelProfile profile, CancellationToken ct)
    {
        Refuse("started or switched");
        int stopsBefore;
        lock (_state) stopsBefore = _stopRequests;

        await _lifecycle.WaitAsync(ct);
        try
        {
            Refuse("started or switched"); // a job may have begun while this call waited
            if (IsReadyWith(profile)) return;
            await StopCoreAsync();
            // A stop from outside may still be waiting for its process, which holds the port and the VRAM.
            Task ending;
            lock (_state) ending = _ending;
            await ending.WaitAsync(ct);
            ct.ThrowIfCancellationRequested();

            if (Launch(profile, stopsBefore) is not { } session) return;
            try
            {
                await WaitUntilReadyAsync(session, ct);
            }
            catch (OperationCanceledException)
            {
                await StopCoreAsync();
                throw;
            }
        }
        finally
        {
            _lifecycle.Release();
        }
    }

    public async Task StopAsync(CancellationToken ct)
    {
        Refuse("stopped");
        lock (_state) _stopRequests++;
        // Without the semaphore: a start that is still loading holds it for minutes, and killing its server is
        // what ends it. A start still waiting for it gives up in Launch; a later start is not touched.
        await StopCoreAsync();
    }

    public void Dispose()
    {
        Session? session;
        lock (_state)
        {
            session = _session;
            _session = null;
        }
        session?.Process?.Kill();
        session?.Process?.Dispose();
        if (session is not null) CloseLog(session);
    }

    /// <summary><see cref="LlamaServerOptions.IsJobRunning"/> is false for the calls of the job itself.</summary>
    private void Refuse(string action)
    {
        if (options.IsJobRunning())
            throw new InvalidOperationException($"The engine cannot be {action} while a job is running.");
    }

    public bool IsReadyWith(ModelProfile profile)
    {
        lock (_state)
            return _status.State == EngineState.Ready && _session?.Profile is { } running
                && running.Id == profile.Id && running.Model == profile.Model && running.Server == profile.Server;
    }

    private Session? Launch(ModelProfile profile, int stopsBefore)
    {
        var server = options.ServerPath();
        if (server is null)
        {
            Publish(new EngineStatus(EngineState.NotInstalled, profile.Id,
                new EngineFailure(EngineFailureKind.Unknown, "llama-server is not installed.", "Open Setup.")));
            return null;
        }

        string model;
        try
        {
            model = ModelPaths.Resolve(profile.Model, options.ModelsRoot());
        }
        catch (InvalidOperationException ex)
        {
            return Fail(profile, new EngineFailure(EngineFailureKind.ModelFileInvalid, ex.Message, "Edit the profile."));
        }
        if (!File.Exists(model))
            return Fail(profile, new EngineFailure(EngineFailureKind.ModelFileInvalid,
                $"The model file does not exist: {model}", "Download the model."));

        if (ServerArguments.RefusedArgument(profile.Server.ExtraArgs) is { } refused)
            return Fail(profile, new EngineFailure(EngineFailureKind.Unknown, ServerArguments.Refusal(refused), "Edit the profile."));

        int port = options.Port();
        if (!(options.IsPortFree ?? IsPortFree)(port)) return Fail(profile, FailureDiagnosis.PortTaken());

        var session = new Session(profile);
        EngineStatus status;
        lock (_state)
        {
            if (_stopRequests != stopsBefore) return null; // stopped since this start was asked for
            if (_session is not null) throw new InvalidOperationException("The engine is already starting.");
            _session = session;
            status = _status = new EngineStatus(EngineState.Starting, profile.Id, null);
        }

        try
        {
            StatusChanged?.Invoke(status);
            try
            {
                var arguments = ServerArguments.Build(profile, model, port);
                Log(session, $"> {server} {string.Join(' ', arguments)}");
                session.Process = launcher.Start(server, arguments, line => Log(session, line));
            }
            catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                var message = $"llama-server did not start: {ex.Message}";
                bool current;
                lock (_state) // one step: a stop between the check and the clear would publish Failed after Stopping
                {
                    current = _session == session;
                    if (current) _session = null;
                }
                if (!current)
                {
                    // A stop won while the server was being launched: EndAsync publishes Stopped and closes the log.
                    Log(session, message);
                    return null;
                }
                CloseLog(session);
                return Fail(profile, new EngineFailure(EngineFailureKind.Unknown, message, null));
            }

            // A stop in the gap has ended the session; EndAsync, waiting for Launched, kills this process.
            if (!IsCurrent(session)) return null;
            session.Process.Exited.ContinueWith(task => OnExited(session, task), TaskScheduler.Default);
            return session;
        }
        finally
        {
            session.Launched.TrySetResult(session.Process);
        }
    }

    private async Task WaitUntilReadyAsync(Session session, CancellationToken ct)
    {
        var url = new Uri($"http://127.0.0.1:{options.Port().ToString(CultureInfo.InvariantCulture)}/health");
        var started = time.GetTimestamp();
        while (true)
        {
            var code = await HealthAsync(url, ct);
            if (code == HttpStatusCode.OK)
            {
                Transition(session, EngineState.Ready);
                return;
            }
            if (code == HttpStatusCode.ServiceUnavailable) Transition(session, EngineState.Loading);
            if (!IsCurrent(session)) return; // stopped or exited meanwhile

            if (time.GetElapsedTime(started) > LoadTimeout)
            {
                await EndAsync(session, new EngineStatus(EngineState.Failed, session.Profile.Id,
                    new EngineFailure(EngineFailureKind.Unknown, "The model did not load within 10 minutes.", "Check the log.")));
                return;
            }
            await Task.Delay(PollInterval, time, ct);
            if (!IsCurrent(session)) return;
        }
    }

    private async Task<HttpStatusCode?> HealthAsync(Uri url, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(HealthTimeout);
        try
        {
            using var response = await health.GetAsync(url, timeout.Token);
            return response.StatusCode;
        }
        catch (HttpRequestException) { return null; } // not listening yet
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null; }
    }

    private async Task StopCoreAsync()
    {
        Session? session;
        EngineStatus stopping;
        // One step: published after another stop had ended the session, "Stopping" would stay for ever.
        lock (_state)
        {
            session = _session;
            if (session is null) return;
            stopping = _status = new EngineStatus(EngineState.Stopping, session.Profile.Id, null);
        }
        StatusChanged?.Invoke(stopping);
        await EndAsync(session, new EngineStatus(EngineState.Stopped, null, null));
    }

    /// <summary>
    /// A GUI process cannot send Ctrl+Break to its console child, so there is nothing graceful to wait for:
    /// the server is killed.
    /// </summary>
    private async Task EndAsync(Session session, EngineStatus final)
    {
        // Completed after the final status is out, so a waiting start publishes after it.
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_state)
        {
            if (_session != session) return;
            _session = null;
            _ending = ended.Task;
        }
        try
        {
            // A start may still be inside launcher.Start: its process is killed here, not by the start.
            if (await session.Launched.Task is { } process)
            {
                process.Kill();
                await Task.WhenAny(process.Exited, Task.Delay(TimeSpan.FromSeconds(10)));
                process.Dispose();
            }
            CloseLog(session);
            Publish(final); // no newer session yet: every start waits for _ending before it launches
        }
        finally
        {
            ended.SetResult();
        }
    }

    private void OnExited(Session session, Task<int> exit)
    {
        EngineStatus status;
        lock (_state)
        {
            if (_session != session) return; // stopped on purpose
            _session = null;
            string[] tail;
            lock (_logLock) tail = session.Tail.ToArray();
            int? code = exit.IsCompletedSuccessfully ? exit.Result : null;
            status = _status = new EngineStatus(EngineState.Failed, session.Profile.Id,
                FailureDiagnosis.Diagnose(code, tail, session.Profile));
        }
        session.Process?.Dispose();
        CloseLog(session);
        StatusChanged?.Invoke(status);
    }

    private bool IsCurrent(Session session)
    {
        lock (_state) return _session == session;
    }

    private void Transition(Session session, EngineState state)
    {
        EngineStatus status;
        lock (_state)
        {
            if (_session != session || _status.State == state) return;
            status = _status = new EngineStatus(state, session.Profile.Id, null);
        }
        StatusChanged?.Invoke(status);
    }

    private Session? Fail(ModelProfile profile, EngineFailure failure)
    {
        Publish(new EngineStatus(EngineState.Failed, profile.Id, failure));
        return null;
    }

    private void Publish(EngineStatus status)
    {
        lock (_state) _status = status;
        StatusChanged?.Invoke(status);
    }

    private void Log(Session session, string line)
    {
        lock (_logLock)
        {
            if (session.Ended) return; // a late line must not reopen the file
            _log.Enqueue(line);
            while (_log.Count > LogCapacity) _log.Dequeue();
            session.Tail.Enqueue(line);
            while (session.Tail.Count > DiagnosisLines) session.Tail.Dequeue();
            try
            {
                var name = $"llama-server-{time.GetLocalNow().ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log";
                if (name != _logFileName)
                {
                    _logFile?.Dispose();
                    Directory.CreateDirectory(options.LogFolder);
                    var stream = new FileStream(Path.Combine(options.LogFolder, name),
                        FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                    _logFile = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                    _logFileName = name;
                }
                _logFile!.WriteLine(line);
            }
            catch (IOException) { } // a full disk must not take the engine down
        }
    }

    private void CloseLog(Session session)
    {
        lock (_logLock)
        {
            session.Ended = true;
            _logFile?.Dispose();
            _logFile = null;
            _logFileName = null;
        }
    }

    private static bool IsPortFree(int port) =>
        IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().All(endpoint => endpoint.Port != port);
}
