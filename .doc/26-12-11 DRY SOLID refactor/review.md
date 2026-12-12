# Review — App service logic to Core (DRY SOLID refactor, part 1)

Phase 4 QA review, 2026-12-12. Compared: working tree of `feature/app-logic-to-core` (nothing committed beyond the
docs commit `6cb7ac8`) against `main`, with `spec.md` and `todo.md`.

## 1. Summary & verdict

The three services (`JobService`, `ProjectService`, `EngineService`) and their helpers are in Core, the App keeps only
hosting (`JobWorker`, DI, tray, Blazor). The moves are faithful: the diff of each moved file is namespaces, usings,
the listed delegations (`RunSettings`, `StoreGuards`, `OutputLog`, `SyncProgress<T>`, `IProjectJobs.EnsureIdle`) and
the constructor changes from §3. No logic edit beyond the spec was found. The step definitions now call the real
services; the eight new rules have scenarios.

- `dotnet build BookTranslator.slnx`: succeeded, 0 warnings, 0 errors.
- `dotnet test BookTranslator.slnx`: 948 passed, 0 failed.
- `dotnet test tests/BookTranslator.Specs --filter "Description=Jobs"`: 24 passed, 5 runs in a row, no flake.
- `.doc/rules-overview.md`: current (124 ✅, 1 ◐), `Meta` green.

> **Round 2 (2026-12-12, after follow-up tasks 19–28): see §6.** Verdict there: ready for commit and merge; two nits.

**Verdict: ready for commit and merge.** One low-severity behaviour change (F1: `EngineService` is now created after
the host has started, so the first engine status lines can go unlogged) is worth a one-line fix; the rest are test
traceability items and nits.

## 2. Spec compliance checklist

| Spec item | Status | Note |
|---|---|---|
| §2 Core: `JobService`, `JobGate`, `IProjectJobs`, `RunSettings`, `ProjectService`, `StoreGuards`, `EngineService`, `ChangeNotifier`, `Plural`, `SyncProgress`, `OutputLog` | ✅ | All present at the listed paths. |
| §2 Core csproj: explicit `Microsoft.Extensions.Logging.Abstractions` | ✅ | 10.0.15, same as `Microsoft.Extensions.Http`. |
| §2 App: six files removed, `JobWorker` added | ✅ | `src/BookTranslator.App/Services` holds `DebugLlmClient`, `JobWorker`, `MonitorService`. |
| §2 App: `DebugLlmClient` usings, Razor files | ✅ (no change needed) | The global `@using`s in `_Imports.razor` were enough; no Razor or `DebugLlmClient` edit. |
| §3 `JobService.RunAsync` instead of `BackgroundService.ExecuteAsync` | ✅ | `JobWorker.ExecuteAsync` only calls it. |
| §3 `JobService` on `ILlamaServerHost` | ✅ | `EngineService.IsReadyWith/StartAsync/Status` were pure pass-throughs to the host (checked on `main`), so behaviour is the same. |
| §3 `JobOptions` instead of `SettingsStore` / `AppPaths` | ✅ | `Languages` and `FakeModel` are read per job (`Func<>`), as `_settings.Current` was. |
| §3 `Drift` / `RestoreSettings` / `ResetRun` delegate to `RunSettings`, busy check stays | ✅ | `Drift` now reads the profile once instead of twice; same result. |
| §3 `IProjectJobs` + `EnsureIdle`, message in one place | ✅ | `grep` finds "A job is running for this project." once in `src`. |
| §3 `ProjectService(IProjectStore, IProfileStore, IProjectJobs, ILogger)` | ✅ | |
| §3 `EngineService`: `Func<string> modelsRoot`, injected `TimeProvider` | ✅ | `Program.cs` passes `() => paths.Models` and the registered `TimeProvider.System`. |
| §3 `StoreGuards`, `FileProjectStore` uses the extension | ✅ | Also `ProjectMetadata`. "There is no project" is gone from `src`. One other wording left: F4. |
| §3 `OutputLog.Write` | ✅ | Same text as both old copies. |
| §4 DI: `JobService` singleton, `JobWorker` hosted, `IProjectJobs` → same instance | ✅ | Side effect on `EngineService` creation time: F1. |
| §4 Job tests: background loop, 10 s waits, no sleeps, stopped in `[AfterScenario]` | ✅ | `JobSteps.StopTheLoop` releases the held request, cancels, awaits the loop and the exit task. |
| §4 Time: steps use `FakeTimeProvider` | ◐ | `JobSteps` does; `EngineServiceSteps` uses `TimeProvider.System`. No `Engine.Activity` example depends on time, so harmless (F9). |
| §4 Culture of `ExitQuestion` | ✅ | `InEnglish` pins `en-US`; the expected text is built from the same local time. |
| §5 Rules `Jobs.*`, `Projects.BusyRefusal`, `Projects.SettingsLimits`, `Engine.Activity` | ✅ | All examples of the §5 table have a scenario. `Projects.BusyRefusal` wording claims more than its examples: F2. |
| §5 `Run.SettingsDrift`, `Projects.Duplicate` call the real code | ✅ | `DriftSteps` → `RunSettings`, `ProjectSteps` → `ProjectService.UploadAsync / CreateAnyway / Discard`. |
| todo 18 manual check | ◐ | Engine start/stop and the tray exit question were not checked by hand (F8). |

