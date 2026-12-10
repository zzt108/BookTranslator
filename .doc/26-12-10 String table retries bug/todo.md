# Todo — String table retries bug

Spec: `spec.md` (Phase 1b applied, `spec-review.md`). Branch: `bug/string-table-retries`.
Every task ends with a green `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx`.
Scenarios go under their `Rule:` block (feature file named per task); text cells are quoted, `(null)` for null. A new
step phrase gets its reason in the task's done note (the expected phrases are listed in spec §5 "Steps").
Order: exceptions and waiting first, then the limit, then the batch flow, then the notes, then the App.

## Setup

- [x] **1. Version marker.** Create the empty file `.version/pr-<N>` with the number of the draft PR (opened right after
  the Phase 2 commit; the marker goes in with the next commit, i.e. this task).
  **Verification:** `dotnet build` shows the version `v2.<N> · …`.
  Done: `.version/pr-16`; the App is built as `2.16`.

## Core: bad answers and waiting — rule `Translation.Retry` (`Translation.feature`)

- [x] **2. `BadAnswerException`.** New abstract `Translation/BadAnswerException.cs`; `EmptyResponseException`,
  `ResponseCutOffException` and `NumberedLinesException` derive from it. `ResponseCutOffException`'s message becomes
  "The model's answer was cut off at the length limit." `StringTableSource.IsBadAnswer` becomes
  `ex is BadAnswerException`. No behaviour change.
  **Verification:** build green; all existing tests green (the cut-off scenario checks only "cut off").
  Done: 473 tests green.

- [x] **3. No wait after a bad answer.** `RetryPolicy` waits `Delay` only before a retry after a failure that is not a
  `BadAnswerException`. Update the `Translation.Retry` description to the approved wording (spec §5). New step
  `the model's answer is cut off` (RetrySteps); two new scenarios: cut off, cut off, "Szia." → 2 retries, 0 s
  waited; fail "first", cut off, "Szia." → 2 retries, 10 s waited. The three existing scenarios stay unchanged.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Translation"` green, the 5
  `Translation.Retry` scenarios run (count not 0).
  Done: 475 tests green. New step `the model's answer is cut off`: no existing phrase gives `RetrySteps` a bad answer.
  The rules overview was regenerated here, not only in task 11, because its `Meta` scenario goes red with every rule change.

## Core: output limit — rule `Translation.OutputLimit` (`Translation.feature`)

- [x] **4. `OutputLimit`.** New `Translation/OutputLimit.cs`: `Minimum = 256`, `For(text, settings)` returns
  `Math.Max(256, text.Length * 3 / 2)` with thinking off, null with thinking on. New `Rule: Translation.OutputLimit`
  (approved description) with the scenarios of the pure function: 6 → 256, 2000 → 3000, 171 → 256, 175 → 262,
  thinking on → no limit. New steps: `the output limit for a text of {int} characters is {int}` and a phrase for
  thinking on.
  **Verification:** the 5 scenarios run and pass.
  Done: 480 tests green. New phrases, none of which existed: `the output limit for a text of {int} characters is
  {int}`, `there is no output limit for a text of {int} characters` (`{int}` cannot say "none"), `the profile has
  thinking on`.

- [x] **5. `max_tokens` on every request.** `ILlmClient.ChatAsync(messages, settings, int? maxTokens, ct)`;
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
  Done: 483 tests green. New phrases: `request {int} allows at most {int} tokens` (nothing read the limit);
  `... from the model server with a limit of {int}` and `the request body (does not) hold(s) {}` (nothing read the
  body). `request {int} has no token limit` was not added: no approved example uses it.

## Core: batch flow — rules `StringTable.BatchRetry` (new), `StringTable.Fallback` (`StringTable.feature`)

- [x] **6. Plural step forms.** `the model then answers {int} time(s)…`, `the next {int} response(s) are cut off`,
  `the next {int} request(s) fail with the HTTP error {}`. No scenario changes.
  **Verification:** all tests green; the existing "1 times" in `StringTable.feature` still binds.
  Done: 483 tests green; the phrases take `time(s)`, `response(s)`, `request(s)`, so a count of 1 reads naturally.

- [x] **7. New batch flow.** `BatchTranslator` per spec §3: the batch action catches `ResponseCutOffException` and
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
  Done: 485 tests green. `BatchTranslator` is split into `AskBatchAsync`, `AskAloneAsync` and `Request`; the
  `IsBadAnswer` helper is gone (`catch (BadAnswerException)`). Added phrase `the next {int} response is cut off`, so
  that a count of 1 reads naturally.

