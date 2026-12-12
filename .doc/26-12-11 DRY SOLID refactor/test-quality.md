# Test quality — App service logic to Core (DRY SOLID refactor, part 1)

Phase 5 test review, 2026-12-12. Scope: the scenarios and step definitions in the diff against `main`
(`Jobs.feature` new; `Projects.feature`, `Engine.feature` new rules; `JobSteps`, `ProjectServiceSteps`,
`EngineServiceSteps` new; `DriftSteps`, `ProjectSteps`, `Fakes` changed) and the coverage of the changed production
files. Findings already in `review.md` are referred to, not repeated.

## 1. Summary & verdict

The new tests do what the refactor wanted: they drive the real `JobService`, `ProjectService`, `EngineService` and
`RunSettings` instead of copies of their glue. The job harness is solid: no fixed sleeps, 10 s waits on observable
state, a held fake model request for the "in progress" moments, the loop cancelled and awaited after every scenario.
The 24 `Jobs` cases passed 5 runs in a row. Coverage confirms that the hard-to-reach branches are really hit: for
example `JobService.Settle` line 400 ("pause asked while the output was written") is covered, so that scenario is not
silently passing through another branch.

The weak spots are where the rule wording promises more than the scenarios check (T2, and F2 in `review.md`), one
loose assertion where an exact step already exists (T1), and the large untested part of the moved `ProjectService`
and `EngineService` (Coverage). The latter is not new: that code had no test at all on `main`; it is now measurable.

**Verdict: acceptable for merge; T1 and T2 are worth fixing in this feature, the coverage gaps are a backlog
decision.**

> **Round 2 (2026-12-12, after follow-up tasks 22–26): see §6.**

## 2. Checklist findings (only the items that fail)

### T1 — Drift refusals are checked with `Contain`, an exact step exists (`[MED]`, items 4, 10)

`Jobs.Refusals` "A book with a changed glossary is not queued" and "A retranslation with a changed glossary is
refused" use the new step `the request is refused naming "GlossarySha256"`, which only checks that the message
contains the text. A refusal listing several changed fields, or one that names `GlossarySha256` in an unrelated
message, stays green. `RunSteps` already has `the run is refused because {} changed`, which compares
`SettingsDriftException.Changed` exactly.

Proposal: assert the changed list exactly (reuse the existing phrase through a shared refusal state, or make the new
step compare `SettingsDriftException.Changed` with `Equal`), and drop `the request is refused naming`.

### T2 — `Jobs.StepAside` and `Jobs.Refusals` name the retranslation and the repair, no scenario runs them (`[MED]`, item 12)

`Jobs.StepAside`: "A trial, a retranslation or a repair ... a running full run steps aside for it". Only trials are
exercised. `Jobs.Refusals`: "A full run, a retranslation or a repair with changed settings is refused". The repair
refusal has no example. Coverage agrees: `JobService.Repair` (213-219), the success path of `Retranslate`
(208-209) and the job bodies of both (423-424, 461-474) never run. These are the paths that build the user-visible
messages "Chunk {n} translated again.", "Nothing to fix." and "Fixed {n} chunks: ...", and the one that keeps a stale
repair list from starting the engine (`TranslationRun.NeedsRepair`).

Proposal: add three examples (a retranslation of chunk 1 during a full run ends "Chunk 1 translated again." and the
full run goes on; a repair with nothing open ends "Nothing to fix." without starting the engine; a repair with a
changed glossary is refused), or tag both rules `@partial` with a `Gaps:` line. Rule wording stays the user's.

### T3 — `Projects.BusyRefusal` checks part of its wording (`[MED]`, item 12)

Same as F2 in `review.md`. Coverage confirms: `AddSupportingAsync`, `RemoveSupporting`, `MoveSupporting`
(97-113), `Undo` (181), `SaveLineAsync`, `SaveTranslation` (184-203) and the metadata saves (224-240) never run.

### T4 — "the change is saved" does not read the project back (`[LOW]`, item 1)

