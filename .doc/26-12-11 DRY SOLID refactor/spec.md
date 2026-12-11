# Spec — App service logic to Core (DRY SOLID refactor, part 1)

## 1. Context & Goal

`tests/BookTranslator.Specs` references only `BookTranslator.Core`. The three App services that hold real logic
(`JobService`, `ProjectService`, `EngineService`) are therefore untested, and step definitions rebuild their glue by hand
(`DriftSteps` composes drift and restore like `JobService`; `ProjectSteps` copies the `ProjectService.UploadAsync`
flow). A refactor of that code has no safety net.

Goal: the logic of the three services moves to Core, where the specs reach it; the App keeps only hosting (a
`BackgroundService` that drives the job loop, DI wiring, settings file, tray, Blazor). The specs call the real services
instead of copies, and the behaviour that had no test gets scenarios. This follows the project rule "Core holds all
logic, no Windows or UI dependency".

Behaviour stays the same, with one visible exception: the "project not found" refusal gets one wording,
`Project not found: {slug}` (today `JobService` says `There is no project {slug}.`).

Scope (assumed, to be confirmed at the approval stop):
- **In:** the move of the three services and their helpers; the DRY items the move touches anyway: S1 (run settings out
  of `JobService` into `RunSettings`), D4 (output notes logging), D7 (shared `SyncProgress<T>`, one `EnsureIdle`, one
  "not found" guard per store).
- **Out, parked for part 2 (own feature folder):** D1 (manifest warning update), D2 (output folder helper), D3
  (`SourceFormats` catalog), D5 (`NumberedLines.TryParse`), D6 + S2 (`ProgressMeter`, `ExecuteAsync` split), S3–S7.

## 2. Affected Files

Core — new:
- `src/BookTranslator.Core/Jobs/JobService.cs` — moved from App; no longer a `BackgroundService` (see §3). Holds
  `JobKind`, `JobPhase`, `JobState`, `QueueSnapshot`, `JobOutcome`, `JobOptions`.
- `src/BookTranslator.Core/Jobs/JobGate.cs` — moved from App, unchanged.
- `src/BookTranslator.Core/Jobs/IProjectJobs.cs` — `IsBusyWith`, `Forget`, plus the `EnsureIdle` extension.
- `src/BookTranslator.Core/Translation/RunSettings.cs` — `Drift`, `Restore`, `Reset` (out of `JobService`).
- `src/BookTranslator.Core/Projects/ProjectService.cs` — moved from App with its records (`SourceInfo`, `SourceKind`,
  `ReviewItem`, `TrialColumn`, `TrialView`, `UploadResult`, `Created`, `Duplicate`, `CheckedLines`).
- `src/BookTranslator.Core/Projects/StoreGuards.cs` — `IProjectStore.Existing(slug)`, `IProfileStore.Existing(id)`.
- `src/BookTranslator.Core/Engine/EngineService.cs` — moved from App with `Activity`, `EnginePlan`.
- `src/BookTranslator.Core/ChangeNotifier.cs`, `src/BookTranslator.Core/Plural.cs`,
  `src/BookTranslator.Core/SyncProgress.cs`, `src/BookTranslator.Core/Translation/OutputLog.cs`.

Core — modified:
- `src/BookTranslator.Core/BookTranslator.Core.csproj` — explicit `Microsoft.Extensions.Logging.Abstractions`
  (already there transitively through `Microsoft.Extensions.Http`).

App — removed (moved): `Services/JobService.cs`, `Services/JobGate.cs`, `Services/ProjectService.cs`,
`Services/EngineService.cs`, `Services/ChangeNotifier.cs`, `Services/Plural.cs`.

App — new: `src/BookTranslator.App/Services/JobWorker.cs` (`BackgroundService` that runs `JobService.RunAsync`).

App — modified (namespaces and wiring only):
- `src/BookTranslator.App/Program.cs` — registrations, `JobOptions`, `JobWorker`, `EngineService` arguments.
- `src/BookTranslator.App/Components/_Imports.razor` — `@using BookTranslator.Core.Jobs`, `@using BookTranslator.Core`.
- `src/BookTranslator.App/Components/Shared/LiveComponent.cs`, `src/BookTranslator.App/Hosting/TrayTooltip.cs`,
  `src/BookTranslator.App/Services/MonitorService.cs`, `src/BookTranslator.App/Services/DebugLlmClient.cs` — usings.
