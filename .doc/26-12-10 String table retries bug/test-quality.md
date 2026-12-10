# Test Quality — String table retries bug

Phase 5, 2026-12-10. Scope: every scenario and step binding in `git diff main -- tests/` (branch
`bug/string-table-retries`, PR #16, working tree), checked against the test quality checklist (`process.md` §5 of the
`test-review` skill). Only failing items are recorded. Findings already in `review.md` are referred to, not repeated.

## 1. Summary & Verdict

- Scenarios in the diff: 27 (`Translation.Retry` +2, `Translation.OutputLimit` 10, `StringTable.BatchRetry` 4,
  `StringTable.Fallback` +1 new, `Run.RetryLog` 6), plus the changed bindings in `Fakes.cs`, `RetrySteps.cs`,
  `RunSteps.cs`, `StringTableSteps.cs`, `TranslationSteps.cs`.
- `dotnet test tests/BookTranslator.Specs`: 493 passed, 0 failed, 0 skipped; `Meta` green.
- Oracles are independent literals (748 = ⌊499 × 1.5⌋, 460 = ⌊307 × 1.5⌋, 262 for 175 characters separates floor
  from ceiling rounding); assertions are exact (`Equal` on the notes, `Be` on counts, limits and waited time); no
  shared paths, no wall clock, no machine culture; no thinking-aloud comments. The two comments in
  `Translation.feature` explain an oracle and are fine.

**Verdict: good, no blocking finding.** One Medium gap (T1: the empty answer of a batch has no example), three Low
findings (T2–T4), one Info (T5).

## 2. Findings

### T1 — [MED] An empty batch answer has no example

Spec §3, batch flow step 2: "Broken numbering or an empty answer: asked again at once". `NumberedLines.Parse` throws
`EmptyResponseException` for an empty answer, and it only takes the "asked again, then one by one" path because
`EmptyResponseException` derives from `BadAnswerException` (`catch (BadAnswerException)` in `BatchTranslator`). No
scenario sends an empty answer through a run or through `RetryPolicy`: the only empty-answer scenarios call
`ResponseCleaner` or `NumberedLines.Parse` directly.

Failure that would stay green: `EmptyResponseException` loses its `BadAnswerException` base (e.g. a refactor back to
`Exception`). Then an empty batch answer waits 10 s before each try and, after the third, escapes `BatchTranslator`
and stops the whole run instead of asking the strings one by one. The book path would wait 10 s per empty answer.

Recommendation (existing steps only), under `StringTable.BatchRetry` in `StringTable.feature`:

```gherkin
Scenario: An empty answer is asked again as a batch
  Given a string table project with the texts "Alpha", "Beta"
  And the model then answers 1 time with the lines ""
  When the book is translated
  Then the model was asked 2 times
  And batch 1 is stored as "[1] hu Alpha\n[2] hu Beta"
```

Wording note (the user owns it, proposal only): the `StringTable.BatchRetry` description says "broken numbering"; an
empty answer is broken numbering in effect, so the wording can stay. If it should be explicit:

```diff
-  A batch whose answer has broken numbering is asked again at once, ...
+  A batch whose answer is empty or has broken numbering is asked again at once, ...
```

### T2 — [LOW] `"max_tokens":300` also matches 3000

`Translation.feature`, "The limit is sent to the model server": `Then the request body holds ""max_tokens":300""`
asserts a substring. A body with `"max_tokens":3000` (or 3001…) passes too, so a client that scaled the limit
(e.g. ×10) would stay green. Checklist item 4 (exact assertion).

Recommendation: read the value from the JSON instead of searching the text, e.g. a phrase in the existing vocabulary
style, `the request to the model server allows at most {int} tokens`, implemented with
`JsonDocument.Parse(_requestBody).RootElement.GetProperty("max_tokens").GetInt32()`. The "does not hold
"max_tokens"" scenario is fine as it is (absence is exact, and `NotBeEmpty` guards against an unread body).

### T3 — [LOW] "Only the server failure is followed by a wait" cannot tell which try waited

`Translation.Retry`: fail "first", cut off, answer → 10 s. An inverted policy (wait after a bad answer, not after a
server failure) also waits 10 s in this order, and in the opposite order too. The rule is still guarded: "Two failures
and a success" (20 s) and "A bad answer is asked again at once" (0 s) both go red under the inversion. So no gap at
rule level; the scenario on its own only proves "exactly one wait", which is less than its title says.