Same as F3 in `review.md`. The limit rows still catch an off-by-one in the check (50 refused would go red), but a
`Save` that dropped the value would stay green. Proposal: compare the stored `ChunkWords` / `PdfPagesPerChapter`.

### T5 — The start-time question recomputes the production formatting (`[LOW]`, items 2, 6)

`ThenExitQuestionAnnounces` builds the expected text with `At(time).LocalDateTime.ToString("ddd HH:mm", en-US)`,
the same expression as `JobService.ExitQuestion`, because production reads the machine's local zone
(`at.LocalDateTime`) instead of the injected `TimeProvider`. A wrong format string in production would be wrong in
the oracle too only if someone copied it there, so the risk is small, but the scenario cannot state the literal
"Mon 14:00" that the spec example has. Spec §4 chose this deliberately.

Proposal: either accept (reason: spec §4), or add the seam: `TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone)` in
production, `FakeTimeProvider.SetLocalTimeZone(UTC)` in the steps, and assert the literal text in the feature file.

### T6 — New step phrases without a done note (`[LOW]`, item 10)

`todo.md` has no done note explaining the new phrases (process rule: a new phrase needs a reason). Most are justified
by the new area (queue, held request, engine starts), but some overlap existing ones:

| New phrase | Existing near-synonym |
|---|---|
| `the request is refused with {}` (JobSteps) | `the refusal reads {}` (StringTableSteps) |
| `the change is refused with {}` (ProjectServiceSteps) | `the refusal reads {}` |
| `the engine page refuses with {}` (EngineServiceSteps) | `the refusal reads {}` |
| `the request is refused naming {}` (JobSteps) | `the refusal names {}` (ProjectSteps), `the run is refused because {} changed` (RunSteps) |
| `a job runs for the project {}` (ProjectServiceSteps), `a job is using the engine` (EngineServiceSteps) | `a job is running` (HealthSteps) |

Each existing phrase is bound to its own class's state, which is why reuse was not free. Proposal: write the reasons
into the done notes of todo 9, 7 and 16 now; a shared `Refusal` context object (one `the refusal reads {}` for all)
fits part 2.

### T7 — Two near-duplicate scenarios in `Jobs.Settle` (`[LOW]`, item 8)

"A pause while translating leaves the entry waiting at the head" and "An exit leaves the running book waiting and the
queue paused" differ in one `When` step (`the user pauses the job queue` / `the app exits`) and share every other
step and outcome. Proposal: one Scenario Outline with a `<stop>` column. The two drift scenarios of `Jobs.Refusals`
(queue / retranslate) are the same shape, and would merge the same way after T1.

### T8 — Logic in a step: the profile choice in `DriftSteps.Stored()` (`[LOW]`, item 10)

`Stored()` keeps the project's profile id when it is among the scenario's profiles and otherwise substitutes the
scenario's profile. That condition is glue the scenario does not show; a scenario that points the project at a
missing profile would silently use another one instead of meeting "There is no profile ...". Proposal: accept with
this reason (it reproduces how the old steps used `context.Profile`), or set the id explicitly in the `Given` that
creates the project.

### T9 — Undisposed test objects (`[LOW]`, item 5)

Same as F5 in `review.md`.

## 3. Vocabulary, silent-green cells, declarative steps

- **Vocabulary:** see T6. No step contains logic beyond calling production code and asserting, except T8.
- **Silent-green cells:** text cells are quoted, null is `(null)`. The start-time cells (`"2026-12-07 14:00"`) imply
  UTC, documented in a comment on `At()` and the same convention as the queue steps: accepted. Culture is pinned to
  `en-US` around `ExitQuestion` (`InEnglish`). No edge-whitespace cells.
- **Declarative steps:** the job scenarios name mechanism (`request 2 is under way`, `the held request is
  released`). Accepted: they are the only way to make the concurrent moments deterministic, and they read as one
  clear moment each. Rule/scenario mismatches: T2, T3.

## 4. Rules overview

