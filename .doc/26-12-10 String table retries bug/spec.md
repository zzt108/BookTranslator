# Spec — String table retries bug

Status: Phase 1b done (2026-12-10). Decisions 1–4, the rule descriptions in §5 and the answers to Q1–Q4 approved by
the user; the findings of `spec-review.md` applied as proposed (user, 2026-12-10), with the limit factor set by the
measurement in §4.

## 1. Context & Goal

A full string table run (RDR2, 5589 batches of up to 40 strings, Qwen3.6 35B A3B, temperature 0.3) spent about half
of its generation time on retries (`001 issue.md`). Four causes, all in how a request and a bad answer are handled:

1. No `max_tokens` is sent, so a repetition loop runs until the 16384-token context is full (about 9 min), and the
   same batch usually loops again when it is asked again.
2. One string with a structural token difference makes the whole batch be asked again, twice.
3. Every retry waits 10 s, also after a bad answer the server returned without trouble.
4. The reason of a retry is dropped, so none of this was visible in the log.

Goal: a bad answer costs a fraction of a batch, a runaway answer stops early, a wait happens only when the server
failed, and every retry leaves a log line with its reason.

Agreed decisions:

| # | Decision |
|---|---|
| 1 | Every translation request sends `max_tokens` = 1.5 × the character count of the text to translate, at least 256. Book and string table alike. Not part of the run fingerprint: it does not change a translation that fits. (The factor was 1× in Phase 1; raised to 1.5× after the measurement in §4.) |
| 2 | Per kind of failure: server failure → 10 s wait, at most 3 tries in all (as now). Cut-off batch → no batch retry, its strings are asked one by one. Broken numbering → batch asked again at once, at most 3 tries in all, then one by one. Structural token difference → good strings kept, only the differing ones asked one by one, the batch is not asked again. |
| 3 | Sampling settings (top_p, top_k, presence_penalty) are out of scope: backlog idea "Sampling settings in model profiles". |
| 4 | Retry reasons are reported from Core to the App through a callback (`RetryNote`); `JobService` logs them. Core stays without a logging dependency. The run's retry count counts only retries, not the switch to one-by-one asking. |

Out of scope: sampling settings, the book path's behaviour after three bad answers (it still fails the job), a
change to the run file format.

## 2. Affected Files

Core:

- `src/BookTranslator.Core/Translation/OutputLimit.cs` (new): the `max_tokens` rule.
- `src/BookTranslator.Core/Translation/BadAnswerException.cs` (new): base class of the answers that are wrong but
  came back from a working server.
- `src/BookTranslator.Core/Translation/ILlmClient.cs`: `ChatAsync` gets `int? maxTokens`.
- `src/BookTranslator.Core/Translation/LlmClient.cs`: sends `max_tokens` when given; `ResponseCutOffException` derives
  from `BadAnswerException`, its message becomes "The model's answer was cut off at the length limit."
- `src/BookTranslator.Core/Translation/ResponseCleaner.cs`: `EmptyResponseException` derives from
  `BadAnswerException`.
- `src/BookTranslator.Core/StringTables/NumberedLines.cs`: `NumberedLinesException` derives from `BadAnswerException`.
- `src/BookTranslator.Core/Translation/RetryPolicy.cs`: waits only before a retry after a failure that is not a
  `BadAnswerException`. No other change: a cut-off batch is caught inside the batch's own action (see §3).
- `src/BookTranslator.Core/Translation/TranslationSource.cs`: `ChunkJob.OnRetry` carries the attempt and the
  exception; new `ChunkJob.OnNote`.
- `src/BookTranslator.Core/Translation/ChunkedBook.cs`: passes the limit and the retry details.
- `src/BookTranslator.Core/StringTables/StringTableSource.cs`: `BatchTranslator` flow of decision 2; notes.
- `src/BookTranslator.Core/Translation/TranslationRun.cs`: `RetryNote`, the notes callback on `ExecuteAsync` and
  `RetranslateAsync`, the limit for the title request.

App:

- `src/BookTranslator.App/Services/JobService.cs`: passes a callback that logs each note, to both
  `ExecuteAsync` and `RetranslateAsync`.
- `src/BookTranslator.App/Services/EngineService.cs`: the Setup test sentence sends a limit.
- `src/BookTranslator.App/Services/DebugLlmClient.cs`: `DebugLlmClient` and `SwitchingLlmClient` follow the new
  `ChatAsync` signature.

Tests:

