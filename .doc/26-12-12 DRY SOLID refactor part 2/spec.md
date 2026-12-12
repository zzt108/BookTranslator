# Spec — DRY SOLID refactor, part 2

Abbreviations: DRY (Don't Repeat Yourself), SRP (Single Responsibility Principle), ISP (Interface Segregation
Principle), YAGNI (You Aren't Gonna Need It), ETA (Estimated Time of Arrival).

## 1. Context & Goal

Part 1 (`.doc/26-12-11 DRY SOLID refactor/`) moved the App services to Core. Its Phase 4–6 reviews left a list of
parked items, collected in `001 DRY SOLID refactor part 2.md`. Phase 1 of this feature (2026-12-12) chose what is
worth doing now; everything else stays parked (see the issue file, "Decisions").

Goal, without changing what the user sees (one exception: F4, below):

1. **DS2 + D6/S2.** `JobService` keeps the queue; executing one job moves to a new `JobRunner`. The remaining-time
   and finish-time estimate of `TranslationRun` (computed twice today) moves to a `ProgressMeter`, and
   `ExecuteAsync` is cut into private steps.
2. **Small DRY items.** One `GlossaryFile` (DS4), one `LoadSource` in `ProjectService` (DS5), one
   `RunManifest.SetWarning` (D1), one `NumberedLines.TryParse` (D5), the profile guard in `ProfileStore.Clone`
   (F4/DS11).
3. **Tests.** The repair that fixes lines (U1), the rejected-answer folder and the trial asked while the engine starts
   (two `[MED]` coverage rows), the start-time seam (T5), merged near-duplicates (T7), no hidden profile substitution
   (T8), a shared refusal context (T6), and test-side DRY.

The one visible change is F4. A failed Clone on the Profiles page shows "There is no profile x." instead of
"There is no profile x. (Parameter 'id')".

**Base.** This feature builds on part 1's code, which is not committed yet (branch `feature/app-logic-to-core`).
Phase 2 needs part 1 committed, and preferably merged, before it creates this feature's branch.

**Out of scope (parked):** DS6 + S4 (`IProfileReader`, narrowing `IProjectStore`), D2 (`OutputFolder`), D3
(`SourceFormats`), S3, S6, S7, the queue and engine coverage rows (`Jobs.Resume`, queue start time, queue file errors,
`Forget`, `EngineService` actions and throttle), DS1 (`ProjectWriteGate`, its own feature).

## 2. Affected Files

**Create**

| Path | What |
|---|---|
| `src/BookTranslator.Core/Jobs/JobRunner.cs` | `JobRunner` and the public `JobRequest` record |
| `src/BookTranslator.Core/Translation/ProgressMeter.cs` | remaining time and finish time from model time per unit |
| `src/BookTranslator.Core/Translation/GlossaryFile.cs` | static `Read` / `Write` of a project's glossary |
| `tests/BookTranslator.Specs/Steps/Refusal.cs` | shared refusal context (T6) |
| `tests/BookTranslator.Specs/Steps/RefusalSteps.cs` | the two shared refusal `Then` bindings (T6) |
| `tests/BookTranslator.Specs/Steps/TestStores.cs` | one "project store over `temp.File("projects")`" helper |

**Modify (production)**

| Path | Change |
|---|---|
| `src/BookTranslator.Core/Jobs/JobService.cs` | job execution moves out (private `RunAsync(Job, ...)`, `EnsureEngineAsync`, `EnsureNoDrift`); private `Job` → `JobRequest`; constructor; `ExitQuestion` uses `_time.LocalTimeZone` (T5) |
| `src/BookTranslator.Core/Translation/TranslationRun.cs` | `RunPlan.ReadGlossary` removed; `ProgressMeter` in `ExecuteAsync` and `RepairAsync`; `ExecuteAsync` split into private steps; private `SetWarning` removed |
| `src/BookTranslator.Core/Translation/RunSettings.cs` | `EnsureNoDrift(slug)`; `GlossaryFile` in `Drift` and `Restore` |
| `src/BookTranslator.Core/Translation/RunManifest.cs` | two static `SetWarning` overloads |
| `src/BookTranslator.Core/Translation/TranslationSource.cs` | `TranslationSources.Store` uses `RunManifest.SetWarning` |
| `src/BookTranslator.Core/Projects/ProjectService.cs` | `GlossaryFile` in `ReadGlossary` / `SaveGlossary`; private `LoadSource` overloads in 7 methods |
| `src/BookTranslator.Core/StringTables/NumberedLines.cs` | `TryParse` |
| `src/BookTranslator.Core/StringTables/StringTableSource.cs` | 4 call sites use `TryParse` (`CheckEdit`, `CheckLine`, `RepairAsync`, `StoredBatches`) |
| `src/BookTranslator.Core/Engine/ProfileStore.cs` | `Clone` uses `this.Existing(id)`; the `ProfileStoreGuards` doc comment corrected (`review.md` R1) |
| `src/BookTranslator.App/Program.cs` | register `RunSettings` and `JobRunner` |

**Modify (tests)**

| Path | Change |
|---|---|
| `tests/BookTranslator.Specs/Steps/JobSteps.cs` | build `RunSettings` + `JobRunner` (with the fake `_clock`); `Refusal` (its two `Then` bindings move to `RefusalSteps`); `_clock.SetLocalTimeZone(TimeZoneInfo.Utc)`; the `announces the start time` step deleted; new steps for the held engine start; `RunContext.StoreProject()` |
| `tests/BookTranslator.Specs/Steps/Fakes.cs` | `FakeLlamaServerHost`: an optional first start that waits until it is cancelled |
| `tests/BookTranslator.Specs/Steps/DriftSteps.cs` | `Stored()` without the profile substitution (T8); `RunContext.StoreProject()` |
| `tests/BookTranslator.Specs/Steps/RunContext.cs` | `Project.ProfileId` = the scenario profile's id; `StoreProject()` |
| `tests/BookTranslator.Specs/Steps/ProjectServiceSteps.cs` | `Refusal` (`the change is refused with {}` deleted); `TestStores` |
| `tests/BookTranslator.Specs/Steps/EngineServiceSteps.cs` | `Refusal` (`the engine page refuses with {}` deleted) |
| `tests/BookTranslator.Specs/Steps/ProjectSteps.cs`, `SupportingSteps.cs` | `TestStores` |
| `tests/BookTranslator.Specs/Steps/MetadataSteps.cs` | `RunContext.StoreProject()` if it stores the same way (checked in Phase 3) |
| `tests/BookTranslator.Specs/Features/Jobs.feature` | T7 outlines, T5 literal, U1, trial while the engine starts |
| `tests/BookTranslator.Specs/Features/Diagnostics.feature` | the rejected-answer folder example |
| `tests/BookTranslator.Specs/Features/Engine.feature`, `Projects.feature` | the refusal phrase (T6) |
| `.doc/rules-overview.md` | regenerated |

Not touched: the Razor pages. `ProjectService.ReadGlossary` keeps its signature and its `""` for a missing file,
so `GlossaryTab.razor` is unchanged. `Profiles.razor` and `Setup.razor` call `Clone` inside `LiveComponent.Try`,
which shows `ex.Message` for any exception type. The three Razor places that format a start time with
`.LocalDateTime` (`JobPanel.razor:42`, `QueuePanel.razor:19`, `RunTab.razor:61`) are not changed (T5 touches only
`JobService.ExitQuestion`; no test reaches the Razor pages). `StringTableSteps.cs:259` keeps its own catch around
`NumberedLines.Parse`, because that step tests `Parse` itself.

## 3. Architecture & Data Flow

### 3.1 `JobRunner` (DS2)

```csharp
public sealed record JobRequest(string Slug, string Title, JobKind Kind, string? ProfileId = null, int? Limit = null,
                                ChunkId? Chunk = null, bool FromScratch = false);

public sealed class JobRunner(IProjectStore projects, IProfileStore profiles, RunSettings settings,
    ILlamaServerHost engine, TranslationRun run, ISleepBlocker sleep, JobOptions options, JobGate gate,
    TimeProvider time, ILogger<JobRunner> logger)
{
    public Task<(string Message, RunResult? Result)> RunAsync(JobRequest job, Action<JobPhase> phase,
        IProgress<RunProgress> progress, CancellationToken ct, CancellationToken yieldAt);
}
```

**Moves from `JobService` into `JobRunner.RunAsync`, unchanged:**

- the `Translating {title}` sleep block;
- loading the project, building the `RunPlan`, the drift check of full, retranslation and repair jobs;
- `JobGate.Enter`;
- the engine decision (`Retranslate` → yes, `Repair` → `NeedsRepair`, else `NeedsModel`; `FakeModel` → no);
- `EnsureEngineAsync`, with the yield during the engine start (`RunYieldedException`);
- the retry-note log and the rejected-answer saving;
- the restart-once loop;
- the four result messages, the title-note warning and `OutputLog.Write`.

**Stays in `JobService`:** the queue commands, the pending slot, the loop (`RunAsync(CancellationToken)`, `TakeNext`,
`SleepAsync`), `ExecuteJobAsync` with its catch blocks and their messages ("Paused.", "Stopped.", "Removed from the
queue."), `Settle`, `Outcome`, the exit, queue persistence, `SetPhase` / `Update`, and the button-time checks
(`EnsureQueueable`, the drift check in `Retranslate` / `Repair`).

`ExecuteJobAsync` calls
`_runner.RunAsync(job, SetPhase, new SyncProgress<RunProgress>(p => Update(s => s with { Progress = p })), linked.Token, yieldAt)`.
Exceptions pass through the runner unchanged, so the catch blocks keep working as they do today.

**Constructors after the cut.**

- `JobService(IProjectStore projects, IProfileStore profiles, RunSettings settings, JobRunner runner,
  ISleepBlocker sleep, JobOptions options, TimeProvider time, ILogger<JobService> logger)`. `sleep` stays for the
  start-time block. `options` stays for `QueueJson`.
- `JobService` no longer depends on `ILlamaServerHost`, `TranslationRun` or `JobGate`.

**`RunSettings`** gets `public void EnsureNoDrift(string slug)`, which throws `SettingsDriftException`. Today
`JobService` has this as a private method. After the cut both the service (button time) and the runner (run time)
need it. `RunSettings` becomes a DI singleton: `JobService` no longer creates it itself, and both classes receive the
same instance. It is stateless.

**`Program.cs`** gains `services.AddSingleton<RunSettings>()` and `services.AddSingleton<JobRunner>()`. The other
registrations stay as they are.

SOLID notes:

- `JobService` keeps one reason to change: the queue.
- `JobRunner` has one reason to change: how one job runs.
- `JobOptions` is shared. The runner reads `RejectedFolder`, `Languages` and `FakeModel`; the service reads
  `QueueJson`. Splitting the record would serve ISP, but each half has one user, so YAGNI says not to split it.

### 3.2 `ProgressMeter` and the `ExecuteAsync` split (D6/S2)

```csharp
public sealed class ProgressMeter(TimeProvider time)
{
    /// <summary>Adds the time of one model call; units may be 0 (a request that asked nothing still took its time).</summary>
    public void Add(int units, TimeSpan elapsed);

    /// <summary>Null remaining and finish until a unit is done.</summary>
    public (TimeSpan? Remaining, DateTimeOffset? Finish) Estimate(int unitsLeft);
}
```

- `Estimate` computes `remaining = modelTime / units * unitsLeft` (the same expression as today) and
  `finish = time.GetUtcNow() + remaining`.
- `ExecuteAsync` measures in words: `Add(chunk.Words, elapsed)` per translated chunk, `Estimate(remainingWords)`.
- `RepairAsync` measures in asked lines: `Add(result.Asked, elapsed)` for every chunk, as `modelTime` grows today even
  when nothing was asked (`Asked` is 0 then), and `Estimate(pending)`.
- A `ProgressMeter` is created per run (`new ProgressMeter(time)`) and is not registered in DI: it holds state.
- The tokens-per-second fallback of `ExecuteAsync` (`tokens / elapsed`) is not an estimate and stays where it is.

`ExecuteAsync` is cut into private steps. Phase 3 picks the names. The intended steps:

- prepare the store (scratch / cleanup);
- propose the title before the first model chunk;
- advance the manifest after a chunk;
- report progress;
- finish (output, `Finished`, `RunResult`).

The split adds no new public type besides `ProgressMeter`. The loop's mutable state (`completed`, `translated`,
`retries`, `tokens`, the speed sum and count, `previous`, `project`, `titleNote`, `manifest`) lives in a private nested
class of `TranslationRun`. `retries` is incremented from the retry callback of the `ChunkJob`, so it cannot be a
method parameter.

The order of the side effects stays exactly as it is:

1. the yield check;
2. the title proposal: it uses the `ChunkJob`'s retry callback and runs before the model timer starts, so its time is
   not added to the `ProgressMeter`;
3. the model call;
4. the manifest save for the chunk, then the report;
5. after the loop, the output before `Finished`.

### 3.3 `GlossaryFile` (DS4)

```csharp
public static class GlossaryFile
{
    public static string? Read(ProjectPaths paths);           // null when the file is missing
    public static void Write(ProjectPaths paths, string text);
}
```

The class is named `GlossaryFile`, not `Glossary`, because `RunManifest`, `RestoredSettings` and `ProjectPaths` all
have a member named `Glossary`, and a type of the same name would be ambiguous inside them.

`RunPlan.ReadGlossary()` is deleted. Its callers change as follows:

- `TranslationRun` (3 calls) uses `GlossaryFile.Read(plan.Paths)`.
- `RunSettings.Drift` uses `GlossaryFile.Read(paths)`. It no longer builds a throwaway `RunPlan`.
- `RunSettings.Restore` and `ProjectService.SaveGlossary` use `GlossaryFile.Write`.
- `ProjectService.ReadGlossary` returns `GlossaryFile.Read(Paths(slug)) ?? ""`. The difference between `null` and
  `""` is now visible in this one line.

### 3.4 `LoadSource` (DS5)

These are private overloads in `ProjectService`:

```csharp
private (ProjectPaths Paths, ITranslationSource Source) LoadSource(TranslationProject project);
private (ProjectPaths Paths, ITranslationSource Source) LoadSource(string slug); // store.Existing(slug)
```

- By project: `AnalyzeAsync`, `ReviewAsync`, `CheckLinesAsync`, `TrialsAsync`, and `RebuildOutputAsync`, which
  passes its `store.Load(slug) ?? project` with the comment kept.
- By slug: `SaveLineAsync`, `SaveTranslation`.

`TrialsAsync` uses only `.Chunks` of the source. `CheckLinesAsync` keeps its `as ILineRepairer` cast and its message.

### 3.5 `RunManifest.SetWarning` (D1)

```csharp
public static void SetWarning(IDictionary<string, string> warnings, ChunkId id, string? warning); // null removes
public static void SetWarning(ProjectPaths paths, ChunkId id, string? warning); // load; no run → nothing; set; save
```

- `ExecuteAsync` uses the dictionary overload. Its `warnings` can belong to a manifest kept in memory, or to a
  trial's local dictionary.
- `RetranslateAsync` (only when it is not a trial), `RepairAsync` and `TranslationSources.Store` use the paths
  overload. It reads the manifest again, as all three do today.
- The private `TranslationRun.SetWarning` is deleted.

### 3.6 `NumberedLines.TryParse` (D5)

```csharp
public static bool TryParse(string response, int count,
    [NotNullWhen(true)] out IReadOnlyList<string>? lines, [NotNullWhen(false)] out string? error);
```

`TryParse` catches exactly `NumberedLinesException or EmptyResponseException`, and `error` is that exception's
`Message`. The four call sites keep their messages:

- `CheckEdit`: "Not saved, the numbered lines are broken: {error}"
- `CheckLine`: "Not saved: {error}". It makes two calls, for the stored text and for the read-back.
- `RepairAsync`: returns the chunk unchanged.
- `StoredBatches`: skips the batch.

`StringTableSource.cs` has six `Parse` calls in five places; the four places above hold five of the calls. The call at
`StringTableSource.cs:484` (inside the batch translation) is not changed. It catches only
`NumberedLinesException`, salvages, then rethrows, and an empty answer must keep propagating there.

### 3.7 `ProfileStore.Clone` (F4/DS11)

`var source = this.Existing(id);` replaces the `ArgumentException`, and the `ProfileStoreGuards` doc comment becomes
"The one 'not found' refusal of the profile store." Today it says "worded like the project store's", which is not
true. The profile and project texts stay worded differently.

**Q1 (open).** Should the two "not found" texts read alike, for example "Profile not found: {id}" next to "Project not
found: {id}"? It matters because it would be a second visible change, and `Jobs.Refusals` asserts "There is no
profile nope.". Recommendation: no. Keep "There is no profile {id}.": the gain is cosmetic, and the change would
touch a scenario and the page text.

### 3.8 Tests

- **T6 `Refusal`.** A scenario-scoped context class (Reqnroll context injection: one instance per scenario, shared by
  every step class that asks for it in its constructor) with `Exception? Last`,
  `void Attempt(Action request, params Type[] kinds)` and `Task AttemptAsync(Func<Task> request, params Type[] kinds)`.
  - A thrown exception is recorded when it is assignable to one of `kinds`; any other exception propagates.
  - The async form is needed by `ProjectServiceSteps.AttemptAsync` (which keeps its own `_saved` flag) and by
    `EngineServiceSteps.WhenTestTranslation`.
  - `JobSteps`, `ProjectServiceSteps` and `EngineServiceSteps` record into it.
  - A new `RefusalSteps` class holds the two `Then` bindings and reads `Refusal.Last`: `the request is refused with {}`
    and `the request is refused for the changed settings {}`. Both move there from `JobSteps`.
  - The old bindings `the change is refused with {}` (`ProjectServiceSteps`) and `the engine page refuses with {}`
    (`EngineServiceSteps`) are deleted, not renamed, so the phrase is bound only once.
  - The rows that used them are renamed: 3 in `Projects.feature` (lines 379, 428, 437) and 5 in `Engine.feature`
    (lines 233, 238, 243, 248, 252).
  - The issue file and `test-quality.md` T6 say "one `the refusal reads {}`". That phrase is already bound in
    `StringTableSteps.cs:303` with another meaning (the message of a bad numbered answer), so the shared phrase is
    `the request is refused with {}`.
  - The "no refusal" assertion of `ProjectServiceSteps` reads `Refusal.Last`.
  - The other `_refusal` fields (StringTable, Supporting, Language, Download, Project, ServerArgument) stay: they catch
    other exception types or compare with `Contain`, so merging them would change what they check.
- **T5.** `JobSteps` sets `_clock.SetLocalTimeZone(TimeZoneInfo.Utc)`. The scenario asserts the literal text
  through the existing `the exit question is {}`, and `the exit question announces the start time {}` is deleted. The
  culture stays pinned by `InEnglish`.
- **T8.**
  - `RunContext.Project` starts with `ProfileId = DefaultProfileId`, a constant that `Profile` also uses for its id. A
    property initializer cannot read the `Profile` property, hence the constant.
  - `DriftSteps.Stored()` and `JobSteps.Start()` save `context.Project` as it is, with no substitution.
  - `JobSteps.Start()` also saves `_second` as it is. It is derived from `context.Project`, so it already carries the
    id.
- **Test-side DRY.**
  - `RunContext.StoreProject()` stores the scenario's project under its folder name, writes the glossary, and returns
    the `FileProjectStore` over the projects root. `JobSteps.Start` and `DriftSteps.Stored` use it.
  - `TestStores.Projects(TempFolder temp, IFolderRecycler? recycler = null, TimeProvider? clock = null)` returns the
    store over `temp.File("projects")` that `ProjectSteps`, `ProjectServiceSteps` and `SupportingSteps` build three
    times today.
    - `ProjectSteps` passes its own `RecordingFolderRecycler`, because it asserts on `Recycled`.
    - The other two use the default: a `RecordingFolderRecycler` over `temp.File("bin")`.
  - `RunContext.StoreProject()` stays a separate helper on purpose. It roots the store at the parent of `Paths.Root`,
    which in book scenarios is not `temp.File("projects")`.
- **Held engine start.** `FakeLlamaServerHost.HoldFirstStart` (bool). When it is set, the first `StartAsync` counts
  the start, waits until its token is cancelled, and then throws `OperationCanceledException`. It must not return
  normally: `EnsureEngineAsync` would then fail the job with "The engine did not start" instead of yielding. Later
  starts behave as they do today.

## 4. Edge Cases & Risks

- **Behaviour must not move with the code.** The `Jobs.*`, `Run.*` and `StringTable.*` scenarios are the safety net,
  and the suite has to stay green after each task. Watch three things in particular:
  - the restart-once condition (`wasReady && attempt == 1 && !ct.IsCancellationRequested && not yielded &&
    engine Failed`);
  - `plan with { FromScratch = false }` on the restart;
  - the yield during the engine start (only `yieldAt` cancelled, not `ct`).
- **Phase callback after a stop.** `SetPhase` → `Update` ignores changes once the phase is `Stopping` or `Yielding`,
  as today. The runner calls the callback from the worker thread; `Update` takes the lock, as today.
- **Log category.** The job's log lines (retry notes, rejected answers, the engine restart, the title note, output
  notes) move from the `JobService` category to `JobRunner` in the app log. The texts stay the same. Nobody parses
  these lines, so the move is accepted.
