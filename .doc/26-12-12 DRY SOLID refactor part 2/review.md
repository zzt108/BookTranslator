# Review — DRY SOLID refactor, part 2 (Phase 4)

Two rounds: round 1 (sections 1–5) reviewed tasks 1–22; round 2 (section 6, at the end) reviews the Phase 4–6
follow-ups, tasks 23–35 (commit `aacf2c2`).

Scope: `git diff main` on `feature/dry-solid-part-2` (working tree, nothing committed yet beyond the docs commit),
compared with `spec.md`. Abbreviations: DRY (Don't Repeat Yourself), SRP (Single Responsibility Principle), ETA
(Estimated Time of Arrival).

## 1. Summary & verdict

**Verdict: ready to merge after the optional fix R1.** No blocking finding.

- `dotnet build BookTranslator.slnx`: 0 warnings, 0 errors (App included, built with a separate `--artifacts-path`
  because the running app locks `bin`).
- `dotnet test BookTranslator.slnx`: **964/964 green**, `Meta` included (so `.doc/rules-overview.md` matches the
  feature files). The suite was 961 before the feature: +3 new examples (U1, held engine start, rejected-answer
  folder); the two T7 merges kept the test-case count and removed two scenario definitions.
- Run with `--artifacts-path` outside the repo, the two `Meta` scenarios fail with "Repository root not found": they
  look for `BookTranslator.slnx` above the test binaries. That is the test setup, not a defect; run the suite in place.
- The moved code was compared line by line with the old code: `JobRunner.RunAsync` against the old
  `JobService.RunAsync`, the split `ExecuteAsync` against the old loop, the four `TryParse` sites, both `SetWarning`
  families, `LoadSource` and `GlossaryFile`. The only behavioural difference found is R1 (a timestamp taken a few
  statements earlier).

## 2. Spec compliance checklist

| Spec item | Status | Note |
|---|---|---|
| §3.1 `JobRunner` + public `JobRequest`, everything listed moves | ✅ | Restart-once condition, `plan with { FromScratch = false }` and the yield during the engine start are byte-for-byte the same, apart from `_engine` → `engine` and `SetPhase` → `phase`. |
| §3.1 `JobService` keeps queue, catch blocks, `Settle`, exit, button checks | ✅ | Constructor as specified; no `ILlamaServerHost`, `TranslationRun`, `JobGate`. The unused `_options` field is gone; the `options` parameter stays for `QueueJson`, as §3.1 says. |
| §3.1 progress created in `ExecuteJobAsync` | ✅ | One `SyncProgress` per job instead of one per attempt; `SyncProgress` holds no state, so this is the same. |
| §3.1 `RunSettings.EnsureNoDrift`, DI singleton, shared instance | ✅ | `Program.cs` registers `RunSettings` and `JobRunner`; no `new RunSettings` in `src`. |
| §3.2 `ProgressMeter`, per run, same division | ✅ | `Repair` adds `result.Asked` for every chunk; `asked` only grew in the `else` branch, where `Asked > 0`, so the estimate is the same. |
| §3.2 `ExecuteAsync` split, state in a private nested class, side-effect order | ✅ / R1 | Steps `PrepareStore`, `ProposeTitleOnceAsync`, `AdvanceManifest`, `ProgressOf`, `Finish`; `RunState`. Order of the five listed side effects unchanged. R1: the run's start timestamp moved earlier. |
| §3.3 `GlossaryFile`, `RunPlan.ReadGlossary` deleted | ✅ | `glossary.txt` occurs once in `src` (`ProjectPaths`). `ReadGlossary` keeps `""`. |
| §3.4 `LoadSource` overloads, 7 methods | ✅ | `FileProjectStore.Load` sets `Slug = slug`, so `LoadSource(slug)` → `Paths(project.Slug)` is the same folder as the old `Paths(slug)`. |
| §3.5 `RunManifest.SetWarning`, two overloads; private one deleted | ✅ | |
| §3.6 `NumberedLines.TryParse`, four sites, line 484 untouched | ✅ | `Format` stays outside, as before; it only throws `ArgumentException`, which was never caught. |
| §3.7 `ProfileStore.Clone` via `Existing`, doc comment | ✅ | Q1 kept as recommended. |
| §3.8 T6 `Refusal` + `RefusalSteps`, old phrases deleted, 3 + 5 rows renamed | ✅ | Each phrase bound once; the other `_refusal` fields stay. |
| §3.8 T5 local zone via `_time.LocalTimeZone`, literal asserted | ✅ | Razor pages untouched. |
| §3.8 T8 no hidden profile substitution | ✅ | `RunContext.DefaultProfileId`; grep finds no `ProfileId = context.Profile.Id`. |
| §3.8 test DRY: `RunContext.StoreProject()`, `TestStores.Projects` | ✅ / R3 | `MetadataSteps` uses `StoreProject()` too (decided in task 8). |
| §3.8 held engine start | ✅ | `Task.Delay(Timeout.Infinite, ct)`: ends only by cancellation, never returns normally. |
| §5 new examples (U1, held start, rejected-answer folder, T5, T7) | ✅ | Each turned red once by hand (todo done notes). |
| §2 affected files | ✅ | `git diff --stat` holds exactly the files of §2, plus the overview, the marker `.version/pr-27` and `todo.md`. |

## 3. Findings

### R1 — The tokens-per-second fallback starts its clock earlier than before (Low)

**Where:** `TranslationRun.ExecuteAsync` / `RunState.Started`.

**Evidence:** The old loop took `started = time.GetTimestamp()` after `planned` and `remainingWords` were computed.
`RunState` now takes it in its initializer, before those two lines. `remainingWords` calls `store.Exists` once per
planned chunk, so for a large string table the elapsed time of the first chunks also holds that file check time.

**Effect:** Only the fallback `tokens / elapsed` in `ProgressOf` uses `Started`, and only while the model reports no
`TokensPerSecond`. The shown speed is a little lower at the start of a run; the remaining time and the manifest are not
affected. No scenario sees it (the fake clock does not move between those statements).

**Proposal:** Build `RunState` after `remainingWords`, keeping the `OpenManifest` call (it saves the manifest) where it
is now in a local:

```csharp
var manifest = plan.IsTrial ? null : OpenManifest(plan, glossary, source);
var planned = ...;
int remainingWords = ...;
var state = new RunState(time, project, manifest);
```

Cost: three lines. Benefit: the split is then exactly the old behaviour, which is what the spec promised.

### R2 — `JobOptions` doc comment still names only the job service (Nit)

**Where:** `JobService.cs`, `/// <summary>What the job service needs of the app's settings and folders.</summary>`.

**Evidence:** After the cut, `JobRunner` reads `RejectedFolder`, `Languages` and `FakeModel`; `JobService` reads only
`QueueJson`.

**Proposal:** "What the job service and its runner need of the app's settings and folders." Optionally move the record
to `JobRunner.cs`, since most of its members serve the runner. Cost: one line.

### R3 — `MetadataSteps` now also writes the glossary file (Info)

**Where:** `MetadataSteps.Save` → `RunContext.StoreProject()`.

**Evidence:** The old inline code saved only the project. `StoreProject()` also writes `context.Glossary` when a
scenario set one, and the stored project now carries `ProfileId = "test"`.

**Effect:** None today: metadata saves read neither the glossary nor the profile. Recorded so a later metadata scenario
with a glossary is not surprised. No change proposed.

### R4 — `FakeLlamaServerHost.Starts` is read across threads without a memory barrier (Info)

**Where:** `JobSteps.WhenEngineStarting` → `WaitFor(() => _host.Starts == 1, ...)`.

**Evidence:** The worker thread increments `Starts`; the test thread polls it. The lambda is called through a delegate on
every poll, so the read is not hoisted in practice, and `ThenEngineStarts` already reads it the same way. If it ever
flakes, `Interlocked.Increment` / `Volatile.Read` is the fix. No change proposed.

### Accepted by the spec (not findings)

- The job's log lines moved from the `JobService` to the `JobRunner` category (§4, "Log category").
- F4 has no scenario (§5, "Accepted without a scenario").
- Coverage of `JobRunner.cs` is measured in Phase 5 (§5).

## 4. Recommended follow-ups

1. R1: build `RunState` after `remainingWords` (one task in `todo.md`, verification: suite green, `Run` filter green).
2. R2: reword the `JobOptions` comment (can ride along with R1).
3. Phase 5 (test review), if wanted: `JobRunner.cs` coverage against the moved lines, plus the new steps and the
   `Refusal` context.

## 5. Diagrams (as built)

Components after the cut. Same as spec §6; the only addition is the nested `RunState` that holds the loop state of
`ExecuteAsync`.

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
  [RunState (nested)] as ST
  [ProgressMeter] as PM
  [RunSettings] as RS
  [GlossaryFile] as GF
  [RunManifest] as RM
}
[ILlamaServerHost] as EH
JS --> JR : RunAsync(JobRequest, phase, progress)
JS --> RS : EnsureNoDrift (button)
JR --> RS : EnsureNoDrift (run)
JR --> JG : Enter
JR --> EH : StartAsync / Status
JR --> TR : Execute / Retranslate / Repair
TR --> ST : ExecuteAsync loop state
ST --> PM : one per run
TR --> PM : RepairAsync (own instance)
TR --> GF : Read
TR --> RM : SetWarning
RS --> GF : Read / Write
note right of ST : as built, not drawn in the spec\n(spec 3.2 names it in prose)
@enduml
```

One full-run job, as built. It matches the spec's sequence diagram; R1 sits in the `ExecuteAsync` box.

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
note right of TR : PrepareStore, RunState (R1: start time),\nloop: ProposeTitleOnce, model call,\nAdvanceManifest, ProgressOf; Finish
TR --> JR : RunResult
JR --> JS : ("Done: ...", result)
JS -> JS : Outcome, Settle, LastOutcome
note over JS : catch blocks stay here:\nPaused / Stopped / Removed / yielded
@enduml
```

