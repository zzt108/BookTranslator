# Test quality — DRY SOLID refactor, part 2 (Phase 5)

Scope: the scenarios and step code in `git diff main` on `feature/dry-solid-part-2` (working tree), checked against
the test quality checklist (`test-review` skill, `process.md` §5), plus the coverage of the changed production files
(§11). Findings already in `review.md` are referred to, not repeated. IDs here are `TQ<n>`, so they do not clash with
the spec's `Q1`/`Q2` or `review.md`'s `R<n>`.

## 1. Summary & verdict

**Verdict: the tests are sound; two follow-ups are worth a task (TQ-C1, TQ-C2), the rest are `[LOW]`.**

- `dotnet test BookTranslator.slnx`: **964/964 green** (with coverage collection). `dotnet build BookTranslator.slnx`
  fails only in `BookTranslator.App`: the running app (`BookTranslator`, PID 51028) locks
  `src/BookTranslator.App/bin/Debug/net10.0-windows/BookTranslator.Core.dll` (MSB3027). Core and Specs build with 0
  errors; `review.md` built the App to a separate `--artifacts-path`.
- The new examples (U1, held engine start, rejected-answer folder, T5 literal, the two T7 outlines) all assert exact,
  literal values: messages, file names, counts. No oracle recomputes production formatting any more (part 1's T5 is
  gone with the deleted `announces the start time` step).
- The shared `Refusal` context and `RefusalSteps` bind each refusal phrase once and compare the whole message
  (`Be`, not `Contain`), which closes part 1's T1/T3 pattern for the three migrated step classes.
- Coverage met the spec's expectation (§5): `JobRunner.cs` is 97.3 % lines, and three `[MED]` rows of part 1 are
  closed (rejected-answer folder, trial during the engine start, the repair's result message).
- The one gap the spec did not foresee: spec §5 counts the DS5 code as covered by the `StringTable.*` scenarios, but
  those drive `StringTableSource` and `TranslationSources` directly. **No test runs `ProjectService.LoadSource`**
  or any of its seven callers (TQ-C1).

## 2. Checklist findings (only the items that fail)

### TQ1 — `the engine is starting` opens with an assertion that cannot fail (`[LOW]`, items 1, 9)

**Where:** `JobSteps.WhenEngineStarting`, `Jobs.Should().NotBeNull();`.

**Evidence:** `Jobs` is `_jobs ??= Start()`, so it is never null; the step before it (`"book" is queued`) has already
started the service. The line reads as a check and checks nothing.

**Proposal:** delete the line; `WaitFor(() => _host.Starts == 1, ...)` is the whole step. Cost: one line.

### TQ2 — The local-zone comment in `JobSteps.Start()` names one of its two users (`[LOW]`, item 6)

**Where:** `JobSteps.Start()`, `_clock.SetLocalTimeZone(TimeZoneInfo.Utc); // the start time of the exit question is
written in this zone`.

**Evidence:** The new `Diagnostics.RejectedAnswerFile` example asserts
`"book-0001_0001-20261207-120000000-a1.txt"`. `JobRunner.SaveRejected` names the file from `time.GetLocalNow()`, so
that literal depends on the same zone. Someone who moves the zone into the exit-question step only, as the comment
suggests is safe, would make the Diagnostics example follow the fake's default zone instead. (It is UTC today, so the
example would still pass by luck.)

**Proposal:** "the exit question's start time and the rejected answers' file names are written in this zone". Cost:
one line.

### TQ3 — `Refusal.Last` is never cleared, and three step classes now share it (`[LOW]`, item 1)

**Where:** `tests/BookTranslator.Specs/Steps/Refusal.cs`.

**Evidence:** `Attempt` / `AttemptAsync` overwrite `Last` on a refusal but leave it alone on success. Before T6 each
class had its own `_refusal` with the same habit; now `JobSteps`, `ProjectServiceSteps` and `EngineServiceSteps`
write into one instance. A `Then the request is refused with "X"` therefore passes on any refusal "X" recorded
earlier in the scenario, by any of the three classes, also when the `When` it follows succeeded. The reverse case
fails loudly (`the change is saved` after an earlier refusal), so only the first direction is a silent-green risk.
No scenario today attempts twice with the same message, so no current test is wrong.

**Proposal:** clear `Last` at the start of `Attempt` and `AttemptAsync`, so the assertion always reads the latest
attempt. Cost: two lines; the suite should stay green as is (verify).

Thread visibility of `FakeLlamaServerHost.Starts` in `the engine is starting`: see `review.md` R4 (Info, no change).

## 3. Vocabulary, silent-green cells, declarative steps

- **Vocabulary.** Two new phrases, both with reasons in the done note of task 17: `the first engine start waits until
  it is cancelled` and `the engine is starting`. Three phrases deleted (`the change is refused with {}`,
  `the engine page refuses with {}`, `the exit question announces the start time {}`); each is gone from `tests`
  (`review.md` §2). `the request is refused with {}` and `the request is refused for the changed settings {}` are
  bound once, in `RefusalSteps`. The steps are thin: `RefusalSteps` asserts only, `Refusal` records only.
