# Spec — BookTranslator app

Input: `001 App with UI.md`. Status: approved 2026-12-05. Updated 2026-12-06 with the Phase 4/5 follow-ups
(`review.md` F1-F12, `test-quality.md`; rule changes A1-A7 approved by the user).

## 1. Context & Goal

BookTranslator today is a console tool: it reads an EPUB or PDF, cuts it into ~800-word chunks, sends each
chunk to a local OpenAI-compatible LLM server (`llama-server` from llama.cpp), writes every translated chunk
to its own file (so a run can resume), and assembles the result into EPUB + Markdown. Setting up and
running the model is manual: install llama.cpp with `winget`, start `llama-server` in a second PowerShell
window with the right flags, watch Task Manager for VRAM, disable sleep by hand.

Goal: replace the console tool with a Windows desktop app that has a browser UI and that sets up, manages
and monitors the local AI as well as running translations.

- **Host:** one `BookTranslator.exe`. It runs Kestrel (the ASP.NET Core web server) bound to `127.0.0.1`,
  serves a Blazor Server UI, and shows a tray icon. Closing the browser tab does not stop anything; exiting
  from the tray icon does.
- **Setup:** the app downloads a pinned llama.cpp build and GGUF models into its own data folder, with
  progress, resume and checksum verification. Every step also shows the manual alternative (existing
  `llama-server` on `PATH`, an existing `.gguf` file).
- **Manage:** model profiles (model + server arguments + request parameters + prompt strategy). The app
  starts and stops `llama-server` as a child process and restarts it when the profile changes.
- **Monitor:** engine state, live server log, VRAM/GPU/RAM, job progress, token/s, ETA, end-of-run summary.
- **Translate:** projects (one per book), source preview, glossary editor, trial runs per profile, full
  runs (now or at a set time) with sleep blocked, chunk review/edit/re-translate, output rebuild.
- **Out of scope (v1):** CLI, installer, LAN access, job queue, Ollama engine, automatic GPU offload
  tuning, paragraph alignment in the review editor, history and charts, OCR.

Target platform: Windows 11 x64, .NET 10 (LTS). UI language: English. The reference machine has an
RTX 4070 Laptop GPU (8 GB VRAM, driver CUDA 13.3), 64 GB RAM.

## 2. Affected Files

Solution layout (all paths relative to the repository root `C:\Git\BookTranslator`):

| Path | Action |
|---|---|
| `BookTranslator.slnx` | create |
| `Directory.Build.props` | create: `Nullable`, `ImplicitUsings`, `TreatWarningsAsErrors`, `LangVersion` |
| `src/BookTranslator.Core/BookTranslator.Core.csproj` | create, `net10.0`, `UglyToad.PdfPig` (pinned version) |
| `src/BookTranslator.Core/Books/{Book,BookReader,Chunker,EpubWriter,MarkdownWriter,LanguageCodes}.cs` | move from root `Model.cs`, `BookReader.cs`, `Chunker.cs`, `EpubWriter.cs`; messages to English |
| `src/BookTranslator.Core/Projects/*.cs` | create: `TranslationProject`, `ProjectPaths`, `ProjectSlug`, `IProjectStore`, `FileProjectStore` |
| `src/BookTranslator.Core/Translation/*.cs` | create: `IPromptStrategy`, `ChatTranslatorPrompt` (from `Prompts.cs`), `ILlmClient`, `LlmClient` (from `LlmClient.cs`), `ResponseCleaner`, `RetryPolicy`, `ChunkStore`, `RunFingerprint`, `RunManifest`, `TranslationRun`, `RunScheduler` |
| `src/BookTranslator.Core/Engine/*.cs` | create: `ModelProfile`, `IProfileStore`, `BuiltInProfiles`, `ServerArguments`, `EngineStatus`, `ILlamaServerHost`, `LlamaServerHost`, `FailureDiagnosis`, `LlamaReleaseResolver`, `CudaVariantSelector`, `EngineInstaller` |
| `src/BookTranslator.Core/Downloads/*.cs` | create: `ResumableDownloader`, `HuggingFaceCatalog`, `ModelFileGroup` |
| `src/BookTranslator.Core/Monitoring/*.cs` | create: `ResourceSnapshot`, `IResourceProbe`, `NvidiaSmiParser` |
| `src/BookTranslator.Core/Platform/*.cs` | create: interfaces `ISleepBlocker`, `IProcessLauncher`, `IGpuQuery` |
| `src/BookTranslator.App/BookTranslator.App.csproj` | create, `net10.0-windows`, Web SDK, `UseWindowsForms` (tray icon only) |
| `src/BookTranslator.App/Program.cs` | create: host, single instance, DI, Kestrel on loopback |
| `src/BookTranslator.App/Hosting/{TrayIcon,SingleInstance,LocalOnlyMiddleware,AutoStart}.cs` | create |
| `src/BookTranslator.App/Platform/{WindowsSleepBlocker,JobObjectProcessLauncher,NvidiaSmiQuery}.cs` | create |
| `src/BookTranslator.App/Services/{JobService,EngineService,MonitorService}.cs` | create |
| `src/BookTranslator.App/Components/Pages/{Dashboard,Setup,Profiles,Projects,Project,Logs}.razor` | create (Project has tabs: Source, Glossary, Trial, Run, Review, Output) |
| `tests/BookTranslator.Specs/BookTranslator.Specs.csproj` | create, `net10.0`, Reqnroll.NUnit, NUnit, AwesomeAssertions, `Microsoft.Extensions.TimeProvider.Testing` |
| `tests/BookTranslator.Specs/Features/{Reading,Chunking,Translation,Run,Engine,Models,Output,Projects,Monitoring,Meta}.feature` | create |
| `tests/BookTranslator.Specs/Steps/*.cs`, `tests/BookTranslator.Specs/Catalog/*` | create (catalog from the `test-review` skill template) |
| `.doc/rules-overview.md` | generated |
| `.doc/archive/console-prototype/*` (the prototype, moved out of the root before the baseline commit) | `git mv` into Core or `git rm` (no CLI); the folder disappears. Rule: the repository root holds no source files |
| `README.md` | archive to `.doc/archive/README.hu.md`, then rewrite in English for the final app |
| `CLAUDE.md` | replace the `TBD`s: stack, projects, build/test commands, measured filter properties |
| `.gitignore` | update: `bin/`, `obj/`, `*.part`, test output |