## 3. Findings

### F1 — `EngineService` is created after the host has started (Low, behaviour)

On `main`, `JobService` was a hosted service that took `EngineService` in its constructor, so `EngineService` was
built during `app.StartAsync()` and subscribed to `ILlamaServerHost.StatusChanged` before any job could run. Now
`JobService` depends on the host directly, and the first resolve of `EngineService` is in `Program.cs` after
`app.StartAsync()` (the `TrayTooltip` line). `JobWorker` starts the job loop inside `StartAsync`, so a queue that
resumes at start-up (a saved queue that is not paused and has a waiting book, e.g. after a crash, or a start time
that is due) can start the engine before `EngineService` listens.

Consequence: the `Engine Starting (...)` information line, and in a fast failure the `Engine Failed: ...` error line,
of that first start can be missing from the app log. The engine itself and the pages are not affected (they read
`Status` from the host). The window is a few milliseconds, so it is rare.

Proposal: resolve `EngineService` once before `app.StartAsync()` (one line in `Program.cs`), with a comment that it
must listen to the host before the job loop runs.

### F2 — `Projects.BusyRefusal` is ✅ but checks only part of its wording (Low, traceability)

The rule says supporting sources, translations, metadata and "undoing a suspect line" are covered; the scenarios
check settings, glossary, output rebuild, delete, accept, and another project. Not exercised: `AddSupportingAsync`,
`RemoveSupporting`, `MoveSupporting`, `SaveTranslation`, `SaveLineAsync`, the metadata saves, and `Undo` (which must still work).

Proposal: either add those as rows of the existing Scenario Outline (cheap: same step shape), or tag the rule
`@partial` with a `Gaps:` line. Rule wording stays the user's.

### F3 — "the change is saved" only checks that nothing was thrown (Low, silent-green risk)

`ProjectServiceSteps.ThenSaved` asserts `_saved` (no exception). For `Projects.SettingsLimits` the 50-words and
1-page rows would stay green even if `Save` silently dropped the value. Proposal: read the project back and compare
the saved field. Better handled in Phase 5 if it runs.

### F4 — `ProfileStore.Clone` keeps its own "There is no profile" (Info)

`src/BookTranslator.Core/Engine/ProfileStore.cs:54` throws `ArgumentException($"There is no profile {id}.")`, the
second copy of the text that the D7 item named. It is inside the store and uses a different exception type, so the
spec's "one guard per store" does not strictly cover it. Proposal: leave it for part 2, or use `this.Existing(id)`
if an `InvalidOperationException` is acceptable to the Profiles page.

