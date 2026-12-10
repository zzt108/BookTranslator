# Review — String table retries bug

Phase 4, 2026-12-10. Compared: `git diff main` (working tree, branch `bug/string-table-retries`, PR #16) against
`spec.md` (Phase 1b applied) and `todo.md`.

## 1. Summary & Verdict

The change does what the spec asks: every translation request sends `max_tokens` (1.5 × the characters of the text to
translate, at least 256, none with thinking on); a bad answer is asked again without the 10 s wait; a cut-off batch is
not asked again; a structural token difference no longer re-asks the whole batch; every retry and every switch to
one-by-one asking reaches the App log through `RetryNote`. Book and string table paths share one retry policy, the
run fingerprint and the run file format are untouched.

- Build: green, 0 warnings, 0 errors (`dotnet build BookTranslator.slnx`).
- Tests: 491 passed, 0 failed, 0 skipped (`dotnet test BookTranslator.slnx`); the `Meta` scenarios are green, so
  `.doc/rules-overview.md` matches the feature files (✅ 81 · ◐ 1).
- Every example of spec §5 has its scenario: `Translation.Retry` 5, `Translation.OutputLimit` 9 (6 outline rows + 3),
  `StringTable.BatchRetry` 4, `StringTable.Fallback` 5, `Run.RetryLog` 5.

**Verdict: ready to merge after the manual check (todo task 13).** No blocking finding; one Low test gap (F1), one
Low addition to the manual check (F3), one Nit (F2).

## 2. Spec Compliance Checklist

| Spec item | Status | Where |
|---|---|---|
| D1 `max_tokens` = max(256, 1.5 × characters), thinking on → none | ✅ | `OutputLimit.For` |
| D1 text per caller: book chunk, numbered lines, title, test sentence | ✅ | `ChunkedBook.cs`, `StringTableSource.Request`, `TranslationRun.ProposeTitleAsync`, `EngineService.TestTranslationAsync` |
| D1 `LlmClient` writes `max_tokens` only when given | ✅ | `LlmClient.ChatAsync` |
| D1 limit not in `RunFingerprint` | ✅ | no change to the fingerprint |
| D2 server failure → 10 s wait, 3 tries in all | ✅ | `RetryPolicy` (`ex is not BadAnswerException`) |
| D2 cut-off batch → no batch retry, one by one | ✅ | `AskBatchAsync` catches `ResponseCutOffException` inside the action |
| D2 broken numbering / empty → asked again at once, 3 tries, then one by one | ✅ | `AskBatchAsync`, `NumberedLines.Parse` throws `EmptyResponseException` / `NumberedLinesException` |
| D2 structural difference → good strings kept, the rest one by one | ✅ | `AskBatchAsync` (`TokensDiffer`) |
| D2 single string: 3 tries, structural difference and cut-off are failed tries | ✅ | `AskAloneAsync` |
| D2 server failure on the last try stops the run | ✅ | `BadAnswerException` is the only type caught |
| D4 `RetryNote`, `notes` on `ExecuteAsync` and `RetranslateAsync` | ✅ | `TranslationRun.cs` |
| D4 retry count counts `OnRetry` only | ✅ | `Job(...)` `count()` inside `OnRetry` only |
| D4 title request reports with the id of the chunk it comes before | ✅ (untested, F1) | `ExecuteAsync` builds the `ChunkJob` before the title request and passes `job.OnRetry` |
| D4 `JobService` logs `{Project} {Chunk}: {Text}` for both calls | ✅ (manual, task 13) | `JobService.LogNote` |
| Bad answer types derive from `BadAnswerException` | ✅ | `ResponseCutOffException`, `EmptyResponseException`, `NumberedLinesException` |
| `ResponseCutOffException` message | ✅ | "The model's answer was cut off at the length limit." |
| `StringTableSource.IsBadAnswer` → `ex is BadAnswerException` | ✅ deviation, better | helper removed, `catch (BadAnswerException)` (todo task 7 note) |
| Old scenarios rewritten on purpose | ✅ | outline removed, "Only the string that lost a structural token…" moved to `StringTable.BatchRetry` with 1 answer / 2 asks |
| Backlog entry moved to "Waiting for a manual check" | ✅ | `.doc/plans-issues.md` |
| Rules overview regenerated | ✅ | `.doc/rules-overview.md` |
| Manual RDR2 check | ⏳ open | todo task 13 |

Documented step deviations (todo done notes, accepted): `request {int} has no token limit` not added (no approved
example needs it); extra singular phrases `the next {int} response is cut off`, `the next {int} request fails with the
HTTP error {}`; `there is no output limit for a text of {int} characters` because `{int}` cannot say "none".

## 3. Findings

### F1 — Low — The title request's limit and retry note are not tested

Spec §3 gives the title request its own limit (the original title) and says its retries are reported with the id of
the chunk it comes before. The code does both (`ProposeTitleAsync` gets `limit` and `job.OnRetry`), but no scenario
goes through that path: the default `RunContext` project already has `TranslatedTitle = "Könyv"`, so every
`Run.RetryLog` and `Translation.OutputLimit` scenario skips the title request. A later change that, for example,
creates the `ChunkJob` after the title again, or passes `() => retries++` back, would stay green.

Recommendation: one scenario under `Run.RetryLog`, with existing steps only: a project without a translated title, a
book of 1 chunk, the next request fails with "first" → notes `0001_0001: retry 1 (first)`, the run counts 1 retry,
request 1 allows at most 256 tokens.

### F2 — Nit — `ResponseCutOffException` summary no longer matches its use

`LlmClient.cs`: "The answer hit the length limit; the same request would be cut off again." Since this change a
cut-off string asked alone is asked again on purpose (Q3), a cut-off book chunk is asked again (unchanged), and the
limit is now usually `max_tokens`, not the context. Suggested summary: "The answer hit the length limit (`max_tokens`
or the context size)."