- [x] **8. Limit of a string table request.** Scenario under `Translation.OutputLimit`: string table project with two
  50-word texts (149 characters each), first response cut off → request 1 allows at most 460, request 2 (the first
  string alone) at most 256. New step: a phrase that puts word-count texts into a string table project.
  **Verification:** the scenario runs and passes; `Translation.OutputLimit` has 9 scenarios.
  Done: 486 tests green. New phrase `a string table project with texts of {} words`: the existing word-count step
  feeds the batch planner only, not a project.

## Core: retry notes — rule `Run.RetryLog` (`Run.feature`)

- [x] **9. `RetryNote` and the notes callback.** `ChunkJob.OnRetry` becomes `Action<int, Exception>`, new
  `ChunkJob.OnNote` (`Action<string>`); `RetryNote(ChunkId Chunk, string Text)`; `TranslationRun.ExecuteAsync` and
  `RetranslateAsync` take `Action<RetryNote>? notes = null`; `OnRetry` counts and writes `retry <attempt>
  (<message>)`; `BatchTranslator` writes `asking <n> string(s) one by one (<reason>)` through `OnNote`; the title
  request reports with the id of the chunk it comes before. New `Rule: Run.RetryLog` (approved description) with the
  5 examples of spec §5; new step `the notes are {}`.
  **Verification:** `--filter "Description=Run"` green, the 5 `Run.RetryLog` scenarios run; the run's retry count
  scenarios (`the run counts …`) stay green.
  Done: 491 tests green. New phrases: `the notes are {}` (nothing read notes) and `the next {int} request fails with
  the HTTP error {}` (a count of 1 reads naturally).

## App

- [x] **10. Log the notes.** `JobService` passes `note => _logger.LogInformation("{Project} {Chunk}: {Text}", …)` to
  both `ExecuteAsync` and `RetranslateAsync`.
  **Verification:** build green; all tests green. The log line itself is checked in task 15 (no seam in the specs
  project, which references only Core).
  Done: build and 491 tests green; `JobService.LogNote` serves both calls.

## Docs