`.doc/rules-overview.md` matches the diff: the five `Jobs.*` rules, `Projects.BusyRefusal`,
`Projects.SettingsLimits` and `Engine.Activity` are listed with the scenario and case counts of the feature files
(for example `Jobs.Refusals` 5 scenarios / 6 cases, `Projects.BusyRefusal` 3 / 6); totals 124 ✅, 1 ◐. The `Meta`
scenarios are green.

## 5. Coverage

Command (results outside the repo, in the session scratchpad):

```powershell
dotnet test BookTranslator.slnx --collect "Code Coverage;Format=cobertura" --results-directory <scratchpad>\cov
pwsh -File ~\.claude\skills\test-review\templates\coverage\Get-CoverageSummary.ps1 -Path <scratchpad>\cov -Base main
```

Totals: `BookTranslator.Core` 88.5 % lines (4060/4588), 82.6 % branches (2388/2891). No earlier baseline exists for
the moved files: on `main` they were in `BookTranslator.App`, which no test project references (0 % in effect).

Changed files:

| File | Lines | Branches |
|---|---|---|
| `Projects/ProjectService.cs` | 16.5 % | 12.5 % |
| `Engine/EngineService.cs` | 50.4 % | 44.4 % |
| `Jobs/JobService.cs` | 80.1 % | 71.0 % |
| `Projects/ProjectStore.cs` | 93.2 % | 73.0 % (uncovered ranges all outside the changed hunks) |
| `ChangeNotifier.cs` | 69.2 % | 100 % |
| `Translation/OutputLog.cs` | 57.1 % | 80.0 % |
| `Plural.cs` | 0 % | 0 % |
| `Jobs/JobGate.cs`, `Translation/RunSettings.cs`, `Jobs/IProjectJobs.cs`, `Projects/ProjectMetadata.cs`, `Projects/StoreGuards.cs`, `SyncProgress.cs` | 100 % | 50–100 % |

### Risk table (changed files, in scope)