Recommendation: optional. Either rename it to "A server failure and a bad answer wait once", or leave it, since the
three scenarios together pin the behaviour.

### T4 — [LOW] The title limit scenario cannot tell which text the limit came from (accepted)

`Translation.OutputLimit`, "The title request is sent with a limit": the original title and the chunk are both under
the 256-token floor, so a title request that computed its limit from the chunk text would also give 256. Already
recorded and accepted in todo task 13 (the scenario proves the limit is sent; the text is checked by reading). No
action proposed; listed so it is not rediscovered.

### T5 — [Info] Two phrases for a cut-off answer

`RetrySteps`: `the model's answer is cut off` (one call of the retry policy's own fake). `StringTableSteps`:
`the next {int} response(s) are cut off` and `the next {int} response is cut off` (the run's fake). They bind to two
different fakes, so one phrase cannot serve both without sharing the fake; the singular forms were documented in the
Phase 3 done notes and accepted in `review.md` §2. No action.

## 3. Vocabulary

New phrases in the diff, each with its reason in a `todo.md` done note or `review.md` §2:

| Phrase | Binding | Status |
|---|---|---|
| `the model's answer is cut off` | `RetrySteps` | spec §5, expected |
| `request {int} allows at most {int} tokens` | `RunSteps` | spec §5, expected |
| `the output limit for a text of {int} characters is {int}` | `TranslationSteps` | spec §5, expected |
| `there is no output limit for a text of {int} characters` | `TranslationSteps` | deviation, `{int}` cannot say "none" (accepted) |
| `the notes are {}` | `RunSteps` | spec §5, expected |
| `the profile has thinking on` | `TranslationSteps` | spec §5, expected |
| `the chunk is requested from the model server with a limit of {int}` | `TranslationSteps` | spec §5 (request body) |
| `the request body holds {}` / `does not hold {}` | `TranslationSteps` | spec §5 (request body); see T2 |
| `a string table project with texts of {} words` | `StringTableSteps` | spec §5, expected |
| `the model then answers {int} time(s) …`, `the next {int} response(s) are cut off`, `the next {int} request(s) fail …` + singular forms | `StringTableSteps` | spec §5 plural forms; singulars accepted in `review.md` |

No step holds logic beyond calling production code and asserting. `LimitFor` builds a text of `n` × "x" and calls
`OutputLimit.For`; the oracle stays the literal in the table.

## 4. Silent-green Risks

- **Edge whitespace / line breaks:** all multi-line answers are quoted with `\n` escapes (`"[1] x\n[2] y"`); stored
  batches are compared exactly.
- **Null:** `batch 1 has the warning (null)` used where no warning is expected.
- **Culture:** `int.Parse(n, CultureInfo.InvariantCulture)` in `GivenProjectOfWords`; no formatted numbers or dates
  in the new examples.
- **Substring assertions:** T2 (`"max_tokens":300`). `ThenBodyLacks` guards against an empty body. The notes are
  compared with `Equal`, not `Contain`.
- **Implicit defaults:** the `OutputLimit` outline relies on the default profile having thinking off. A change of the
  default turns the rows red (loud, not silent), so no action.

## 5. Declarative Steps

The scenarios read as behaviour (what the model answered → what was asked, stored and noted). Rule descriptions and
scenarios agree, with the one gap of T1 (empty answer mentioned in the spec, not in an example). The
`Translation.OutputLimit` outline is `Then`-only; acceptable for a pure calculation rule.

## 6. Rules Overview

`.doc/rules-overview.md` matches the diff (`Meta` green): ✅ 78 → 81 (+`Run.RetryLog`, `StringTable.BatchRetry`,
`Translation.OutputLimit`). Scenario counts: `Run.RetryLog` 6, `StringTable.BatchRetry` 4, `StringTable.Fallback` 5,
`Translation.Retry` 5, `Translation.OutputLimit` 10 (7 scenarios, the outline with 4 rows). The changed descriptions
of `StringTable.Fallback` and `Translation.Retry` are the approved wording of spec §5.

## 7. Recommended Follow-ups

1. T1: add the empty-answer scenario under `StringTable.BatchRetry` (Phase 2 → 3 task). Optional wording change for
   the user to decide.
2. T2: assert the `max_tokens` value from the JSON body instead of a substring.
3. T3: optional rename of "Only the server failure is followed by a wait".
4. Open from `todo.md`: task 14 (`ResponseCutOffException` summary, `review.md` F2) is still unchecked.
