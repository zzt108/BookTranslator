# Todo — Translation check

Spec: `spec.md` (both spec review rounds applied, D5–D7). Branch: `feature/translation-check`, cut from `main` after PR 18 is
merged. Rules go to `tests/BookTranslator.Specs/Features/StringTable.feature`.

Every task ends with a green `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx`.

## Core

- [ ] **1. `SuspectLines` check.** Add `src/BookTranslator.Core/StringTables/SuspectLines.cs` (§3.1: `Unchanged`,
  `SourceEchoed`, `Repeated`, the sentence-end character set, trimmed ordinal compare, null translations skipped).
  Add the rule `StringTable.SuspectLines` with every row of the "Suspect lines" table, and the steps
  `the translations {} of the string table texts {} are checked` and `the suspect lines are {}` in
  `StringTableSteps.cs`.
  **Verification:** the `StringTable.SuspectLines` scenarios pass
  (`dotnet test tests/BookTranslator.Specs --filter "Description=StringTable"`, count > 0); full suite green.

- [ ] **2. `LineWarnings`.** Add `src/BookTranslator.Core/StringTables/LineWarnings.cs` with `Format`, `Parse` (split
  only at `; ` followed by `line <n>: `) and `Merge` (§3.3). `BatchTranslator.TranslateAsync` uses `Format`; behaviour
  unchanged.
  **Verification:** full suite green with no scenario changed (refactor); `Parse` and `Merge` get their behaviour
  checks through the `StringTable.Repair` scenarios of task 6.

- [ ] **3. Suspect lines in a batch answer.** `AskBatchAsync`: `again` = gaps ∪ token mismatches ∪ suspect lines; the
  suspect check only looks at lines that are neither (null for them, so they do not count toward `repeated`); the
  note joins the salvage reason, `structural tokens differ`
  and the distinct suspect reasons in §3.1 order (§3.2). Rule `StringTable.SuspectRetry`, Run rows 1–3.
  **Verification:** those scenarios pass with the existing vocabulary (`the model was asked {int} times`,
  `batch {int} is stored as {}`, `the notes are {}`, `batch {int} has the warning {}`, `the run counts {int} retries`);
  the existing `StringTable.BatchRetry` and `StringTable.Fallback` scenarios stay green.

- [ ] **4. Suspect answer to a line asked alone.** `AskAloneAsync`: after the token check, an unchanged or echoed
  answer throws `NumberedLinesException(reason)`; not handed to `OnRejected`. Rule `StringTable.SuspectRetry`, Run
  row 4 (`line 1: source text kept (unchanged)`, the notes `retry 1 (unchanged)` and `retry 2 (unchanged)`,
  2 retries).
  **Verification:** the row passes; full suite green.

- [ ] **5. Stored check.** Add `src/BookTranslator.Core/Translation/ILineRepairer.cs` (`SuspectLine` with
  `KeptBefore`, `ChunkRepair`, `RepairResult`, `ILineRepairer`). `StringTableSource.FindSuspects(store, warnings)`:
  `EnsureSameLayout` first, skip missing or unreadable batches, mark kept before (reason `unchanged` and a warning
  entry starting with `source text kept (`). Rule `StringTable.StoredCheck`, all five rows; step
  `the stored translation is checked`; for the kept-before row, the new Given step
  `batch {int} has the stored warning {}` (an edit would clear the other lines' warnings, spec §3.3 and §5).
  **Verification:** the `StringTable.StoredCheck` scenarios pass; full suite green.

- [ ] **6. Repair.** `StringTableSource.RepairAsync(job, stored, warning, ct)` asks each suspect line that is not kept
  before with `AskAloneAsync` and merges the warning with `LineWarnings.Merge`.
  `TranslationRun.RepairAsync(plan, progress, ct, notes, rejected)`: refuse a trial plan and a source that is not an
  `ILineRepairer`, `FindSuspects`, then per chunk repair → write → save the warning in `run.json` → progress; retry
  count unchanged; return at once when nothing is to fix. Rule `StringTable.Repair`, all seven rows; step
  `the flagged lines are fixed`. Answers for the repair are queued with an explicit `Given` keyword after the `When`
  steps; request counts are totals including the run's.
  **Verification:** the `StringTable.Repair` scenarios pass (rows 3–5 check `Merge`'s drop, order and `Parse`'s
  `; ` rule); full suite green.

- [ ] **7. Rules overview.** Regenerate:
  `$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.
  **Verification:** `.doc/rules-overview.md` lists the four new rules; the `Meta` scenarios are green.

## App

- [ ] **8. Repair job.** `JobService`: `JobKind.Repair`, `Repair(slug)` (drift check at the button, as `Retranslate`),
  the branch in `RunAsync` inside the engine-restart loop, `needsModel` true only when a suspect line is not kept
  before, the messages `Fixed … chunks: … lines asked again, … kept their source text.` and `Nothing to fix.`, the
  "already running" message naming the repair. `JobPanel.razor`: the yielding text names the repair.
  **Verification:** build green; full suite green (App layer has no specs, as for `Translate again`).

- [ ] **9. Review tab.** `ProjectService.SuspectsAsync(project)` (reads `run.json` warnings, `FindSuspects` on a worker
  thread). `ReviewTab.razor`, string tables only: `Check translation` with the summary
  `<n> suspect lines in <m> chunks (<k> kept before)` and the list (chunk, line, reason, source, translation, kept
  before; clicking a chunk selects it); `Fix flagged lines` disabled when every finding is kept before, there is none,
  or an interactive job runs; its title says a full run waits until the repair ends; the list is computed again when
  the job ends; a layout refusal is shown as an error.
  **Verification:** build green; the app starts and the Review tab of a string table project shows both buttons (a
  book project does not).

## Docs and manual check

- [ ] **10. Docs.** `README.md` (string table section and the Review step), `docs/images/string-table.svg` (the check box
  of the flow), `.doc/plans-issues.md` (the backlog entry points to this folder).
  **Verification:** the README describes both buttons and the run-time check; the SVG opens in a browser.

- [ ] **11. Manual check** on `german-translation` (the user runs it, Claude watches the log):
  `Check translation` lists about 760 lines; `Fix flagged lines` runs with progress and `Stop` visible; a second check
  lists only lines marked kept before (and, rarely, repeated lines whose alone answers are again the same), and with
  only kept-before lines `Fix flagged lines` is disabled; a resumed run logs `(unchanged)` or
  `(repeated)` notes when it meets one.
  **Verification:** the user confirms each point; the result is noted here.
