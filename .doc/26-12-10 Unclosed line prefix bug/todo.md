# Todo — Unclosed line prefix

Spec: `spec.md`. Branch: `bug/unclosed-line-prefix` (from `main`, after PR #17 was merged).

Every task ends with a green build and green tests. A task that adds or changes a scenario also regenerates
`.doc/rules-overview.md`, so the `Meta` scenarios stay green.

## Tasks

- [x] **1. `NumberedLines.Salvage` (spec §3.1).** In `NumberedLines.cs`: the `SalvagedLines` record, the `Unclosed`
  regex, `Salvage(string response, int count)`, and a private `SplitLines` shared with `Parse`. `Parse` keeps its
  behaviour. In `StringTable.feature`: new rule `StringTable.Salvage` with the approved wording and the salvage
  examples of §5 (including `[2> b`); one new example under `StringTable.NumberedLines` (`"[1] A\n[2~B"`). New steps
  in `StringTableSteps.cs`: `the response … is salvaged as {n} numbered lines`, `the kept lines are {}`,
  `the salvage reason is {}`.
  Rules: `StringTable.Salvage`, `StringTable.NumberedLines`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=StringTable"` green, count not 0.
  Done: 525 tests green. New step phrases: `is salvaged as {n} numbered lines` (no step ran `Salvage`),
  `the kept lines are {}` and `the salvage reason is {}` (the `numbered texts` step has no gaps).

- [x] **2. Salvage in the batch path (spec §3.2, D2).** In `StringTableSource.cs`: the `Answer` record, `Request`
  gets `bool salvage` and returns lines with gaps plus the salvage reason; `AskBatchAsync` asks the gaps alone and
  joins the reasons; `AskAloneAsync` passes `salvage: false`. In `StringTable.feature`: the three run examples under
  `StringTable.Salvage`; the new wording and the new scenario of `StringTable.BatchRetry`.
  Rules: `StringTable.Salvage`, `StringTable.BatchRetry`.
  **Verification:** `--filter "Description=StringTable"` green, count not 0; the new run scenarios were red before
  the code change.
  Done: the five new scenarios were red, 530 tests green after the change.

- [x] **3. Rejected answers and the unchanged rules (D3, D4).** A salvaged answer is handed over with the salvage
  reason (in `Request`, through `HandOver`). XML doc comments in `TranslationSource.cs` and `RejectedAnswer.cs`:
  "refused or salvaged for its numbering". In `StringTable.feature`: the new wording and scenario of
  `StringTable.RejectedAnswer`; one new scenario each under `StringTable.Fallback` and `StringTable.ReviewSave`.
  Rules: `StringTable.RejectedAnswer`, `StringTable.Fallback`, `StringTable.ReviewSave`.
  **Verification:** `dotnet test BookTranslator.slnx` green.
  Done: 533 tests green; the doc comment of `TranslationRun`'s `rejected` parameter was changed too.

- [x] **4. Docs.** `README.md` (string table section): one clause, a line that lost its number is asked alone and
  the good lines of the batch are kept. `docs/images/string-table.svg`: the "numbering broken" line gets the salvage.
  `.doc/plans-issues.md`: the `unnumbered line` entry says the fix is built and what is still open (task 5).
  **Verification:** the README row and the picture read right when rendered; build and tests green.
  Done: build and tests green, the SVG parses; neither the README nor the picture was looked at rendered.

## Review follow-ups (`review.md`)

- [x] **6. F1: the salvage reason step asserts null too.** In `StringTableSteps.cs`, `ThenSalvageReason`:
  `(_salvaged?.Reason).Should().Be(reason.Value)`, so a non-null reason fails when `Salvage` returned null.
  Rule: `StringTable.Salvage`.
  **Verification:** temporarily change one expected reason of a not-salvaged row from `(null)` to `"x"`: the row
  fails; with `(null)` back, `--filter "Description=StringTable"` green, count not 0.
  Done: with `"x"` the 4 not-salvaged rows failed; with `(null)` back, 111 StringTable tests green.

- [x] **7. F4: two edge-case examples.** In `StringTable.feature`, under `StringTable.Salvage`: a salvage row
  `"[1] a\n[2\n[3] c"` → kept `"1: a", "3: c"`, reason `"unclosed prefix in 2"`. Under `StringTable.BatchRetry`,
  scenario "An answer salvaged on the second attempt ends the retries": add
  `And the rejected answers are "0001_0001 attempt 1 of 3: missing 2", "0001_0001 attempt 2 of 3: unclosed prefix in 2"`.
  Existing step vocabulary only. Regenerate `.doc/rules-overview.md`.
  Rules: `StringTable.Salvage`, `StringTable.BatchRetry`.
  **Verification:** `dotnet test BookTranslator.slnx` green; `Meta` scenarios green; the overview shows the new counts.
  Done: build and 534 tests green, overview regenerated (`StringTable.Salvage` 14 tests).

Phase 5 (test review): skipped (user, 2026-12-11). F2 and F3 (Nits) are not done.

## Manual check

- [x] **5. RDR2 run with the new build (user).** Resume the `german-translation` run without a reset for at least 100
  batches.
  **Verification:** no drift; the log shows `asking 1 string one by one (unclosed prefix in …)` where batches used to
  fall back completely; the time of such a batch is close to a normal one.
  Done: confirmed by the user on 2026-12-11.
