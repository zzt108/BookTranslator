using BookTranslator.App.Components;
using BookTranslator.App.Hosting;
using BookTranslator.App.Platform;
using BookTranslator.App.Services;
using BookTranslator.Core;
using BookTranslator.Core.Downloads;
using BookTranslator.Core.Engine;
using BookTranslator.Core.Jobs;
using BookTranslator.Core.Monitoring;
using BookTranslator.Core.Platform;
using BookTranslator.Core.Projects;
using BookTranslator.Core.Translation;
using BookTranslator.Core.Versioning;
using Microsoft.AspNetCore.Components.Server.Circuits;

var paths = new AppPaths();
var settings = new SettingsStore(paths);

using var instance = SingleInstance.TryAcquire();
if (instance is null)
{
    Shell.Open(settings.Url); // the running instance does the work
    return;
}

LogCleanup.Prune(paths.Logs, DateTime.Now);
RejectedAnswerFile.Prune(paths.RejectedAnswers, DateTime.Now);

// After the single-instance check: a second instance must never clear the running one's pending books.
new FileProjectStore(() => settings.ProjectsRoot, new ShellFolderRecycler()).ClearReceived();

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory, // "start with Windows" runs with another working directory
});
builder.WebHost.UseStaticWebAssets();
builder.WebHost.UseUrls(settings.Url);
builder.Configuration["AllowedHosts"] = "localhost;127.0.0.1";
builder.Logging.AddProvider(new FileLoggerProvider(paths.Logs));
builder.Logging.AddFilter("System.Net.Http", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);

var services = builder.Services;
services.AddRazorComponents().AddInteractiveServerComponents();
services.AddHttpClient(LlmClient.HttpClientName);

var version = AppVersion.FromAssembly(typeof(App).Assembly);
if (version is not null) services.AddSingleton(version);

services.AddSingleton(TimeProvider.System);
services.AddSingleton(paths);
services.AddSingleton(settings);
services.AddSingleton<IEngineSelection>(settings);
services.AddSingleton<JobGate>();
services.AddSingleton<CircuitCounter>();
services.AddSingleton<CircuitHandler>(sp => sp.GetRequiredService<CircuitCounter>());

services.AddSingleton<ISleepBlocker, WindowsSleepBlocker>();
services.AddSingleton<IProcessLauncher, JobObjectProcessLauncher>();
services.AddSingleton<IGpuQuery, NvidiaSmiQuery>();
services.AddSingleton<IResourceProbe, WindowsResourceProbe>();

services.AddSingleton<IFolderRecycler, ShellFolderRecycler>();
services.AddSingleton<IProjectStore>(sp => new FileProjectStore(
    () => settings.ProjectsRoot, sp.GetRequiredService<IFolderRecycler>(), sp.GetRequiredService<TimeProvider>()));
services.AddSingleton<IProfileStore>(_ => new JsonProfileStore(paths.Profiles));
services.AddSingleton<ILlmClient>(sp => new SwitchingLlmClient(
    new LlmClient(sp.GetRequiredService<IHttpClientFactory>(),
        () => new Uri($"http://127.0.0.1:{settings.Current.EnginePort}/")),
    new DebugLlmClient(), settings));
services.AddSingleton<RetryPolicy>();
services.AddSingleton<TranslationRun>();

// Downloads run for hours: no overall timeout, the downloader watches for a stalled stream itself.
var web = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
web.DefaultRequestHeaders.UserAgent.ParseAdd("BookTranslator");
services.AddSingleton(_ => new ResumableDownloader(web));
services.AddSingleton(_ => new HuggingFaceCatalog(web));
services.AddSingleton(_ => new LlamaReleaseResolver(web));
services.AddSingleton(sp => new EngineInstaller(
    sp.GetRequiredService<ResumableDownloader>(), settings, paths.Engine));
services.AddSingleton<ILlamaServerHost>(sp =>
{
    var gate = sp.GetRequiredService<JobGate>();
    var installer = sp.GetRequiredService<EngineInstaller>();
    return new LlamaServerHost(
        sp.GetRequiredService<IProcessLauncher>(),
        new HttpClient(),
        new LlamaServerOptions(installer.ActiveServerPath, () => paths.Models, () => settings.Current.EnginePort,
            paths.Logs, () => gate.BlocksCaller),
        TimeProvider.System);
});

services.AddSingleton(new EngineOptions(() => paths.Models));
services.AddSingleton<EngineService>();
services.AddSingleton(sp => new JobOptions(paths.QueueJson, paths.RejectedAnswers,
    () => settings.Current.Languages, () => settings.Current.FakeModel));
services.AddSingleton<RunSettings>();
services.AddSingleton<JobRunner>();
services.AddSingleton<JobService>();
services.AddSingleton<IProjectJobs>(sp => sp.GetRequiredService<JobService>());
services.AddHostedService<JobWorker>();
services.AddSingleton<MonitorService>();
services.AddHostedService(sp => sp.GetRequiredService<MonitorService>());
services.AddSingleton<ProjectService>();

var app = builder.Build();
app.UseMiddleware<LocalOnlyMiddleware>(settings.Current.AppPort);
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.MapGet("/projects/{slug}/output/{file}", (string slug, string file, ProjectService projects) =>
{
    // The name is matched against the folder's content, never used as a path.
    var match = projects.Get(slug) is null ? null : projects.OutputFiles(slug).FirstOrDefault(f => f.Name == file);
    return match is null ? Results.NotFound() : Results.File(match.FullName, "application/octet-stream", match.Name);
});

// EngineService subscribes to the engine host in its constructor; it must exist before the job loop (JobWorker) starts.
var engineService = app.Services.GetRequiredService<EngineService>();

try
{
    await app.StartAsync();
}
catch (IOException ex)
{
    app.Logger.LogError(ex, "The app could not start.");
    TrayIcon.ShowError($"The app port {settings.Current.AppPort} is in use.\n\nChange \"appPort\" in {settings.FilePath}.");
    return;
}

var jobs = app.Services.GetRequiredService<JobService>();
var engine = app.Services.GetRequiredService<ILlamaServerHost>();
using (var tooltip = new TrayTooltip(jobs, engineService,
           app.Services.GetRequiredService<TimeProvider>(), version?.ShortText))
using (new TrayIcon(settings.Url, tooltip, () => jobs.ExitQuestion, async () =>
       {
           await jobs.CancelAndWaitAsync();
           await engine.StopAsync(CancellationToken.None);
           app.Lifetime.StopApplication();
       }, app.Logger))
{
    if (settings.Current.OpenBrowser) Shell.Open(settings.Url);
    await app.WaitForShutdownAsync();
}
await app.DisposeAsync();
