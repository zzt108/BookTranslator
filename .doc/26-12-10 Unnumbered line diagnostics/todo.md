# Todo — Unnumbered line diagnostics

Spec: `spec.md`. Branch: `feature/unnumbered-line-diagnostics`.
Every task ends with a green `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx`.
Scenarios go under their `Rule:` block (feature file named per task); text cells are quoted, `(null)` for null. A new
step phrase gets its reason in the task's done note. A task that adds or changes a rule or scenario regenerates the
rules overview (otherwise `Meta` is red):
`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.
Order: version marker, message (A), hook, file, App wiring, docs, manual check.

## Setup

- [x] **1. Version marker.** Create the empty file `.version/pr-<N>` with the number of the draft PR (opened right after
  the Phase 2 commit; the marker goes in with the next commit, i.e. this task).
  **Verification:** `dotnet build` shows the version `v2.<N> · …`.
  Done: `.version/pr-17`; the App is built as `2.17`.

## Core: message (A) — rule `StringTable.NumberedLines` (`StringTable.feature`)

- [x] **2. Line number and excerpt.** `NumberedLines.Parse` throws
  `unnumbered line {i} of {m}: "{excerpt}"` (spec §3.1): `i` and `m` count the non-blank lines after `StripThinking`;
  the excerpt is the trimmed line, control characters replaced by `?`, over 60 characters → the first 60 and `…`.
  New step `the response is refused with exactly {}` (the existing step only checks a substring). New scenario outline
  with the 5 examples of spec §5 (preamble line, second line, blank lines skipped, 70 × `x`, control character).
  The existing refusal examples stay unchanged. The exact-text warnings of the two existing `StringTable.Fallback`
  scenarios ("A batch of one is not asked in smaller pieces" and the one asserting `line 2: source text kept
  (unnumbered line)`) change to the new message, `unnumbered line 1 of 1: "no idea"`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=StringTable"` green, count not 0;
  the 5 new examples run.
  Done: 499 tests green, 84 string table. New step `the refusal reads {}` instead of the spec's `the response is
  refused with exactly {}`: that one would also match `the response is refused with {}` (ambiguous binding).

## Core: hook (B) — rule `StringTable.RejectedAnswer` (`StringTable.feature`)

- [x] **3. `RejectedAnswer` and `OnRejected`.** New `Translation/RejectedAnswer.cs` with the record of spec §3.2;
  `ChunkJob` gets `Action<RejectedAnswer>? OnRejected = null` as last parameter; `BatchTranslator.Request` counts its
  attempts, reports a `NumberedLinesException` from `Parse` and rethrows; `TranslationRun.ExecuteAsync` and
  `RetranslateAsync` take `Action<RejectedAnswer>? rejected = null` and pass it into `ChunkJob`. `RunSteps` collects
  the answers (like `_notes`). New `Rule: StringTable.RejectedAnswer` (approved description) with the examples of spec
  §5: broken 3× → attempts 1–3 `missing 2`, each asked `"[1] Alpha\n[2] Beta"` and answered `"[1] x"`; broken once →
  one; 3 empty → none; cut off → none; token differs → none; good → none. Plus one for Q1: texts "Alpha", 3 answers
  `"[2] x"` → 3 rejected answers `extra 2`. New steps: `the rejected answers are {}` (no step sees the hook) and a
  phrase that checks what one rejected answer asked and answered.
  **Verification:** `--filter "Description=StringTable"` green, the `StringTable.RejectedAnswer` scenarios run (count
  not 0).
  Done: 507 tests green, 92 string table. New steps `the rejected answers are {}` and `rejected answer {int} was asked
  {} and answered {}`. Added a retranslate scenario (`RetranslateAsync` passes the hook on too).

## Core: file — rule `Diagnostics.RejectedAnswerFile` (`Diagnostics.feature`, new)

- [x] **4. Name, content, write.** `RejectedAnswerFile.Name`, `Content` and `Write` (spec §3.3). New
  `Diagnostics.feature` with the rule (approved description) and `DiagnosticsSteps.cs`: file name with and without
  trial; content as header, `----- asked -----`, asked, `----- answer -----`, answer verbatim; a write into a path
  that is a file → `(null)`, no exception.
  **Verification:** `--filter "Description=Diagnostics"` green, count not 0.
  Done: 511 tests green, 4 diagnostics scenarios. New area, so all `Diagnostics` step phrases are new.

- [x] **5. Prune.** `RejectedAnswerFile.Prune(folder, today)`: deletes `*.txt` last written before
  `today.Date.AddDays(-14)`; a missing folder or a locked file is skipped. Scenario under the same rule: prune on
  2026-12-24 → written 2026-12-09 deleted, 2026-12-10 kept, a non-`.txt` file kept.
  **Verification:** `--filter "Description=Diagnostics"` green, the prune scenario runs.
  Done: 513 tests green, 6 diagnostics scenarios (a missing folder has its own).

## App

- [x] **6. Wiring.** `AppPaths.RejectedAnswers` (`logs\rejected`); `JobService` gets a `SaveRejected` local next to
  `LogNote` (Information `"{Project} {Chunk}: rejected answer saved as {File}"`, Warning
  `"{Project} {Chunk}: rejected answer not saved"`), passed to `ExecuteAsync` and `RetranslateAsync`; `Program.cs`
  calls `RejectedAnswerFile.Prune` next to `LogCleanup.Prune`.
  **Verification:** build green (App included), all tests green. The files and log lines are checked in task 8 (the
  Specs project does not reference the App).
  Done: build 0 warnings, 513 tests green. `JobService` keeps the folder in `_rejectedFolder` (it keeps no `AppPaths`).

## Docs

- [x] **7. Overview and backlog.** Regenerate `.doc/rules-overview.md` once more; in `.doc/plans-issues.md` the issue
  "String table batches fail with `unnumbered line`" points to this feature folder and task 8.
  **Verification:** the overview lists `StringTable.RejectedAnswer` and `Diagnostics.RejectedAnswerFile` as ✅; `Meta`
  scenarios green.
  Done: both rules listed as ✅, 513 tests green.

## Review follow-ups (`review.md` F1–F3, accepted 2026-12-10)

Order: tasks 9–11 run before task 8 is closed (the manual check goes on with the build that has them). They are
needed first by `.doc/26-12-10 Unclosed line prefix bug/` (its spec review S3): that bug branches from `main` after
this PR is merged.

- [x] **9. Guarded hook (F1).** In `BatchTranslator.Request`, an exception thrown by `job.OnRejected` is caught and
  ignored; the original `NumberedLinesException` is rethrown unchanged, so `RetryPolicy` and the fallback behave as
  without a hook. `RunSteps` gets a way to make the hook throw. New scenario under `Diagnostics.RejectedAnswerFile`
  (its wording already says "a failed save never stops a run"): texts "Alpha", "Beta", the model answers 3 times
  `"[1] x"`, handing over a rejected answer fails → model asked 5 times, batch 1 stored as
  `"[1] hu Alpha\n[2] hu Beta"`, warning `(null)`, the run counts 2 retries (same as `StringTable.BatchRetry`
  "Numbering broken to the end sends the strings one by one"). Spec: one line in §3.2 ("the call is guarded") and
  §4 "Write failure".
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Diagnostics"` green, count not 0;
  the new scenario fails when the guard is removed (check once by hand, then restore).
  Done: the scenario was red before the guard (`hand over failed` ended the run), green with it; 514 tests green. New
  step `handing over a rejected answer fails` (no step could make the hook fail).

