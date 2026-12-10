# Todo — Unclosed line prefix

Spec: `spec.md`. Branch: `bug/unclosed-line-prefix` (from `main`, after PR #17 was merged).

Every task ends with a green build and green tests. A task that adds or changes a scenario also regenerates
`.doc/rules-overview.md`, so the `Meta` scenarios stay green.

## Tasks

- [ ] **1. `NumberedLines.Salvage` (spec §3.1).** In `NumberedLines.cs`: the `SalvagedLines` record, the `Unclosed`
  regex, `Salvage(string response, int count)`, and a private `SplitLines` shared with `Parse`. `Parse` keeps its
  behaviour. In `StringTable.feature`: new rule `StringTable.Salvage` with the approved wording and the salvage
  examples of §5 (including `[2> b`); one new example under `StringTable.NumberedLines` (`"[1] A\n[2~B"`). New steps
  in `StringTableSteps.cs`: `the response … is salvaged as {n} numbered lines`, `the kept lines are {}`,
  `the salvage reason is {}`.
  Rules: `StringTable.Salvage`, `StringTable.NumberedLines`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=StringTable"` green, count not 0.

- [ ] **2. Salvage in the batch path (spec §3.2, D2).** In `StringTableSource.cs`: the `Answer` record, `Request`
  gets `bool salvage` and returns lines with gaps plus the salvage reason; `AskBatchAsync` asks the gaps alone and
  joins the reasons; `AskAloneAsync` passes `salvage: false`. In `StringTable.feature`: the three run examples under
  `StringTable.Salvage`; the new wording and the new scenario of `StringTable.BatchRetry`.
  Rules: `StringTable.Salvage`, `StringTable.BatchRetry`.
  **Verification:** `--filter "Description=StringTable"` green, count not 0; the new run scenarios were red before
  the code change.

- [ ] **3. Rejected answers and the unchanged rules (D3, D4).** A salvaged answer is handed over with the salvage
  reason (in `Request`, through `HandOver`). XML doc comments in `TranslationSource.cs` and `RejectedAnswer.cs`:
  "refused or salvaged for its numbering". In `StringTable.feature`: the new wording and scenario of
  `StringTable.RejectedAnswer`; one new scenario each under `StringTable.Fallback` and `StringTable.ReviewSave`.
  Rules: `StringTable.RejectedAnswer`, `StringTable.Fallback`, `StringTable.ReviewSave`.
  **Verification:** `dotnet test BookTranslator.slnx` green.

- [ ] **4. Docs.** `README.md` (string table section): one clause, a line that lost its number is asked alone and
  the good lines of the batch are kept. `docs/images/string-table.svg`: the "numbering broken" line gets the salvage.
  `.doc/plans-issues.md`: the `unnumbered line` entry says the fix is built and what is still open (task 5).
  **Verification:** the README row and the picture read right when rendered; build and tests green.

## Manual check

- [ ] **5. RDR2 run with the new build (user).** Resume the `german-translation` run without a reset for at least 100
  batches.
  **Verification:** no drift; the log shows `asking 1 string one by one (unclosed prefix in …)` where batches used to
  fall back completely; the time of such a batch is close to a normal one.