### F5 — Test objects not disposed (Nit)

`JobSteps` keeps a `CancellationTokenSource` and two `ManualResetEventSlim`s; `EngineServiceSteps` creates an
`HttpClient` per scenario. None is disposed. No visible effect in a test run; a `Dispose` in the existing
`[AfterScenario]` hooks fixes it.

### F6 — `FakeLlamaServerHost.IsReadyWith` ignores the profile (Nit)

It answers "ready" for any profile once the state is `Ready`. No current scenario switches profiles, so nothing is
hidden today; a future "switch profile mid-queue" scenario would pass without a restart.

### F7 — Usings out of order (Nit)

New usings were prepended instead of sorted in `TrayTooltip.cs`, `MonitorService.cs`, `Program.cs`,
`ProjectService.cs` (`Microsoft.Extensions.Logging` above `System.*`).

### F8 — Manual check gaps (Info)

todo 18 did not cover engine start/stop on the Setup page or the tray exit question. Both are covered by scenarios
(`Engine.Activity`, `Jobs.ExitQuestion`), but F1 touches exactly the engine start-up, so one start/stop with a real
llama-server (and a look at the log) is worth doing before merge.

### F9 — Harmless deviations from the spec text (Info)

`DebugLlmClient` and the Razor files needed no edit; `EngineServiceSteps` uses `TimeProvider.System` (no time-based
example). Neither needs a spec change.

### F10 — Git state (Info)

Nothing is committed yet. The renames are staged (`RM`), the edits on top of them are not, and the new files plus
`.version/pr-26` are untracked; the marker must go into the first code commit. Similarity of the moved files is
86–95 %, so git detects the renames and `git blame` keeps working even if everything goes into one commit.

## 4. Recommended follow-ups

1. F1: resolve `EngineService` before `app.StartAsync()`. Small, here.
2. F2 + F3: more rows for `Projects.BusyRefusal` (or `@partial`), and a read-back in "the change is saved". Small,
   here or via Phase 5.
3. F8: one manual engine start/stop with a real llama-server after F1.
4. F5–F7: optional nits.
5. F4: part 2 (own feature folder) with D1–D3, D5, D6, S2–S7.

## 5. As-built diagrams

Components after the move. Differences from the spec's component diagram: `JobWorker` resolves `JobService` as a
class, `ProjectService` sees it only as `IProjectJobs`, and `JobService` builds its own `RunSettings` (not from DI).

```plantuml
@startuml
package "App (hosting only)" {
  [JobWorker] as Worker
  [Program / DI] as DI
  [Razor pages + TrayTooltip] as Pages
  [SettingsStore + AppPaths] as Settings
}
package "Core" {
  [JobService] as Jobs
  [IProjectJobs] as PJ
  [RunSettings] as RunSettings
  [ProjectService] as Projects
  [EngineService] as Engine
  [ILlamaServerHost] as Host
  [StoreGuards / OutputLog / SyncProgress] as Helpers
}
Worker --> Jobs : RunAsync(ct)
DI --> Settings
DI ..> Jobs : JobOptions
DI ..> Engine : () => paths.Models
Pages --> Jobs
Pages --> Projects
Pages --> Engine
Jobs ..|> PJ
Jobs --> RunSettings : new, not DI
Jobs --> Host
Projects --> PJ : EnsureIdle, Forget
Engine --> Host : StatusChanged
Jobs --> Helpers
Projects --> Helpers
note right of Engine : F1 - first resolved after\napp.StartAsync(), no longer\nwith JobService
@enduml
```

Start-up order as built (F1):

```plantuml
@startuml
participant "Program" as P
participant "Host (DI)" as DI
participant "JobWorker" as W
participant "JobService" as J
participant "ILlamaServerHost" as H
participant "EngineService" as E
P -> DI : app.StartAsync()
DI -> W : StartAsync
W -> J : RunAsync(ct) (background)
J -> H : StartAsync(profile) (queue resumes)
H -> H : StatusChanged(Starting)
note right of H : no subscriber yet:\nthe log line is lost (F1)
P -> DI : GetRequiredService<EngineService>()
DI -> E : new EngineService(...)
E -> H : StatusChanged += OnStatus
@enduml
```