- Razor files that use the moved types (compile-driven; no markup change expected): `Pages/Dashboard`, `Logs`,
  `Profiles`, `Project`, `Projects`, `Setup`; `ProjectTabs/GlossaryTab`, `OutputTab`, `ReviewTab`, `RunTab`,
  `SourceTab`, `TrialTab`; `Shared/ActivityPanel`, `EngineStatusLine`, `JobPanel`, `QueuePanel`, `SystemPanel`.

Tests:
- `tests/BookTranslator.Specs/Steps/DriftSteps.cs` — calls `RunSettings` instead of composing it.
- `tests/BookTranslator.Specs/Steps/ProjectSteps.cs` — the upload steps call `ProjectService.UploadAsync`.
- `tests/BookTranslator.Specs/Steps/Fakes.cs` — `FakeLlamaServerHost`, `NoSleepBlocker`, `FakeProjectJobs`,
  `FakeGpuQuery`.
- `tests/BookTranslator.Specs/Steps/JobSteps.cs` (new), `ProjectServiceSteps.cs` (new), `EngineServiceSteps.cs` (new).
- `tests/BookTranslator.Specs/Features/Jobs.feature` (new), `Projects.feature`, `Engine.feature`.
- `.doc/rules-overview.md` — regenerated.

## 3. Architecture & Data Flow

**Core `JobService`** keeps today's public members and its lock design. Changes:
- Not a `BackgroundService`: the loop that was `ExecuteAsync` becomes `public Task RunAsync(CancellationToken)`. The App's
  `JobWorker : BackgroundService` only calls it. The tests run the same loop on a background task.
- Engine: depends on `ILlamaServerHost` (Core) instead of `EngineService`; it used only `IsReadyWith`, `StartAsync` and
  `Status`, which the host has.
- Settings and paths: `JobOptions(string QueueJson, string RejectedFolder, Func<UserLanguages> Languages, Func<bool>
  FakeModel)` instead of `SettingsStore` and `AppPaths` (both stay App).
- `Drift`, `RestoreSettings`, `ResetRun` delegate to `RunSettings`; `JobService` adds only the busy check.
- Implements `IProjectJobs`.

**`RunSettings(IProjectStore projects, IProfileStore profiles)`**:
- `IReadOnlyList<string> Drift(string slug)` — today's `JobService.Drift`, including the shortcut "no run → []".
- `IReadOnlyList<string> Restore(string slug)` — today's `RestoreSettings` without the busy check.
- `void Reset(string slug, DateTimeOffset now)`.

**`IProjectJobs`** (ISP, Interface Segregation Principle: `ProjectService` needs two members, not the whole job
service): `bool IsBusyWith(string slug)`, `void Forget(string slug)`; extension
`EnsureIdle(this IProjectJobs, string slug)` throws `InvalidOperationException("A job is running for this project.")`,
the single place of that message.

**Core `ProjectService(IProjectStore, IProfileStore, IProjectJobs, ILogger<ProjectService>)`** — moved as it is;
`EnsureIdle` via the extension, "not found" via `store.Existing(slug)`, output notes via `OutputLog`.

**Core `EngineService`** — moved; `AppPaths` is replaced by `Func<string> modelsRoot`, and `TimeProvider` is injected
(today `Run` reads `TimeProvider.System`; the default registration passes `TimeProvider.System`, so nothing changes).

