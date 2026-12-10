# Spec review — String table retries bug

Reviewed: `001 issue.md`, `spec.md` (Phase 1, 2026-12-10), and the code it names. Every caller and implementer of a
changed signature was searched in `src` and `tests` (`ChatAsync`, `ILlmClient`, `RetryPolicy.ExecuteAsync`,
`ChunkJob`, `OnRetry`, `TranslationRun.ExecuteAsync` / `RetranslateAsync`, the three exception types,
`IsBadAnswer`). The request counts in §5 were traced against `FakeLlmClient` (queued behaviours first, then
`Default`) and the `StringTableSteps` behaviours. Both PlantUML diagrams pass `plantuml -checkonly`.

## 1. Summary & verdict

**Verdict: needs changes (small) before Phase 2.** The design is sound and matches the issue: the four causes map
to the four decisions, the run file format and the fingerprint stay as they are (a running `run.json` resumes
without drift: `max_tokens` is not in `RunFingerprint`, `RunManifest` is untouched, `Retries` keeps adding to the
stored value), and §2 names every production file the change touches. Nothing goes beyond the request.

What has to change is mostly in §5:

- One `Run.RetryLog` example cannot happen as written: two broken answers are not enough to switch to one by one,
  because the third request gets the fake's default answer, which is correct (F1, high).
- Two `Translation.OutputLimit` examples cannot fail. One would stay green even if the previous passage were
  wrongly counted, the other has no number (F2).
- The reason text of the most common switch to one by one (structural tokens differ) is not specified, and the
  retranslation example names no input or output (F3).
- The 1-token-per-character limit is backed by a rule of thumb. The llama-server log already on disk can check it
  before Phase 3 (F4).

The remaining findings are low: wording, step vocabulary, diagram details, §2 completeness for test call sites.

## 2. Findings

### F1 — high — `Run.RetryLog` example 2: "twice" gives no switch to one by one

