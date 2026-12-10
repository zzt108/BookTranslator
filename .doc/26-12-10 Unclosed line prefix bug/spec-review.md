# Spec Review — Unclosed line prefix

Phase 1b, 2026-12-10. Reviewed: `001 Unclosed line prefix.md` (D1–D4), `spec.md`, and the working tree of
`feature/unnumbered-line-diagnostics` (including the uncommitted diagnostics feature): `NumberedLines.cs`,
`StringTableSource.cs`, `RetryPolicy.cs`, `TranslationRun.cs`, `TranslationSource.cs`, `RejectedAnswer.cs`,
`StringTable.feature`, `Run.feature`, `Diagnostics.feature`, `StringTableSteps.cs`, `RunSteps.cs`,
`DiagnosticsSteps.cs`, `Fakes.cs`, `ArgumentTransformations.cs`, `BookArgumentTransformations.cs`, `README.md`,
`docs/images/string-table.svg`, and the diagnostics feature's `review.md`.

## 1. Summary & Verdict

The design is sound and small: a pure `NumberedLines.Salvage` next to the unchanged strict `Parse`, called only
from the batch path, with the gaps sent down the existing "ask alone" path. It matches D1–D4. Every caller of the
changed private `Request` is in `StringTableSource.cs`. `Parse` has three callers (`CheckEdit`, `Translations`,
`Request`) plus one step, and all of them stay strict.

Every expected value in §5 was traced through the code and the fake LLM, and all of them hold:

- `FakeLlmClient.Numbered` (`tests/BookTranslator.Specs/Steps/Fakes.cs:40-41`) answers each line `[n] text` as
  `[n] hu text`.
- "Asked N times" counts: BatchRetry 2 and 3, RejectedAnswer, Fallback 3, Run examples 2 and 3.
- Stored texts, warnings, notes and reasons.
- The reason order `unclosed prefix in 2; structural tokens differ`, with the strings taken in index order 0, 1.
- All nine Salvage rows, including `[23 b` (number 23 ≠ 2, so `null`) and the no-gap guard.

No existing scenario becomes salvageable by accident. Every scripted batch answer in `StringTable.feature` and
`Run.feature` falls into one of these cases:

- It has the wrong line count (`"[1] x"` for 2, `"no idea"` for 2, `""`).
- It is a batch of one, which never reaches `AskBatchAsync` (`StringTableSource.cs:162-169`).
- It already passes `Parse`.

So all existing counts, notes and rejected answers stay as they are.

**Verdict: needs changes (small).** The changes are to the test vocabulary, one rule wording and the branch plan, not
to the design:

- S1: the proposed Salvage step does not bind to multi-line Examples cells.
- S2: the `StringTable.Salvage` wording, read literally, covers a batch of one and contradicts the Fallback example.
- S3: the branch base is an open question without a recommendation, and it interacts with two open findings of the
  diagnostics feature.

The rest are Low and Nit. After S1–S3 are settled, the spec is ready for Phase 2.

## 2. Findings

### S1 — Medium — The proposed Salvage step does not bind to multi-line Examples cells

Evidence:

- `spec.md:174-175` proposes `the response {} is salvaged as {int} numbered lines` for the Salvage examples table
  (`spec.md:137-149`). Every row of that table holds a `\n`.
- In a Gherkin Examples cell, `\n` is an escape: it arrives in the step text as a real line break. The anonymous
  Cucumber parameter `{}` is `.*` (the only pattern string in `Reqnroll.dll` 3.3.4), and `.*` does not match a line
  break.
- The project already works around this twice, with a comment each time:
  - `StringTableSteps.cs:141-142` (`the response ([\s\S]*) is read as (\d+) numbered lines`).
  - `DiagnosticsSteps.cs:16-17`.
- A third workaround is to double the backslash in the cells, as in `StringTable.feature:241-242` (`\\n`).