- **`ProgressMeter` arithmetic.** Use the same division as today (`TimeSpan / int * int`) so that the
  `Run.RemainingTime` values stay exact.
  - "Nothing estimated before the first unit": with 0 units, `Estimate` returns `(null, null)`.
  - "A chunk already on disk gives no estimate" follows from that, because chunks read from disk add nothing.
  - A repair chunk with nothing asked adds time but no units, as today.
- **`TryParse` and exceptions.**
  - Only the two exception types are caught, so any other exception still propagates.
  - In `CheckLine`, `NumberedLines.Format` can throw `ArgumentException` for a line break. The new text is pre-checked
    ("Not saved, a line cannot hold a line break."). `Format` itself stays outside `TryParse`, so any other
    `ArgumentException` (e.g. a stored line with a lone `\r`) propagates as it does today.
- **`GlossaryFile.Write` with `null`.** `RestoredSettings.Glossary` is a non-null `string` (`run.Glossary ?? ""`), so
  no caller passes `null`.
- **T5 time zone.**
  - `JobSteps` sets `_clock.SetLocalTimeZone(TimeZoneInfo.Utc)` once, explicitly. The fake's default is probably UTC
    too (Phase 3 confirms this by reading it once), but the literal depends on the zone, so it is set on purpose.
  - 2026-12-07 is a Monday, so the literal is "Mon 14:00".
  - In production `TimeProvider.System.LocalTimeZone` is `TimeZoneInfo.Local`, the same zone `LocalDateTime` uses
    today.
