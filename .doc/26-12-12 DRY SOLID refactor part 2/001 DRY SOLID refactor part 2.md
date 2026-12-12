# DRY SOLID refactor, part 2 — input

Collected 2026-12-12 from the Phase 4–6 reviews of part 1 (`.doc/26-12-11 DRY SOLID refactor/`: `review.md`,
`test-quality.md`, `dry-solid.md`) plus the parked items of its issue file. Nothing here is decided: Phase 1 of this
feature chooses which items are worth doing (YAGNI) and in what order.

Abbreviations: DRY (Don't Repeat Yourself), SRP (Single Responsibility Principle), ISP (Interface Segregation
Principle), YAGNI (You Aren't Gonna Need It).

## Production code

| # | Item | Source | Note |
|---|---|---|---|
| DS2 | `JobService` still runs the queue and executes the jobs (609 lines). Move job execution to a `JobRunner` in `Core/Jobs`. | `dry-solid.md` DS2 | Same seam as D6/S2; makes retranslation, repair and engine-restart messages testable without the background loop. |
| D6/S2 | `TranslationRun.ExecuteAsync` split (store setup, title, loop, statistics/ETA, manifest, output); `ProgressMeter` for remaining and finish time. | issue file D6, S2 | Do together with DS2. |
| DS4 | Glossary file known in four places; static `Glossary` with `Read` / `Write`. | `dry-solid.md` DS4 | Also the D7 "glossary read 2×" (`null` vs `""`). |
| DS5 | `ProjectService` loads the source the same way seven times; private `LoadSource`. | `dry-solid.md` DS5 | |
| DS6 + S4 | `IProfileReader` (2 of 5 `IProfileStore` members used) together with narrowing `IProjectStore` (15 members, 4 used). | `dry-solid.md` DS6, issue file S4 | Borderline against YAGNI; do both or neither. |
| F4 | `ProfileStore.Clone` keeps its own "There is no profile {id}." with `ArgumentException`. | `review.md` F4 | Check what the Profiles page catches first. |
| D1–D3, D5 | Manifest warning helper, output folder helper, `SourceFormats` catalog, `NumberedLines.TryParse`. | issue file | Not touched by part 1. |
| S3, S6, S7 | Source-kind branching, `EngineService` responsibilities, `FileProjectStore` format validation. | issue file, `dry-solid.md` DS9 | Parked: S3 waits for a third source format. |

## Tests

| # | Item | Source |
|---|---|---|
| T5 | Start-time seam: `TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone)` in production, `FakeTimeProvider.SetLocalTimeZone(UTC)` in the steps, literal "Mon 14:00" in the feature file. | `test-quality.md` T5 |
| T7 | Merge near-duplicate scenarios into Scenario Outlines (`Jobs.Settle` pause/exit; the two drift refusals). | `test-quality.md` T7 |
| T8 | `DriftSteps.Stored()` profile substitution: accept or set the id explicitly. | `test-quality.md` T8 |
| T6 | Shared `Refusal` context so one `the refusal reads {}` serves all step classes. | `test-quality.md` T6 |
| — | Test-side DRY: `RunContext.StoreProject()`, one store-over-`temp.File("projects")` helper. | `dry-solid.md` §4 |
| — | `[MED]` coverage rows (new rule `Jobs.Resume` for `UnfinishedRuns`; queue start time and `ScheduleQueue`/`ResumeQueue`; rejected folder; trial asked while the engine starts; engine progress throttle with `FakeTimeProvider`; queue file load/save errors; `Forget`; create failing after upload; `EngineService` background start, install, rollback, download, test translation success; read-only views of `ProjectService`). | `test-quality.md` §5 risk table |

## Decisions (Phase 1, 2026-12-12)

Accepted by the user ("Igen, mind a hármat") on the three recommendations:

1. **Scope.** In: DS2 + D6/S2, DS4, DS5, D1, D5, F4/DS11; tests U1, the rejected-answer folder and the trial asked
   while the engine starts (two `[MED]` rows), T5, T6, T7, T8, test-side DRY. Parked: DS6 + S4 (YAGNI: the only gain
   is a fake without three throwing members), D2, D3 (own small feature), S3/S6/S7, the queue and engine coverage
   rows (`Jobs.Resume`, queue start time, queue file errors, `Forget`, `EngineService`): they test code this feature
   does not change.
2. **`JobRunner` cut: option A** (as `dry-solid.md` DS2). One `RunAsync(JobRequest, Action<JobPhase>,
   IProgress<RunProgress>, ct, yieldAt)`; the catch blocks, `Settle` and the queue stay in `JobService`. Rejected: B
   (pure helpers only, restart and rejected folder stay untestable without the loop), C (the runner would need the
   queue). `ProgressMeter` shared by `ExecuteAsync` (words) and `RepairAsync` (lines); the rest of `ExecuteAsync`
   becomes private steps, no other new public type.
3. **Example Mapping: light.** No new rule, no rule wording change; new example rows under existing rules, merged
   outlines (T7), one refusal phrase (T6). Recorded in `spec.md` §5.

Open (recommendation in `spec.md`): Q1 whether the profile and project "not found" texts should read alike
(recommended: no, keep "There is no profile {id}."); Q2 where the rejected-answer folder example goes (recommended:
`Diagnostics.RejectedAnswerFile`).

## Phase 1b (2026-12-12)

`spec-review.md` (fresh subagent): verdict "needs changes (small)", 12 findings (SR1–SR5 Medium, all in the test half).
The user accepted all ("Igen, mindet"); all are applied to `spec.md`. Notable: the T6 shared phrase is
`the request is refused with {}`, not `the refusal reads {}` as written in the T6 row above (that phrase already exists
in `StringTableSteps` with another meaning); the rejected-folder example uses the existing
`the rejected answers folder holds {}` with the exact file name; U1 uses "Das ist ein Test." because "Alpha" is not a
suspect line.

## Not part of this feature

DS1 (`ProjectWriteGate`, one writer per project, race between a rebuild and a starting job) changes behaviour and
carries the Phase 5 `[HIGH]` output-lock gap. It needs its own feature folder and a new rule (e.g.
`Projects.OneWriter`); see `dry-solid.md` DS1 for the evidence and the proposal.