**Helpers:**
- `ChangeNotifier`, `Plural` — moved unchanged.
- `SyncProgress<T>(Action<T>) : IProgress<T>` — replaces the private `Report` classes of `JobService` and `EngineService`
  (reports in order, on the caller's thread).
- `OutputLog.Write(ILogger, string slug, OutputFiles?)` — the two warnings that `JobService.RunAsync` and
  `ProjectService.LogNotes` both write today, same text.
- `StoreGuards`: `IProjectStore.Existing(slug)` → `Project not found: {slug}`; `IProfileStore.Existing(id)` →
  `There is no profile {id}.`. `FileProjectStore` drops its private `Existing` and calls the extension on itself.
  `EngineService.StartInBackground` uses the profile guard too.

**SOLID notes:**
- SRP (Single Responsibility Principle): run settings leave `JobService`; the App keeps only hosting.
- DIP (Dependency Inversion Principle): `JobService` depends on `ILlamaServerHost` and `JobOptions`, not on App classes.
- Logging in Core: `ILogger` is an abstraction with no Windows or UI part; it does not break the Core rule.

**What does not move:** `AppPaths`, `SettingsStore`, `AppSettings` (App configuration), `MonitorService` and
`CircuitCounter` (Blazor hosting), `TrayIcon`, `TrayTooltip`, platform implementations, `DebugLlmClient`.

## 4. Edge Cases & Risks

- **Moved code must not change.** Every move is a cut and paste plus namespace; logic edits are limited to the
  listed delegations. Each step builds and runs the whole suite.
- **Threading in job tests.** `RunAsync` runs on a background task; steps wait for an observable state
  (`LastOutcome`, `Current.Phase`, queue entry state) with a timeout (10 s) and no fixed sleeps. Requests that must be
  "in progress" are held by `FakeLlmClient` hooks (as the `Queue.Yield` steps do). Every scenario cancels the loop and
  awaits it in an `[AfterScenario]` hook, so no loop outlives its temp folder.
- **Time.** `JobService` and `EngineService` take `TimeProvider`; the steps use `FakeTimeProvider`. A start-time
  scenario must not wait for real 15 s naps: it advances the fake clock and wakes the loop.
- **Culture.** `ExitQuestion` formats `{at.LocalDateTime:ddd HH:mm}` with the current culture and the local zone. The
  scenario sets `en-US` and builds the expected text from the same local time, so it passes in any time zone.
- **Dispose order.** `EngineService` unsubscribes from `ILlamaServerHost.StatusChanged`; the fake host must support
  subscribe and unsubscribe.
- **DI.** `JobService` was registered once and resolved as hosted service; now `JobService` is a singleton and
  `JobWorker` a hosted service that gets it. `MonitorService`, `TrayTooltip` and the pages keep resolving the singleton.
- **The App is not built by `dotnet test`** (see memory note): every task runs `dotnet build BookTranslator.slnx` too.
- **Git history.** Moving files loses `git blame` continuity unless the move is a pure rename in its own commit; the
  plan keeps each move as one commit-sized task (commits only when the user asks).

## 5. Verification Strategy — Rules & Examples

The existing scenarios are the safety net for the moved code; they stay green after every task. `Run.SettingsDrift`
and `Projects.Duplicate` keep their wording; only their steps change (they call `RunSettings` and
`ProjectService.UploadAsync`). New rules cover what had no test.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Jobs.Settle` | New | full run succeeds → entry done · run fails "boom" → entry failed "boom", next book starts · Pause while translating → entry waiting at the head, queue paused · Pause while the output is written (run succeeds) → entry done, queue paused · Remove while running → entry gone, next book starts · app exits during the run → entry waiting, queue paused | — | `Jobs.feature` |
| `Jobs.StepAside` | New | full run of 3 chunks, trial of 1 chunk asked during request 2 → trial runs, then the full run translates chunk 3 and is done · a second trial while one waits → refused "A trial, retranslation or repair is already running." · a trial while the app exits → refused "The app is exiting." · Stop during a trial → outcome "Stopped.", the queue goes on | — | `Jobs.feature` |
| `Jobs.Refusals` | New | add to queue with a changed glossary → refused, names `glossary` · retranslate with a changed glossary → refused · restore settings while the project's job runs → "A job is running for this project." · reset run while it runs → same · trial with profile "nope" → "There is no profile nope." · retranslate in project "gone" → "Project not found: gone" | — | `Jobs.feature` |
| `Jobs.EngineRestart` | New | engine fails during request 2 → engine started twice, job done, 3 chunks · fails again after the restart → job failed · engine never gets ready → job failed "The engine did not start. …", started once | — | `Jobs.feature` |
| `Jobs.ExitQuestion` | New | a job runs → "A translation job is running. Stop it and exit?" · a trial waits → same · start time ahead with a waiting book → "The queue waits to start at Mon 14:00. Exit anyway?" · start time with no waiting book → `(null)` · nothing → `(null)` | — | `Jobs.feature` |
| `Projects.BusyRefusal` | New | save settings while a job runs for the project → "A job is running for this project." · save glossary → same · rebuild output → same · delete → same · accept a suspect line → accepted · save settings of another project → saved | — | `Projects.feature` |
| `Projects.SettingsLimits` | New | chunk words 49 → "A chunk needs at least 50 words." · 50 → saved · PDF pages per chapter 0 → "A chapter needs at least 1 page." · 1 → saved | — | `Projects.feature` |
| `Engine.Activity` | New | a download while another runs → "Another download or install is running." · install while the engine is ready → "Stop the engine before installing." · switch builds while ready → "Stop the engine before switching builds." · start in background while a job runs → "The engine cannot be started or switched while a job is running." · test translation with a stopped engine → "Start the engine first." · download cancelled → message "Cancelled. Starting it again resumes the download." | — | `Engine.feature` |

Proposed rule descriptions (the user approves the wording):

```gherkin
Rule: Jobs.Settle
  When a full run ends, its queue entry follows how it ended: done when it succeeded, failed with its message when it failed, waiting at the head with the queue paused when it was paused or the app exited, and gone when it was removed; the queue then goes on with the next book unless it is paused.

Rule: Jobs.StepAside
  A trial, a retranslation or a repair is not queued: a running full run steps aside for it and continues afterwards. Only one of them runs or waits at a time, none starts while the app exits, and stopping one does not stop the queue.

Rule: Jobs.Refusals
  A full run, a retranslation or a repair with changed settings is refused at the button; a project's run settings are not restored or reset while its job runs; a missing project or profile is refused with its name.

Rule: Jobs.EngineRestart
  An engine that fails in the middle of a job is restarted once and the run continues from its chunk files; a second failure fails the job, and an engine that never got ready is not started again.

Rule: Jobs.ExitQuestion
  An exit asks first while a job runs or waits, or while the queue waits for its start time with a waiting book; otherwise it asks nothing.

Rule: Projects.BusyRefusal
  While a job runs for a project, the project, its settings, glossary, supporting sources, translations, metadata and output cannot be changed; accepting or undoing a suspect line still works, and other projects are not affected.

Rule: Projects.SettingsLimits
  A chunk has at least 50 words and a PDF chapter at least 1 page.

Rule: Engine.Activity
  One engine install or model download runs at a time; the engine is not installed or switched while it runs and not started while a job runs; a test translation needs a ready engine; a cancelled download says that starting it again resumes it.
```

Test commands: `dotnet build BookTranslator.slnx`; `dotnet test BookTranslator.slnx`; per feature
`dotnet test tests/BookTranslator.Specs --filter "Description=Jobs"` (check that the count is not 0).

## 6. Diagrams

Components after the move:

```plantuml
@startuml
package "App (hosting only)" {
  [JobWorker] as Worker
  [Program / DI] as DI
  [Razor pages] as Pages
  [SettingsStore + AppPaths] as Settings
}
package "Core" {
  [JobService] as Jobs
  [RunSettings] as RunSettings
  [ProjectService] as Projects
  [EngineService] as Engine
  [ILlamaServerHost] as Host
  [TranslationRun] as Run
}
package "Specs" {
  [Job / Project / Engine steps] as Steps
  [DriftSteps] as Drift
}
Worker --> Jobs : RunAsync(ct)
DI --> Settings
DI ..> Jobs : JobOptions
Pages --> Jobs
Pages --> Projects
Pages --> Engine
Jobs --> RunSettings
Jobs --> Host
Jobs --> Run
Projects --> Jobs : IProjectJobs
Engine --> Host
Steps --> Jobs
Steps --> Projects
Steps --> Engine
Drift --> RunSettings
@enduml
```

A job scenario (`Jobs.StepAside`) as the steps drive it:

```plantuml
@startuml
participant "JobSteps" as Steps
participant "JobService" as Jobs
participant "TranslationRun" as Run
participant "FakeLlmClient" as Llm
Steps -> Jobs : RunAsync(ct) on a background task
Steps -> Jobs : AddToQueue(book)
Jobs -> Run : ExecuteAsync(full run)
Run -> Llm : request 1
Run -> Llm : request 2 (held)
Steps -> Jobs : StartTrial(book, profile, 1)
Jobs -> Jobs : yield the full run
Steps -> Llm : release request 2
Run --> Jobs : RunYieldedException
Jobs -> Run : ExecuteAsync(trial)
Run --> Jobs : trial done
Jobs -> Run : ExecuteAsync(full run, resumes)
Run -> Llm : request for chunk 3
Run --> Jobs : done
Steps -> Jobs : wait for LastOutcome (10 s timeout)
@enduml
```