### F3 — Low — The Setup test sentence is not in the manual check

`EngineService.TestTranslationAsync` now sends a limit (256 for the test sentence). The Specs project references only
Core, so neither this call nor `JobService.LogNote` has an automated test. Task 13 covers the log lines but not the
Setup page. Recommendation: add to task 13 "press the test translation on the Setup page once; the sentence comes back
whole".

### F4 — Info — Tokens of a cut-off answer are not counted (unchanged)

`LlmClient` throws `ResponseCutOffException` before it builds an `LlmResult`, so the completion tokens and speed of a
cut-off answer never reach `Usage` or the run's token count. This was already so; with the limit a runaway now costs at
most 1.5 × the batch instead of the whole context, so the undercount is much smaller. No action proposed.

## 4. Edge Cases Re-checked

- **Mixed series:** broken numbering, then two server failures → `RetryPolicy` rethrows the last (HTTP) error, which is
  not a `BadAnswerException`, so it leaves `BatchTranslator` and stops the run. Unchanged, scenario "after 6 asks".
- **Broken numbering, then a cut-off** in one batch series: the cut-off is returned from the action, the batch goes
  one by one with the cut-off as reason; the earlier retry stays counted.
- **Batch of one:** skips `AskBatchAsync` and its note, goes straight to `AskAloneAsync` (spec diagram note).
- **Cancellation:** `RetryPolicy`'s filter `!ct.IsCancellationRequested` is unchanged; a cancelled call writes no note.
- **Thinking on:** `OutputLimit.For` returns null, `LlmClient` writes no `max_tokens`.
- **Resume:** no fingerprint or run file change, so a running project resumes without drift.
- **Line endings:** the edited files are CRLF throughout; git's "LF will be replaced by CRLF" warnings are only the
  `autocrlf` normalisation, not mixed endings.

## 5. Recommended Follow-ups

1. F1: add the title scenario under `Run.RetryLog` (Phase 2 → 3 task).
2. F2: reword the `ResponseCutOffException` summary (same task, no behaviour change).
3. F3: extend todo task 13 with the Setup test sentence.
4. Todo task 13 (user): the RDR2 run; then the backlog entry moves to "Done" and the PR leaves draft.

## 6. Diagrams (as built)

Batch flow. Matches the spec diagram; the method names are the ones the code uses.

```plantuml
@startuml
start
if (More than one string?) then (yes)
  :AskBatchAsync with max_tokens;
  note right
    Request() builds the messages and the
    limit once; RetryPolicy calls it per try.
    Server failure: 10 s wait, last try stops the run.
  end note
  if (ResponseCutOffException?) then (yes)
    :All strings alone\nreason = cut-off message;
    note right: caught inside the action,\nno OnRetry, no batch retry
  elseif (Numbering broken or empty\nafter 3 tries?) then (yes)
    :All strings alone\nreason = last message;
  else (intact)
    :Good lines kept;
    :Strings whose tokens differ alone\nreason = structural tokens differ;
  endif
  if (Any string alone?) then (yes)
    :OnNote "asking n strings one by one";
  endif
else (no)
  :The one string alone;
endif
:AskAloneAsync per string, at most 3 tries;
note right: still failing: source text kept,\nwarning
:Store the batch;
stop
@enduml
```

Retry notes from Core to the log. Deviation from the spec diagram: none in the flow; the title request (not shown)
uses the same `ChunkJob.OnRetry` and is not covered by a scenario (F1).

```plantuml
@startuml
participant JobService
participant TranslationRun
participant BatchTranslator
participant RetryPolicy
participant LlmClient

JobService -> TranslationRun : ExecuteAsync(plan, ..., LogNote)
TranslationRun -> TranslationRun : Job(..., notes, retries++)
TranslationRun -> BatchTranslator : TranslateAsync(ChunkJob)
BatchTranslator -> RetryPolicy : ExecuteAsync(ask, job.OnRetry)
RetryPolicy -> LlmClient : ChatAsync(messages, settings, limit)
LlmClient --> RetryPolicy : NumberedLinesException("missing 2")
RetryPolicy -> TranslationRun : OnRetry(1, ex)
TranslationRun -> JobService : RetryNote(0001_0001, "retry 1 (missing 2)")
note right of RetryPolicy : BadAnswerException:\nno wait before try 2
RetryPolicy -> LlmClient : ChatAsync (try 2, at once)
LlmClient --> BatchTranslator : lines, one string's tokens differ
BatchTranslator -> TranslationRun : OnNote("asking 1 string one by one (structural tokens differ)")
TranslationRun -> JobService : RetryNote(...)
BatchTranslator -> LlmClient : ChatAsync(the string alone, 256)
LlmClient --> BatchTranslator : answer
BatchTranslator --> TranslationRun : ChunkTranslation
@enduml
```
