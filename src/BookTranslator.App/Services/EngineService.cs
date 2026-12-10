using BookTranslator.App.Hosting;
using BookTranslator.Core.Downloads;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Platform;
using BookTranslator.Core.Translation;

namespace BookTranslator.App.Services;

/// <summary>A long operation of the setup: an engine install or a model download.</summary>
public sealed record Activity(string Title, bool Running, DownloadProgress? Progress, string? Message, bool Failed);

public sealed record EnginePlan(EngineBuild Build, CudaSelection Cuda, string ManualCommands);

/// <summary>The engine process, its installation and the model files. The pages observe; nothing runs on them.</summary>
public sealed class EngineService : IDisposable
{
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(500);

    private readonly ILlamaServerHost _host;
    private readonly EngineInstaller _installer;
    private readonly LlamaReleaseResolver _resolver;
    private readonly HuggingFaceCatalog _catalog;
    private readonly ResumableDownloader _downloader;
    private readonly IGpuQuery _gpu;
    private readonly IProfileStore _profiles;
    private readonly ILlmClient _llm;
    private readonly AppPaths _paths;
    private readonly JobGate _gate;
    private readonly ILogger<EngineService> _logger;
    private readonly SemaphoreSlim _activityLock = new(1, 1);
    private CancellationTokenSource? _activityCancel;

    public EngineService(ILlamaServerHost host, EngineInstaller installer, LlamaReleaseResolver resolver,
        HuggingFaceCatalog catalog, ResumableDownloader downloader, IGpuQuery gpu, IProfileStore profiles,
        ILlmClient llm, AppPaths paths, JobGate gate, ILogger<EngineService> logger)
    {
        (_host, _installer, _resolver, _catalog, _downloader) = (host, installer, resolver, catalog, downloader);
        (_gpu, _profiles, _llm, _paths, _gate, _logger) = (gpu, profiles, llm, paths, gate, logger);
        Changes = new ChangeNotifier("engine", logger);
        _host.StatusChanged += OnStatus;
    }

    public ChangeNotifier Changes { get; }
    public EngineStatus Status => _host.Status;
    public IReadOnlyList<string> Log => _host.RecentLog;
    public Activity? Activity { get; private set; }
    public string? ServerPath => _installer.ActiveServerPath();
    public string? ServerOnPath => EngineInstaller.FindOnPath(Environment.GetEnvironmentVariable("PATH"));

    public bool IsRunning => Status.State is EngineState.Starting or EngineState.Loading or EngineState.Ready;

    public bool IsReadyWith(ModelProfile profile) => _host.IsReadyWith(profile);

    public string ModelPath(ModelProfile profile) => ModelPaths.Resolve(profile.Model, _paths.Models);

    public bool HasModel(ModelProfile profile)
    {
        try { return File.Exists(ModelPath(profile)); }
        catch (InvalidOperationException) { return false; }
    }

    public Task StartAsync(ModelProfile profile, CancellationToken ct) => _host.StartAsync(profile, ct);

    public Task StopAsync() => _host.StopAsync(CancellationToken.None);

    /// <summary>Starts without making the caller wait; the outcome shows in <see cref="Status"/>.</summary>
    public void StartInBackground(string profileId)
    {
        var profile = _profiles.Get(profileId) ?? throw new InvalidOperationException($"There is no profile {profileId}.");
        if (_gate.BlocksCaller) throw new InvalidOperationException("The engine cannot be started or switched while a job is running.");
        _ = Task.Run(async () =>
        {
            try { await _host.StartAsync(profile, CancellationToken.None); }
            catch (Exception ex) { _logger.LogError(ex, "The engine did not start."); }
        });
    }

    public async Task<EnginePlan> PlanInstallAsync(CancellationToken ct)
    {
        var build = await _resolver.ResolveAsync(ct);
        var cuda = CudaVariantSelector.Select(await _gpu.DriverCudaVersionAsync(ct), build.Assets.Select(a => a.Name));
        return new EnginePlan(build, cuda, _installer.ManualCommands(build, cuda));
    }