Why it matters: with `missingOrPendingStepsOutcome: Error` (`reqnroll.json`), every Salvage row would fail as "no
matching step definition" in Phase 3. The fix is to use a regex binding like the `is read as` step. Writing `\\n` in
the cells would also work, but then this table would differ from the NumberedLines table right above it.

No ambiguity was found otherwise:

- Reqnroll anchors regex bindings, so `is read as` cannot match `is salvaged as`.
- `the kept lines are {}` and `the salvage reason is {}` collide with no existing pattern. The only broad `Then`
  pattern, `{} is {} with {}` (`QueueSteps.cs:51`), needs ` with `, and none of the four reasons contain it.

### S2 — Medium — The `StringTable.Salvage` wording covers a batch of one, which the Fallback example contradicts

Evidence:

- The rule wording at `spec.md:161-163` reads "A batch answer that fails the numbering but has as many lines as were
  asked, each starting with its own number, keeps its good lines … and the batch is not asked again."
- A batch of one is a batch in this vocabulary (`StringTable.feature:336` "A batch of one is not asked in smaller
  pieces"). The answer `"[1~x"` has 1 line, starting with its own number `[1`.
- Read literally, the rule therefore says that answer is salvaged and not asked again. The Fallback example
  (`spec.md:134`) expects 3 attempts.
- The code agrees with the example: a batch of one goes straight to `AskAloneAsync` (`StringTableSource.cs:162-171`),
  where D4 turns salvage off. The rule text should say so.
- The wording also does not carry D4's other half, "a string asked alone is not salvaged", for strings asked alone
  after a salvage.

Why it matters: the rule description is the contract, and here an example under another rule contradicts it.

Recommendation: the wording change in §3 (proposed, the user decides). Also add one example under
`StringTable.Salvage` that shows D4 in its natural place:

- Input: texts "Alpha", "Beta"; the model answers `"[1] x\n[2~y"` once, then `"[1~y"` 3 times.
- Expected: model asked 4 times; stored `"[1] x\n[2] Beta"`; warning
  `line 2: source text kept (unnumbered line 1 of 1: "[1~y")`.

All of these values were traced through the code. The Fallback example can stay where it is.

### S3 — Medium — The branch base is open, without a recommendation, and the diagnostics review's F1/F2 get worse

Evidence: `spec.md:39-41` ("the branch base is settled in Phase 2"). The diagnostics feature is uncommitted: its
todo task 8 is open, and its `review.md` has the Low findings F1 (an exception from the hook replaces the refusal)
and F2 (rejected-answer file names collide within one second).

Why it matters: Phase 1b expects every open question to have a recommendation. This feature also changes both of
those findings:

- **F2.** The file name is `{slug}-{chunk}-{yyyyMMdd-HHmmss}-a{attempt}.txt` (`RejectedAnswer.cs:16-18`). After a
  salvage at batch attempt 1, the broken string is asked alone right away, with its own counter starting at 1. If
  that single ask is refused within the same second, it overwrites the file of the salvaged 35-line batch answer,
  which is the most useful file of all. Today, batch attempt 1 is about 27 s older than any single ask, so this pair
  cannot collide.
- **F1.** In the salvaged path, `OnRejected` is called before a successful `return`. A throwing hook would turn a
  good salvage into what looks like a server failure: a 10 s pause and the batch asked again.

Recommendation:

1. Close the diagnostics feature first: decide F1/F2 (F2's fix, milliseconds in the name, also removes the new
   collision), commit, and merge PR #17.
2. Branch `bug/unclosed-line-prefix` from `main` after that.
3. State in §3.2 that a hook guard, if F1 adds one, wraps the `OnRejected` call on both paths.

If F2 is accepted rather than fixed, record the batch/single collision in §4.

### S4 — Low — Doc comments and the README diagram still say "refused" or "batch again"

Evidence:

- `TranslationSource.cs:13` ("`OnRejected` each string table answer refused for its numbering") and
  `RejectedAnswer.cs:6` ("A string table answer refused for its numbering"). Both files are listed as "Not touched"
  (`spec.md:39`). Under D3, salvaged answers go through the same callback, and the rule wording changes to "refused
  or salvaged".
- `docs/images/string-table.svg`, shown in the README section the spec edits (`README.md:128`), says "numbering
  broken → batch again, then one by one". That is no longer true for a salvageable answer.

Why it matters: the comments and the diagram would describe the old behavior right next to the code and text that
change. Recommendation: two one-line doc comment edits and one diagram line, added to §2.

### S5 — Low — "Never worse than today" is not exact; the empty-text and invalid-character case changes too

Evidence: `spec.md:112` "every string asked alone, without the two batch retries; never worse than today."

There are two problems with this claim:

- **A retry may have helped.** If attempt 1 breaks many lines but attempt 2 would have come back whole, today costs
  2 requests, and the salvage costs 1 + the number of broken strings. D2 accepts this, because in the evidence the
  retries repeat the same break, but the sentence claims more than D2 does.
- **A case §4 does not mention.** An answer refused today for `empty text for n` or `invalid character in n` almost
  always has every line numbered in place, so it is now always salvaged and never asked again as a batch. The one
  exception is a wrong order after the empty line, which `Parse` reports as `empty text` first.

Why it matters: §4 should state the trade-off D2 made, not a guarantee. The wording is in §3.

### S6 — Low — `\d` matches non-ASCII digits, so `int.Parse` can throw out of a "never throws" `Salvage`

Evidence:

- `Line` is `^\s*\[(\d{1,9})\](.*)$` (`NumberedLines.cs:14`), and `Unclosed` is proposed as `^\s*\[(\d{1,9})(?!\d)`
  (`spec.md:62`).
- In .NET, `\d` matches every Unicode decimal digit, for example `１` (U+FF11) or `١`. `int.Parse(…,
  CultureInfo.InvariantCulture)` (`NumberedLines.cs:32`) accepts only `0`–`9` and throws `FormatException` for those
  characters.
- The failing path: line 1 is `[1~x`, so `Parse` throws `NumberedLinesException` at line 1. `Salvage` then reaches a
  later line `[１] y`, and `int.Parse` throws.
- `FormatException` is not a `BadAnswerException`. It leaves `BatchTranslator` and fails the run. This contradicts
  "`Salvage` never throws" (`spec.md:69`).

`Parse` already has this latent bug for a line with a Unicode digit. The salvage adds a second way to reach it.

Why it matters: the chance is small, but the result is a failed run, not a fallback. Recommendation: in `Unclosed`,
use `[0-9]`. In `Salvage`, read numbers with `int.TryParse(…, NumberStyles.None, CultureInfo.InvariantCulture)`,
and treat a failure as "anything else" (`null`). Park the `Parse`/`Line` latent bug in `.doc/plans-issues.md` and
leave `Parse` unchanged (D4).

### S7 — Low — No example pins that the strict check refuses an unclosed prefix

Evidence: `spec.md:135` says "an existing `unnumbered line` example covers it". The existing examples
(`StringTable.feature:185, 196-200`) cover a preamble, a bare `B`, an over-long line and a control character. None
of them has `[n~`. D4 rests on Review save and the output build staying strict for exactly this shape.

Why it matters: if a later change taught `Line` to accept `[n~`, no test would fail, and a hand-edited `[2~y` would
be saved. Recommendation: add one row to `StringTable.NumberedLines`, and one scenario to `StringTable.ReviewSave`
because it checks D4's reason directly. Both examples are proposed in §3; the values were traced:
`CheckEdit` → `Parse` → `unnumbered line 2 of 2: "[2~y"` (`StringTableSource.cs:69-72`).

### S8 — Nit — Notes are written without the chunk prefix; the retry count goes unchecked

`spec.md:132` writes the notes as `retry 1 (missing 2)`, but `the notes are` produces `0001_0001: retry 1 (missing 2)`
(`RunSteps.cs:94`). The Run examples (`spec.md:154`) use the full form. The note and the retry count also belong to
`Run.RetryLog` ("… the run's retry count counts only the retries", `Run.feature:191-192`). A salvage counts 0
retries, and the BatchRetry example 2 counts 1. Adding `And the run counts 0 retries` to the first Run example costs
one line and pins this.

### S9 — Nit — The diagrams leave out two things

- Activity diagram (`spec.md:189-192`): the "no" branch of `Parse ok?` also covers `EmptyResponseException`, which is
  neither salvaged nor handed over (`spec.md:87`). Label the branch with `NumberedLinesException`.
- Sequence diagram (`spec.md:212-235`):
  - It has no `OnRejected` call, although D3 hands the salvaged answer over.
  - The single ask returns `Req --> BT`, past `RetryPolicy`.

### S10 — Nit — Implementation notes worth one line in §3

- `Answer.Lines` is `IReadOnlyList<string?>`. With `<Nullable>enable</Nullable>` and `TreatWarningsAsErrors`
  (`Directory.Build.props`), `AskAloneAsync` needs `Lines[0]!` (or a guard) before `TokensDiffer`.
- "The lines are taken as in `Parse`" (`spec.md:55`): a shared private `SplitLines(response)` used by both methods
  keeps the two from drifting.
- For the not-salvaged rows, `the kept lines are (none)` together with `the salvage reason is (null)` states one fact
  twice. That is acceptable. A single `the response is not salvaged` would read better, but it is one more phrase.

## 3. Proposed spec changes

Rule wording belongs to the user: the rule diffs below are proposals only.

S1, step vocabulary (`spec.md:171-175`):

```diff
 Steps: existing vocabulary for the run examples (`a string table project with the texts`, `the model then answers …
 with the lines`, `the book is translated`, `the model was asked {int} times`, `batch {int} is stored as`,
 `batch {int} has the warning`, `the notes are`, `the rejected answers are`, `rejected answer {int} was asked … and
-answered …`). New phrases, each with a reason: `the response {} is salvaged as {int} numbered lines` (no step runs
-`Salvage`), `the kept lines are {}` and `the salvage reason is {}` (the existing `numbered texts` step has no gaps).
+answered …`). New phrases, each with a reason: `the response <response> is salvaged as <count> numbered lines` (no step
+runs `Salvage`), bound like the `is read as` step with the regex
+`the response ([\s\S]*) is salvaged as (\d+) numbered lines`, because a `\n` in an Examples cell arrives as a real line
+break, which `{}` does not match; `the kept lines are {}` and `the salvage reason is {}` (the existing `numbered texts`
+step has no gaps).
```

S2, rule wording (proposal; `spec.md:161-163`):

```diff
-- `StringTable.Salvage` (new) — "A batch answer that fails the numbering but has as many lines as were asked, each
-  starting with its own number, keeps its good lines; a line whose prefix lost its `]`, or whose text is empty or
-  cannot be written, is asked alone, and the batch is not asked again."
+- `StringTable.Salvage` (new) — "A batch answer of two or more strings that fails the numbering but has as many lines
+  as were asked, each starting with its own number, keeps its good lines; a line whose prefix lost its `]`, or whose
+  text is empty or cannot be written, is asked alone, and the batch is not asked again. A string asked alone is never
+  salvaged."
```

S2, a run example under the new rule (`spec.md:151-157`):

```diff
 - texts "~1~ Alpha", "Beta", "Gamma"; answers `"[1] x\n[2~y\n[3] z"` once → model asked 3 times; stored
   `"[1] hu ~1~ Alpha\n[2] hu Beta\n[3] z"`; notes
   `0001_0001: asking 2 strings one by one (unclosed prefix in 2; structural tokens differ)`.
+- texts "Alpha", "Beta"; answers `"[1] x\n[2~y"` once, then `"[1~y"` 3 times → model asked 4 times; stored
+  `"[1] x\n[2] Beta"`; warning `line 2: source text kept (unnumbered line 1 of 1: "[1~y")` (the string asked alone is
+  not salvaged, D4).
```

S3, branch base (`spec.md:39-41`):

```diff
 Not touched: `RejectedAnswer.cs`, `TranslationRun.cs`, `TranslationSource.cs`, the App. The feature builds on the
 diagnostics feature (`ChunkJob.OnRejected`, `RejectedAnswer`, the step `the rejected answers are {}`), which is not
-committed yet; the branch base is settled in Phase 2.
+committed yet. Recommended order: close the diagnostics feature first (decide its review findings F1 and F2, commit,
+merge PR #17), then branch `bug/unclosed-line-prefix` from `main`. F2 matters more here: a salvaged batch answer
+(attempt 1) and the first refused attempt of a string asked right after it can get the same file name.
```

S3, §3.2 (`spec.md:83-86`):

```diff
 - `NumberedLinesException ex` → `salvaged = salvage ? NumberedLines.Salvage(result.Text, texts.Count) : null`;
   `job.OnRejected` gets the `RejectedAnswer` with reason `salvaged?.Reason ?? ex.Message` (D3); then
   `salvaged is null` → rethrow (today's path: `RetryPolicy` asks again, at most 3 attempts); otherwise return
   `new Answer(salvaged.Texts, salvaged.Reason)`. Returning ends the retry loop: the batch is not asked again (D2).
+  If the diagnostics feature guards the `OnRejected` call (its review F1), the guard covers both outcomes: a throwing
+  hook must neither replace the refusal nor undo a salvage.
```

S4, affected files (`spec.md:20-41`):

```diff
 - `src/BookTranslator.Core/StringTables/StringTableSource.cs` — **modify**: `BatchTranslator.Request` gets a
   `bool salvage` parameter and returns the lines with gaps plus the salvage reason; `AskBatchAsync` puts the gaps into
   the strings asked alone; `AskAloneAsync` passes `salvage: false`.
+- `src/BookTranslator.Core/Translation/TranslationSource.cs`, `src/BookTranslator.Core/Translation/RejectedAnswer.cs` —
+  **modify** the XML doc comments only: "refused for its numbering" → "refused or salvaged for its numbering".
@@
 - `README.md` — the string table section (around line 131): one clause on keeping the good lines of a batch.
+- `docs/images/string-table.svg` — the line "numbering broken → batch again, then one by one" gets the salvage, e.g.
+  "a line that lost its number → only that string one by one; otherwise batch again, then one by one".
 
-Not touched: `RejectedAnswer.cs`, `TranslationRun.cs`, `TranslationSource.cs`, the App. The feature builds on the
+Not touched: `TranslationRun.cs`, the App, and the code of `RejectedAnswer.cs` and `TranslationSource.cs`. The feature builds on the
```

S5, edge cases (`spec.md:112`):

```diff
-- **Every line broken**: every string asked alone, without the two batch retries; never worse than today.
+- **Every line broken**: every string asked alone, without the two batch retries. Fewer requests than today's full
+  fallback, but a batch retry that would have come back whole is given up; D2 accepts this, since the evidence shows
+  the retries repeating the same break.
+- **Empty text or invalid character**: an answer refused today for `empty text for n` or `invalid character in n` has,
+  almost always, every line numbered in place, so it is now salvaged and no longer asked again as a batch.
```

S6, §3.1 (`spec.md:59-65`, `spec.md:69`):

```diff
 2. For line i (1-based):
    - It matches `Line` (`^\s*\[(\d{1,9})\](.*)$`): the number must be i, otherwise `null`. Text trimmed; empty →
      gap with failure `empty text for i`; not XML text (`IsXmlText`) → gap with failure `invalid character in i`;
      otherwise the text is kept.
-   - Else it matches `Unclosed` (`^\s*\[(\d{1,9})(?!\d)`, the `]` lost): the number must be i, otherwise `null`.
+   - Else it matches `Unclosed` (`^\s*\[([0-9]{1,9})(?![0-9])`, the `]` lost): the number must be i, otherwise `null`.
      Gap with failure `unclosed prefix in i`. Whatever follows the number is never used (the RDR2 token check cannot
      see a stray `~`, see the issue file).
    - Anything else (no prefix) → `null`.
+   Numbers are read with `int.TryParse(…, NumberStyles.None, CultureInfo.InvariantCulture)`; a number that does not
+   parse (`\d` in `Line` also matches non-ASCII digits) → `null`. The same latent `FormatException` in `Parse` is parked
+   in the backlog; `Parse` stays unchanged (D4).
```

S7, §5 table (`spec.md:135`):

```diff
-| `StringTable.NumberedLines` | Unchanged | the strict check still refuses `"[1] a\n[2~b"` (an existing `unnumbered line` example covers it) | — | `StringTable.feature` |
+| `StringTable.NumberedLines` | Unchanged (new example) | `"[1] A\n[2~B"` read as 1 numbered line → refusal reads `unnumbered line 2 of 2: "[2~B"` (no existing example has an unclosed prefix) | — | `StringTable.feature` |
+| `StringTable.ReviewSave` | Unchanged (new example) | texts "Alpha", "Beta", translated; batch 1 edited to `"[1] x\n[2~y"` → edit refused with `unnumbered line 2 of 2`; batch 1 still stored as `"[1] hu Alpha\n[2] hu Beta"` | — | `StringTable.feature` |
```

S8, §5 table and run example (`spec.md:132`, `spec.md:153-154`):

```diff
-| `StringTable.BatchRetry` | Changed (wording) | texts "Alpha", "Beta"; answers `"[1] x\n[2~y"` once → model asked 2 times, stored `"[1] x\n[2] hu Beta"` · answers `"[1] x"` then `"[1] x\n[2~y"` → asked 3 times, notes `retry 1 (missing 2)`, `asking 1 string one by one (unclosed prefix in 2)` · existing examples unchanged | — | `StringTable.feature` |
+| `StringTable.BatchRetry` | Changed (wording) | texts "Alpha", "Beta"; answers `"[1] x\n[2~y"` once → model asked 2 times, stored `"[1] x\n[2] hu Beta"` · answers `"[1] x"` then `"[1] x\n[2~y"` → asked 3 times, notes `0001_0001: retry 1 (missing 2)`, `0001_0001: asking 1 string one by one (unclosed prefix in 2)`, the run counts 1 retry · existing examples unchanged | — | `StringTable.feature` |
@@
 - texts "Alpha", "Beta", "Gamma"; answers `"[1] x\n[2~y\n[3] z"` once → model asked 2 times; stored
-  `"[1] x\n[2] hu Beta\n[3] z"`; warning `(null)`; notes `0001_0001: asking 1 string one by one (unclosed prefix in 2)`.
+  `"[1] x\n[2] hu Beta\n[3] z"`; warning `(null)`; notes `0001_0001: asking 1 string one by one (unclosed prefix in 2)`;
+  the run counts 0 retries.
```

S9, diagrams (`spec.md:189-192`, `spec.md:225-234`):

```diff
-if (NumberedLines.Parse ok?) then (yes)
+if (NumberedLines.Parse) then (ok)
   :return all lines;
   stop
-else (no)
+else (NumberedLinesException)
@@
 Req -> NL : Salvage
 NL --> Req : 34 lines + gap 19\n"unclosed prefix in 19"
+Req -> Req : OnRejected("unclosed prefix in 19")
 Req --> RP : Answer (no exception)
@@
 Llm --> Req : [1] Ez a selyemnyakkendő ...
-Req --> BT : line 19
+Req --> RP : line 19
+RP --> BT : line 19
```
