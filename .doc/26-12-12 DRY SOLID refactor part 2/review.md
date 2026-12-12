# Review — DRY SOLID refactor, part 2 (Phase 4)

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
