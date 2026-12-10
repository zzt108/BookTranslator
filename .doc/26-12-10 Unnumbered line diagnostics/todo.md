# Todo — Unnumbered line diagnostics

Spec: `spec.md`. Branch: `feature/unnumbered-line-diagnostics`.
Every task ends with a green `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx`.
Scenarios go under their `Rule:` block (feature file named per task); text cells are quoted, `(null)` for null. A new
step phrase gets its reason in the task's done note. A task that adds or changes a rule or scenario regenerates the
rules overview (otherwise `Meta` is red):
`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.
Order: version marker, message (A), hook, file, App wiring, docs, manual check.

## Setup

- [ ] **1. Version marker.** Create the empty file `.version/pr-<N>` with the number of the draft PR (opened right after
  the Phase 2 commit; the marker goes in with the next commit, i.e. this task).
  **Verification:** `dotnet build` shows the version `v2.<N> · …`.

## Core: message (A) — rule `StringTable.NumberedLines` (`StringTable.feature`)

- [ ] **2. Line number and excerpt.** `NumberedLines.Parse` throws
  `unnumbered line {i} of {m}: "{excerpt}"` (spec §3.1): `i` and `m` count the non-blank lines after `StripThinking`;
  the excerpt is the trimmed line, control characters replaced by `?`, over 60 characters → the first 60 and `…`.
  New step `the response is refused with exactly {}` (the existing step only checks a substring). New scenario outline
  with the 5 examples of spec §5 (preamble line, second line, blank lines skipped, 70 × `x`, control character).
  The existing refusal examples stay unchanged. The exact-text warnings of the two existing `StringTable.Fallback`
  scenarios ("A batch of one is not asked in smaller pieces" and the one asserting `line 2: source text kept
  (unnumbered line)`) change to the new message, `unnumbered line 1 of 1: "no idea"`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=StringTable"` green, count not 0;
  the 5 new examples run.

## Core: hook (B) — rule `StringTable.RejectedAnswer` (`StringTable.feature`)

- [ ] **3. `RejectedAnswer` and `OnRejected`.** New `Translation/RejectedAnswer.cs` with the record of spec §3.2;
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

## Core: file — rule `Diagnostics.RejectedAnswerFile` (`Diagnostics.feature`, new)

- [ ] **4. Name, content, write.** `RejectedAnswerFile.Name`, `Content` and `Write` (spec §3.3). New
  `Diagnostics.feature` with the rule (approved description) and `DiagnosticsSteps.cs`: file name with and without
  trial; content as header, `----- asked -----`, asked, `----- answer -----`, answer verbatim; a write into a path
  that is a file → `(null)`, no exception.
  **Verification:** `--filter "Description=Diagnostics"` green, count not 0.

- [ ] **5. Prune.** `RejectedAnswerFile.Prune(folder, today)`: deletes `*.txt` last written before
  `today.Date.AddDays(-14)`; a missing folder or a locked file is skipped. Scenario under the same rule: prune on
  2026-12-24 → written 2026-12-09 deleted, 2026-12-10 kept, a non-`.txt` file kept.
  **Verification:** `--filter "Description=Diagnostics"` green, the prune scenario runs.

## App

- [ ] **6. Wiring.** `AppPaths.RejectedAnswers` (`logs\rejected`); `JobService` gets a `SaveRejected` local next to
  `LogNote` (Information `"{Project} {Chunk}: rejected answer saved as {File}"`, Warning
  `"{Project} {Chunk}: rejected answer not saved"`), passed to `ExecuteAsync` and `RetranslateAsync`; `Program.cs`
  calls `RejectedAnswerFile.Prune` next to `LogCleanup.Prune`.
  **Verification:** build green (App included), all tests green. The files and log lines are checked in task 8 (the
  Specs project does not reference the App).

## Docs

- [ ] **7. Overview and backlog.** Regenerate `.doc/rules-overview.md` once more; in `.doc/plans-issues.md` the issue
  "String table batches fail with `unnumbered line`" points to this feature folder and task 8.
  **Verification:** the overview lists `StringTable.RejectedAnswer` and `Diagnostics.RejectedAnswerFile` as ✅; `Meta`
  scenarios green.

## Manual check

- [ ] **8. RDR2 run with the new build (user).** Resume the `german-translation` run without a reset for at least 100
  batches.
  **Verification:** no drift; `%LOCALAPPDATA%\BookTranslator\logs\rejected\` holds files for the failing batches; the
  log names them; `unnumbered line` messages hold line number and excerpt. Read a handful and record the kinds of
  failure in the done note and in `.doc/plans-issues.md`.