| Location | What the code does | Risk if it is wrong | Severity | Proposal |
|---|---|---|---|---|
| `Jobs/JobService.cs:208-219, 423-424, 461-474` | retranslation and repair jobs: request, engine decision, run, result message | a repair starts the engine for nothing, or a wrong/missing result message; the rule says they step aside | `[HIGH]` | T2: examples under `Jobs.StepAside` / `Jobs.Refusals` |
| `Projects/ProjectService.cs:257-269` | `WithOutputLockAsync`: one output write per project at a time (rebuild, title, authors) | two writes at once can leave a broken EPUB/MD in the output folder | `[HIGH]` | new rule in Phase 1 (e.g. `Output.OneWriteAtATime`): two rebuilds started together, the second waits; seam: a blocking `write` |
| `Projects/ProjectService.cs:97-113, 181-203, 224-240` | busy refusals of supporting sources, line/translation saves, metadata saves; `Undo` | a change slips in while the job writes the same files | `[MED]` | T3 / F2: rows in the `Projects.BusyRefusal` outline |
| `Projects/ProjectService.cs:67-70` | a failed create after upload discards the received file | a stray received file stays in the inbox | `[MED]` | scenario under `Projects.Duplicate` (a store that fails `CreateFrom`) or accept: `FileProjectStore` tests cover `Discard` |
| `Projects/ProjectService.cs:82-84` | delete success: store delete, then `jobs.Forget` | a deleted project's queue entry stays | `[MED]` | example in `Projects.BusyRefusal` "an idle project is deleted and forgotten" (`FakeProjectJobs.Forgotten`) |
| `Jobs/JobService.cs:185-188` | `Forget`: drops the entry unless it is running | the running entry is removed under the job, or a stale one stays | `[MED]` | scenario under `Jobs.Settle` |
| `Projects/ProjectService.cs:115-175, 206-221` | analysis, review list, line check, trial view: read-only views over Core readers | wrong numbers or lists on the Source/Review/Trial tabs | `[MED]` | accept for part 1 (the readers themselves are covered by their own features); revisit with S3 in part 2 |
| `Jobs/JobService.cs:265-271` | `UnfinishedRuns`: runs offered for resume, minus busy and queued projects | the Dashboard offers a busy or already queued book | `[MED]` | scenario under a new rule `Jobs.Resume` (Phase 1) |
| `Jobs/JobService.cs:339` (partial), `155, 167` | the queue starts at its start time (short last nap), `ScheduleQueue`, `ResumeQueue` | a scheduled queue starts late or never | `[MED]` | scenario under `Jobs.Settle` with the fake clock advanced past the start time (spec §4 "advance the clock and wake the loop") |
| `Jobs/JobService.cs:433-441` | saving a rejected answer to `JobOptions.RejectedFolder` | rejected answers go nowhere; the new `JobOptions` wiring is unchecked | `[MED]` | scenario: a bad answer during a full run leaves a file in the rejected folder |
| `Jobs/JobService.cs:453-455` | a trial asked while the engine starts drops the start | the trial waits for the whole engine start | `[MED]` | example under `Jobs.StepAside` (fake host whose start is held); not `[HIGH]`: the effect is a delay, no data or hang |
| `Engine/EngineService.cs:73-85, 90-104, 109-119, 134-138` | background start, install plan, install, rollback, multi-part download, test translation success | Setup page actions fail without a message | `[MED]` | accept for part 1 (`EngineInstaller`, `ResumableDownloader`, host have their own features); add one success example per action when the Setup page changes next |
| `Engine/EngineService.cs:165-184` | activity progress throttle on the injected `TimeProvider`; Done/failed messages | progress floods or freezes the page; wrong end message | `[MED]` | scenario under `Engine.Activity` with `FakeTimeProvider` (the seam this refactor added is not used yet) |
| `Engine/EngineService.cs:147-153` | engine status log lines | missing log lines (see F1) | `[LOW]` | accept: log only; F1 fix in `Program.cs` |
| `Jobs/JobService.cs:85, 570-573, 581-584, 591-594` | queue file load/save errors and unreadable project title: logged, never thrown | a broken queue file stops the app instead of being logged | `[MED]` | scenario under `Jobs.Settle`: a locked/garbled queue file starts an empty queue and logs |
| `Jobs/JobService.cs:97, 109-116, 157-165, 195, 226, 240-241, 479, 502` | UI state getters, move up/down, retry, re-run trial, stop with no job, exit during a trial, title note log | small UI-state errors | `[LOW]` | accept: thin delegation to `TranslationQueue` (covered by `Queue.*`) or trivial guards |
| `Translation/OutputLog.cs:11-14`, `ChangeNotifier.cs:31-46`, `Plural.cs:6` | log lines; subscriber count log; plural word | a log text or plural is wrong | `[LOW]` | accept: log only / `Plural` is reached by T2's repair example |
| `Translation/RunSettings.cs:29` (partial) | restore without a run refuses "There is no run to restore from." | a crash instead of the message | `[LOW]` | accept: the Run tab hides Restore without a run |

### Changed files with no coverage data

`BookTranslator.App` is referenced by no test project:

- `Program.cs` — DI wiring: the 12-argument positional `EngineService` factory, `JobOptions`, `JobWorker`,
  `IProjectJobs`. `[MED]`: a swapped argument of the same type would compile; it was checked once by hand (todo 18)
  and F1 lives here. Proposal: accept with the manual check (F8 in `review.md`).
- `Services/JobWorker.cs` — one line calling `RunAsync`. `[LOW]`, accept.
- `Hosting/TrayTooltip.cs`, `Services/MonitorService.cs`, `Components/Shared/LiveComponent.cs`,
  `Components/_Imports.razor` — usings only. `[LOW]`, accept.

## 6. Round 2 — after the follow-ups (tasks 22–26)

Phase 5 test review, 2026-12-12, second pass. Scope: the scenarios and steps added or changed by tasks 22–26
(`Jobs.feature`: the retranslation and repair examples, the exact drift step; `Projects.feature`: the new
`Projects.BusyRefusal` rows and scenarios, the read-back in `the change is saved`; `JobSteps`, `ProjectServiceSteps`,
`EngineServiceSteps`, `Fakes`), and the coverage of the changed production files again.

