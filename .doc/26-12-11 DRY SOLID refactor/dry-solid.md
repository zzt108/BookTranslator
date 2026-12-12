# DRY and SOLID — App service logic to Core (DRY SOLID refactor, part 1)

Phase 6 analysis, 2026-12-12. Scope: the production code in the diff against `main` (`JobService`, `ProjectService`,
`EngineService`, `RunSettings`, `IProjectJobs`, `StoreGuards`, `OutputLog`, `SyncProgress`, `JobWorker`,
`Program.cs`) and the code it calls or duplicates (`TranslationRun`, `RunPlan`, `FileProjectStore`, `ProfileStore`).

Abbreviations: DRY (Don't Repeat Yourself), SRP (Single Responsibility Principle), OCP (Open/Closed Principle), LSP
(Liskov Substitution Principle), ISP (Interface Segregation Principle), DIP (Dependency Inversion Principle), YAGNI
(You Aren't Gonna Need It), TOCTOU (Time Of Check To Time Of Use).

## 1. Summary & verdict

Part 1 did what it set out to do: the three duplicated guards have one home each (`IProjectJobs.EnsureIdle`,
`StoreGuards`), the output notes one (`OutputLog`), the progress adapters one (`SyncProgress<T>`), and the run
settings left `JobService` (`RunSettings`). DIP is better than on `main`: `JobService` depends on
`ILlamaServerHost` and `JobOptions`, `ProjectService` on `IProjectJobs`. No LSP problem was found.

What is left falls into two groups. One finding is a real design gap with a concurrency consequence (DS1: who may
write a project's files is decided in three places, and a check-then-write leaves a race). The rest are moderate:
`JobService` is still 609 lines with two jobs (DS2), the `EngineService` registration lost its DI (Dependency
Injection) convenience (DS3), and a handful of small DRY and ISP items.

> **Round 2 (2026-12-12, after follow-up tasks 19–21 and 26): see §6.**

**Verdict: nothing blocks the merge.** DS3, DS7 and DS8 are cheap enough for this feature. DS1 changes behaviour and
belongs in Phase 1 of its own feature; DS2, DS4–DS6 fit part 2.

| # | Principle | Location | Severity |
|---|---|---|---|
| DS1 | DRY (knowledge), SRP | `ProjectService` busy checks + `_outputLocks`, `JobService.IsBusyWith` | Medium |
| DS2 | SRP | `JobService` (609 lines) | Medium |
| DS3 | DIP / consistency | `Program.cs` `EngineService` factory | Low–Medium |
| DS4 | DRY | glossary file read/write in 4 places | Low |
| DS5 | DRY | `ProjectService`: 7× paths → project → `TranslationSources.Load` | Low |
| DS6 | ISP | `IProfileStore` (5 members, Core services read 2) | Low |
| DS7 | Cohesion, DRY | `StoreGuards` profile guard, `ProfileStore.Clone` | Low |
| DS8 | DRY | `JobService.RunAsync`: the same progress adapter twice | Low |
| DS9 | OCP, ISP, SRP (parked) | S3, S4, S6 of the issue file | Info |

## 2. Findings

### DS1 — "Who may write this project's files" is decided in three places (Medium; DRY of knowledge, SRP)

**Evidence.** The rule "only one writer touches a project's chunk and output files at a time" has three separate
guards:

- `IProjectJobs.EnsureIdle(slug)` in 11 `ProjectService` methods: a point-in-time check of
  `JobService.IsBusyWith`, which is `Current?.Slug == slug` (the running job only).
- `ProjectService._outputLocks` (`WithOutputLockAsync`): serialises rebuild and metadata saves among themselves,
  but not against a job.
- The job's own output write (`TranslationRun.ExecuteAsync`, `source.WriteOutput`, line 170) takes neither.

The check and the write are not atomic. `RebuildOutputAsync` checks "idle", then waits for the output lock and runs
the write on the thread pool. If the queue starts a full run of the same book in between (a waiting entry, the start
time arriving, the user pressing Resume in another tab), the job and the rebuild write the same output folder at the
same time: a TOCTOU race. It is rare (milliseconds, and mostly user-driven), but the consequence is a broken output
file, and Phase 5 already rated the output lock `[HIGH]` for missing tests. `RestoreSettings` / `ResetRun` have the
same check-then-act shape against a starting job.

**Proposal.** One per-project write gate in Core, say `ProjectWriteGate` (a per-slug `SemaphoreSlim` like
`_outputLocks`, plus a non-blocking `TryEnter`):

- `JobService` holds it for a job's whole run of that project (full run, retranslation, repair; not a trial, which
  writes only its trial folder). A queued book whose gate is taken waits.
- `ProjectService` write methods take it with `TryEnter`: taken means "A job is running for this project." (the
  `EnsureIdle` message, now atomic); rebuild and metadata saves keep waiting for each other as today.
- `IProjectJobs.IsBusyWith` stays for the pages' read-only state.

**Cost / benefit.** Medium cost: the gate must survive a yield (a full run stepping aside for a trial releases and
re-takes it), and the busy refusals now depend on the gate instead of `Current`. Benefit: the race is gone, the
knowledge lives in one class, and the Phase 5 `[HIGH]` gap gets a natural rule to hang scenarios on. Because the
behaviour changes, this needs Phase 1 (a new rule, e.g. `Projects.OneWriter`).

```plantuml
@startuml
left to right direction
package "Today" {
  [ProjectService] as PS1
  [JobService] as JS1
  [output folder] as O1
  PS1 --> JS1 : EnsureIdle (check)
  PS1 --> O1 : write under _outputLocks
  JS1 --> O1 : write, no lock
}
package "Proposed" {
  [ProjectService] as PS2
  [JobService] as JS2
  [ProjectWriteGate] as G
  [output folder] as O2
  PS2 --> G : TryEnter / wait
  JS2 --> G : hold for the job
  G ..> O2 : one writer
}
@enduml
```

### DS2 — `JobService` still runs the queue and executes the jobs (Medium; SRP)

**Evidence.** After `RunSettings` left, `JobService` (609 lines) still holds two reasons to change:

1. *Queue and scheduling:* queue commands (`AddToQueue`, `PauseQueue`, `RemoveFromQueue`, `Schedule`...), the
   pending trial/retranslation/repair slot, the loop (`RunAsync`, `TakeNext`, `SleepAsync`), `Settle`, the exit
   (`CancelAndWaitAsync`, `ExitQuestion`), queue persistence (`LoadQueue`, `Save`).
2. *Executing one job:* the private `RunAsync(Job, ...)` (lines 409-492) and `EnsureEngineAsync`: plan building,
   the engine decision, the engine restart on a mid-run failure, rejected-answer saving, the result messages
   ("Chunk {n} translated again.", "Nothing to fix.", "Fixed ...", "Done: ...").

Phase 5 found that group 2 is where the untested paths are (T2: retranslation and repair never run), and it is hard
to test because every scenario has to go through the background loop and its threading.

**Proposal.** Move group 2 to a `JobRunner` in `Core/Jobs` with one method,
`Task<(string Message, RunResult? Result)> RunAsync(JobRequest job, Action<JobPhase> phase, IProgress<RunProgress>
progress, CancellationToken ct, CancellationToken yieldAt)`. `JobService` keeps the queue and calls the runner. The
private `Job` record becomes the public `JobRequest`.

**Cost / benefit.** Medium cost: a cut-and-paste of about 100 lines plus passing `SetPhase` and the progress as
arguments; the existing `Jobs.*` scenarios stay the safety net. Benefit: retranslation, repair and engine-restart
messages become testable with plain synchronous steps, `JobService` drops to about 500 lines with one reason to
change. Fits part 2 with D6/S2 (the `TranslationRun.ExecuteAsync` split), which touches the same seam.

### DS3 — `EngineService` is registered with a 12-argument positional factory (Low–Medium; DIP, consistency)

**Evidence.** Replacing `AppPaths` with `Func<string> modelsRoot` made the constructor unresolvable by the container,
so `Program.cs` builds it by hand with 12 positional `GetRequiredService` calls. Two arguments of the same type
swapped would compile; Phase 5 rated this wiring `[MED]` because no test reaches `BookTranslator.App`. `JobService`
solved the same problem differently: a `JobOptions` record registered once, and the service resolved by type.

**Proposal.** `public sealed record EngineOptions(Func<string> ModelsRoot);` in `Core/Engine`, constructor takes it,
`Program.cs` registers `services.AddSingleton(new EngineOptions(() => paths.Models))` and goes back to
`services.AddSingleton<EngineService>()`. The steps pass `new EngineOptions(() => temp.File("models"))`.

**Cost / benefit.** Small (one record, one constructor parameter, the factory deleted). Benefit: one pattern for
"what a Core service needs of the app's folders", and the untested wiring shrinks to two lines. Worth doing in this
feature.

### DS4 — The glossary file is known in four places (Low; DRY)

**Evidence.**
- Read: `RunPlan.ReadGlossary()` returns `null` when the file is missing; `ProjectService.ReadGlossary(slug)`
  returns `""`. (This is the D7 "glossary read 2×" item; part 1 did not touch it.)
- Write: `ProjectService.SaveGlossary` and `RunSettings.Restore` both call `AtomicFile.WriteAllText(paths.Glossary,
  ...)`.
- `RunSettings.Drift` builds a whole `RunPlan` only to call `ReadGlossary()` on it.

**Proposal.** A small static `Glossary` in `Core/Translation` with `string? Read(ProjectPaths)` and
`void Write(ProjectPaths, string)`; `RunPlan.ReadGlossary` delegates to it, `ProjectService.ReadGlossary` returns
`Glossary.Read(paths) ?? ""`, `RunSettings` uses it directly. Cost small; benefit: the null-vs-empty difference
becomes visible in one place. Part 2.

### DS5 — `ProjectService` loads the source the same way seven times (Low; DRY)

**Evidence.** `AnalyzeAsync`, `ReviewAsync`, `CheckLinesAsync`, `SaveLineAsync`, `SaveTranslation`, `TrialsAsync`,
`RebuildOutputAsync` each do `var paths = Paths(slug)`, get the project (from the argument, `store.Existing(slug)` or
`store.Load(slug) ?? project`), then `TranslationSources.Load(project, paths)`.

**Proposal.** A private `(ProjectPaths Paths, TranslationSource Source) LoadSource(TranslationProject project)` and
an overload by slug that uses `store.Existing`. Cost small, benefit small: shorter methods and one place to decide
"stored project or the page's snapshot" (today `RebuildOutputAsync` alone uses the stored one, with a comment why).
Part 2, or with DS1 if that touches these methods anyway.

### DS6 — Core services use two of the five `IProfileStore` members (Low; ISP)

**Evidence.** `JobService`, `RunSettings`, `EngineService` and `ProjectService` only call `Get` (through
`Existing`) and `All`. The test double `FakeProfileStore` has to throw `NotSupportedException` for `Save`, `Delete`
and `Clone`, the usual sign of a too-wide interface.

**Proposal.** `public interface IProfileReader { IReadOnlyList<ModelProfile> All(); ModelProfile? Get(string id); }`,
`IProfileStore : IProfileReader`, the four services take `IProfileReader`, the DI registration forwards it. Cost
small (one interface, four constructor types, one registration). Benefit modest: the fake loses three throwing
members. Weighed against YAGNI it is borderline; do it only together with S4 (`IProjectStore`, 15 members) in part 2,
so both stores follow the same pattern.

### DS7 — The profile guard lives in `Projects`, and `ProfileStore.Clone` keeps its own copy (Low; cohesion, DRY)

**Evidence.** `StoreGuards` (namespace `BookTranslator.Core.Projects`) holds `IProfileStore.Existing`, so
`EngineService` and `RunSettings` import `Projects` just for a profile guard. `ProfileStore.Clone` (line 54) still
words "There is no profile {id}." itself, with `ArgumentException` (F4 in `review.md`).

**Proposal.** Move `IProfileStore.Existing` to `Core/Engine/ProfileStore.cs` (next to the interface, as a
`ProfileStoreGuards` static class), keep the project guard in `StoreGuards`. Whether `Clone` uses it depends on
whether the Profiles page may see an `InvalidOperationException` instead of an `ArgumentException`; check its catch
first. Cost very small. This feature or part 2.

### DS8 — The same progress adapter is built twice in `JobService.RunAsync` (Low; DRY)

**Evidence.** Lines 468 and 476: `new SyncProgress<RunProgress>(p => Update(s => s with { Progress = p }))` for the
repair and for the full run.

**Proposal.** One local `var progress = ...` before the attempt loop. Trivial; this feature, or with DS2.

### DS9 — Parked items unchanged (Info)

From the issue file, still true and still parked by decision: S3 (OCP: `ProjectService.AnalyzeAsync` branches on
`StringTableSource` / casts to `BookSource`, `CheckLinesAsync` on `ILineRepairer`), S4 (ISP: `IProjectStore`), S6
(SRP: `EngineService` holds process facade, install, download and test translation, hence its 12 constructor
dependencies), D1–D3, D5, D6/S2. The YAGNI judgement from Phase 1 stands: S3 waits for a third source format.

## 3. Weighed and not a finding

- `jobs.EnsureIdle(slug)` at the top of 11 `ProjectService` methods: one line each, each method has its own meaning;
  a decorator or interceptor would cost more than it saves. (DS1 changes what the line does, not that it is there.)
- `JobService` creates `new RunSettings(projects, profiles)` itself instead of getting it from DI: one user, no
  variation; YAGNI.
- The private `Load` / `Profile` aliases in `JobService`: they keep call sites short; harmless.
- `OutputLog` as a static helper with an `ILogger` parameter: two callers, no state; fine.
- `JobOptions` with `Func<>` members: needed so a settings change applies to the next job without a restart.

## 4. Outside the scope (test code)

`JobSteps.Start` and `DriftSteps.Stored` both "store the scenario's project under its folder name and write its
glossary" with a `FileProjectStore` over `context.Paths.Root`'s parent; `ProjectSteps` and `ProjectServiceSteps` both
build a store over `temp.File("projects")`. A `RunContext.StoreProject()` helper would remove the copy. Together with
the shared refusal state of T6 in `test-quality.md`, this is test-side DRY for part 2.

## 5. Proposed order

1. This feature (small, no behaviour change): DS3, DS8, DS7 (the move; `Clone` after checking the page).
2. Own feature, Phase 1 first (behaviour change): DS1.
3. Part 2 (with the parked items): DS2 together with D6/S2, DS4, DS5, DS6 together with S4, test-side DRY.

## 6. Round 2 — after the follow-ups (tasks 19–21, 26)

Phase 6 analysis, 2026-12-12, second pass. Scope: the production changes of the follow-up tasks (`EngineOptions`,
`Program.cs` registration and resolve order, `ProfileStoreGuards`, the single `progress` in `JobService`, the sorted
usings) and whether they closed the round 1 findings or opened new ones. The production diff against `main` is now
15 files, +99 / −125 lines.

### 6.1 Summary & verdict

The three findings taken into this feature are done as proposed, and none of them added a new abstraction with a
single user. `EngineService` and `JobService` now follow one pattern for "what a Core service needs of the app's
folders and settings" (an options record registered once, the service resolved by type). Two small leftovers remain
(DS10, DS11). Neither is a design problem.

**Verdict: nothing blocks the merge.** DS10 and DS11 can ride along with the `review.md` R1/R2 nits as one small
edit. The rest stays where §5 put it.

### 6.2 Round 1 findings, status

| # | Status | Note |
|---|---|---|
| DS1 `ProjectWriteGate` | parked | Own feature, Phase 1 first (behaviour change). Unchanged. |
| DS2 `JobRunner` | parked | Part 2 with D6/S2. `JobService.cs` is 608 lines, the same as before. |
| DS3 `EngineOptions` | done | `Program.cs`: `AddSingleton(new EngineOptions(() => paths.Models))` and `AddSingleton<EngineService>()`; the 12-argument factory is gone. |
| DS4 glossary | parked | Part 2. |
| DS5 `LoadSource` | parked | Part 2. |
| DS6 `IProfileReader` | parked | Part 2 with S4. |
| DS7 profile guard | partly done | Moved to `ProfileStore.cs` as `ProfileStoreGuards`. `EngineService` still imports `Projects`: DS10. `Clone` keeps its own copy: DS11. |
| DS8 one `progress` | done | One local before the repair/full-run branch in `JobService.RunAsync(job, ...)`. |
| DS9 parked items | unchanged | S3, S4, S6, D1–D3, D5, D6/S2. |

### 6.3 Findings

#### DS10 — `EngineService` still imports `BookTranslator.Core.Projects` (Low; cohesion)

**Evidence.** DS7 moved the profile guard out of `Projects` so that `EngineService` would no longer depend on the
project namespace "just for a profile guard". After the move, `src/BookTranslator.Core/Engine/EngineService.cs:4`
still has `using BookTranslator.Core.Projects;`, and no type from that namespace is used in the file. The build does
not warn, because `IDE0005` is not enforced. (`RunSettings` keeps its `Projects` using rightly: it uses
`IProjectStore`.) Same kind as the stale `App.Services` usings of `review.md` R2.

**Proposal.** Delete the line. Cost: none. Benefit: DS7's cohesion gain becomes real. The dependency of `Engine` on
`Projects` is gone, as the namespaces now suggest.

#### DS11 — `ProfileStore.Clone` can use the guard now, and the page risk is checked (Low; DRY)

**Evidence.** `JsonProfileStore.Clone` (`ProfileStore.cs:61`) throws
`ArgumentException($"There is no profile {id}.", nameof(id))` next to `ProfileStoreGuards.Existing`, which throws the
same text as `InvalidOperationException`. DS7 and F4 left it because the Profiles page might rely on the exception
type. That check is now done: both callers (`Profiles.razor` Clone button, `Setup.razor` `UseLocalModel`) run inside
`LiveComponent.Try`, which catches every `Exception` and shows `ex.Message`. So the type does not matter to any
caller.

There is one visible difference, and it favours the guard. `ArgumentException` with a parameter name appends
" (Parameter 'id')" to its `Message`, so today the page shows "There is no profile x. (Parameter 'id')". With the
guard it shows "There is no profile x.", the same as every other refusal.

**Proposal.** `var source = this.Existing(id);` in `Clone`, and correct the `ProfileStoreGuards` doc comment
(`review.md` R1) to say what it is ("The one 'not found' refusal of the profile store."). Whether the profile and
project texts should be worded alike ("Profile not found: {id}") stays a separate, visible choice for part 2. Cost:
one line plus one comment. Benefit: one "profile not found" text in the code instead of two, and the stray parameter
suffix leaves the page. This is a small visible change, so it needs the user's yes. Otherwise it stays in part 2
with F4.

### 6.4 Weighed and not a finding

- `EngineOptions` and `JobOptions` are two records with one pattern, not a duplicate: each holds what its own service
  needs, and they share no field. A common `AppOptions` would couple two services that do not need each other's
  settings (ISP), and it has no second user (YAGNI).
- Resolving `EngineService` in `Program.cs` before `app.StartAsync()` only to keep its constructor's subscription
  alive (task 20) is an ordering dependency, but a documented one. An `IHostedService` wrapper whose only job is to
  build it would hide the same dependency in a class. The comment is cheaper.
- `EngineService` still takes 12 dependencies. That is S6 (process facade, install, download, test translation in
  one class), parked in DS9. DS3 removed the risky wiring, not the width.

### 6.5 Proposed order (update of §5)

1. With the commit of this feature, if the user agrees: DS10, and DS11 together with `review.md` R1 and R2 (all in
   one edit, no new scenario; the suite stays the check).
2. Own feature, Phase 1 first: DS1. Unchanged.
3. Part 2: DS2 with D6/S2, DS4, DS5, DS6 with S4, test-side DRY (§4), plus the `test-quality.md` §6 items that were
   not taken here (U1 if not done, T5, T7, T8).
