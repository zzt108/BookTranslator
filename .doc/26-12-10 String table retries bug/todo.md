# Todo — String table retries bug

Spec: `spec.md` (Phase 1b applied, `spec-review.md`). Branch: `bug/string-table-retries`.
Every task ends with a green `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx`.
Scenarios go under their `Rule:` block (feature file named per task); text cells are quoted, `(null)` for null. A new
step phrase gets its reason in the task's done note (the expected phrases are listed in spec §5 "Steps").
Order: exceptions and waiting first, then the limit, then the batch flow, then the notes, then the App.

## Setup

- [ ] **1. Version marker.** Create the empty file `.version/pr-<N>` with the number of the draft PR (opened right after
  the Phase 2 commit; the marker goes in with the next commit, i.e. this task).
  **Verification:** `dotnet build` shows the version `v2.<N> · …`.

## Core: bad answers and waiting — rule `Translation.Retry` (`Translation.feature`)

- [ ] **2. `BadAnswerException`.** New abstract `Translation/BadAnswerException.cs`; `EmptyResponseException`,
  `ResponseCutOffException` and `NumberedLinesException` derive from it. `ResponseCutOffException`'s message becomes
  "The model's answer was cut off at the length limit." `StringTableSource.IsBadAnswer` becomes
  `ex is BadAnswerException`. No behaviour change.
  **Verification:** build green; all existing tests green (the cut-off scenario checks only "cut off").

- [ ] **3. No wait after a bad answer.** `RetryPolicy` waits `Delay` only before a retry after a failure that is not a
  `BadAnswerException`. Update the `Translation.Retry` description to the approved wording (spec §5). New step
  `the model's answer is cut off` (RetrySteps); two new scenarios: cut off, cut off, "Szia." → 2 retries, 0 s
  waited; fail "first", cut off, "Szia." → 2 retries, 10 s waited. The three existing scenarios stay unchanged.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Translation"` green, the 5
  `Translation.Retry` scenarios run (count not 0).

## Core: output limit — rule `Translation.OutputLimit` (`Translation.feature`)

- [ ] **4. `OutputLimit`.** New `Translation/OutputLimit.cs`: `Minimum = 256`, `For(text, settings)` returns
  `Math.Max(256, text.Length * 3 / 2)` with thinking off, null with thinking on. New `Rule: Translation.OutputLimit`
  (approved description) with the scenarios of the pure function: 6 → 256, 2000 → 3000, 171 → 256, 175 → 262,
  thinking on → no limit. New steps: `the output limit for a text of {int} characters is {int}` and a phrase for
  thinking on.
  **Verification:** the 5 scenarios run and pass.