- `tests/BookTranslator.Specs/Steps/Fakes.cs`: `FakeLlmClient` records the limit of each call.
- `tests/BookTranslator.Specs/Steps/RetrySteps.cs`, `StringTableSteps.cs`, `RunSteps.cs`, `TranslationSteps.cs`:
  steps for the scenarios of §5; the `ChatAsync` calls in `RetrySteps` and `TranslationSteps` pass the new
  `maxTokens` argument (null).
- `tests/BookTranslator.Specs/Features/Translation.feature`, `StringTable.feature`, `Run.feature`: the rules of §5.
- `.doc/rules-overview.md`: regenerated, never edited by hand.

Docs:

- `.doc/plans-issues.md`: the backlog entry "String table runs spend about half their time on retries" moves to
  "Waiting for a manual check" until the RDR2 check is done, then to "Done".

## 3. Architecture & Data Flow

### Output limit

```csharp
public static class OutputLimit
{
    public const int Minimum = 256;
    /// <summary>Null when thinking is on: the length of a thinking block cannot be foreseen.</summary>
    public static int? For(string text, RequestSettings settings);
}
```

`For` returns `Math.Max(Minimum, text.Length * 3 / 2)` (integer division) when `settings.DisableThinking` is true,
otherwise null. `text` is the
text to translate, never the prompt around it:

| Caller | Text |
|---|---|
| `BookSource.BookTranslator` | `job.Chunk.Text` (not the previous passage) |
| `StringTableSource.BatchTranslator` | `NumberedLines.Format(texts)` of the strings in that request |
| `TranslationRun.ProposeTitleAsync` | the original title |
| `EngineService.TestTranslationAsync` | the test sentence |

`ILlmClient.ChatAsync(messages, settings, int? maxTokens, ct)`; `LlmClient` writes `"max_tokens"` into the body only
when `maxTokens` has a value. A limit reached ends in `finish_reason: "length"`, which is already a
`ResponseCutOffException`. The limit is not in `RunFingerprint`: the fingerprint holds what changes a translation,
and a limit only cuts an answer that would otherwise loop.

### Bad answers and the retry policy

`BadAnswerException` (abstract) marks an answer that came back from a working server but is unusable:
`EmptyResponseException`, `ResponseCutOffException`, `NumberedLinesException`. Everything else (HTTP errors,
time-outs, `InvalidDataException`) is a server failure.

The signature of `RetryPolicy.ExecuteAsync` does not change.

- At most `Attempts` (3) tries in all, as now. A cancellation by the caller is never retried.
- Before a retry after a `BadAnswerException`: no wait. After any other failure: `Delay` (10 s).
- The last error of a series decides: broken numbering followed by two server failures ends with the server failure
  (unchanged).

`StringTableSource.IsBadAnswer` becomes `ex is BadAnswerException`.

### Batch flow (`StringTableSource.BatchTranslator`)

A request of more than one string ("batch"):

1. Ask with the limit. The action catches a `ResponseCutOffException` itself and returns "cut off" as its result,
   so `RetryPolicy` never sees it and does not retry it.
2. Broken numbering or an empty answer: asked again at once, at most 3 tries in all.
3. Numbering intact: each string whose structural tokens differ is a "mismatched" string; the others are kept. A
   mismatch is not a failed try any more.
4. Cut off, or still broken after 3 tries: every string of the batch is "mismatched".
5. If any string is mismatched: one note `asking <n> strings one by one (<reason>)` (`string` when n is 1), then each
   is asked alone. `<reason>` is the message of the cut-off or of the last broken answer, or
   `structural tokens differ` when the numbering was intact.

A request of one string (a string asked alone, or a batch of one): at most 3 tries in all; a structural token
difference and a cut-off are failed tries (unchanged), and no try waits unless the server failed. A string that still
fails keeps its source text with the warning `source text kept (<reason>)` (unchanged).

A server failure on the last try of a series leaves `BatchTranslator` and stops the run (unchanged).

### Retry notes

```csharp
public sealed record RetryNote(ChunkId Chunk, string Text);

public sealed record ChunkJob(..., RetryPolicy Retry, Action<int, Exception> OnRetry, Action<string> OnNote);

public Task<RunResult> ExecuteAsync(RunPlan plan, IProgress<RunProgress>? progress, CancellationToken ct,
                                    CancellationToken yieldAt = default, Action<RetryNote>? notes = null);
public Task RetranslateAsync(RunPlan plan, ChunkId id, CancellationToken ct, Action<RetryNote>? notes = null);
```