### 6.1 Summary & verdict

The round 1 findings that were taken into this feature are fixed, and the fixes can fail: T1's exact compare and T4's
read-back were each turned red once by hand (done notes of tasks 22 and 25). `JobService.cs` went from 80.1 % to
85.8 % lines, `ProjectService.cs` from 16.5 % to 26.9 %. What is left is one gap the round 1 proposal did not close
(U1: the repair that actually fixes something) and one scenario that does not check its own precondition (U2).

**Verdict: acceptable for merge.** U1 is worth one example (here or in part 2); U2 is a two-line step change.

### 6.2 Round 1 findings, status

| Finding | Status | Note |
|---|---|---|
| T1 drift `Contain` | fixed | `the request is refused for the changed settings {}` compares `SettingsDriftException.Changed` with `Equal`. |
| T2 retranslation / repair | mostly fixed | Retranslation step-aside and refusal, repair "nothing to fix" and refusal are in. The repair that fixes lines is not: U1. |
| T3 `Projects.BusyRefusal` rows | fixed | 11 outline rows plus forget, undo, accept, other project: 16 cases. |
| T4 read-back | fixed | `ChunkWords` and `PdfPagesPerChapter` are read from the store. |
| T5 start-time seam | parked | part 2, as decided in `todo.md`. |
| T6 done notes | fixed | tasks 7, 9, 16 (and the new phrases of 22, 24, 25). |
| T7 near-duplicates | parked, grown | The three drift scenarios of `Jobs.Refusals` (queue, retranslation, repair) now share one shape; queue and retranslation merge into one outline (the repair one has another `Given`). Part 2. |
| T8 logic in `DriftSteps.Stored()` | parked | part 2. |
| T9 disposal | fixed | Both `[AfterScenario]` hooks dispose; see `review.md` R3 for the order after a timeout. |

### 6.3 Checklist findings (only the items that fail)

#### U1 — The repair that fixes lines never runs (`[MED]`, items 1, 12)

`Jobs.StepAside` says a repair steps aside for a running full run. Its only repair example, "A repair with nothing
open ends at once and does not start the engine", runs without a full run and without a stored translation. It can
fail (if `JobService` asked `NeedsModel` instead of `NeedsRepair`, the engine would start once), so it is a real
test, but it is the early exit. Coverage agrees: the "Fixed {n} chunks: ..." branch of `JobService.cs:470` is never
taken and `Plural.cs` is still 0 %. That message is the only thing the Review tab shows after a repair.

Proposal: one example under `Jobs.StepAside`: a string table with one stored suspect line is repaired during a full
run of another book; the repair ends "Fixed 1 chunk: 1 line handled again, 0 still not translated." and the full run
goes on. Reuse the string table and suspect-line steps of `StringTableSteps` if they fit; otherwise tag the rule
`@partial` with a `Gaps:` line. Rule wording stays the user's.

#### U2 — "A suspect line can still be undone" does not check that the accept worked (`[LOW]`, items 1, 10)

The scenario accepts, undoes, then asserts the line is not accepted. Both `When` steps go through `Attempt`, which
swallows an `InvalidOperationException`. If a future change refused `Accept` while busy, the undo scenario would stay
green (nothing accepted, so nothing to see); only the separate accept scenario would go red. Also,
`the line {} is not accepted in the project {}` checks only the pair with the hidden literal `"Szia"`, not the
source line.

Proposal: `ThenNotAccepted` asserts `_refusal` is null and checks that the source line has no accepted translation at
all (not only "Szia").

### 6.4 Vocabulary, silent-green cells, declarative steps

- **Vocabulary:** every new phrase of tasks 22–25 has a reason in its done note. `a retranslation of chunk {int}`
  maps the number to `ChunkId(n, 1)` inside the step; the expected message `"Chunk 0001_0001 translated again."`
  makes that visible, so accepted.
- **Silent-green cells:** text cells quoted, no edge whitespace, no culture-dependent cells in the new examples.
  Cosmetic only: the `49` row of the chunk-size outline in `Projects.SettingsLimits` is not aligned with its header.