Added during Phase 3 (not planned above):

- Core: `AtomicFile`, `Json`; `ChunkedBook`, `OutputBuilder`, `RunRestore`.
- App: `JobGate`, `ChangeNotifier`, `ProjectService`, `DebugLlmClient` / `SwitchingLlmClient`, `FileLogger`,
  `AppSettings` / `SettingsStore` / `AppPaths`, shared components (`LiveComponent` and panels).
- Several types share a file: `LlamaReleases.cs`, `Monitoring.cs`, `Prompting.cs`; `EngineStatus` lives in
  `LlamaServerHost.cs`.
- Danish is offered as a source language (user request).

Runtime data (not in the repository):

| Location | Content |
|---|---|
| `%LOCALAPPDATA%\BookTranslator\settings.json` | ports, active engine build, projects root, auto-start |
| `%LOCALAPPDATA%\BookTranslator\engine\<build>\` | extracted llama.cpp build, e.g. `engine\b12977\llama-server.exe` |
| `%LOCALAPPDATA%\BookTranslator\models\<repo>\<file>.gguf` | downloaded models (`.part` while downloading) |
| `%LOCALAPPDATA%\BookTranslator\profiles\<id>.json` | user profiles (built-in profiles live in code) |
| `%LOCALAPPDATA%\BookTranslator\logs\` | app log and `llama-server-<yyyyMMdd>.log` |
| `Documents\BookTranslator\<slug>\` | one project, see below |

Project folder (`Documents\BookTranslator\the-hobbit\`):

```
project.json            settings: title, source file, from/to, chunk words, pdf pages/chapter, profile id
source\The Hobbit.epub  copy of the uploaded book
glossary.txt            "Source = Target" per line
source.md               extracted text (the old --dry-run output)
chunks\0001_0001.txt    full-run translations, one file per chunk
trials\<profileId>\     trial-run translations, same naming
run.json                run manifest: fingerprint, started/finished, stats, chunk warnings
output\<name>.<lang>.epub, output\<name>.<lang>.md
archive\<yyyyMMdd-HHmmss>\   chunks moved here when a run is reset
```

## 3. Architecture & Data Flow

### 3.1 Projects and layering

- **`BookTranslator.Core`** holds all logic and has no Windows or UI dependency. Everything with a side
  effect the tests cannot control sits behind an interface: `ISleepBlocker`, `IProcessLauncher`,
  `IGpuQuery`, `ILlmClient`, `HttpMessageHandler` (for GitHub and Hugging Face), `TimeProvider` (clock and
  timers). File system access uses real temp folders in the tests.
- **`BookTranslator.App`** is the composition root: hosting, tray icon, Windows implementations of the
  platform interfaces, singleton services the Blazor pages bind to, and the Razor components. Pages hold
  no logic beyond binding and calling services (thin UI, so the untested part stays small).
- **`BookTranslator.Specs`** references Core only.

### 3.2 Host

- `Program.cs`:
  1. `SingleInstance`: a named mutex `Local\BookTranslator`. A second launch opens the browser at the
     running instance's URL and exits.
  2. Build the `WebApplication`: Kestrel on `http://127.0.0.1:<appPort>` (default 5170, from
     `settings.json`); `AllowedHosts` = `localhost;127.0.0.1`; `LocalOnlyMiddleware` rejects requests
     whose `Origin` header is present and not the app's own origin (protects the SignalR hub from other
     web pages open in the same browser).
  3. Register services (singletons unless noted), map Razor components with interactive server render mode.
  4. Start the tray icon on its own STA thread (`TrayIcon`, WinForms `NotifyIcon` + `ApplicationContext`).
     Menu: Open, Exit. Exit while a job is running asks for confirmation (native `MessageBox`), then
     cancels the job, stops the engine and calls `IHostApplicationLifetime.StopApplication()`.
  5. Open the default browser at startup (setting, default on).
- `AutoStart`: on/off writes or deletes `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\BookTranslator`.

### 3.3 Engine: install, models, process