- `TranslationRun` builds each `ChunkJob` with `OnRetry = (attempt, ex) => { retries++; notes?.Invoke(new(id,
  $"retry {attempt} ({ex.Message})")); }` and `OnNote = text => notes?.Invoke(new(id, text))`. The title request
  reports its retries with the id of the chunk it comes before.
- `RetranslateAsync` reports notes, but has no retry count (unchanged).
- `JobService` passes `note => _logger.LogInformation("{Project} {Chunk}: {Text}", slug, note.Chunk, note.Text)`.
  Log line example: `german-translation 0001_1191: retry 1 (missing 17)`.
- The retry count (`RunProgress.Retries`, `RunManifest.Retries`, `RunResult.Retries`) counts `OnRetry` calls only.
  After this change a cut-off batch adds 0 to it; the drop of the panel's number is intended.

### SOLID notes

- `OutputLimit` is one small rule with one reason to change; callers choose the text, the client only sends it.
- `BadAnswerException` lets `RetryPolicy` decide about waiting without knowing the string table types (open for a new
  kind of bad answer, closed for change).
- The cut-off of a batch is a string table decision, so it stays in `BatchTranslator`; `RetryPolicy` gets no
  predicate with a single user.
- `RetryNote` keeps logging an App concern; Core reports facts through a delegate, like `IProgress<RunProgress>`.

## 4. Edge Cases & Risks

- **Thinking on:** no limit is sent (`OutputLimit.For` returns null); a thinking block of unknown length would
  otherwise be cut. Such a profile keeps today's behaviour.
- **Oversized chunk or string:** a text longer than the context gives a limit over the context; the server's own
  context limit still applies, nothing to clamp.
- **A legitimate answer longer than the limit (measured, 2026-12-10):** the stored translations were tokenized with
  the model's own vocabulary (`llama-tokenize`, engine b12977) and compared with the character count of their
  source text, as `OutputLimit` counts it:

  | Source | Chunks | Median | p99 | Max (tokens per source character) |
  |---|---|---|---|---|
  | RDR2 string table, German → Hungarian | 1213 | 0.40 | 0.46 | 0.58 |
  | Books (Antwort auf Hiob, Zhuangzi, Holotropic Mind) | 373 | 0.31 | 0.59 | 0.86 |

  The book maximum is a Bible verse index (`- 48,4 u. 6-7: 74`): digits are one token each. With 1× the margin
  there would be 1.16×, and on the book path a cut-off fails the job after three tries; so the factor is 1.5×
  (margin ≥ 1.74× on this data). A runaway answer of a 2000-character batch then stops at 3000 tokens (about
  100 s at 30 t/s, against about 9 min today). The single string has a floor of 256 tokens. To watch in the manual
  check (warnings `source text kept (... cut off ...)`).
- **Thinking switch ticked for a model that ignores it:** the limit is sent and the thinking block counts against
  it, so answers may be cut off. Only cloned profiles; accepted, the switch should match the model.
- **Mixed failures:** the last error of the series decides. Broken numbering followed by two server failures stops
  the run (unchanged).
- **Many mismatched strings in one batch:** all of them are asked alone (up to 40 requests). Accepted: today's logs
  show 1–4 per batch; a batch with broken numbering already does the same.
- **A runaway string asked alone:** retried up to 3 times with a limit of at least 256 tokens, so a few seconds each.
- **Book path:** a bad answer is still tried 3 times and then fails the job (unchanged), now without the 10 s waits.
- **Cancellation:** unchanged; a cancelled call is never retried and writes no note.
- **Concurrency:** one run at a time; `retries` and the notes callback are called one after another from the run's
  single asynchronous flow (on thread-pool threads after `ConfigureAwait(false)`), never at the same time. `ILogger`
  is thread-safe in any case.
- **Data on disk:** no format change. `run.json` keeps counting from its stored `retries`; a running project
  resumes without drift (the limit is not in the fingerprint).
- **Exception messages in notes:** `ex.Message` of an HTTP error can hold the server's JSON body; it goes only to the
  local log, as the job failure message already does.

## 5. Verification Strategy — Rules & Examples

