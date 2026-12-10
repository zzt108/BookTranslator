# Spec — Unclosed line prefix

Issue, evidence and decisions D1–D4: `001 Unclosed line prefix.md`.

## 1. Context & Goal

The diagnostics of `.doc/26-12-10 Unnumbered line diagnostics/` showed why string table batches fail with
`unnumbered line`: the model writes `[19~Ez a …` (or `[25> Szarvasbőr …`) in place of `[19] Ez a …`, losing the `]`
of a line; one answer can have several such lines (1369: 25, 27, 28, 34). The same lines fail on all three attempts,
and then every string of the batch (35–40) is asked alone, though only a few lines were broken.

Goal: when a batch answer fails the strict numbering check but every line still stands at its place with its own
number, keep the good lines and ask only the broken ones alone, without asking the batch again (D1, D2). For the
observed case this is 1 batch request + 1 single request instead of 3 + 35.

Not changed: the prompt (no settings drift for running projects), the strict check used by Review save and the output
build, the path of a string asked alone, the stored chunk format.

## 2. Affected Files

Core:
- `src/BookTranslator.Core/StringTables/NumberedLines.cs` — **modify**: new `SalvagedLines` record and
  `Salvage(string response, int count)`; an `Unclosed` regex next to `Line`. `Parse` unchanged.
- `src/BookTranslator.Core/StringTables/StringTableSource.cs` — **modify**: `BatchTranslator.Request` gets a
  `bool salvage` parameter and returns the lines with gaps plus the salvage reason; `AskBatchAsync` puts the gaps into
  the strings asked alone; `AskAloneAsync` passes `salvage: false`.
- `src/BookTranslator.Core/Translation/TranslationSource.cs`, `src/BookTranslator.Core/Translation/RejectedAnswer.cs` —
  **modify** the XML doc comments only: "refused for its numbering" → "refused or salvaged for its numbering".

Tests:
- `tests/BookTranslator.Specs/Features/StringTable.feature` — **modify**: new rule `StringTable.Salvage`; wording and a
  scenario each for `StringTable.BatchRetry` and `StringTable.RejectedAnswer`; one scenario under
  `StringTable.Fallback`.
- `tests/BookTranslator.Specs/Steps/StringTableSteps.cs` — **modify**: steps that run `NumberedLines.Salvage`.
- `.doc/rules-overview.md` — regenerated.

Docs:
- `.doc/plans-issues.md` — the entry "String table batches fail with `unnumbered line`" names the cause and points to
  this folder.
- `README.md` — the string table section (around line 131): one clause on keeping the good lines of a batch.
- `docs/images/string-table.svg` — the line "numbering broken → batch again, then one by one" gets the salvage, e.g.
  "a line that lost its number → only that string one by one; otherwise batch again, then one by one".

Not touched: `TranslationRun.cs`, the App, and the code of `RejectedAnswer.cs` and `TranslationSource.cs`. The feature
builds on the diagnostics feature (`ChunkJob.OnRejected`, `RejectedAnswer`, the step `the rejected answers are {}`),
merged with PR #17, including its review fixes: the guarded hook (F1) and milliseconds in the file name (F2), which
keep a salvaged batch answer and the refused attempt of a string asked right after it apart.

## 3. Architecture & Data Flow

### 3.1 `NumberedLines.Salvage` (D1)

```csharp
/// <summary><paramref name="Texts"/> has one entry per asked line; null means: ask this string alone.</summary>
public sealed record SalvagedLines(IReadOnlyList<string?> Texts, string Reason);

/// <summary>The good lines of an answer that failed <see cref="Parse"/>, or null when it cannot be salvaged.</summary>
public static SalvagedLines? Salvage(string response, int count)
```

The lines are taken as in `Parse`: `StripThinking`, split on `\n`, `TrimEnd('\r')`, blank lines dropped. Then:

1. Not exactly `count` lines → `null`.
2. For line i (1-based):
   - It matches `Line` (`^\s*\[(\d{1,9})\](.*)$`): the number must be i, otherwise `null`. Text trimmed; empty →
     gap with failure `empty text for i`; not XML text (`IsXmlText`) → gap with failure `invalid character in i`;
     otherwise the text is kept.
   - Else it matches `Unclosed` (`^\s*\[([0-9]{1,9})(?![0-9])`, the `]` lost): the number must be i, otherwise
     `null`. Gap with failure `unclosed prefix in i`. Whatever follows the number is never used (the RDR2 token check
     cannot see a stray `~`, see the issue file).
   - Anything else (no prefix) → `null`.

   Numbers are read with `int.TryParse(…, NumberStyles.None, CultureInfo.InvariantCulture)`; a number that does not
   parse (`\d` in `Line` also matches non-ASCII digits) → `null`. The same latent `FormatException` in `Parse` is
   parked in the backlog; `Parse` stays unchanged (D4).