    public void Install(EnginePlan plan)
    {
        if (IsRunning) throw new InvalidOperationException("Stop the engine before installing.");
        Run($"Installing llama.cpp {plan.Build.Build} ({plan.Cuda.Variant})",
            (progress, ct) => _installer.InstallAsync(plan.Build, plan.Cuda, progress, ct));
    }

    public void Rollback()
    {
        if (IsRunning) throw new InvalidOperationException("Stop the engine before switching builds.");
        _installer.Rollback();
        Changes.Notify();
    }

    public void Changed() => Changes.Notify();

    public Task<IReadOnlyList<ModelFileGroup>> ListModelsAsync(string repo, CancellationToken ct) =>
        _catalog.ListGgufAsync(repo, ct);

    public void DownloadModel(ModelProfile profile)
    {
        if (profile.Model is not { Repo: { } repo, File: { } file })
            throw new InvalidOperationException("This profile uses a local file; there is nothing to download.");
        Run($"Downloading {file}", async (progress, ct) =>
        {
            var group = (await _catalog.ListGgufAsync(repo, ct)).FirstOrDefault(g => g.Parts.Any(p => p.Path == file))
                        ?? throw new DownloadException($"{repo} has no file {file}.");
            foreach (var part in group.Parts)
            {
                var target = ModelPaths.Resolve(profile.Model with { File = part.Path }, _paths.Models);
                await _downloader.DownloadAsync(part.Url, target, part.Size, part.Sha256, progress, ct);
            }
        });
    }

    public void CancelActivity()
    {
        try { _activityCancel?.Cancel(); }
        catch (ObjectDisposedException) { } // it has just finished
    }

    /// <summary>One sentence through the running engine.</summary>
    public async Task<string> TestTranslationAsync(string to, CancellationToken ct)
    {
        var profile = Status is { State: EngineState.Ready, ProfileId: { } id } ? _profiles.Get(id) : null;
        if (profile is null) throw new InvalidOperationException("Start the engine first.");
        const string sentence = "The weather was fine, so we walked to the old harbour.";
        var messages = PromptStrategies.For(profile.Request.Prompt)
            .Build(new TranslationRequest(sentence, null, "English", to, null));
        var result = await _llm.ChatAsync(messages, profile.Request, OutputLimit.For(sentence, profile.Request), ct);
        return string.Join(" ", ResponseCleaner.Clean(result.Text));
    }

    public void Dispose()
    {
        _host.StatusChanged -= OnStatus;
        CancelActivity();
    }

    private void OnStatus(EngineStatus status)
    {
        if (status.Failure is { } failure)
            _logger.LogError("Engine {State}: {Message} {Suggestion}", status.State, failure.Message, failure.Suggestion);
        else
            _logger.LogInformation("Engine {State} ({Profile})", status.State, status.ProfileId);
        Changes.Notify();
    }

    private void Run(string title, Func<IProgress<DownloadProgress>, CancellationToken, Task> work)
    {
        if (!_activityLock.Wait(0)) throw new InvalidOperationException("Another download or install is running.");
        var cancel = _activityCancel = new CancellationTokenSource();
        Activity = new Activity(title, true, null, null, false);
        Changes.Notify();
        _ = Task.Run(async () =>
        {
            long last = 0;
            var progress = new Report(p =>
            {
                Activity = new Activity(title, true, p, null, false);
                if (TimeProvider.System.GetElapsedTime(last) < ProgressInterval) return;
                last = TimeProvider.System.GetTimestamp();
                Changes.Notify();
            });
            try
            {
                await work(progress, cancel.Token);
                Activity = new Activity(title, false, null, "Done.", false);
            }
            catch (OperationCanceledException)
            {
                Activity = new Activity(title, false, null, "Cancelled. Starting it again resumes the download.", false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "{Title} failed.", title);
                Activity = new Activity(title, false, null, ex.Message, true);
            }
            finally
            {
                cancel.Dispose();
                _activityLock.Release();
                Changes.Notify();
            }
        });
    }

    /// <summary>Unlike <see cref="Progress{T}"/> it does not post to the circuit that started the work.</summary>
    private sealed class Report(Action<DownloadProgress> report) : IProgress<DownloadProgress>
    {
        void IProgress<DownloadProgress>.Report(DownloadProgress value) => report(value);
    }
}