- **Cells.** Every new text cell is quoted. The two T7 outlines put step text in a cell (`<stop>`, `<request>`), as
  `Projects.feature` already does for `<change>`. A typo there gives an undefined step, and `reqnroll.json` sets
  `missingOrPendingStepsOutcome` to `Error`, so it fails the run instead of passing silently.
- **Culture and zone.** The exit question is read through `InEnglish` (culture) with the fake clock's zone set to UTC
  (zone); the literal "Mon 14:00" is independent of the machine. The rejected-answer file name is built with the
  invariant culture; its zone dependence is TQ2.
- **Declarative.** The new scenarios read as behaviour. "A trial asked while the engine starts drops the start and
  goes first" asserts "goes first" only indirectly, but tightly: the held start ends only through a cancellation, so
  the full run cannot translate before the trial; "started 2 times" and "asked 4 times" rule out a second start and
  a repeated chunk. No finding.
- **Near-duplicates.** The two T7 merges leave no pair of scenarios that differ in one input. The repair scenario of
  `Jobs.Refusals` stays apart for a good reason (another `Given`).

## 4. Rules overview

`.doc/rules-overview.md` matches the diff: the `Meta` scenarios pass, and the four changed rows agree with the feature
files. `Diagnostics.RejectedAnswerFile` 6 → 7 scenarios (8 test cases); `Jobs.Settle` 6 → 5 scenarios (6 test cases:
one outline with 2 examples); `Jobs.StepAside` 6 → 8; `Jobs.Refusals` 6 → 5 scenarios (7 test cases). No rule wording
changed; no rule became ❌ or `@partial`.

## 5. Coverage

Command (results outside the repo, in the session scratchpad):

```powershell
dotnet test BookTranslator.slnx --no-build --collect "Code Coverage;Format=cobertura" --results-directory <scratchpad>\cov
pwsh -File ~\.claude\skills\test-review\templates\coverage\Get-CoverageSummary.ps1 -Path <scratchpad>\cov -Base main
```

Totals: `BookTranslator.Core` **89.8 % lines (4133/4603), 83.2 % branches (2392/2875)**. Part 1, round 2:
89.5 % / 82.9 %. No changed file dropped.

| File | Lines (part 1 round 2 → now) | Branches |
|---|---|---|
| `Jobs/JobService.cs` | 85.8 → 85.9 % | 74.5 → 71.8 % (fewer branches: the execution block left; no changed line is partial) |
| `Jobs/JobRunner.cs` | new → 97.3 % | 89.1 % |
| `Projects/ProjectService.cs` | 26.9 → 27.5 % | 12.5 % |
| `Engine/ProfileStore.cs` | 2.0 → 2.0 % | 7.7 → 8.3 % |
| `Translation/TranslationRun.cs` | 99.6 % | 90.0 % |
| `StringTables/StringTableSource.cs` | 98.1 % | 88.6 % |
| `StringTables/NumberedLines.cs`, `Translation/RunManifest.cs`, `RunSettings.cs`, `TranslationSource.cs`, `GlossaryFile.cs`, `ProgressMeter.cs` | 100 % | 75–100 % |

**Closed since part 1** (the moved `JobService` lines are now in `JobRunner.cs`):

- rejected answers saved to `JobOptions.RejectedFolder` (`[MED]`, part 1 §5): `JobRunner.cs:49-57` covered by the new
  `Diagnostics.RejectedAnswerFile` example, except the "not saved" log line (TQ-C5);
- a trial asked while the engine starts drops the start (`[MED]`, part 1 §5): `JobRunner.cs:66-72` covered by the
  held-start example, except the stop branch (TQ-C2);
- the result message of a repair that fixed lines (`[MED]`, part 1 §6.6, U1): `JobRunner.cs:86-90` covered.

The JobRunner expectation of spec §5 holds: the moved lines are covered as before, plus these three.

### Risk table (changed code only)

