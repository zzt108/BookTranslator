# Todo — Translation check

Spec: `spec.md` (both spec review rounds applied, D5–D7; D8–D10 from the manual check). Branch:
`feature/translation-check`, cut from `main` after PR 18 is merged. Draft PR: #19. Rules go to
`tests/BookTranslator.Specs/Features/StringTable.feature`.

Every task ends with a green `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` (add
`-c Release` while the app is running: it holds the Debug DLLs). A task that changes a rule or its scenarios also
regenerates the overview:
`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.

## Core

- [x] **1. `SuspectLines` check.** Add `src/BookTranslator.Core/StringTables/SuspectLines.cs` (§3.1: `Unchanged`,
  `SourceEchoed`, `Repeated`, the sentence-end character set, trimmed ordinal compare, null translations skipped).
  Add the rule `StringTable.SuspectLines` with every row of the "Suspect lines" table, and the steps
  `the translations {} of the string table texts {} are checked` and `the suspect lines are {}` in
  `StringTableSteps.cs`.
  **Verification:** the `StringTable.SuspectLines` scenarios pass
  (`dotnet test tests/BookTranslator.Specs --filter "Description=StringTable"`, count > 0); full suite green.

- [x] **2. `LineWarnings`.** Add `src/BookTranslator.Core/StringTables/LineWarnings.cs` with `Format`, `Parse` (split
  only at `; ` followed by `line <n>: `) and `Merge` (§3.3). `BatchTranslator.TranslateAsync` uses `Format`; behaviour
  unchanged.
  **Verification:** full suite green with no scenario changed (refactor); `Parse` and `Merge` get their behaviour
  checks through the `StringTable.Repair` scenarios of task 6.

- [x] **3. Suspect lines in a batch answer.** `AskBatchAsync`: `again` = gaps ∪ token mismatches ∪ suspect lines; the
  suspect check only looks at lines that are neither (null for them, so they do not count toward `repeated`); the
  note joins the salvage reason, `structural tokens differ`
  and the distinct suspect reasons in §3.1 order (§3.2). Rule `StringTable.SuspectRetry`, Run rows 1–3.
  **Verification:** those scenarios pass with the existing vocabulary (`the model was asked {int} times`,
  `batch {int} is stored as {}`, `the notes are {}`, `batch {int} has the warning {}`, `the run counts {int} retries`);
  the existing `StringTable.BatchRetry` and `StringTable.Fallback` scenarios stay green.

- [x] **4. Suspect answer to a line asked alone.** `AskAloneAsync`: after the token check, an unchanged or echoed
  answer throws `NumberedLinesException(reason)`; not handed to `OnRejected`. Rule `StringTable.SuspectRetry`, Run
  row 4 (`line 1: source text kept (unchanged)`, the notes `retry 1 (unchanged)` and `retry 2 (unchanged)`,
  2 retries).
  **Verification:** the row passes; full suite green.

- [x] **5. Stored check.** Add `src/BookTranslator.Core/Translation/ILineRepairer.cs` (`SuspectLine` with
  `KeptBefore`, `ChunkRepair`, `RepairResult`, `ILineRepairer`). `StringTableSource.FindSuspects(store, warnings)`:
  `EnsureSameLayout` first, skip missing or unreadable batches, mark kept before (reason `unchanged` and a warning
  entry starting with `source text kept (`). Rule `StringTable.StoredCheck`, all five rows; step
  `the stored translation is checked`; for the kept-before row, the new Given step
  `batch {int} has the stored warning {}` (an edit would clear the other lines' warnings, spec §3.3 and §5).
  **Verification:** the `StringTable.StoredCheck` scenarios pass; full suite green.

  Done: `the check is refused with {}` is a new step too (no step reported a refused check). Builds and tests
  ran with `-c Release`: the running app held the Debug DLLs.

- [x] **6. Repair.** `StringTableSource.RepairAsync(job, stored, warning, ct)` asks each suspect line that is not kept
  before with `AskAloneAsync` and merges the warning with `LineWarnings.Merge`.
  `TranslationRun.RepairAsync(plan, progress, ct, notes, rejected)`: refuse a trial plan and a source that is not an
  `ILineRepairer`, `FindSuspects`, then per chunk repair → write → save the warning in `run.json` → progress; retry
  count unchanged; return at once when nothing is to fix. Rule `StringTable.Repair`, all seven rows; step
  `the flagged lines are fixed`. Answers for the repair are queued with an explicit `Given` keyword after the `When`
  steps; request counts are totals including the run's.
  **Verification:** the `StringTable.Repair` scenarios pass (rows 3–5 check `Merge`'s drop, order and `Parse`'s
  `; ` rule); full suite green.

- [x] **7. Rules overview.** Regenerate:
  `$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.
  **Verification:** `.doc/rules-overview.md` lists the four new rules; the `Meta` scenarios are green.

## App

- [x] **8. Repair job.** `JobService`: `JobKind.Repair`, `Repair(slug)` (drift check at the button, as `Retranslate`),
  the branch in `RunAsync` inside the engine-restart loop, `needsModel` true only when a suspect line is not kept
  before, the messages `Fixed … chunks: … lines asked again, … kept their source text.` and `Nothing to fix.`, the
  "already running" message naming the repair. `JobPanel.razor`: the yielding text names the repair.
  **Verification:** build green; full suite green (App layer has no specs, as for `Translate again`).

- [x] **9. Review tab.** `ProjectService.SuspectsAsync(project)` (reads `run.json` warnings, `FindSuspects` on a worker
  thread). `ReviewTab.razor`, string tables only: `Check translation` with the summary
  `<n> suspect lines in <m> chunks (<k> kept before)` and the list (chunk, line, reason, source, translation, kept
  before; clicking a chunk selects it); `Fix flagged lines` disabled when every finding is kept before, there is none,
  or an interactive job runs; its title says a full run waits until the repair ends; the list is computed again when
  the job ends; a layout refusal is shown as an error.
  **Verification:** build green; the app starts and the Review tab of a string table project shows both buttons (a
  book project does not).

  Checked on a seeded project in an isolated copy of the app (own mutex name, port, data folder, fake model): both
  buttons show, the list names the two seeded lines, `Fix flagged lines` fixes them and the list empties. A book
  project without the buttons was not opened.

## Docs

- [x] **10. Docs.** `README.md` (string table section and the Review step), `docs/images/string-table.svg` (the check box
  of the flow), `.doc/plans-issues.md` (the backlog entry points to this folder).
  **Verification:** the README describes both buttons and the run-time check; the SVG opens in a browser.

## Whitespace, label and accepted lines (D8–D10, from the manual check)

- [x] **12. Whitespace in the check (D10).** `SuspectLines.Check` compares source and translation, and groups
  translations for `repeated`, with every run of whitespace (U+00A0 included) made one plain space and trimmed (§3.1).
  Stored and listed texts are not changed. `Unescape` in `BookArgumentTransformations.cs` learns `\u00A0`. Rule
  `StringTable.SuspectLines`: the three D10 rows of the "Suspect lines" table and the added sentence of the wording
  (§5).
  **Verification:** the new rows fail before the change and pass after it; full suite green; overview regenerated.

- [x] **13. Label `translation failed` (D9).** The listed line in `StringTableSteps.cs` ends with
  `, translation failed`; the rules `StringTable.StoredCheck` and `StringTable.Repair` say `translation failed` where
  they said `kept before`; the Review tab (summary, list, button title) and `README.md` too. The code name
  `KeptBefore` stays.
  **Verification:** the `StringTable.StoredCheck` and `StringTable.Repair` scenarios pass; a search for `kept before`
  finds only code comments and identifiers; overview regenerated.

- [x] **14. Accepted lines in the stored check (D8).** Add `src/BookTranslator.Core/StringTables/AcceptedLines.cs`
  (§3.5: `Load`, `Contains`, `Accept`, `Undo`; one lock, `Json.Write`; an unreadable file counts as empty for `Load`,
  while `Accept` and `Undo` refuse with `accepted.json cannot be read; repair or delete it.`) and
  `ProjectPaths.AcceptedJson`. `SuspectLine` gets `Accepted` and `Open`; `FindSuspects` sets `Accepted`. Rule
  `StringTable.Accepted` (new): the "Accepted" rows of §5 except "the flagged lines are fixed"; new steps
  `suspect line {int} of batch {int} is accepted`, `the acceptance of line {int} of batch {int} is taken back`,
  `the accepted lines file holds {}`, `the acceptance is refused with {}`; a listed accepted line ends with
  `, accepted` (also when its translation failed).
  **Verification:** the `StringTable.Accepted` scenarios pass; full suite green; overview regenerated.

- [x] **15. Repair skips accepted lines (D8).** `StringTableSource.RepairAsync` loads the accepted lines and asks only
  `Open` ones; `TranslationRun` counts open suspects by `Open` (`NeedsRepair` follows). A chunk with nothing left to ask
  when its turn comes is not written and not counted (the progress total shrinks with it). Rule `StringTable.Accepted`:
  the row "the flagged lines are fixed"; rule `StringTable.Repair`: the D8 wording (§5).
  **Verification:** the scenarios of both rules pass; full suite green; overview regenerated. Accepting during a
  running repair has no scenario in §5: it is checked by reading the code in Phase 4.

- [x] **16. Accept and Undo on the Review tab (D8).** `ProjectService.Accept` and `ProjectService.Undo`. `ReviewTab.razor`:
  `Accept` or `Undo` in each row, also while a job runs; a click changes its row only, without a new check; an accepted
  row reads `accepted`; the summary reads `<n> suspect lines in <m> chunks (<k> translation failed, <a> accepted)`,
  without the accepted part when none is, and an accepted line is not counted as translation failed;
  `Fix flagged lines` is disabled when no line is open; a refusal is shown as an error.
  **Verification:** build green; full suite green; on a seeded project in an isolated copy of the app: `Accept`, `Undo`,
  the summary and the disabled button behave as above.

  Checked on a seeded project in an isolated copy of the app (own mutex name, port, data folder, fake model):
  `Accept`, `Undo` and the summary work, the button is disabled with every line accepted, and a fix changed only the
  line that was not accepted. A refusal on the tab and a click while a job runs were not tried.

- [x] **17. Docs (D8–D10).** `README.md`: `Accept` / `Undo`, `accepted.json`, the whitespace rule.
  `.doc/plans-issues.md`: the rule `StringTable.Accepted` in the list. `spec.md` header: decisions D1–D10.
  **Verification:** the README describes what the Review tab shows after task 16.

## Button name (D11)

- [x] **18. `Translate open lines again` (D11).** The button, its title and the summary on the Review tab (open count
  first), the step `the open lines are translated again`, `README.md`, `spec.md`.
  **Verification:** build green; full suite green; no `Fix flagged lines` left in code, tests or `README.md`.

## Line edit and feedback (D12–D14)

- [x] **19. Save one line (D12).** `ILineRepairer.CheckLine` in `StringTableSource` and `TranslationSources.SaveLine`
  (§3.3). Rule `StringTable.LineEdit` (new), the four "Line edit" rows of §5; new steps
  `line {int} of batch {int} is saved as {}` and `the line is refused with {}`.
  **Verification:** the scenarios pass; full suite green; overview regenerated.

- [x] **20. Edit in the list (D12).** `ProjectService.SaveLine`; `ReviewTab.razor`: `Edit` in a row, a text box with
  `Save` and `Cancel`; the list is checked again after a save.
  **Verification:** on an isolated copy of the app, a saved line leaves the list and is in the chunk file.

  Done on a seeded project: line 38 saved from its row is in the chunk file and left the list; an empty text showed
  `Not saved: empty text for 1`.

- [x] **21. Feedback (D13, D14).** The status next to the buttons, the time of the check, the disabled buttons, the
  error box that stays in view, the focus on the opened chunk (§3.4).
  **Verification:** on the isolated copy: each state is seen on the screen.

  Seen: `Starting…`, `Starting the engine…`, the chunk count, `Checking…`, the outcome, the check time; the table's
  chunk button focused the chunk and scrolled to it. `Saving…` and the waiting text were too short or never occurred.

## Review follow-ups (`review.md` F2, F5–F8; `test-quality.md` T1–T5)

Not planned: F3 (`Stop` keeps what is fixed at chunk level, as the spec says) and F4 (only if task 11 shows a delay of
more than a second or two before `Starting the engine…`).

- [x] **22. Honest cells and names (T1, T2).** `StringTable.feature`: the two literal U+00A0 characters (the
  `"Ich habe es geschworen ..."` outline row and "A no-break space does not part equal sentences") become `\u00A0`.
  "An unreadable accepted lines file is not overwritten" also checks the file, with the new step
  `the accepted lines file is still {}`.
  **Verification:** the feature file holds no U+00A0; the `StringTable.SuspectLines` and `StringTable.Accepted`
  scenarios pass.

- [x] **23. Line edit refusals (T3, F5).** Rule `StringTable.LineEdit`: "An empty line is refused" becomes an outline
  over `""`, `" "`, a line break and a character XML cannot hold (all `Not saved`, text unchanged). A new scenario: a
  save after a changed chunk size is refused with `The batches changed since the run started`.
  **Verification:** the `StringTable.LineEdit` scenarios pass; overview regenerated.

- [x] **24. Check boundaries (T4, T5, F5).** `StringTable.SuspectLines`: three lines with one 3-word sentence are
  repeated, three with one 2-word sentence are not. `StringTable.StoredCheck`: a batch whose file is gone is left out
  (new step `batch {int} is deleted`). `StringTable.SuspectRetry`: a batch answer with a token mismatch and an
  unchanged line notes `asking 2 strings one by one (structural tokens differ; unchanged)`.
  **Verification:** the new rows and scenarios pass; overview regenerated.

- [x] **25. Repair refusals and a missing `run.json` (F5).** `StringTable.Repair`: fixing a trial is refused with
  `Only the full run can be fixed`, fixing a book with `Only a string table can be fixed`, and without `run.json` the
  line is fixed and no `run.json` appears. New steps only where none exists (`the repair is refused with {}`, a trial
  form of `the open lines are translated again`, deleting `run.json`); the existing repair step keeps throwing, so an
  unexpected refusal still fails.
  **Verification:** the `StringTable.Repair` scenarios pass; overview regenerated.

- [x] **26. A chunk that changed during a repair is skipped (F2).** `StringTableSource.RepairAsync` returns an empty
  `ChunkRepair` (`Asked` 0) for a stored text whose numbered lines do not parse; `TranslationRun.RepairAsync` treats a
  chunk whose file is gone the same way, so both take the existing path: not written, not counted, total reduced.
  `StringTable.Repair`: two batches, the second one broken (and, in a second row, deleted) while the model answers for
  the first, with a new step for that; the first is fixed and the repair ends without an error. Add to the rule wording
  (the user owns it): "A batch that became missing or unreadable since the check is left out." `spec.md` §3.3 and §4
  say the same.
  **Verification:** the new scenarios fail before the change and pass after it; full suite green; overview regenerated.

- [x] **27. Status of other jobs (F6).** `JobService.IsRepairPending(slug)`; `ReviewTab.Status` shows
  `Waiting for its turn…` only while this project's repair is pending, otherwise the last outcome.
  **Verification:** build and full suite green; on an isolated copy of the app: while another project's trial runs, the
  tab shows no waiting text.

- [x] **28. Singular counts (F7).** `ReviewTab.Summary` and the repair outcome in `JobService.RunAsync` write
  `1 suspect line in 1 chunk`, `Fixed 1 chunk: 1 line asked again`.
  **Verification:** build and full suite green; on an isolated copy of the app with one suspect line, both texts are
  singular.

- [x] **29. Spec §2 (F8).** Add `TranslationSource.cs`, `app.css` and `docs/user-guide.md`.
  **Verification:** every file of `git diff --name-only main...HEAD` outside `.doc/` and `.version/` is in §2.

## Manual check (last)

- [x] **11. Manual check** on `german-translation`, after all the other tasks, with the app restarted from the new build
  (the user runs it, Claude watches the log):
  - before a fix, `Check translation` lists about 86 `unchanged` and 8 `source echoed` lines among the others, among
    them `0001_0260` line 30 (D10);
  - `Translate open lines again` runs with progress and `Stop` visible;
  - a second check lists only lines marked `translation failed` or `accepted` (and, rarely, repeated lines whose alone
    answers are again the same); with no open line `Translate open lines again` is disabled;
  - a resumed run logs `(unchanged)` or `(repeated)` notes when it meets one;
  - `Accept` on the `Wheeler, Rawson & Co.` line marks it `accepted` and survives a restart of the app; `Undo` takes
    the mark back (D8).

  - a line edited in its row is saved and leaves the list (D12);
  - `Check translation` and `Translate open lines again` say what they do (D13), and a chunk button shows its chunk
    (D14);
  - the time from `Translate open lines again` to `Starting the engine…` is noted (F4);
  - a refused action shows its error on the tab, and `Accept` works while a job runs (`review.md` F1).

  **Verification:** the user confirms each point; the result is noted here.

  Result so far (2026-12-11, from `app-20261211.log`, the project files and one read-only `Check translation` after the
  restart at 07:50; 1725 chunks stored):

  - Seen: the check lists `32 suspect lines in 32 chunks (0 open, 26 translation failed, 6 accepted)` and
    `Translate open lines again` is disabled.
  - Seen: `0001_0009` line 34 `Wheeler, Rawson & Co.` is still `accepted` after a restart; `0001_0260` line 30 is
    translated.
  - Seen: the run of 03:36–06:33 logs `(unchanged)`, `(source echoed)` and one `(repeated)` note; no warning or error
    line in the log.
  - Seen, with builds from before tasks 22–29: two repairs, `Fixed 82 chunks: 739 lines asked again, 21 kept their
    source text` (00:51–01:13) and `Fixed 21 chunks: 50 lines asked again, 0 kept their source text` (01:58–01:59).
  - F4: from the start of the repair job to `Engine Starting` it took 11 s and 2 s (the check at the button comes on
    top and is not logged).
  - Confirmed by the user: progress and `Stop` during a repair, `Undo`, a row edit (D12), the button texts and the
    chunk button (D13, D14).
  - Not tried by the user, checked by Claude on an isolated copy of the app (fake model, a 200-line test table):
    `Accept` during a full run of the same book marks the row and writes `accepted.json`; with a broken
    `accepted.json` the tab shows `accepted.json cannot be read; repair or delete it.` and the file stays as it is.
  - Not checked: the counts before a first fix (D10), which cannot be seen any more.