```csharp
public sealed record ModelRef(string? Repo, string? File, string? LocalPath);   // Repo+File or LocalPath
public sealed record ServerSettings(int GpuLayers, int? CpuMoeLayers, int ContextSize, bool Jinja, string? ExtraArgs);
public sealed record RequestSettings(double Temperature, bool DisableThinking, PromptStrategyKind Prompt);
public sealed record ModelProfile(string Id, string Name, ModelRef Model, ServerSettings Server,
                                  RequestSettings Request, bool BuiltIn);

public enum EngineState { NotInstalled, Stopped, Starting, Loading, Ready, Stopping, Failed }
public sealed record EngineFailure(EngineFailureKind Kind, string Message, string? Suggestion);
public sealed record EngineStatus(EngineState State, string? ProfileId, EngineFailure? Failure);

public interface ILlamaServerHost
{
    EngineStatus Status { get; }
    event Action<EngineStatus>? StatusChanged;
    IReadOnlyList<string> RecentLog { get; }          // ring buffer, last 5000 lines
    bool IsReadyWith(ModelProfile profile);           // ready, same Id, Model and Server settings
    Task StartAsync(ModelProfile profile, CancellationToken ct);
    Task StopAsync(CancellationToken ct);
}
```

- **Built-in profiles** (verified against Hugging Face on 2026-12-05):

  | Id | Model | Size | Server | Request |
  |---|---|---|---|---|
  | `qwen36-35b-a3b-q6k` | `unsloth/Qwen3.6-35B-A3B-GGUF` / `Qwen3.6-35B-A3B-UD-Q6_K.gguf` | 29.3 GB | `-ngl 99 --n-cpu-moe 40 -c 16384 --jinja` | T 0.3, thinking off, `ChatTranslator` |

  Built-in profiles are read-only; "Clone" creates an editable user profile.
- **`ServerArguments.Build(profile, modelPath, port)`** returns the argument list: `-m <path> -ngl <n>`,
  `--n-cpu-moe <n>` only when set, `-c <n>`, `--jinja` when set, `--host 127.0.0.1 --port <port>`,
  then `ExtraArgs` split on whitespace (quoted parts kept). `--host` and `--port` in `ExtraArgs` are refused:
  the app owns the binding. `RefusedArgument(extraArgs)` names the first such argument: the Profiles page
  refuses to save it, and a start fails before the process with "Edit the profile."
- **`LlamaReleaseResolver`**: `GET /repos/ggml-org/llama.cpp/releases/latest` returns the latest stable
  release (e.g. `v1.1.1`), which carries one asset `nightly-tag.txt` naming the build (e.g. `b12977`).
  Then `GET /repos/ggml-org/llama.cpp/releases/tags/<build>` lists the binaries. Result:
  `EngineBuild(string Stable, string Build, IReadOnlyList<ReleaseAsset> Assets)`. Pinning to the stable
  release (not the newest nightly) keeps the app off builds that are hours old.
- **`CudaVariantSelector.Select(Version? driverCuda, IEnumerable<string> assetNames)`** picks
  `llama-<build>-bin-win-cuda-<v>-x64.zip` plus `cudart-llama-bin-win-cuda-<v>-x64.zip` with the highest
  `<v>` that is `<=` the driver's CUDA version; falls back to `llama-<build>-bin-win-cpu-x64.zip` when
  there is no NVIDIA driver or no matching CUDA asset. On the reference machine (driver 13.3, assets 12.4
  and 13.5) this is 12.4. The driver version comes from `nvidia-smi` (`IGpuQuery`).
- **`EngineInstaller`**: downloads both zips with `ResumableDownloader` (SHA-256 checked when the GitHub
  asset has a `digest`), extracts into `engine\<build>.tmp\`, renames to `engine\<build>\`, sets it active
  in `settings.json`. Keeps the previous build (rollback in the UI). Detects `llama-server.exe` on `PATH`
  and offers it as "use existing". Shows the equivalent manual commands.
- **`HuggingFaceCatalog.ListGgufAsync(repo)`**: `GET https://huggingface.co/api/models/<repo>/tree/main?recursive=true`.
  Returns `ModelFileGroup(string Name, IReadOnlyList<RemoteFile> Parts, long TotalSize)`; drops
  `mmproj-*` files; groups split files `<name>-00001-of-00002.gguf` into one entry. `RemoteFile` carries
  size and the LFS `oid` (SHA-256).
- **`ResumableDownloader.DownloadAsync(Uri url, string target, long? size, string? sha256,
  IProgress<DownloadProgress> progress, CancellationToken ct)`**: writes `target.part`, resumes with
  `Range: bytes=<partLength>-`, starts over when the server answers `200` instead of `206`, checks the
  final size, then the SHA-256 (with progress, a 29 GB hash takes about a minute), then renames to
  `target`. A mismatch deletes the `.part` file and throws.
- **`LlamaServerHost`**:
  1. `StartAsync`: refuse when a job is running or the port is taken (`PortInUse` without starting); a ready
     server with the same profile id, model and server settings is left alone (`IsReadyWith`; the name and the
     request settings do not count), a changed model or server setting restarts it; starts and stops are
     serialized, so two overlapping starts launch one server;
     resolve the model path; launch via `IProcessLauncher` (Windows: process assigned to a Job Object with
     `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`, so the server dies with the app); capture stdout/stderr into
     the ring buffer and the daily log file; state `Starting`.
  2. Poll `GET /health` every second: `503` → `Loading`, `200` → `Ready`; timeout 10 minutes.
  3. Process exit while not `Stopping` → `Failed` with `FailureDiagnosis.Diagnose(exitCode, logTail, profile)`.
  4. `StopAsync`: kill the process at once (a GUI parent cannot send Ctrl+Break to its console child, so
     there is nothing graceful to wait for), state `Stopped`. It does not wait for the start lock: it ends the
     starts asked before it and leaves a later one alone. A start asked after a stop waits for the old server to
     exit (it holds the port and the VRAM) and launches only after the old end has published its state.
  5. Profile switch = `StopAsync` + `StartAsync`, refused while a job is running.