## 6. Round 2 — after the follow-ups (tasks 19–28)

Phase 4 QA review, 2026-12-12, second pass. Compared: working tree of `feature/app-logic-to-core` against `main`, with
`spec.md`, `todo.md` (tasks 19–28) and the findings of §3, `test-quality.md` and `dry-solid.md` they came from.

### 6.1 Summary & verdict

Every follow-up task is done and checked in `todo.md`, including the user-run manual check F8. The code matches what
the tasks say; no new behaviour change was found.

- `dotnet build BookTranslator.slnx`: succeeded, 0 warnings, 0 errors.
- `dotnet test BookTranslator.slnx`: 961 passed, 0 failed.
- `--filter "Description=Jobs"`: 27 passed, 5 runs in a row, no flake.
- `--filter "Description=Projects"`: 102 passed.
- `.doc/rules-overview.md`: current, `Meta` green (part of the 961).

**Verdict: ready for commit and merge.** Two nits (R1, R2), both optional.

### 6.2 Follow-up compliance checklist

| Task | Finding | Status | Note |
|---|---|---|---|
| 19 | DS3 | ✅ | `EngineOptions(Func<string> ModelsRoot)`; `Program.cs` registers it and `AddSingleton<EngineService>()`, no factory left. |
| 20 | F1 | ✅ | `EngineService` is resolved above `app.StartAsync()` with the comment; the tray reuses that instance. |
| 21 | DS8, DS7 | ✅ | One `progress` for repair and full run in `RunAsync(job, ...)`; `ProfileStoreGuards.Existing` lives in `ProfileStore.cs`, `StoreGuards` holds only the project guard. Wording of its doc comment: R1. |
| 22 | T1 | ✅ | `the request is refused for the changed settings {}` compares `SettingsDriftException.Changed` exactly; the hand check is in the done note. |
| 23 | T2 | ✅ | "A full run steps aside for a retranslation and continues afterwards", "A retranslation with a changed glossary is refused". |
| 24 | T2 | ✅ | "A repair with nothing open ends at once and does not start the engine", "A repair with a changed glossary is refused". |
| 25 | T3/F2, T4/F3 | ✅ | `Projects.BusyRefusal` 16 cases (supporting sources, translation, line, title, authors, delete and forget, undo); `the change is saved` reads the project back. |
| 26 | T9/F5, F6, F7 | ◐ | Disposes in both `[AfterScenario]` hooks; `IsReadyWith` compares `ProfileId`; usings sorted in the four named files. Two files the task did not name are still out of order: R2. |
| 27 | T6 | ✅ | Done notes of tasks 7, 9 and 16 hold the reasons for the new step phrases. |
| 28 | overview, F8 | ✅ | Overview regenerated; F8 done note: first start logs `Engine Starting`, as F1 intends. |
| — | F4 | parked | `ProfileStore.Clone` keeps `ArgumentException("There is no profile ...")`: part 2, as decided. |

### 6.3 Findings

#### R1 — `ProfileStoreGuards` comment claims a wording it does not have (Nit)

`src/BookTranslator.Core/Engine/ProfileStore.cs:14` says the guard is "worded like the project store's", but it throws
`There is no profile {id}.` while `StoreGuards` throws `Project not found: {slug}`. The behaviour is right (the text is
the one `main` had, and `Jobs.Refusals` only asks for the name); the comment is wrong.

Proposal: make the comment say what it is ("The one 'not found' refusal of the profile store.") now; whether the two
texts should match goes to part 2 together with F4 (`Clone`), since changing the text is a visible change.

#### R2 — Two using blocks still unsorted, two stale usings (Nit)