Rule descriptions approved by the user (2026-12-10), with the Phase 1b changes approved the same day: "at most three
times in all" (review F5) and the factor 1.5 in `Translation.OutputLimit` (§4 measurement). Rule IDs: `Translation.Retry` and `StringTable.Fallback`
exist; the other three are new.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Translation.Retry` | Changed | fail "first", fail "second", answer "Szia." → "Szia.", 2 retries, 20 s waited · 3 server failures → fails with "third" after 3 calls, 20 s waited · cut off, cut off, answer "Szia." → "Szia.", 2 retries, 0 s waited · fails "first", cut off, answer "Szia." → 2 retries, 10 s waited · cancelled → 1 call, no retry | — | `Translation.feature` |
| `Translation.OutputLimit` | New | text of 6 characters → 256 · text of 2000 characters → 3000 · text of 171 characters → 256 (171 × 1.5 = 256, the floor) · text of 175 characters → 262 · thinking on → no limit · book chunks of 10 and 100 words, chunk 1 already translated as "Previous passage." → request 1 (chunk 2, "word" × 100 = 499 characters, with the previous passage) allows at most 748 · string table batch of two 50-word texts (149 characters each) → request 1 allows at most 460 (`[1] …\n[2] …` = 307 characters); after a cut-off, request 2 (the first string alone, 153 characters) allows at most 256 · `LlmClient` with limit 300 → body holds `"max_tokens":300`; without → no `max_tokens` | Q1 | `Translation.feature` |
| `StringTable.BatchRetry` | New | numbering broken 3× ("[1] x" for 2 strings) → 3 batch asks, then 2 alone = 5 · numbering broken once, then intact → 2 asks · batch cut off once → 1 batch ask, then 2 alone = 3 · "~1~ Alpha", "Beta" answered "[1] x\n[2] y" once → 2 asks, stored "[1] hu ~1~ Alpha\n[2] y" | Q2 | `StringTable.feature` |
| `StringTable.Fallback` | Changed | "Beta" never translatable → 7 asks, "[1] hu Alpha\n[2] Beta", warning "line 2: source text kept (unnumbered line)" (unchanged) · batch of one "Alpha" never translatable → 3 asks (unchanged) · batch cut off, then "Alpha" alone cut off once → 4 asks, "[1] hu Alpha\n[2] hu Beta" · 3 server failures → run fails "HTTP 500" after 3 asks (unchanged) · numbering broken 3×, then 3 server failures alone → run fails after 6 asks (unchanged) | Q3 | `StringTable.feature` |
| `Run.RetryLog` | New | book chunk 1: fail "first", then answer → note "retry 1 (first)" for chunk 0001_0001, run counts 1 retry · string table batch 1 answered "[1] x" 3 times for 2 strings → notes "retry 1 (missing 2)", "retry 2 (missing 2)", "asking 2 strings one by one (missing 2)", 5 asks, run counts 2 retries · batch cut off → note "asking 2 strings one by one (The model's answer was cut off at the length limit.)", run counts 0 retries · "~1~ Alpha", "Beta" answered "[1] x\n[2] y" once → note "asking 1 string one by one (structural tokens differ)", run counts 0 retries · batch 1 of "Alpha", "Beta" translated again, answered "[1] x" 3 times → notes "retry 1 (missing 2)", "retry 2 (missing 2)", "asking 2 strings one by one (missing 2)" | Q4 | `Run.feature` |

Rule blocks:

```gherkin
Rule: Translation.Retry
  A failed request is tried up to three times in all; only a failure of the model server waits 10 seconds before the next try, a bad answer is asked again at once. The last error fails the job. A cancelled job is not retried.

Rule: Translation.OutputLimit
  A request allows the model at most one and a half times as many tokens as the text to translate has characters, but at least 256; with thinking on it sends no limit.

Rule: StringTable.BatchRetry
  A batch whose answer has broken numbering is asked again at once, at most three times in all; a cut-off batch answer is not asked again; strings whose structural tokens differ do not make the batch be asked again.

Rule: StringTable.Fallback
  The strings a batch could not give are asked one by one, each at most three times in all; a string that still fails keeps its source text, gets a warning, and the run goes on. Only a failure to reach the model stops the run.

Rule: Run.RetryLog
  Every retry and every switch to asking strings one by one is reported with the chunk and the reason; the run's retry count counts only the retries.