- **`FailureDiagnosis`**: maps log patterns to `EngineFailureKind` (`OutOfMemory`, `PortInUse`,
  `ModelFileInvalid`, `Unknown`) and a suggestion, e.g. out of memory with `--n-cpu-moe 40` → "Raise
  `--n-cpu-moe` to 45".

### 3.4 Translation

```csharp
public sealed record TranslationRequest(string Source, string? PreviousTranslated,
                                        string From, string To, string? Glossary);
public sealed record ChatMessage(string Role, string Content);
public interface IPromptStrategy
{
    PromptStrategyKind Kind { get; }
    IReadOnlyList<ChatMessage> Build(TranslationRequest request);
}
public sealed record LlmResult(string Text, int CompletionTokens, double? TokensPerSecond);
public interface ILlmClient
{
    Task<bool> IsReadyAsync(CancellationToken ct);
    Task<LlmResult> ChatAsync(IReadOnlyList<ChatMessage> messages, RequestSettings settings, CancellationToken ct);
}
```

- **Prompt strategies.** `ChatTranslatorPrompt` is the current `Prompts.cs` (system + user message,
  Hungarian dialogue and tegezés/magázás rules when the target is Hungarian, glossary in the system
  message). There is one strategy; `IPromptStrategy` stays the place where another model family is added.
  **Change (2026-12-05, user decision):** the TranslateGemma profile and its prompt strategy were removed.
  Its chat template translates the whole user message, instructions included, and the user does not need it.
- **`LlmClient`**: the current class with `CancellationToken` everywhere, `IHttpClientFactory`, and
  `TokensPerSecond` read from llama-server's `timings.predicted_per_second` when present.
- **`ResponseCleaner`**: strips `<think>…</think>`, trims, splits into paragraphs on blank lines
  (the current `SplitParagraphs`). An empty result is an error (retried).
- **`RetryPolicy`**: 3 attempts, 10 s apart (`TimeProvider` delay); `OperationCanceledException` from
  the job's token is never retried.
- **`ChunkStore(string folder)`**: `Exists(id)`, `Read(id)`, `Write(id, text)` (write `<file>.tmp`, then
  `File.Move(..., overwrite: true)`), `CleanupTemp()` (deletes leftover `.tmp` files). `ChunkId` =
  `(chapter, index)` → `0001_0001.txt`.
- **`RunFingerprint`**: `record(string ModelFile, PromptStrategyKind Prompt, double Temperature,
  bool DisableThinking, string From, string To, int ChunkWords, int PdfPagesPerChapter, string GlossarySha256)`.
  GPU placement (`-ngl`, `--n-cpu-moe`) and context size are deliberately not part of it: they change
  speed, not the translation. `Diff(other)` returns the names of the changed fields.
- **`RunManifest`** (`run.json`): fingerprint, mode (`Full`), started/finished, completed chunk count,
  retries, average token/s, per-chunk warnings.