- [ ] **5. `max_tokens` on every request.** `ILlmClient.ChatAsync(messages, settings, int? maxTokens, ct)`;
  `LlmClient` writes `"max_tokens"` only when given. Callers pass `OutputLimit.For(...)` with the text of spec §3
  (book: `job.Chunk.Text`; string table: the numbered lines of the request; title: the original title;
  `EngineService.TestTranslationAsync`: the test sentence). Follow the signature in `DebugLlmClient`,
  `SwitchingLlmClient`, `FakeLlmClient` (records the limit per call) and the `ChatAsync` calls in `RetrySteps` and
  `TranslationSteps` (null). Scenarios: `LlmClient` with limit 300 → body holds `"max_tokens":300`, without → no
  `max_tokens` (read the body inside the stub's respond function); book chunks of 10 and 100 words, chunk 1 already
  translated as "Previous passage." → request 1 allows at most 748. New steps: `request {int} allows at most {int}
  tokens`, `request {int} has no token limit`, a phrase that reads the request body.
  **Verification:** build green (App included); the `Translation.OutputLimit` scenarios (now 8) run and pass; all
  other tests green.

## Core: batch flow — rules `StringTable.BatchRetry` (new), `StringTable.Fallback` (`StringTable.feature`)

- [ ] **6. Plural step forms.** `the model then answers {int} time(s)…`, `the next {int} response(s) are cut off`,
  `the next {int} request(s) fail with the HTTP error {}`. No scenario changes.
  **Verification:** all tests green; the existing "1 times" in `StringTable.feature` still binds.

- [ ] **7. New batch flow.** `BatchTranslator` per spec §3: the batch action catches `ResponseCutOffException` and
  returns "cut off"; in a request of more than one string a structural token difference is no longer a failed try;
  the reason of the switch to one by one is kept (cut-off message, last broken answer, or
  `structural tokens differ`); a request of one string keeps its 3 tries. **Rewrite the two old scenarios on
  purpose** (they would stay green by coincidence, spec §5): remove the `StringTable.Fallback` outline "A batch that
  stays unusable…" and the scenario "Only the string that lost a structural token…"; add `Rule:
  StringTable.BatchRetry` (approved description) with: numbering broken 3× → 5 asks; numbering broken once, then
  intact → 2 asks; batch cut off once → 3 asks; "~1~ Alpha", "Beta" answered "[1] x\n[2] y" once → 2 asks, stored
  "[1] hu ~1~ Alpha\n[2] y". Update the `StringTable.Fallback` description (approved wording) and add: batch cut off,
  then "Alpha" alone cut off once → 4 asks, "[1] hu Alpha\n[2] hu Beta".
  **Verification:** `--filter "Description=StringTable"` green; `StringTable.BatchRetry` runs 4 scenarios,
  `StringTable.Fallback` keeps its unchanged scenarios (7 asks, 3 asks, HTTP 500 after 3, after 6) plus the new one.

- [ ] **8. Limit of a string table request.** Scenario under `Translation.OutputLimit`: string table project with two
  50-word texts (149 characters each), first response cut off → request 1 allows at most 460, request 2 (the first
  string alone) at most 256. New step: a phrase that puts word-count texts into a string table project.
  **Verification:** the scenario runs and passes; `Translation.OutputLimit` has 9 scenarios.

## Core: retry notes — rule `Run.RetryLog` (`Run.feature`)

- [ ] **9. `RetryNote` and the notes callback.** `ChunkJob.OnRetry` becomes `Action<int, Exception>`, new
  `ChunkJob.OnNote` (`Action<string>`); `RetryNote(ChunkId Chunk, string Text)`; `TranslationRun.ExecuteAsync` and
  `RetranslateAsync` take `Action<RetryNote>? notes = null`; `OnRetry` counts and writes `retry <attempt>
  (<message>)`; `BatchTranslator` writes `asking <n> string(s) one by one (<reason>)` through `OnNote`; the title
  request reports with the id of the chunk it comes before. New `Rule: Run.RetryLog` (approved description) with the
  5 examples of spec §5; new step `the notes are {}`.
  **Verification:** `--filter "Description=Run"` green, the 5 `Run.RetryLog` scenarios run; the run's retry count
  scenarios (`the run counts …`) stay green.

## App

- [ ] **10. Log the notes.** `JobService` passes `note => _logger.LogInformation("{Project} {Chunk}: {Text}", …)` to
  both `ExecuteAsync` and `RetranslateAsync`.
  **Verification:** build green; all tests green. The log line itself is checked in task 13 (no seam in the specs
  project, which references only Core).

## Docs

- [ ] **11. Rules overview.** Regenerate: `$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs }
  finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.
  **Verification:** `.doc/rules-overview.md` lists `Translation.OutputLimit`, `StringTable.BatchRetry` and
  `Run.RetryLog` as ✅ and the changed descriptions of `Translation.Retry` and `StringTable.Fallback`; the `Meta`
  scenarios are green.

- [ ] **12. Backlog.** In `.doc/plans-issues.md` move the issue "String table runs spend about half their time on
  retries" to "Waiting for a manual check" (pointer to task 13).
  **Verification:** the entry is no longer under "Issues"; it names this feature folder and task 13.

## Manual check

- [ ] **13. RDR2 run with the new build (user).** Note `retries` and `completedChunks` of
  `german-translation/run.json`, then resume the full job without a reset (no drift message expected) for at least
  100 batches. Compute (retries after − retries before) / (batches after − batches before) and compare with 0.68.
  Look in `app-YYYYMMDD.log` for lines `retry …` and `asking … one by one (…)`, and in the run's warnings for new
  `source text kept (… cut off …)` that would show a limit too low.
  **Verification:** no drift; the new ratio is clearly below 0.68; log lines present with chunk ids and reasons; no
  run of `cut off` warnings. Result in the done note.