- **T8 fallout.**
  - No step creates `context.Project` with `new()`; the initializer is the only one.
  - No step changes `context.Profile.Id`, and `RunFingerprint` holds no profile id.
  - A project that points at a missing profile now fails with "There is no profile ..." instead of being substituted
    silently. That is the point of T8.
- **Held engine start.** The waiting start must honour its token, or a scenario hangs until the 10 s timeout and the
  `[AfterScenario]` stop. The first start is counted at entry, so "started 2 times" means the cancelled start plus
  the trial's start. The full run resumes on a ready engine and does not start it again.
- **Concurrency.** `JobRunner` holds no mutable state. One job runs at a time (the worker loop), and `JobGate` still
  separates the job from the Setup page's test translation.
- **Memory.** The runner keeps the `using` scopes of the code it receives (sleep block, gate, linked token sources).
  The `Running` tokens stay owned and disposed by `JobService`.

## 5. Verification Strategy — Rules & Examples

No rule is new and no rule's wording changes. Example Mapping is light: only new example rows under existing rules,
merged outlines, and a renamed step phrase. The suite is the check for the refactor tasks. Each task ends with a green
build and suite, and every new example is turned red once by hand (the done note says how).

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Jobs.StepAside` | Changed (U1) | string table "Das ist ein Test." (4 words and a full stop: the `unchanged` suspect, `SuspectLines.cs:43`), `batch 1 is stored as "[1] Das ist ein Test."` → a repair of "book" is asked → the repair of "book" ends "Fixed 1 chunk: 1 line handled again, 0 still not translated."; engine started 1 time | — ("Alpha" is not a suspect line: it would end "Nothing to fix.") | `Jobs.feature` |
| `Jobs.StepAside` | Changed (`[MED]` row) | book of 3 chunks, first engine start held → queued, engine starting, trial of 1 asked → trial ends "Done: trial 1/3."; full run succeeds; engine started 2 times; model asked 4 times | — | `Jobs.feature` |
| `Diagnostics.RejectedAnswerFile` | Changed (`[MED]` row) | string table "Alpha", "Beta", model answers once "[1] x" → "book" queued → full run succeeds; the rejected answers folder holds "book-0001_0001-20261207-120000000-a1.txt" | Q2: this rule or a `Jobs` rule (recommendation: this rule, its wording "A rejected answer is saved as one file…" covers it; the rule's `Background` only builds an unrelated answer object) | `Diagnostics.feature` |
| `Jobs.ExitQuestion` | Changed (T5) | scheduled for "2026-12-07 14:00" (UTC, local zone UTC) → exit question is "The queue waits to start at Mon 14:00. Exit anyway?" | — | `Jobs.feature` |
| `Jobs.Settle` | Changed (T7) | one outline, `<stop>`: "the user pauses the job queue" / "the app exits" → ends "Paused.", entry waiting at the head, queue paused | — | `Jobs.feature` |
| `Jobs.Refusals` | Changed (T7) | one outline, `<request>`: `"book" is queued` / `a retranslation of chunk 1 of "book" is asked` → refused for "GlossarySha256"; the repair scenario stays apart (other `Given`) | — | `Jobs.feature` |
| `Projects.BusyRefusal`, `Engine.*` rows using the old phrases | Changed (T6, phrase only) | same rows, `the request is refused with {}` | — | `Projects.feature`, `Engine.feature` |

New step phrases, and why each one is needed (they also go into the done notes):

- `the first engine start waits until it is cancelled` (`JobSteps`): no existing step holds the engine start. The
  model-hold steps hold a request, not the start.
- `the engine is starting` (`JobSteps`): waits until the host has entered the held start (`_host.Starts == 1`).
  - The phase is not the condition. `TakeNext` creates the job already in `JobPhase.StartingEngine`
    (`JobService.cs:323`), so the phase is true before the runner reaches `StartAsync`. It also turns to `Yielding`
    once the trial is asked.
  - `request {int} is under way` cannot express a moment before the first request.

No new phrase for the rejected-answer folder:

- The existing `the rejected answers folder holds {}` (`DiagnosticsSteps`) reads `temp.File("rejected")`, which is
  the folder `JobSteps` gives `JobOptions.RejectedFolder`.
- A new phrase `the rejected answers folder holds {int} file(s) of {}` would match both bindings (`{}` is anonymous),
  and Reqnroll would report the step as ambiguous.
- The file name is deterministic: slug `book` (the string table project folder), the fake clock at 12:00 UTC with the
  local zone UTC (T5), chunk `0001_0001`, attempt 1. For this, `JobSteps` gives the `JobRunner` the fake `_clock` as
  its `TimeProvider`.

Deleted phrases:

- `the change is refused with {}`, `the engine page refuses with {}`: T6.
- `the exit question announces the start time {}`: T5.

Accepted without a scenario:

- **F4.** `JsonProfileStore` has no feature yet (backlog: a `Profiles.*` rule; `test-quality.md` §6.6). The change is
  one line through a guard that is already covered, and both callers show `ex.Message`. A manual check on the Profiles
  page is not needed, because the text it would show already comes from the covered guard.
- **The refactors (DS2, D6/S2, DS4, DS5, D1, D5).** No behaviour changes. The existing scenarios cover the moved
  code: `Jobs.*`, `Run.RemainingTime`, `Run.SettingsDrift`, `StringTable.ReviewSave`, `StringTable.LineEdit`,
  `StringTable.Repair`, `StringTable.StoredCheck`. Coverage of `JobRunner.cs` is measured in Phase 5. It should match
  the coverage of the moved `JobService` lines, plus U1 and the two new rows.

Commands: `dotnet build BookTranslator.slnx`, `dotnet test BookTranslator.slnx`, and the overview regeneration from
`CLAUDE.md` Phase 3. `Meta` must stay green.

## 6. Diagrams

Components after the cut (new parts marked):

```plantuml
@startuml
left to right direction
package "Core/Jobs" {
  [JobService] as JS
  [JobRunner] as JR
  [JobGate] as JG
}
package "Core/Translation" {
  [TranslationRun] as TR
  [ProgressMeter] as PM
  [RunSettings] as RS
  [GlossaryFile] as GF
  [RunManifest] as RM
}
[ILlamaServerHost] as EH
JS --> JR : RunAsync(JobRequest)
JS --> RS : EnsureNoDrift (button)
JR --> RS : EnsureNoDrift (run)
JR --> JG : Enter
JR --> EH : StartAsync
JR --> TR : Execute / Retranslate / Repair
TR --> PM : Add / Estimate
TR --> GF : Read
TR --> RM : SetWarning
RS --> GF : Read / Write
note right of JR : new (DS2)
note right of PM : new (D6)
note right of GF : new (DS4)
@enduml
```

One full-run job, who does what:

```plantuml
@startuml
participant JobService as JS
participant JobRunner as JR
participant RunSettings as RS
participant ILlamaServerHost as EH
participant TranslationRun as TR
JS -> JS : TakeNext (under the lock)
JS -> JR : RunAsync(job, SetPhase, progress, ct, yieldAt)
JR -> RS : EnsureNoDrift(slug)
JR -> EH : StartAsync(profile) when the model is needed
JR -> JS : phase(Translating)
JR -> TR : ExecuteAsync(plan, progress, ct, yieldAt)
TR --> JR : RunResult
JR --> JS : ("Done: ...", result)
JS -> JS : Outcome, Settle, LastOutcome
note over JS : catch blocks stay here:\nPaused / Stopped / Removed / yielded
@enduml
```