- [x] **11. Rules overview.** Regenerate: `$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs }
  finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.
  **Verification:** `.doc/rules-overview.md` lists `Translation.OutputLimit`, `StringTable.BatchRetry` and
  `Run.RetryLog` as ✅ and the changed descriptions of `Translation.Retry` and `StringTable.Fallback`; the `Meta`
  scenarios are green.
  Done: regenerated after every rule change; the three new rules are listed as ✅, 491 tests green.

- [x] **12. Backlog.** In `.doc/plans-issues.md` move the issue "String table runs spend about half their time on
  retries" to "Waiting for a manual check" (pointer to task 15).
  **Verification:** the entry is no longer under "Issues"; it names this feature folder and task 15.
  Done.

## Review follow-ups (`review.md`, accepted 2026-12-10)

- [x] **13. Title request scenarios (F1).** Two scenarios that go through `ProposeTitleAsync`, existing steps only:
  - Under `Run.RetryLog` (`Run.feature`), "A retry of the title request is reported with the chunk it comes before":
    a book of 1 chunks, the project has no translated title, the title request fails once with "connection lost", the
    model translates the title as "A hobbit", the book is translated → the notes are
    `"0001_0001: retry 1 (connection lost)"`, the run counts 1 retry.
  - Under `Translation.OutputLimit` (`Translation.feature`), "The title request is sent with a limit": a book of 1
    chunks, the project has no translated title, the model translates the title as "A hobbit", the book is translated
    → request 1 allows at most 256 tokens. (The title "Book" is under the floor, so the scenario proves that the
    limit is sent, not which text it was computed from; that is `OutputLimit.For(originalTitle, …)` by reading.)
  Regenerate the rules overview.
  **Verification:** `--filter "Description=Run"` and `--filter "Description=Translation"` green, counts not 0;
  `Run.RetryLog` has 6 scenarios, `Translation.OutputLimit` 10 in `.doc/rules-overview.md`; `Meta` green. Mutation
  check by hand: in `ExecuteAsync`, passing `(_, _) => retries++` instead of `job.OnRetry` to `ProposeTitleAsync`
  turns the notes scenario red; in `ProposeTitleAsync`, passing `null` instead of `limit` turns the limit scenario red
  (revert both afterwards).
  Done: 493 tests green, no new step phrases. Mutation check: with both mutations in, exactly the two new scenarios
  were red; both reverted.

- [x] **14. `ResponseCutOffException` summary (F2).** In `LlmClient.cs` replace "The answer hit the length limit; the
  same request would be cut off again." with "The answer hit the length limit (`max_tokens` or the context size)."
  No behaviour change.
  **Verification:** build green, all tests green.
  Done: the summary already had the new text; 494 tests green. The running app locked its output DLL, so the App was
  compiled into a separate output folder (0 warnings, 0 errors).

## Manual check

- [x] **15. RDR2 run with the new build (user).** Note `retries` and `completedChunks` of
  `german-translation/run.json`, then resume the full job without a reset (no drift message expected) for at least
  100 batches. Compute (retries after − retries before) / (batches after − batches before) and compare with 0.68.
  Look in `app-YYYYMMDD.log` for lines `retry …` and `asking … one by one (…)`, and in the run's warnings for new
  `source text kept (… cut off …)` that would show a limit too low. Once, before or after the run: press the test
  translation on the Setup page; the sentence comes back whole (F3: `EngineService.TestTranslationAsync` now sends a
  limit and has no automated test).
  **Verification:** no drift; the new ratio is clearly below 0.68; log lines present with chunk ids and reasons; no
  run of `cut off` warnings; the Setup test sentence is complete. Result in the done note.
  Run result (2026-12-10, batches 1214–1342, 129 batches): no drift; 69 retries, 0.53 per batch (old run 0.68); mean
  time per batch 52 s against 84 s before (median 33 s both; longest 158 s against 1753 s), measured from the chunk
  file times; no new `cut off` warning. Log lines present. Open: `unnumbered line` ended 17 of the 129 batches in
  one-by-one asking (34 % of the time), see `.doc/plans-issues.md`. The Setup test sentence came back whole (user): "Mivel az idő szép volt, gyalog mentünk a régi kikötőbe."

## Test review follow-ups (`test-quality.md`, T1 and T2 accepted 2026-12-10)

- [x] **16. Empty batch answer scenario (T1).** Under `StringTable.BatchRetry` (`StringTable.feature`), existing steps
  only, "An empty answer is asked again as a batch": a string table project with the texts "Alpha", "Beta", the model
  then answers 1 time with the lines "", the book is translated → the model was asked 2 times, batch 1 is stored as
  "[1] hu Alpha\n[2] hu Beta", batch 1 has the warning (null). The rule description stays as it is (the optional
  wording change in `test-quality.md` T1 was not taken). Regenerate the rules overview.
  **Verification:** `--filter "Description=StringTable"` green, count not 0; `StringTable.BatchRetry` has 5 scenarios
  in `.doc/rules-overview.md`; `Meta` green. Mutation check by hand: make `EmptyResponseException` derive from
  `Exception` instead of `BadAnswerException` → the new scenario turns red; revert afterwards.
  Done: with one empty answer the scenario stayed green under the mutation (the second ask succeeds either way). The
  example was changed with the user's approval to 3 empty answers and 5 asks, titled "Empty answers to the end send
  the strings one by one": red with the mutation, green without. 79 string table scenarios green.

- [x] **17. Exact `max_tokens` assertion (T2).** In `Translation.feature`, scenario "The limit is sent to the model
  server": replace `Then the request body holds ""max_tokens":300""` with `Then the request to the model server allows
  at most 300 tokens`. In `TranslationSteps.cs`, bind that phrase to read the value from the JSON body
  (`JsonDocument.Parse(_requestBody).RootElement.GetProperty("max_tokens").GetInt32()`) and compare it exactly; remove
  the `the request body holds {}` binding (its only use is this scenario). `the request body does not hold {}` stays.
  New step phrase, reason: a substring cannot assert a number exactly (`"max_tokens":300` also matches 3000); worded
  after the existing `request {int} allows at most {int} tokens`.
  Regenerate the rules overview (the counts do not change).
  **Verification:** `--filter "Description=Translation"` green, count not 0; `Meta` green. Mutation check by hand:
  send `maxTokens * 10` in `LlmClient` → the scenario turns red (it stayed green with the old substring); revert
  afterwards.
  Done: 494 tests green; red with the mutation, which is reverted. New phrase as given in the task.