```

Open questions, each decided as recommended (user, 2026-12-10):

- **Q1 — Limit with thinking on.** Recommendation: send none (as drafted). A thinking block has no foreseeable
  length; a fixed limit would cut good answers. The built-in profile has thinking off, so this is only for clones.
- **Q2 — Many mismatched strings.** Recommendation: always ask them one by one, whatever their number (as drafted).
  A threshold ("more than half → ask the batch again") adds a rule for a case the logs do not show.
- **Q3 — A string asked alone after a cut-off.** Recommendation: retry it (up to 3 tries). With the 256-token floor a
  runaway costs seconds, and a single string often comes out right on a second try.
- **Q4 — Notes of a retranslation.** Recommendation: log them too (same callback); a retranslation is a job of its
  own and its retries are just as worth seeing.

Tests that change on purpose (counts in the current scenarios):

- `StringTable.Fallback` outline "A batch that stays unusable…": the cut-off row moves to `StringTable.BatchRetry`
  with 1 cut-off and 3 asks (was 3 cut-offs and 5 asks). The "[1] x" row moves too (it is the first
  `StringTable.BatchRetry` example), so the outline is removed.
- `StringTable.Fallback` "Only the string that lost a structural token is asked again": moves to
  `StringTable.BatchRetry`, the model answers once, 2 asks (was 3 answers and 4 asks).
- Both old scenarios would stay green unchanged under the new code (5 and 4 asks by coincidence), so their rewrite
  is an explicit Phase 2 task, not a side effect.
- `Translation.Retry`: unchanged scenarios stay; two new ones for bad answers.

Steps: existing vocabulary first. Expected new phrases, each with its reason in the Phase 3 done note:

- `the model's answer is cut off` (RetrySteps has no bad-answer phrase).
- `request {int} allows at most {int} tokens` and `request {int} has no token limit` (nothing reads the limit
  today).
- `the output limit for a text of {int} characters is {int}`.
- `the notes are {}` (nothing reads notes today).
- A phrase that turns thinking on for the profile (no step sets it).
- A phrase that reads the request body of `LlmClient`, read inside the stub's respond function (the content is
  disposed after the call).
- A phrase that puts word-count texts into a string table project.
- Plural forms: `the model then answers {int} time(s)…`, `the next {int} response(s) are cut off`,
  `the next {int} request(s) fail with the HTTP error {}`, so that a count of 1 reads naturally. The existing
  "1 times" in `StringTable.feature` keeps matching.

Manual check (Phase 3, last task): resume the RDR2 full job with the new build, without a reset (no drift), for at
least 100 batches. Compare the new retries per batch, (retries after − retries before) / (batches after − batches
before) from `run.json`, with the 0.68 of the old run; look for log lines with `retry` and `one by one`, and for
`cut off` warnings that would show a limit too low.

## 6. Diagrams

Batch flow after the change:

```plantuml
@startuml
start
:Ask the batch with max_tokens;
note right
  A request of more than one string.
  A batch of one follows the single-string path.
  Server failure: wait 10 s and ask again.
  A server failure on the last try stops the run.
end note
if (Cut off?) then (yes)
  :All strings mismatched;
elseif (Numbering broken or empty\nafter 3 tries?) then (yes)
  note right: tries 2 and 3 are asked at once
  :All strings mismatched;
else (intact)
  :Mismatched = strings whose\nstructural tokens differ;
endif
if (Any mismatched string?) then (yes)
  :Note "asking n strings one by one";
  :Ask each alone, at most 3 tries;
  note right: still failing: source text kept,\nwarning
endif
:Store the batch;
stop
@enduml
```

Retry notes from Core to the log:

```plantuml
@startuml
participant JobService
participant TranslationRun
participant BatchTranslator
participant RetryPolicy
participant LlmClient

JobService -> TranslationRun : ExecuteAsync(plan, ..., notes)
TranslationRun -> BatchTranslator : TranslateAsync(ChunkJob)
BatchTranslator -> RetryPolicy : ExecuteAsync(ask, OnRetry)
RetryPolicy -> BatchTranslator : ask (try 1)
BatchTranslator -> LlmClient : ChatAsync(messages, settings, maxTokens)
LlmClient --> BatchTranslator : answer
BatchTranslator --> RetryPolicy : NumberedLinesException("missing 17")
RetryPolicy -> TranslationRun : OnRetry(1, ex)
TranslationRun -> JobService : notes(RetryNote(0001_1191, "retry 1 (missing 17)"))
JobService -> JobService : LogInformation
RetryPolicy -> BatchTranslator : ask (try 2, at once, no wait)
BatchTranslator -> LlmClient : ChatAsync(messages, settings, maxTokens)
LlmClient --> BatchTranslator : answer
RetryPolicy --> BatchTranslator : lines, one string mismatched
BatchTranslator -> TranslationRun : OnNote("asking 1 string one by one (structural tokens differ)")
TranslationRun -> JobService : notes(RetryNote(0001_1191, ...))
BatchTranslator -> LlmClient : ChatAsync(the string alone, maxTokens)
LlmClient --> BatchTranslator : answer
BatchTranslator --> TranslationRun : ChunkTranslation
@enduml
```