- **`TranslationRun.ExecuteAsync(RunPlan plan, IProgress<RunProgress> progress, CancellationToken ct)`**:
  1. Read the book, chunk it (`Chunker`), `ChunkStore.CleanupTemp()`.
  2. For each chunk in order: if it exists, read it (resume); else, if `plan.Limit` is reached, stop;
     else build the prompt (previous context = last two paragraphs of the previous chunk's translation,
     including chunks read from disk), call the LLM through `RetryPolicy`, check the paragraph count,
     write the chunk, report progress.
  3. Write `output\` (EPUB + Markdown) from all chunks present, update `run.json`, return `RunResult`.
  4. If every chunk already exists, no LLM call is made and the engine is not needed (output rebuild).
- **Trial run** = `TranslationRun` with `Limit = N` (default 3) into `trials\<profileId>\`; no fingerprint
  check; "Re-run" is `RunPlan.FromScratch`: the folder is cleared inside the job, and after an engine restart
  the re-run continues from what it already translated. The Trial tab shows source and each profile's trial
  side by side.
- **Settings drift**: before a full run starts or resumes, and before one chunk is translated again, the
  stored fingerprint is compared with the current one. On a difference the UI lists the changed fields and offers "Restore previous settings" or
  "Reset run" (moves `chunks\` and `run.json` into `archive\<timestamp>\`, never deletes).
- **`RunScheduler.NextStart(TimeOnly at, DateTimeOffset now, TimeZoneInfo? zone = null)`**: the next occurrence of `at` (today if
  still ahead, else tomorrow), local time.

### 3.5 App services (singletons)

- **`EngineService`**: owns `ILlamaServerHost`, `EngineInstaller`, model downloads; exposes state and
  progress events to the pages.
- **`JobService`** (`BackgroundService`): one active job. `Start(slug, at?)`,
  `StartTrial(slug, profileId, n)`, `RerunTrial(slug, profileId, n)`, `Retranslate(slug, chunkId)`,
  `Cancel()`, `CancelAndWaitAsync()`. Before a run: settings drift check, then it asks the engine to start
  the project's profile (a no-op when that exact profile is already `Ready`). It holds
  `ISleepBlocker.Block("Translating <title>")` from the moment the job is taken, also while it waits for
  its start time (a sleeping computer would never start). When an engine that had been `Ready` fails mid-run
  it restarts it once and continues; a failed first start is not repeated. At startup it finds projects
  whose `run.json` is unfinished and offers "Resume" on the dashboard.
- **`MonitorService`**: every 2 s takes a `ResourceSnapshot` (`IGpuQuery` → `nvidia-smi
  --query-gpu=memory.used,memory.total,utilization.gpu --format=csv,noheader,nounits`, parsed by
  `NvidiaSmiParser`; RAM via `GlobalMemoryStatusEx`) only while at least one browser circuit is connected
  or a job is running.
- Pages subscribe to service events and call `InvokeAsync(StateHasChanged)`; they unsubscribe in
  `Dispose` (otherwise every closed tab leaks a component).

### 3.6 UI pages

| Page | Content |
|---|---|
| Dashboard `/` | engine state + profile, Start/Stop, resources, active job (progress, token/s, ETA, Cancel), resume offers, last run summary |
| Setup `/setup` | wizard: 1 engine (install / use existing / manual commands), 2 model (download from profile / browse `.gguf`), 3 test (start + one-sentence test translation) |
| Profiles `/profiles` | list, clone, edit, delete (user profiles), "Download model" |
| Projects `/projects` | list, "New project" (upload EPUB/PDF) |
| Project `/projects/{slug}` | tabs Source (stats + extracted text), Glossary (editor), Trial, Run (start now / at HH:mm, drift prompt), Review (chunk list with warnings, source/translation editor, re-translate), Output (rebuild, download, open folder) |
| Logs `/logs` | live `llama-server` log with filter, app log |

### 3.7 SOLID notes

- Single responsibility: reading, chunking, prompting, calling, storing, scheduling and process control
  are separate classes; `Program.cs`'s 300-line script disappears.
- Open/closed: a new model family is a new `IPromptStrategy`; a new engine (Ollama, later) is a new
  `ILlamaServerHost`-like implementation behind `EngineService`.
- Dependency inversion: Core depends on the platform interfaces; App provides the Windows implementations.

## 4. Edge Cases & Risks

- **Cancellation.** Cancel aborts the HTTP request; the chunk is not written (atomic write), so resume
  repeats only that chunk. A `.tmp` left by a hard kill is removed by `CleanupTemp()`.
- **`SetThreadExecutionState` is thread-bound.** `ES_CONTINUOUS` stays in force only while the calling
  thread lives, and `async` code hops threads. `WindowsSleepBlocker` runs a dedicated thread that sets
  the state and waits for the dispose signal. Display sleep stays allowed (`ES_SYSTEM_REQUIRED` only).
- **Orphaned `llama-server`.** Without the Job Object a crashed app leaves a process holding ~8 GB VRAM
  and port 8080. With it, Windows kills the child. If the port is still taken at start, `PortInUse` is
  reported, not a silent second server.
- **Port collisions.** App port and engine port are settings; a taken app port at startup shows a native
  error box with the setting's path.
- **Large downloads.** 29 GB over an interrupted connection: resume via `Range`; disk space is checked
  before starting (size + 10 %); hash after download. Hugging Face may redirect to a CDN: follow
  redirects but keep the `Range` header.
- **CUDA build vs driver.** A CUDA build newer than the driver fails at load. The selector never picks a
  newer one; the setup page shows which variant and why.
- **llama.cpp release format changes.** The resolver depends on `nightly-tag.txt` and on asset names. If
  either is missing, setup reports "Cannot resolve llama.cpp build" and shows the manual alternative
  instead of guessing.
- **Model output drift.** The model may merge or split paragraphs. A paragraph-count mismatch is a
  warning on the chunk (shown in Review), not a failure.
- **Blazor circuit lifetime.** Long operations never run on the circuit; they run in singletons and the
  pages only observe. A closed tab must not cancel anything.
- **Concurrency.** `LlamaServerHost` serializes starts with a `SemaphoreSlim`; `JobService` runs one job at a
  time through a lock and a queue that holds at most that one job. Starting a second job, switching profile during a job, or stopping the engine during a job is refused
  with a message. Event handlers are invoked outside the lock.
- **Memory.** The log ring buffer is bounded (5000 lines); chunk texts are read per chunk, not held for
  the whole book except when building the output.
- **Security.** Loopback binding, host filtering and the origin check keep other machines and other web
  pages out. Uploads and downloads never use a path sent by the browser: uploaded files are stored under the
  project folder with a sanitized name, model files stay under the models folder. Explicit path settings
  (an existing `llama-server.exe`, a local `.gguf`) and a profile's extra arguments are trusted local input;
  `--host` and `--port` are refused there, so the server stays on the loopback address.
- **Robustness.** GitHub and Hugging Face API requests time out after 30 s (downloads have the stall watch
  instead). A response cut off at the length limit is an error. Log files older than 14 days are deleted at
  start. A project takes the name of the folder it was loaded from.
- **Encoding.** UTF-8 without BOM for chunks and output, UTF-8 for `source.md`; `InvariantGlobalization`
  stays off in App (culture for dates in the UI), all parsing in Core is culture-invariant.
- **Sleep blocked but lid closed.** Closing a laptop lid can still suspend depending on power settings;
  the Run tab shows a hint, the app does not change power settings.

## 5. Verification Strategy — Rules & Examples

Reqnroll scenarios under `Rule:` blocks in `tests/BookTranslator.Specs/Features`, NUnit runner,
AwesomeAssertions. Every rule below is new. HTTP is stubbed with an `HttpMessageHandler`, time with
`FakeTimeProvider`, the LLM with an `ILlmClient` fake, the process with an `IProcessLauncher` fake, files
in temp folders. App-only code (tray, Job Object, sleep blocker, `nvidia-smi` call, Razor pages) has no
scenarios; it is checked manually in Phase 4 against a checklist.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Reading.EpubParagraphs` | New (existing behaviour) | `<p>a</p><p>b</p>` → `a`, `b` · `<p>x<br/>y</p>` → `x y` · `<p>Tom &amp; Jerry</p>` → `Tom & Jerry` · `<style>p{}</style><p>a</p>` → `a` · `<p> </p>` → no paragraph | — | `Reading.feature` |
| `Reading.SpineOrder` | New (existing behaviour) | spine `c2, c1` → chapters in order `c2, c1` · itemref to a missing manifest item → skipped · href `text/ch%201.xhtml#p3` → file `text/ch 1.xhtml` | — | `Reading.feature` |
| `Reading.PdfParagraphs` | New (existing behaviour) | line `42` alone → dropped · `trans-` + `lation` → `translation` · short line ending with `.` then a capitalised line → two paragraphs · full-width line ending with `.` → same paragraph | — | `Reading.feature` |
| `Chunking.ParagraphBoundaries` | New (existing behaviour) | paragraphs of 300, 300, 300 words, max 800 → chunks `[300, 300]`, `[300]` · one 800-word paragraph → one chunk · empty chapter → no chunk | — | `Chunking.feature` |
| `Chunking.LongParagraph` | New (existing behaviour) | one paragraph of 4 sentences of 300 words, max 800 → chunks `[600], [600]`, split after a sentence end · one 900-word sentence without punctuation → one 900-word chunk | Q3 | `Chunking.feature` |
| `Translation.ResponseCleanup` | New | `<think>hmm</think>\n\nSzia.` → `Szia.` · `A\n\n\nB` → `A`, `B` · `"   "` → empty-response error · `finish_reason` `length` → cut-off error · `"A\r\n\r\nB"` → `A`, `B` · `"<think>hmm"` (never closed) → empty-response error | — | `Translation.feature` |
| `Translation.ParagraphCountCheck` | New | source 3 paragraphs, response 3 → no warning · response 2 → warning `"Paragraph count 2/3"` · response 4 → warning `"Paragraph count 4/3"` | Q4 | `Translation.feature` |
| `Translation.PreviousContext` | New (existing behaviour) | first chunk → no previous passage · second chunk after `A`, `B`, `C` → previous `B\n\nC` · chunk after one read from disk → its last two paragraphs · chunk 2 translated again → the end of chunk 1, and a new warning | — | `Translation.feature` |
| `Translation.PromptStrategy` | New | `ChatTranslator`, to `Hungarian` → system message contains the en dash dialogue rule · `ChatTranslator`, to `German` → no en dash rule · glossary `Hogwarts = Roxfort` → present in system message | — | `Translation.feature` |
| `Translation.Retry` | New | fail, fail, succeed → result, 2 retries, 20 s waited · fail ×3 → job error with the last message · cancelled during the call → no retry, cancelled | — | `Translation.feature` |
| `Run.Resume` | New | 5 chunks, files for 1–2 exist → LLM called for 3–5 only · a `.tmp` of the translated chunk 2 exists → deleted, 3–5 translated · all 5 exist → no LLM call, output written | — | `Run.feature` |
| `Run.TrialLimit` | New | 10 chunks, limit 3 → 3 files in `trials\<profile>\`, result "trial 3/10" · trial folder has 2, limit 3 → 1 LLM call · run again from scratch in a read-only trial folder → chunks 1–2 asked again · progress `0/3` … `3/3` · remaining time follows the words left | — | `Run.feature` |
| `Run.SettingsDrift` | New | glossary changed → drift `GlossarySha256` · temperature 0.3 → 0.5 → drift `Temperature` · `--n-cpu-moe` 40 → 30 → no drift · no `run.json` → no drift · reset → `chunks\` moved to `archive\<timestamp>\` · drifted run → refused before the first request · restore → the profile the run used · no matching profile → the restore says so | Q5 | `Run.feature` |
| `Run.ScheduledStart` | New | now 21:30, at 23:00 → today 23:00 · now 23:30, at 23:00 → tomorrow 23:00 · now 23:00, at 23:00 → today 23:00 (start now) · across the spring clock change (`Europe/Budapest`, 2027-03-27 23:30, at 23:00) → 2027-03-28 23:00 +02:00 | — | `Run.feature` |
| `Engine.ServerArguments` | New | built-in Qwen, model `C:\m\q.gguf`, port 8080 → `-m C:\m\q.gguf -ngl 99 --n-cpu-moe 40 -c 16384 --jinja --host 127.0.0.1 --port 8080` · `CpuMoeLayers` null → no `--n-cpu-moe` · extra `--flash-attn on` → appended · extra `--chat-template "a b"` → one argument `a b` · extra `--host 0.0.0.0` → refused | — | `Engine.feature` |
| `Engine.ReleaseResolution` | New | latest `v1.1.1` with `nightly-tag.txt` = `b12977` → build `b12977` · no `nightly-tag.txt` → "Cannot resolve llama.cpp build" · release request not answered → the resolution error after 30 s | — | `Engine.feature` |
| `Engine.CudaVariant` | New | driver 13.3, assets 12.4 + 13.5 → `cuda-12.4` · driver 13.5 → `cuda-13.5` · driver 12.2 → `cpu-x64` · no NVIDIA driver → `cpu-x64` · the chosen assets are the build zip and its `cudart` zip · no `cudart` zip for 13.5 → `cuda-12.4` | Q2 | `Engine.feature` |
| `Engine.ServerLog` | New (2026-12-06) | the server writes a line → in the log view and in the day's file · a line after the stop → written nowhere | — | `Engine.feature` |
| `Engine.HealthStates` | New | process started → `Starting` · `/health` 503 → `Loading` · 200 → `Ready` · process exits while `Ready` → `Failed` · start while a job runs → refused · second start, same profile → no restart · second start, changed model or server settings → restarted · temperature or name changed while ready → no restart · two starts at once → one server · port taken → `Failed` / `PortInUse`, no process · no `200` within 10 minutes → `Failed` · stop while loading → `Stopped` · stop while a second start waits → nothing more launched · start asked after a stop, old server holds the port until it exits → the start waits for the exit, then `Ready` · extra `--port 9000` → `Failed`, "Edit the profile.", no process | — | `Engine.feature` |
| `Engine.FailureDiagnosis` | New | log `cudaMalloc failed: out of memory`, `--n-cpu-moe 40` → `OutOfMemory`, suggest 45 · same, no `--n-cpu-moe`, `-c 16384` → suggest `-c 8192` · `couldn't bind HTTP server socket` → `PortInUse` · `failed to load model` → `ModelFileInvalid` | — | `Engine.feature` |
| `Models.CatalogListing` | New | tree with `Q6_K.gguf`, `mmproj-F16.gguf`, `README.md` → one entry `Q6_K` · `BF16-00001-of-00002.gguf` + `-00002-of-00002.gguf` → one entry, size = sum, 2 parts · each variant carries its size and checksum · a second page of the tree is read | — | `Models.feature` |
| `Models.ResumableDownload` | New | `.part` of 100 bytes, server 206 → request `Range: bytes=100-`, file complete · server 200 to a range request → restarted from 0 · final size 999 of 1000 → error, `.part` kept · SHA-256 mismatch → error, `.part` deleted · free space below remaining size + 10 % → refused, nothing requested · `.part` of 100 bytes, server `416` to the range request → restarted from 0, file complete | — | `Models.feature` |
| `Models.ModelLocation` | New (2026-12-06) | repo `a/b`, file `m.gguf` → `models\a\b\m.gguf` · file `..\..\x.gguf` → refused | — | `Models.feature` |
| `Output.Epub` | New (existing behaviour) | first zip entry `mimetype`, stored uncompressed · paragraph `A < B & C` → `<p>A &lt; B &amp; C</p>` · 3 chapters → 3 spine items and 3 nav entries | — | `Output.feature` |
| `Output.LanguageCode` | New | `Hungarian` → `hu` · `German` → `de` · `Klingon` → `und` | — | `Output.feature` |
| `Projects.Slug` | New | `The Hobbit.epub` → `the-hobbit` · `the-hobbit` exists → `the-hobbit-2` · `Ünnepi könyv!.pdf` → `unnepi-konyv` · `con.epub` → `con-book` · `!!!.epub` → `book` · a very long name is cut | — | `Projects.feature` |
| `Projects.Storage` | New (2026-12-06) | upload `../x/Book.epub` → `Book.epub` · `a:b.pdf` → `ab.pdf` · `book.txt` → refused · a project copied to `the-hobbit-2` loads as `the-hobbit-2` | — | `Projects.feature` |
| `Monitoring.NvidiaSmi` | New | `3120, 8188, 97` → used 3120 MB, total 8188 MB, util 97 % · empty output → no GPU · `[N/A], 8188, [N/A]` → used unknown, total 8188 · system culture `hu-HU` → the same reading | — | `Monitoring.feature` |