## 6. Round 2 — follow-ups (tasks 23–35)

Scope: commit `aacf2c2` (tasks 23–34) plus the uncommitted `todo.md` change (task 35, the user's manual check),
compared with the findings they answer: `review.md` R1–R2, `test-quality.md` TQ1–TQ3 and TQ-C1–C3, `dry-solid.md`
DS10 and DS12–DS15, and the §5 backlog of `dry-solid.md`.

### 6.1 Summary & verdict

**Verdict: ready to merge.** No blocking finding; the three new findings are a Nit, a Nit and an Info.

- `dotnet build BookTranslator.slnx` in place (App included): 0 warnings, 0 errors.
- `dotnet test BookTranslator.slnx`: **967/967 green**, `Meta` included. 964 → 967: one example each for TQ-C1,
  TQ-C2 and TQ-C3.
- Round 1's R1 and R2 are fixed; R3 and R4 stay "no change", as proposed.
- The manual check of the DI registrations (`RunSettings`, `JobRunner`) was done by the user (task 35).

### 6.2 Compliance checklist

| Source finding | Task | Status | Note |
|---|---|---|---|
| R1 + DS15: `RunState` built after `remainingWords`, speed fallback inside `RunState`, comment on `Warnings` | 28 | ✅ | `manifest` is a local, `OpenManifest` still runs at the same point; `_started` is taken when `RunState` is built, i.e. after the `store.Exists` scan, as before the split. `ProgressOf` reads `state.Speed`. |
| R2 + DS10: `JobOptions` comment, unused `using` | 29 | ✅ | |
| DS12: dispatch by `job.Kind` | 30 | ✅ | `job.Chunk is` no longer in `JobRunner.cs`. A `Full` or `Trial` request never carries a `Chunk` (`JobService` lines 194, 309), so no path changes branch. See R7. |
| DS13: `WarningOf` / `WarningsOf` | 31 | ✅ / R5, R6 | No `GetValueOrDefault` on warnings left in `src` outside `RunManifest.cs`. |
| DS14: `StringTableSource.TextsOf` | 32 | ✅ | Three callers; the nested translator keeps its own list, as the task allowed. |
| TQ3: `Refusal` resets `Last` | 23 | ✅ | Both `Attempt` and `AttemptAsync`. |
| TQ1 + TQ2: no pointless assertion, zone comment | 24 | ✅ | |
| TQ-C2: pause during the engine start | 25 | ✅ | Existing steps only. Path checked: the pause cancels `ct`, so the `when (yieldAt… && !ct…)` filter in `JobRunner` does not match and the `OperationCanceledException` reaches `JobService`'s pause handling. |
| TQ-C3: line of a broken batch refused | 26 | ✅ | Asserts the message and that the batch is unchanged; red once through the first `TryParse` of `CheckLine`. |
| TQ-C1: line saved through `ProjectService.SaveLineAsync` | 27 | ✅ | One new `When` step, reason in the done note; it reuses `context.StoreProject()`, so the stored copy and `context.Paths` are the same folder. |
| §5 backlog: DS1, DS6 + S4, D2, D3, S3, S6, S7, coverage rows | 33 | ✅ | Eight entries in `.doc/plans-issues.md`, each with its evidence folder. |
| Overview regenerated, suite count noted | 34 | ✅ | `Meta` green. |

### 6.3 Findings

#### R5 — `WarningOf(WarningsOf(paths), id)` is composed at two call sites (Nit)

**Where:** `TranslationRun.RepairAsync` (line 270) and `TranslationSources` line edit (`TranslationSource.cs` line 100).

**Evidence:** Both load the manifest only to read one chunk's warning. A third overload
`RunManifest.WarningOf(ProjectPaths, ChunkId)` would turn each into one call.

**Proposal:** Optional. Two callers sit on the YAGNI (You Aren't Gonna Need It) line; leave it unless a third caller
appears. Cost: three lines.

#### R6 — `WarningsOf` returns a mutable `Dictionary` (Nit)

**Where:** `RunManifest.WarningsOf(ProjectPaths)`.

**Evidence:** Every caller only reads (`ILineRepairer.FindSuspects` and `FindTranslatedVia` take an
`IReadOnlyDictionary`). The dictionary is a fresh load, so a write would be lost silently rather than corrupt anything.

**Proposal:** Return `IReadOnlyDictionary<string, string>`, so a future caller cannot mistake it for the manifest's
live warnings (the `RunState.Warnings` comment exists for exactly that confusion). Cost: one word; no caller changes.

#### R7 — The new "a retranslation names its chunk" refusal has no scenario (Info)

**Where:** `JobRunner.RunAsync`, the `job.Chunk ?? throw` line.

**Evidence:** `JobService.Retranslate` always sets `Chunk`, so the app cannot reach the throw; only a hand-built
`JobRequest` (the record is public) can. It is a guard, not a rule.

**Proposal:** Accept without a scenario. If one is wanted, it needs a step that queues a raw `JobRequest`, which no
other scenario does.

### 6.4 Recommended follow-ups

1. R6 (one word) can ride along with the merge commit if wanted; R5 and R7 need nothing.
   **Done:** R6 applied (`WarningsOf` returns `IReadOnlyDictionary<string, string>`); build 0 warnings, 0 errors,
   suite 967/967 green.
2. Phase 5 for round 2 adds little: the three new examples were already written to close `test-quality.md` gaps.
   Recommendation: skip it, mark the PR ready for review. **Decided by the user:** skipped.

### 6.5 Diagrams (as built)

The run's speed and remaining time after task 28: `ProgressOf` only assembles, `RunState` owns the speed.

```plantuml
@startuml
participant TranslationRun as TR
participant RunState as ST
participant ProgressMeter as PM
TR -> TR : OpenManifest (saves run.json)
TR -> TR : planned, remainingWords (store.Exists scan)
TR -> ST : new RunState(time, project, manifest)
note right of ST : _started taken here\n(R1 fixed: after the scan, as before the split)
loop each chunk
  TR -> ST : Count(result)
  TR -> PM : Add(words, elapsed)
  TR -> ST : Speed
  ST --> TR : model average, else tokens / elapsed
  TR -> PM : Estimate(remainingWords)
end
@enduml
```

The job dispatch after task 30: by kind only.

```plantuml
@startuml
start
:EnsureEngineAsync when the model is needed;
if (job.Kind == Retranslate?) then (yes)
  if (job.Chunk set?) then (yes)
    :RetranslateAsync;
  else (no)
    :throw InvalidOperationException;
    note right: R7, unreachable from JobService
  endif
elseif (job.Kind == Repair?) then (yes)
  :RepairAsync;
else (Full or Trial)
  :ExecuteAsync;
endif
stop
@enduml
```