- **Declarative steps:** the busy rows read as user actions ("the title of the project ... is saved by the project
  page"). The rows use data that does not exist (supporting source `"0000"`, line 1 of an untranslated EPUB); that is
  fine because the refusal message is compared exactly and comes before any store access.

### 6.5 Rules overview

`.doc/rules-overview.md` matches the feature files: `Jobs.StepAside` 6 / 6, `Jobs.Refusals` 6 scenarios / 7 cases,
`Projects.BusyRefusal` 6 / 16, `Projects.SettingsLimits` 2 / 4; totals 124 ✅, 1 ◐. `Meta` green.

### 6.6 Coverage

Same command as §5 (results in the session scratchpad, `cov2`). Suite: 961 passed.

Totals: `BookTranslator.Core` 89.5 % lines (4105/4588), 82.9 % branches (2394/2889); round 1: 88.5 % / 82.6 %.
No changed file dropped.

| File | Lines (round 1 → 2) | Branches (round 1 → 2) |
|---|---|---|
| `Jobs/JobService.cs` | 80.1 → 85.8 % | 71.0 → 74.5 % |
| `Projects/ProjectService.cs` | 16.5 → 26.9 % | 12.5 → 12.5 % |
| `Engine/EngineService.cs` | 50.4 → 50.4 % | 44.4 → 44.4 % |
| `Engine/ProfileStore.cs` | not in scope → 2.0 % | → 7.7 % (new in scope: task 21 added `ProfileStoreGuards`) |
| `Plural.cs` | 0 → 0 % | 0 → 0 % |

#### Risk table (changes against §5 only)

Closed since §5: `JobService.cs:208-219, 423-424, 461-474` (retranslation and repair requests and bodies, except
line 470, below), `ProjectService.cs:82-84` (delete and forget), the busy-refusal part of
`ProjectService.cs:97-113, 181-203, 224-240`. All other §5 rows stand unchanged (output lock `[HIGH]`, queue start
time, rejected folder, `UnfinishedRuns`, `Forget`, engine progress throttle, queue file errors, and the rest).

| Location | What the code does | Risk if it is wrong | Severity | Proposal |
|---|---|---|---|---|
| `Jobs/JobService.cs:470` (partial), `Plural.cs:6` | the result message of a repair that fixed lines | the Review tab shows a wrong count or wording after a repair | `[MED]` | U1 |
| `Engine/ProfileStore.cs:22-84` | `JsonProfileStore`: built-in and user profiles, save, clone, delete of `profiles\*.json` | a user profile is lost or not saved; not caused by this feature (the changed hunk, the guard at line 18, is covered) | `[MED]` (pre-existing) | backlog: own scenarios under a `Profiles.*` rule (Phase 1); tests use `FakeProfileStore` today |
| `Projects/ProjectService.cs:99-100, 105-106, 111-113, 187-193, 199-203` | the idle path of the busy-checked changes: delegation to the store and `TranslationSources` | the page call passes a wrong argument through | `[LOW]` | accept: one-line delegations; the store and `TranslationSources` methods have their own features |
| `Jobs/JobService.cs:254-255` | `RestoreSettings` on an idle project | the Run tab's Restore does nothing | `[LOW]` | accept: delegates to `RunSettings.Restore`, covered by `Run.SettingsDrift` |
| `Jobs/JobService.cs:477` (partial) | a title note of a full run is logged | a missing warning line | `[LOW]` | accept: log only |

#### Changed files with no coverage data

Unchanged list (`BookTranslator.App` is referenced by no test project): `Program.cs`, `Services/JobWorker.cs`,
`Hosting/TrayTooltip.cs`, `Services/MonitorService.cs`, `Components/Shared/LiveComponent.cs`,
`Components/_Imports.razor`. `Program.cs` drops from `[MED]` to `[LOW]`: the positional 12-argument `EngineService`
factory is gone (DS3, the container resolves the arguments by type), and the F1 start-up order was checked by hand
with a real engine (F8 done note). The rest are usings or one line: `[LOW]`, accept.