### Rule descriptions changed or added on 2026-12-06 (approved)

- `Engine.HealthStates`: "The engine is Starting, then Loading while the server says so, then Ready; a server
  that exits, does not get ready in time, finds its port taken or is given arguments the app refuses has
  Failed. A ready engine is restarted only when its model or server settings changed, starts do not overlap, and it is not
  started while a job runs. A stop ends the starts asked before it, not the ones asked after it."
- `Engine.ServerLog` (new): "The server's output goes to the log view and to one log file a day; a server that
  has ended writes nothing more."
- `Projects.Storage`: "A project lives in a folder named after its slug and keeps the uploaded book under a
  safe file name: no folder part, no invalid characters, only `.epub` or `.pdf`. A project loaded from a
  folder takes that folder's name."
- `Models.ModelLocation`: "A downloaded model lives under `models\<repo>\<file>`; a repository or file name
  that points outside the models folder is refused."
- `Translation.ResponseCleanup`, appended: "A response cut off at the length limit is an error too."
- `Models.ResumableDownload`, appended: "A download that does not fit on the disk with 10 % to spare is
  refused before it starts."

### Open questions

Decided 2026-12-05: all five recommendations accepted (Q1 send the glossary, later obsolete; Q2 CPU build, Q3 keep the
oversized chunk and mark it, Q4 warning only, Q5 archive).