Evidence: spec.md:193 ("string table batch 1 answered "[1] x" twice for 2 strings → notes "retry 1 (missing 2)",
"retry 2 (missing 2)", "asking 2 strings one by one (missing 2)", run counts 2 retries");
tests/BookTranslator.Specs/Steps/Fakes.cs:46-48 (queued behaviours first, then `Default`);
tests/BookTranslator.Specs/Steps/StringTableSteps.cs:190 (`Default = FakeLlmClient.Numbered`).

Trace with the proposed flow: request 1 → "[1] x" → `missing 2` → `retry 1 (missing 2)`. Request 2 → "[1] x" →
`retry 2 (missing 2)`. Request 3 → the queue is empty, `Numbered` answers "[1] hu Alpha\n[2] hu Beta", so the
numbering is intact and the batch is stored. There is no "asking 2 strings one by one" note, and only 3 requests are
made. The expected notes and the 2 retries hold only with **three** broken answers. Then the third
`NumberedLinesException` leaves `RetryPolicy` without an `onRetry` call, so the count is still 2, and the two strings
asked alone succeed at once, so 5 requests and 2 retries in all. As written, the scenario fails in Phase 3, and an
implementer might "fix" the code to match the example.

### F2 — medium — `Translation.OutputLimit`: one example cannot fail, one has no number

Evidence: spec.md:190; tests/BookTranslator.Specs/Steps/RunContext.cs:19,25 (the run project has a translated
title, the profile has thinking off); RunSteps.cs:33-40 (`a book with chunks of {} words`), RunSteps.cs:73-75
(`chunk {int} was translated as {}`).

- "book chunk "Alpha beta." with a previous passage → limit from "Alpha beta." only (256)". "Alpha beta." has 11
  characters. Added to any short previous passage, the sum stays under 256, so the floor gives 256 whether or not
  the previous passage is counted. The example cannot catch the mistake it is there for. The chunk text must be
  longer than 256 characters. With existing steps: `a book with chunks of "10", "100" words` (chunk 2 is "word"
  × 100 = 499 characters), `chunk 1 was translated as "Previous passage."`. Then request 1 is chunk 2, it carries a
  previous passage, and the expected limit is 499. Counting the passage would give more.
- "string table batch → limit from its numbered lines" states no input and no number. A short batch gives 256 again
  and proves nothing. A concrete form: two texts of 50 words ("w0 w0 …", 149 characters each). The numbered lines
  are `[1] …\n[2] …` = 4 + 149 + 1 + 4 + 149 = 307 characters, so request 1 allows at most 307. After a cut-off, the
  first string alone is `[1] …` = 153 characters, so request 2 allows at most 256 (the floor). Today there is no step
  that puts word-count texts into a string table **project**: `{int} different string table texts of {int} words`
  (StringTableSteps.cs:110-114) only feeds the batch planner. So this needs a new phrase, with its reason.

### F3 — medium — note text for a structural mismatch is not specified; retranslation example is not concrete

Evidence: spec.md:121-124 (steps 3–5: "one note `asking <n> strings one by one (<reason>)`"), spec.md:193.

Step 5 names `<reason>`, but only two of the three ways in have a reason defined: the cut-off message and the last
`NumberedLinesException` message. For "numbering intact, some strings differ" (step 3), the reason is not stated.
This is the most common case in the issue (1–4 strings per batch, spec.md:171). `"structural tokens differ"` (the
existing `StructuralFailure` constant, StringTableSource.cs:152) is the obvious choice. No `Run.RetryLog` example
covers it. Separately, "retranslating a chunk reports its notes" names no input or expected notes, so nobody can
state that example yet.

### F4 — medium — the 1-token-per-character limit is not checked against the data already on disk

Evidence: spec.md:24 (decision 1), spec.md:166-169; `001 issue.md`:21-25 (the llama-server log of 2026-12-10).

§4 argues from "a token is about 2–4 characters for Latin scripts". Two kinds of batch have less margin than prose:

- Batches of short strings: each line adds `[n] ` and a line break, about 6 characters but 4–5 tokens.
- Strings heavy with RDR2 control codes, which tokenize at about 1–2 characters per token.

A batch that is cut off is not lost: its strings are asked one by one. But a limit that is too tight brings back the
cost the bug is about. On the book path the same cut-off fails the whole job after three tries
(spec.md:173). The log behind the issue holds 716 first-ask batches with their completion tokens, and the chunk
files hold their texts. The largest ratio of completion tokens to numbered-line characters among the batches that
finished (`finish_reason: stop`) shows the real margin in a few minutes. Recommendation: record that check in §4,
before Phase 3 (or as the first Phase 3 task). If the largest ratio is above about 0.7, raise the factor, for
example to `1.5 × characters`.

### F5 — low — rule wording: "tried three times" and "up to three times"

Evidence: spec.md:25, spec.md:199, spec.md:205.

- `Translation.Retry` says "A failed request is tried three times". `StringTable.BatchRetry` says "a cut-off batch
  answer is not asked again". Read side by side, the general rule contradicts the special case.
- Decision 2 and `StringTable.BatchRetry` say "asked again at once, up to three times". This can be read as three
  more asks (four requests), while §3 step 2 and the examples mean three requests in all.

The rule descriptions are the user's. Proposed wording is in §3 below.

### F6 — low — §2: call sites in tests and App are not named

Evidence: tests/BookTranslator.Specs/Steps/RetrySteps.cs:102 (`_llm.ChatAsync([], settings, ct)`),
tests/BookTranslator.Specs/Steps/TranslationSteps.cs:178 (`client.ChatAsync([], …, CancellationToken.None)`),
src/BookTranslator.App/Services/JobService.cs:438 and :441.

`maxTokens` comes before `ct`, so it cannot be optional, and both test call sites must change even where no scenario
is about the limit. §2 lists these files only for the new steps. `JobService` has two call sites, one for
`RetranslateAsync` and one for `ExecuteAsync`, and §3 (spec.md:148) does not say both get the callback. Q4 says they
do. `.doc/plans-issues.md` is missing too: its backlog entry is closed by this fix, or moved to "Waiting for a manual
check" until the RDR2 check is done. Earlier specs list it (e.g. `.doc/26-12-07 Placeholder title bug/spec.md:59`).
No other implementer of `ILlmClient` and no other constructor call of `ChunkJob` exists. `Program.cs` needs no
change.

### F7 — low — step vocabulary: phrases missing from the expected list

Evidence: spec.md:233-237; tests/BookTranslator.Specs/Steps/TranslationSteps.cs:176-187;
tests/BookTranslator.Specs/Steps/StubHttp.cs:17-25; src/BookTranslator.Core/Translation/LlmClient.cs:44-45.

- "thinking on → no limit" needs a way to turn thinking on. No step does that today: the run profile has
  `DisableThinking = true` (RunContext.cs:25), and `the output limit for a text of {int} characters is {int}` has no
  thinking flag.
- "`LlmClient` with limit 300 → body holds `"max_tokens":300`" needs a step that reads the request body. The test
  factory in `TranslationSteps` does not expose its `StubHttp`. `LlmClient` disposes the content (`using var content`),
  so the step must read the body inside the respond function, not after the call.
- The new examples state single counts: "the next 1 responses are cut off" for the BatchRetry cut-off row, and one
  HTTP failure for the `Run.RetryLog` book example. `the next {int} responses are cut off` and
  `the next {int} requests fail with the HTTP error {}` need `response(s)` / `request(s)`, like the `time(s)` change.
  `the next {int} requests fail with the HTTP error {}` (StringTableSteps.cs:251) uses `context.Llm`, so the book
  example can reuse it. `the title request fails once with {}` would hit chunk 1 in a project that has a title, and
  should not be used. The `time(s)` change keeps the existing "1 times" at StringTable.feature:283 matching.

### F8 — low — diagrams: details that differ from §3

Evidence: spec.md:247-271, spec.md:275-296.

- Sequence diagram: `LlmClient --> RetryPolicy : NumberedLinesException("missing 17")`. `LlmClient` returns an
  answer, and `NumberedLines.Parse` in `BatchTranslator`'s action throws (NumberedLines.cs:43). The `ChatAsync` call
  also comes from that action, not from `RetryPolicy`. The `OnNote` path ("asking n strings one by one"), half of
  `Run.RetryLog`, is not shown.
- Activity diagram: step 2 includes "an empty answer", but the diagram only says "Numbering still broken". It also
  does not show that the flow applies to more than one string, while a batch of one follows the single-string path
  (spec.md:126). The note "The third server failure stops the run" holds when the **last** try fails at the server
  (see F11).

### F9 — low — old scenarios would stay green by coincidence

Evidence: tests/BookTranslator.Specs/Features/StringTable.feature:218-229, :247-252; spec.md:225-231.

Traced against the new flow, unchanged:

- The outline row "the next 3 responses are cut off" still gives 5 requests: 1 batch, 3 for "Alpha" alone (two
  cut-offs, then the default answer), 1 for "Beta". The meaning differs from the row's name.
- "Only the string that lost a structural token" with "answers 3 times" still gives 4 requests: the two leftover
  "[1] x\n[2] y" answers fail "~1~ Alpha" alone as `extra 2`.

Both stay green without the planned rewrite, so §5's list of tests that change on purpose must become explicit
Phase 2 tasks. The list also does not say where the row "the model then answers 3 times with the lines "[1] x""
goes. It equals the first `StringTable.BatchRetry` example (5 requests). Keeping it in both places duplicates it.
Moving it leaves the Fallback outline with no rows.

### F10 — low — §4 concurrency wording

Evidence: src/BookTranslator.Core/Translation/RetryPolicy.cs:17,22 (`ConfigureAwait(false)`); spec.md:175-176.

"The callback runs on the run's thread" is not accurate. After `ConfigureAwait(false)` the callbacks run on
thread-pool threads. What makes `retries++` and the logging safe is that they are called one after another from one
asynchronous flow, never at the same time. The conclusion holds; the reason given does not.

### F11 — low — edge cases not stated in §4

- **Mixed series:** broken numbering, then two HTTP failures. The last error decides, so the run stops after only
  two server failures (RetryPolicy.cs:19, unchanged). "Only a server failure that outlasts its 3 tries"
  (spec.md:130) reads stricter than the code. This is accepted behaviour today, so it is worth one line.
- **Thinking switch ticked for a model that thinks anyway:** `For` sends a limit whenever `DisableThinking` is true
  (spec.md:82). A cloned profile can tick "Switch thinking off" (Profiles.razor:99) for a model that ignores
  `enable_thinking`. Its thinking block then counts against the limit, and requests are cut off. The built-in profile
  is not affected (BuiltInProfiles.cs:13).
- **Manual check arithmetic:** `run.json` `Retries` adds up across the old and the new semantics. Compare the
  difference (retries after − retries before) / (batches after − batches before) with 0.68, not the stored totals
  (spec.md:239-241).

### F12 — low — scope and simplicity notes (no change required)

- `isRetried` is a general `RetryPolicy` parameter with one user, the cut-off of a batch, and no `Translation.Retry`
  example. Either add one example ("a failure that is not retried → 1 call, no retry, 0 s waited"), or let the batch
  action catch `ResponseCutOffException` and return "all strings mismatched". The second needs no `RetryPolicy`
  change. The predicate is fine if the example is added.
- The exact new `ResponseCutOffException` message ("The model's answer was cut off at the length limit.") appears
  only in an example (spec.md:193). §2 or §3 should state it, since a note and the "source text kept" warning both
  show it.
- Optional: a retry of the title request is logged with the id of the first chunk, and a retry of a string asked
  alone does not say which line it is. A short prefix (`title: retry 1 (…)`, `line 3: retry 1 (…)`) would make the
  log readable without code. Only if the user wants it; it is not needed for the rules.

## 3. Proposed spec changes

Rule descriptions are the user's: the `Rule:` diffs below are proposals, to be approved in Phase 1.

### §5 table, `Run.RetryLog` row (F1, F3)

```diff
-| `Run.RetryLog` | New | book chunk 1: fail "first", then answer → note "retry 1 (first)" for chunk 0001_0001, run counts 1 retry · string table batch 1 answered "[1] x" twice for 2 strings → notes "retry 1 (missing 2)", "retry 2 (missing 2)", "asking 2 strings one by one (missing 2)", run counts 2 retries · batch cut off → note "asking 2 strings one by one (The model's answer was cut off at the length limit.)", run counts 0 retries · retranslating a chunk reports its notes | Q4 | `Run.feature` |
+| `Run.RetryLog` | New | book chunk 1: fail "first", then answer → note "retry 1 (first)" for chunk 0001_0001, run counts 1 retry · string table batch 1 answered "[1] x" 3 times for 2 strings → notes "retry 1 (missing 2)", "retry 2 (missing 2)", "asking 2 strings one by one (missing 2)", 5 asks, run counts 2 retries · batch cut off → note "asking 2 strings one by one (The model's answer was cut off at the length limit.)", run counts 0 retries · "~1~ Alpha", "Beta" answered "[1] x\n[2] y" once → note "asking 1 string one by one (structural tokens differ)", run counts 0 retries · batch 1 of "Alpha", "Beta" translated again, answered "[1] x" 3 times → notes "retry 1 (missing 2)", "retry 2 (missing 2)", "asking 2 strings one by one (missing 2)" | Q4 | `Run.feature` |
```

(Singular "1 string" assumes the note uses the singular for one string. If it stays "1 strings", change the example
instead.)

### §5 table, `Translation.OutputLimit` row (F2)

```diff
-| `Translation.OutputLimit` | New | text of 6 characters → 256 · text of 2000 characters → 2000 · thinking on → no limit · book chunk "Alpha beta." with a previous passage → limit from "Alpha beta." only (256) · string table batch → limit from its numbered lines · `LlmClient` with limit 300 → body holds `"max_tokens":300`; without → no `max_tokens` | Q1 | `Translation.feature` |
+| `Translation.OutputLimit` | New | text of 6 characters → 256 · text of 2000 characters → 2000 · thinking on → no limit · book chunks of 10 and 100 words, chunk 1 already translated as "Previous passage." → request 1 (chunk 2, "word" × 100 = 499 characters, with the previous passage) allows at most 499 · string table batch of two 50-word texts (149 characters each) → request 1 allows at most 307 (`[1] …\n[2] …`); after a cut-off, request 2 (the first string alone, 153 characters) allows at most 256 · `LlmClient` with limit 300 → body holds `"max_tokens":300`; without → no `max_tokens` | Q1 | `Translation.feature` |
```

### §3 Batch flow, step 5 (F3, F12)

```diff
-5. If any string is mismatched: one note `asking <n> strings one by one (<reason>)`, then each is asked alone.
+5. If any string is mismatched: one note `asking <n> strings one by one (<reason>)` (`string` when n is 1), then each
+   is asked alone. `<reason>` is the message of the cut-off or of the last broken answer, or
+   `structural tokens differ` when the numbering was intact.
```

```diff
-- `src/BookTranslator.Core/Translation/LlmClient.cs`: sends `max_tokens` when given; `ResponseCutOffException` derives
-  from `BadAnswerException`, its message no longer says "(context size)".
+- `src/BookTranslator.Core/Translation/LlmClient.cs`: sends `max_tokens` when given; `ResponseCutOffException` derives
+  from `BadAnswerException`, its message becomes "The model's answer was cut off at the length limit."
```

### §2 Affected Files (F6)

```diff
-- `src/BookTranslator.App/Services/JobService.cs`: passes a callback that logs each note.
+- `src/BookTranslator.App/Services/JobService.cs`: passes a callback that logs each note, to both
+  `ExecuteAsync` and `RetranslateAsync`.
```

```diff
-- `tests/BookTranslator.Specs/Steps/RetrySteps.cs`, `StringTableSteps.cs`, `RunSteps.cs`, `TranslationSteps.cs`:
-  steps for the scenarios of §5.
+- `tests/BookTranslator.Specs/Steps/RetrySteps.cs`, `StringTableSteps.cs`, `RunSteps.cs`, `TranslationSteps.cs`:
+  steps for the scenarios of §5; the `ChatAsync` calls in `RetrySteps` and `TranslationSteps` pass the new
+  `maxTokens` argument (null).
+- `.doc/plans-issues.md`: the backlog entry "String table runs spend about half their time on retries" is closed,
+  or moved to "Waiting for a manual check" until the RDR2 check is done.
```

### §4 Edge Cases & Risks (F4, F10, F11)

```diff
 - **A legitimate answer longer than its text in characters:** a token is about 2–4 characters for Latin scripts,
   so the limit is a 2–3× margin. If a target language needs more, the answer is cut and the batch goes one by one;
   the single string has a floor of 256 tokens. To watch in the manual check (warnings `source text kept (... cut
   off ...)`).
+  Batches of short strings and strings heavy with control codes have less margin (each `[n] ` prefix costs about
+  as many tokens as characters). Before Phase 3, the largest ratio of completion tokens to numbered-line characters
+  among the finished batches in `llama-server-20261210.log` is measured; above about 0.7 the factor is raised.
+  On the book path a cut-off still fails the job after three tries, so a limit that is too low hurts more there.
+- **Thinking switch ticked for a model that ignores it:** the limit is sent and the thinking block counts against
+  it, so answers may be cut off. Only cloned profiles; accepted, the switch should match the model.
+- **Mixed failures:** the last error of the series decides. Broken numbering followed by two server failures stops
+  the run (unchanged).
-- **Concurrency:** one run at a time; `retries` and the notes callback are used from the run's own flow only. The
-  callback runs on the run's thread: `ILogger` calls are safe there.
+- **Concurrency:** one run at a time; `retries` and the notes callback are called one after another from the run's
+  single asynchronous flow (on thread-pool threads after `ConfigureAwait(false)`), never at the same time. `ILogger`
+  is thread-safe in any case.
```

### §5 manual check (F11)

```diff
-least 100 batches. Compare retries per batch with the 0.68 of `run.json`, look for log lines with `retry` and
-`one by one`, and for `cut off` warnings that would show a limit too low.
+least 100 batches. Compare the new retries per batch, (retries after − retries before) / (batches after − batches
+before) from `run.json`, with the 0.68 of the old run; look for log lines with `retry` and `one by one`, and for
+`cut off` warnings that would show a limit too low.
```

### §5 tests that change on purpose, and steps (F7, F9)

```diff
 - `StringTable.Fallback` outline "A batch that stays unusable…": the cut-off row moves to `StringTable.BatchRetry`
   with 1 cut-off and 3 asks (was 3 cut-offs and 5 asks).
+  The "[1] x" row moves too (it is the first `StringTable.BatchRetry` example), so the outline is removed. Both old
+  scenarios would stay green unchanged under the new code (5 and 4 asks by coincidence), so their rewrite is an
+  explicit Phase 2 task.
```

```diff
 `and `request {int} has no token limit` (nothing reads the limit today), `the output limit for a text of {int}
 characters is {int}`, `the notes are {}` (nothing reads notes today). `the model then answers {int} times…` needs
 `time(s)` to read "1 time".
+Also: a phrase that turns thinking on for the profile (no step sets it), a phrase that reads the request body of
+`LlmClient` (read inside the stub's respond function: the content is disposed after the call), a phrase that puts
+word-count texts into a string table project, and `response(s)` / `request(s)` in `the next {int} responses are cut
+off` and `the next {int} requests fail with the HTTP error {}`.
```

### §6 sequence diagram (F8)

```diff
 BatchTranslator -> RetryPolicy : ExecuteAsync(ask, OnRetry, isRetried)
-RetryPolicy -> LlmClient : ChatAsync(messages, settings, maxTokens)
-LlmClient --> RetryPolicy : NumberedLinesException("missing 17")
+RetryPolicy -> BatchTranslator : ask (attempt 1)
+BatchTranslator -> LlmClient : ChatAsync(messages, settings, maxTokens)
+LlmClient --> BatchTranslator : answer
+BatchTranslator --> RetryPolicy : NumberedLinesException("missing 17")
 RetryPolicy -> TranslationRun : OnRetry(1, ex)
 TranslationRun -> JobService : notes(RetryNote(0001_1191, "retry 1 (missing 17)"))
 JobService -> JobService : LogInformation
-RetryPolicy -> LlmClient : ChatAsync (at once, no wait)
-LlmClient --> RetryPolicy : answer
+RetryPolicy -> BatchTranslator : ask (attempt 2, at once, no wait)
+BatchTranslator -> LlmClient : ChatAsync(messages, settings, maxTokens)
+LlmClient --> BatchTranslator : answer
 RetryPolicy --> BatchTranslator : lines
```

In the activity diagram: name the empty answer next to broken numbering (`Numbering broken or empty\nafter 3 tries?`),
and add a note at the start that the flow applies to a request of more than one string.

### Proposed rule wording (F5) — for the user's approval, not applied

```diff
 Rule: Translation.Retry
-  A failed request is tried three times; only a failure of the model server waits 10 seconds before the next try, a bad answer is asked again at once. The last error fails the job. A cancelled job is not retried.
+  A failed request is tried up to three times in all; only a failure of the model server waits 10 seconds before the next try, a bad answer is asked again at once. The last error fails the job. A cancelled job is not retried.

 Rule: StringTable.BatchRetry
-  A batch answer with broken numbering is asked again at once, up to three times; a cut-off batch answer is not asked again; strings whose structural tokens differ do not make the batch be asked again.
+  A batch whose answer has broken numbering is asked again at once, at most three times in all; a cut-off batch answer is not asked again; strings whose structural tokens differ do not make the batch be asked again.
```

Decision 2 (spec.md:25) would read the same way: "Broken numbering → batch asked again at once, at most 3 tries in
all, then one by one."