- [x] **10. Milliseconds in the file name (F2).** `RejectedAnswerFile.Name` uses `yyyyMMdd-HHmmssfff`, so two
  rejections of one chunk and attempt within the same second (a string asked alone right after another, or after a
  salvaged batch in the unclosed prefix bug) no longer overwrite each other. The `time:` line of the content stays
  `yyyy-MM-dd HH:mm:ss`. `Diagnostics.feature`: the name examples use a time with milliseconds
  (`"2026-12-10 17:50:57.123"` → `german-translation-0001_1226-20261210-175057123-a1.txt`, trial likewise); the
  `DiagnosticsSteps` time format reads milliseconds. Spec §3.3 and the name collision bullet of §4 updated.
  **Verification:** `--filter "Description=Diagnostics"` green, count not 0; overview regenerated if a scenario
  changed, `Meta` green.
  Done: the two name scenarios were red before the change; 514 tests green, the overview needed no change (`Meta`
  green).

- [x] **11. README (F3).** The folder table row of `%LOCALAPPDATA%\BookTranslator\logs\` (around line 159) also names
  `rejected\`: string table answers refused for their numbering, kept 14 days, holding book text.
  **Verification:** the row reads right in the Markdown preview; build and tests green (no code change).
  Done: row extended; the Markdown preview was not rendered, the row was checked in the source. 514 tests green.

## Manual check

- [x] **8. RDR2 run with the new build (user).** Resume the `german-translation` run without a reset for at least 100
  batches.
  **Verification:** no drift; `%LOCALAPPDATA%\BookTranslator\logs\rejected\` holds files for the failing batches; the
  log names them; `unnumbered line` messages hold line number and excerpt. Read a handful and record the kinds of
  failure in the done note and in `.doc/plans-issues.md`.
  Progress (2026-12-10): batches 1343–1352 with the new build; 2 batches (1343, 1349) failed 3 times each, all six
  files show an unclosed prefix (`[19~…`, `[23~…`); the log names every file. Evidence and fix:
  `.doc/26-12-10 Unclosed line prefix bug/`.
  Done: closed early by the user's decision (2026-12-10), after batches 1343–1369 instead of 100: the cause is
  already clear. 5 batches (1343, 1349, 1356, 1365, 1369) were refused, each for an unclosed prefix (`[n~` or `[n>`
  in place of `[n]`); no other kind of failure was seen. The log names every saved file and has no drift entry.