3. No gap at all → `null` (nothing to salvage; cannot happen after `Parse` failed, kept as a guard).
4. `Reason` = the failures in line order, joined by `; `, e.g. `unclosed prefix in 19; empty text for 23`.

`Salvage` never throws. It has no limit on the number of gaps (D2). A private `SplitLines(response)` shared by `Parse`
and `Salvage` keeps the two from drifting apart.

### 3.2 `BatchTranslator` (D2–D4)

```csharp
private sealed record Answer(IReadOnlyList<string?> Lines, string? Salvaged);

private Func<CancellationToken, Task<Answer>> Request(ChunkJob job, IReadOnlyList<string> texts, Usage usage,
                                                      bool salvage)
```

Per attempt, around `NumberedLines.Parse(result.Text, texts.Count)`:

- `Parse` succeeds → `new Answer(lines, null)`.
- `NumberedLinesException ex` → `salvaged = salvage ? NumberedLines.Salvage(result.Text, texts.Count) : null`;
  `job.OnRejected` gets the `RejectedAnswer` with reason `salvaged?.Reason ?? ex.Message` (D3); then
  `salvaged is null` → rethrow (today's path: `RetryPolicy` asks again, at most 3 attempts); otherwise return
  `new Answer(salvaged.Texts, salvaged.Reason)`. Returning ends the retry loop: the batch is not asked again (D2).
  If the diagnostics feature guards the `OnRejected` call (its review F1), the guard covers both outcomes: a throwing
  hook must neither replace the refusal nor undo a salvage.
- `EmptyResponseException` and the cut-off path are unchanged and not salvaged.

`AskBatchAsync` (`salvage: true`):

- `broken` = indices whose line is null; `mismatched` = indices with a text whose structural tokens differ (as today).
- Every other index gets its line into `translated`.
- Returns `broken ∪ mismatched` in index order, with the reason = the non-null parts of
  `[answer.Salvaged, mismatched.Count > 0 ? "structural tokens differ" : null]` joined by `; `.
- `TranslateAsync` then writes the note as today: `asking 1 string one by one (unclosed prefix in 19)`, or
  `asking 2 strings one by one (unclosed prefix in 19; structural tokens differ)`.

`AskAloneAsync` (`salvage: false`): reads `Lines[0]!`, never null there (the `!` is needed: nullable warnings are
errors in this repo). A single string keeps today's retry (D4):
salvaging its only line would mean asking it again.

SOLID: `Parse` keeps its one job (strict check) for its three callers; `Salvage` is a separate pure function, tested
on its own; `BatchTranslator` only decides when to call it. No new dependency, no change to `ChunkJob`.

## 4. Edge Cases & Risks

- **Number at the wrong place**: `[23 b` as line 2 reads as number 23 → not salvaged. A text starting with a digit
  after a lost `]` (`[3` + `5 Goldbarren` → `[35 Goldbarren`) is therefore refused, never misread.
- **What counts as unclosed**: any character other than a digit or `]` after the number (`[2~b` and `[2> b`, both seen; `[2 b`), or nothing
  (`[2`). Leading whitespace before `[` is allowed, as in `Line`.
- **A line without any prefix**: not salvaged (D1 B rejected): a split line plus a skipped line could give the right
  line count and hide a cut translation.
- **Every line broken**: every string asked alone, without the two batch retries. Fewer requests than today's full
  fallback, but a batch retry that would have come back whole is given up; D2 accepts this, since the evidence shows
  the retries repeating the same break.
- **Empty text or invalid character**: an answer refused today for `empty text for n` or `invalid character in n` has,
  almost always, every line numbered in place, so it is now salvaged and no longer asked again as a batch.
- **Salvaged at a later attempt**: attempt 1 refused (e.g. `missing 2`), attempt 2 salvageable → salvaged at attempt 2,
  no attempt 3. The rejected answers are attempt 1 (refused) and attempt 2 (salvaged).
- **Reason text shared with a refusal**: `empty text for 2` and `invalid character in 2` read the same whether the
  answer was refused or salvaged. The log tells them apart (`retry n (…)` against `asking … one by one (…)`). Accepted.
- **Stray `~` in a closed line** (`[2]~b`): passes `Parse` and the token check today; out of scope, unchanged.
- **Thinking block**: stripped the same way as in `Parse`.
- **Strict callers**: Review save (`CheckEdit`) and the output build call `Parse` only, so a hand-edited broken line
  is still refused, and a stored chunk is still read strictly.
- **Fingerprint / drift**: the prompt and the stored chunk format do not change; nothing in `RunFingerprint` changes.
- **Concurrency, memory**: none new; `Salvage` is pure, the attempt counter is unchanged.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (agreed in Phase 1). The `Salvage` examples are the table approved in Phase 1; the run examples
follow from D2–D4.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `StringTable.Salvage` | New | See "Salvage examples" and "Run examples" below | — | `StringTable.feature` |
| `StringTable.BatchRetry` | Changed (wording) | texts "Alpha", "Beta"; answers `"[1] x\n[2~y"` once → model asked 2 times, stored `"[1] x\n[2] hu Beta"` · answers `"[1] x"` then `"[1] x\n[2~y"` → asked 3 times, notes `0001_0001: retry 1 (missing 2)`, `0001_0001: asking 1 string one by one (unclosed prefix in 2)`, the run counts 1 retry · existing examples unchanged | — | `StringTable.feature` |
| `StringTable.RejectedAnswer` | Changed (wording) | texts "Alpha", "Beta"; answers `"[1] x\n[2~y"` once → rejected answers `0001_0001 attempt 1 of 3: unclosed prefix in 2`, asked `"[1] Alpha\n[2] Beta"`, answered `"[1] x\n[2~y"` · existing examples unchanged | — | `StringTable.feature` |
| `StringTable.Fallback` | Unchanged (new example) | text "Alpha"; answers `"[1~x"` 3 times → asked 3 times, stored `"[1] Alpha"`, warning `line 1: source text kept (unnumbered line 1 of 1: "[1~x")` | — | `StringTable.feature` |
| `StringTable.NumberedLines` | Unchanged (new example) | `"[1] A\n[2~B"` read as 1 numbered line → refusal reads `unnumbered line 2 of 2: "[2~B"` (no existing example has an unclosed prefix) | — | `StringTable.feature` |
| `StringTable.ReviewSave` | Unchanged (new example) | texts "Alpha", "Beta", translated; batch 1 edited to `"[1] x\n[2~y"` → edit refused with `unnumbered line 2 of 2`; batch 1 still stored as `"[1] hu Alpha\n[2] hu Beta"` | — | `StringTable.feature` |

Salvage examples (`NumberedLines.Salvage`, 3 lines asked unless noted; kept lines as `number: text`):

| Response | Kept | Reason |
|---|---|---|
| `"[1] a\n[2~b\n[3] c"` | `"1: a", "3: c"` | `"unclosed prefix in 2"` |
| `"[1] a\n[2]\n[3] c"` | `"1: a", "3: c"` | `"empty text for 2"` |
| `"[1] a\n[2] b\u0001\n[3] c"` | `"1: a", "3: c"` | `"invalid character in 2"` |
| `"[1] a\n[2~b\n[3~c"` | `"1: a"` | `"unclosed prefix in 2; unclosed prefix in 3"` |
| `"[1] a\n[2 b\n[3] c"` | `"1: a", "3: c"` | `"unclosed prefix in 2"` |
| `"[1] a\n[2> b\n[3] c"` | `"1: a", "3: c"` | `"unclosed prefix in 2"` |
| `"[1] a\n[23 b\n[3] c"` | `(none)` | `(null)` (not salvaged) |
| `"[1] a\nb\n[3] c"` | `(none)` | `(null)` |
| `"[1] a\n[2~b"` | `(none)` | `(null)` (2 lines for 3) |
| `"[1] a\n[2] b\n[3] c"` | `(none)` | `(null)` (nothing to salvage) |

Run examples (`StringTable.Salvage`):

- texts "Alpha", "Beta", "Gamma"; answers `"[1] x\n[2~y\n[3] z"` once → model asked 2 times; stored
  `"[1] x\n[2] hu Beta\n[3] z"`; warning `(null)`; notes `0001_0001: asking 1 string one by one (unclosed prefix in 2)`;
  the run counts 0 retries.
- texts "~1~ Alpha", "Beta", "Gamma"; answers `"[1] x\n[2~y\n[3] z"` once → model asked 3 times; stored
  `"[1] hu ~1~ Alpha\n[2] hu Beta\n[3] z"`; notes
  `0001_0001: asking 2 strings one by one (unclosed prefix in 2; structural tokens differ)`.
- texts "Alpha", "Beta"; answers `"[1] x\n[2~y"` once, then `"[1~y"` 3 times → model asked 4 times; stored
  `"[1] x\n[2] Beta"`; warning `line 2: source text kept (unnumbered line 1 of 1: "[1~y")` (the string asked alone is
  not salvaged, D4).

Rule wording (proposed; the user owns it):

- `StringTable.Salvage` (new) — "A batch answer of two or more strings that fails the numbering but has as many lines
  as were asked, each starting with its own number, keeps its good lines; a line whose prefix lost its `]`, or whose
  text is empty or cannot be written, is asked alone, and the batch is not asked again. A string asked alone is never
  salvaged."
- `StringTable.BatchRetry` (changed) — "A batch whose answer has broken numbering and cannot be salvaged is asked again
  at once, at most three times in all; a cut-off batch answer is not asked again; strings whose structural tokens
  differ do not make the batch be asked again."
- `StringTable.RejectedAnswer` (changed) — "Every string table answer refused or salvaged for its numbering is handed
  over with its attempt, its reason, what was asked and the answer as it came; an empty, cut-off or token-differing
  answer is not."

Steps: existing vocabulary for the run examples (`a string table project with the texts`, `the model then answers …
with the lines`, `the book is translated`, `the model was asked {int} times`, `batch {int} is stored as`,
`batch {int} has the warning`, `the notes are`, `the rejected answers are`, `rejected answer {int} was asked … and
answered …`). New phrases, each with a reason: `the response <response> is salvaged as <count> numbered lines` (no step
runs `Salvage`), bound like the `is read as` step with the regex
`the response ([\s\S]*) is salvaged as (\d+) numbered lines`, because a `\n` in an Examples cell arrives as a real line
break, which `{}` does not match; `the kept lines are {}` and `the salvage reason is {}` (the existing `numbered texts`
step has no gaps). For a not-salvaged row, `(none)` kept lines and a `(null)` reason state one fact twice; accepted
(spec review S10).

Manual check (Phase 3, last task): resume the RDR2 `german-translation` run for at least 100 batches with the new
build; the log shows `asking 1 string one by one (unclosed prefix in …)` where batches used to fall back completely;
no drift; the time of such a batch is close to a normal one.

## 6. Diagrams

One batch attempt (`Request` with `salvage: true`):

```plantuml
@startuml
start
:ChatAsync(numbered lines);
if (NumberedLines.Parse) then (ok)
  :return all lines;
  stop
else (NumberedLinesException)
  :Salvage(answer, count);
  if (salvaged?) then (yes)
    :OnRejected(reason = salvage reason);
    :return lines with gaps;
    note right: no batch retry (D2)
    stop
  else (no)
    :OnRejected(reason = refusal);
    :rethrow;
    note right: RetryPolicy asks again,\nat most 3 attempts in all
    stop
  endif
endif
@enduml
```

A batch with one unclosed prefix:

```plantuml
@startuml
participant "BatchTranslator" as BT
participant "RetryPolicy" as RP
participant "Request" as Req
participant "NumberedLines" as NL
participant "ILlmClient" as Llm

BT -> RP : AskBatchAsync (salvage: true)
RP -> Req : attempt 1
Req -> Llm : [1] .. [35]
Llm --> Req : "... [19~Ez a ... ..."
Req -> NL : Parse
NL --> Req : unnumbered line 19 of 35
Req -> NL : Salvage
NL --> Req : 34 lines + gap 19\n"unclosed prefix in 19"
Req -> Req : OnRejected("unclosed prefix in 19")
Req --> RP : Answer (no exception)
RP --> BT : lines with gap 19
BT -> BT : note "asking 1 string one by one\n(unclosed prefix in 19)"
BT -> RP : AskAloneAsync(19) (salvage: false)
RP -> Req : attempt 1
Req -> Llm : [1] Diese Satinkrawatte ...
Llm --> Req : [1] Ez a selyemnyakkendő ...
Req --> RP : line 19
RP --> BT : line 19
@enduml
```