- **Q1 — TranslateGemma and the glossary.** (Obsolete: the profile was removed on 2026-12-05.) The model was trained on plain translation; whether it
  respects an inline glossary is unknown. Recommendation: send it (rule above), and judge it in the first
  trial-run comparison. If it ignores names, the profile shows "glossary not supported" and the rule
  changes.
- **Q2 — No NVIDIA GPU.** CPU build or Vulkan build? Recommendation: CPU. It always works, and the
  reference machine has NVIDIA anyway; Vulkan can be added as a third variant later.
- **Q3 — A sentence longer than the chunk size.** Keep it as one oversized chunk, or hard-split at word
  boundaries? Recommendation: keep it (a mid-sentence cut damages the translation more than a long
  chunk), and mark it in Review.
- **Q4 — Paragraph count mismatch.** Warning only, or one automatic retry first? Recommendation:
  warning only. A retry doubles the cost of that chunk, and merging two short paragraphs is often a
  legitimate translation choice.
- **Q5 — Reset run.** Move to `archive\` (recommended, nothing is lost) or delete?

### Manual checks (Phase 4)

Tray icon open/exit (with and without a running job); second launch focuses the first; browser closed
during a run, run continues; app killed in Task Manager, `llama-server` disappears too; sleep does not
happen during a run (`powercfg /requests` lists the app); full setup on a clean `%LOCALAPPDATA%`;
a trial run with the built-in profile on a real EPUB.

## 6. Diagrams

### 6.1 Components

```plantuml
@startuml
left to right direction
actor User
package "BookTranslator.exe" {
  [Blazor pages] as Pages
  [TrayIcon] as Tray
  [JobService] as Job
  [EngineService] as Eng
  [MonitorService] as Mon
  package "BookTranslator.Core" {
    [TranslationRun] as Run
    [LlamaServerHost] as Host
    [EngineInstaller] as Inst
    [ResumableDownloader] as Dl
  }
}
node "llama-server.exe" as Llama
cloud "GitHub / Hugging Face" as Net
folder "Documents\\BookTranslator" as Projects
User --> Pages : browser, localhost
User --> Tray
Pages --> Job
Pages --> Eng
Pages --> Mon
Job --> Run
Run --> Llama : /v1/chat/completions
Run --> Projects
Eng --> Host
Eng --> Inst
Inst --> Dl
Dl --> Net
Host --> Llama : start, /health, log
@enduml
```

### 6.2 Core classes

```plantuml
@startuml
interface IPromptStrategy {
  +Kind : PromptStrategyKind
  +Build(request) : IReadOnlyList<ChatMessage>
}
class ChatTranslatorPrompt
IPromptStrategy <|.. ChatTranslatorPrompt