- `src/BookTranslator.App/Components/Shared/LiveComponent.cs`: `using BookTranslator.Core;` was prepended above
  `using BookTranslator.App.Services;`.
- `src/BookTranslator.Core/Jobs/JobService.cs`: `BookTranslator.Core.Languages` above `BookTranslator.Core.Engine`.
- `using BookTranslator.App.Services;` in `LiveComponent.cs` and `Hosting/TrayTooltip.cs` is now unused: that
  namespace holds only `DebugLlmClient`, `JobWorker` and `MonitorService`, and neither file uses them. The build does
  not warn because `IDE0005` is not enforced.

Proposal: sort and drop the two stale lines (a minute; no behaviour).

#### R3 — Disposal after a timed-out loop wait (Info, accepted)

`JobSteps.StopTheLoop` disposes `_release` in `finally` even when `_loop.WaitAsync(Timeout)` threw. A loop still
running after 10 s could then touch a disposed `ManualResetEventSlim`. That only happens after the scenario has
already failed on the timeout, so it can add a second error to a red run, never turn a run green. No change proposed.

#### R4 — Git state (Info)

Unchanged from F10: only the docs commit `6cb7ac8` is on the branch; the renames are staged, the rest is unstaged or
untracked, including `.version/pr-26` (must go into the first code commit) and the new `Jobs.feature`. The untracked
`.doc/26-12-12 DRY SOLID refactor part 2/` folder belongs to the next feature and should stay out of this commit.

### 6.4 Recommended follow-ups

1. R1 comment fix and R2 usings: optional, can ride along with the commit (no new tasks needed if done as one edit).
2. Part 2 (`.doc/26-12-12 DRY SOLID refactor part 2/`): the parked list at the end of `todo.md`, plus the R1 wording
   question with F4.
3. DS1 (`ProjectWriteGate`, new rule `Projects.OneWriter`): own feature, Phase 1 first.

### 6.5 As-built diagrams (round 2)

Components after the follow-ups. Changes from §5: `EngineOptions` replaces the lambda in the DI factory, and the
profile guard moved next to the profile store.

```plantuml
@startuml
package "App (hosting only)" {
  [JobWorker] as Worker
  [Program / DI] as DI
  [Razor pages + TrayTooltip] as Pages
}
package "Core" {
  [JobService] as Jobs
  [IProjectJobs] as PJ
  [RunSettings] as RunSettings
  [ProjectService] as Projects
  [EngineService] as Engine
  [EngineOptions] as EOpt
  [JobOptions] as JOpt
  [ILlamaServerHost] as Host
  [StoreGuards (project)] as SG
  [ProfileStoreGuards (profile)] as PG
}
Worker --> Jobs : RunAsync(ct)
DI ..> EOpt : registers
DI ..> JOpt : registers
Pages --> Jobs
Pages --> Projects
Pages --> Engine
Engine --> EOpt
Jobs --> JOpt
Jobs ..|> PJ
Jobs --> RunSettings : new, not DI
Jobs --> Host
Projects --> PJ : EnsureIdle, Forget
Engine --> Host : StatusChanged
Jobs --> SG
Jobs --> PG
Projects --> SG
RunSettings --> SG
RunSettings --> PG
Engine --> PG
@enduml
```

Start-up order as built after task 20 (F1 fixed; compare the §5 sequence):

```plantuml
@startuml
participant "Program" as P
participant "Host (DI)" as DI
participant "EngineService" as E
participant "JobWorker" as W
participant "JobService" as J
participant "ILlamaServerHost" as H
P -> DI : GetRequiredService<EngineService>()
DI -> E : new EngineService(...)
E -> H : StatusChanged += OnStatus
P -> DI : app.StartAsync()
DI -> W : StartAsync
W -> J : RunAsync(ct) (background)
J -> H : StartAsync(profile) (queue resumes)
H -> E : StatusChanged(Starting)
E -> E : log "Engine Starting (...)"
@enduml
```