| ID | Location | What the code does | Risk if it is wrong | Severity | Proposal |
|---|---|---|---|---|---|
| TQ-C1 | `Projects/ProjectService.cs:178-195, 247-253` | `SaveLineAsync` and `SaveTranslation` load the source through `LoadSource(slug)`: `store.Existing(slug)` → `Paths(project.Slug)` (before DS5: `Paths(slug)`) | a line or chunk edit is saved into another folder than the project's, or fails, on the Review tab | `[MED]` | one example through `ProjectService.SaveLineAsync` on an idle string-table project (it runs both `LoadSource` overloads), under `StringTable.LineEdit`; needs a stored string-table project in the `ProjectServiceSteps` store (probably one new `Given`, reason in the done note). Alternative: accept with the reason in `review.md` §2 (`FileProjectStore.Load` sets `Slug = slug`). Part 1 accepted these idle paths as `[LOW]` delegations; DS5 added the slug → project → paths step, and spec §5 counts them as covered, which they are not. |
| TQ-C2 | `Jobs/JobRunner.cs:70` (partial) | the engine start ends by `ct` (the user pauses or stops while the engine starts), not by `yieldAt` | the stop is taken for a yield: the job steps aside and comes back instead of ending "Paused." | `[MED]` | scenario under `Jobs.Settle`: `the first engine start waits until it is cancelled`, `"book" is queued`, `the engine is starting`, `the user pauses the job queue` → ends "Paused.", entry waiting at the head and the queue paused. Existing steps only. |
| TQ-C3 | `StringTables/StringTableSource.cs:107-108` | `CheckLine`: the stored text of the chunk does not parse → "Not saved: {error}" (changed by D5) | a line edit over a broken stored batch is not refused, or refused with the wrong text | `[MED]` | example under `StringTable.LineEdit`: batch stored with a missing line, a line edit → refused with the exact `NumberedLines` message. (The read-back refusal at lines 112-114 is covered.) |
| TQ-C4 | `Projects/ProjectService.cs:115-131, 146-168, 197-211, 233-245` | `AnalyzeAsync`, `ReviewAsync`, `CheckLinesAsync`, `TrialsAsync`, `RebuildOutputAsync` via `LoadSource(project)` | wrong or missing data on the Source, Review and Trial tabs; for the rebuild, see part 1's output-lock row | `[MED]` (pre-existing) | accept, unchanged from part 1: the read-only views wait for S3, and the output lock (`[HIGH]`, part 1 §5) stays parked; DS5 only replaced their load line. TQ-C1's scenario would cover `LoadSource(project)` too. |
| TQ-C5 | `Jobs/JobRunner.cs:53-54` | rejected answer not saved → warning log | a missing log line | `[LOW]` | accept: log only; `RejectedAnswerFile.Write` returning null is covered by "A save that fails returns no file name". |
| TQ-C6 | `Jobs/JobRunner.cs:93-94` | title note of a full run → warning log | a missing log line | `[LOW]` | accept: log only (part 1 §6.6 accepted the same line in `JobService`). |
| TQ-C7 | `Jobs/JobRunner.cs:117` (partial) | "The engine did not start" when the failed status carries no failure | a message with an empty tail | `[LOW]` | accept: the `?.` guard; `Trim()` keeps the text clean. |
| TQ-C8 | `Translation/TranslationRun.cs:130-131` | `PrepareStore` refuses `FromScratch` for a full run | an impossible plan runs | `[LOW]` | accept: unreachable by design (only trials set `FromScratch`, the restart clears it); moved unchanged. |
| TQ-C9 | `Translation/TranslationRun.cs:168, 350` (partial), `293` (partial) | the tokens-per-second fallback when the model reports no speed; `progress?.` in `RepairAsync` | a wrong speed in the job panel; no report without a progress sink | `[LOW]` | accept: display only, moved unchanged. `review.md` R1 sits at line 168, and a fake clock that does not move between statements cannot check R1 anyway. |
| TQ-C10 | `Translation/RunSettings.cs:28` (partial) | `EnsureNoDrift`: the null branch of `is { Count: > 0 }` | — | `[LOW]` | accept: `Drift` never returns null. |
| TQ-C11 | `StringTables/NumberedLines.cs:72` (partial) | `TryParse`: the `when` filter rejects any other exception type | another exception is swallowed | `[LOW]` | accept: `Parse` throws only the two caught types today (read: lines 38-58). The filter is what keeps a future exception propagating (spec §4). |
| TQ-C12 | `Engine/ProfileStore.cs:61` | `Clone` refuses a missing profile through `this.Existing(id)` (F4) | a wrong refusal text on the Profiles page | `[MED]` (pre-existing) | accepted by spec §5 ("Accepted without a scenario"); backlog: `Profiles.*` rule (part 1 §6.6). |

### Changed files with no coverage data

- `src/BookTranslator.App/Program.cs` (`BookTranslator.App` is referenced by no test project): two registrations,
  `RunSettings` and `JobRunner`. `[LOW]`: `Program.cs:134` resolves `JobService` at start-up, so a missing
  registration fails at once, loudly, with no data at risk. Nobody has started the app on this code yet: the running
  instance (PID 51028) holds the old `BookTranslator.Core.dll`. **Proposal:** close it, build in place and start the app
  once before the merge.

## 6. Recommended follow-ups

1. TQ-C2: the "pause while the engine starts" scenario under `Jobs.Settle` (existing steps, cheap with the new
   `HoldFirstStart`).
2. TQ-C1: one `SaveLineAsync` example through `ProjectService`, or accept with the written reason.
3. TQ-C3: the "stored batch is broken" example under `StringTable.LineEdit`.
4. TQ1, TQ2, TQ3: three small step-code fixes; they can ride along with `review.md` R1/R2.
5. Start the app once on this code (Program.cs row).