interface ILlmClient {
  +IsReadyAsync(ct) : Task<bool>
  +ChatAsync(messages, settings, ct) : Task<LlmResult>
}
class TranslationRun {
  +ExecuteAsync(plan, progress, ct) : Task<RunResult>
}
class ChunkStore
class RetryPolicy
class RunFingerprint {
  +Diff(other) : IReadOnlyList<string>
}
TranslationRun --> IPromptStrategy
TranslationRun --> ILlmClient
TranslationRun --> ChunkStore
TranslationRun --> RetryPolicy

interface ILlamaServerHost {
  +Status : EngineStatus
  +StartAsync(profile, ct) : Task
  +StopAsync(ct) : Task
  +IsReadyWith(profile) : bool
}
class LlamaServerHost
interface IProcessLauncher
class FailureDiagnosis
class ModelProfile
ILlamaServerHost <|.. LlamaServerHost
LlamaServerHost --> IProcessLauncher
LlamaServerHost --> FailureDiagnosis
LlamaServerHost ..> ModelProfile
@enduml
```

### 6.3 Full run flow

```plantuml
@startuml
start
:User clicks Start (now or at HH:mm);
:Block sleep;
if (Scheduled?) then (yes)
  :Wait until RunScheduler.NextStart;
endif
if (Fingerprint differs from run.json?) then (yes)
  :Show changed fields;
  :Restore settings or reset run;
  stop
endif
:Ask the host to start the project's profile;
note right: the host decides whether\nthe ready server fits
repeat
  if (Chunk file exists?) then (yes)
    :Read chunk (resume);
  else (no)
    :Build prompt with previous context;
    :Call LLM with RetryPolicy;
    :Check paragraph count;
    :Write chunk atomically;
  endif
  :Report progress;
repeat while (More chunks and not cancelled?) is (yes)
:Write EPUB + Markdown, update run.json;
:Release sleep block;
stop
@enduml
```
