# Review — Unclosed line prefix

Phase 4, 2026-12-10. Compared: `git diff main` on `bug/unclosed-line-prefix` (working tree, uncommitted) against
`spec.md` and decisions D1–D4 of `001 Unclosed line prefix.md`.

## 1. Summary & Verdict

The fix is built as specified: a pure `NumberedLines.Salvage` next to the unchanged strict `Parse`, called only from
the batch path (`Request(..., salvage: true)`), with the gaps sent down the existing "ask alone" path and the salvaged
answer handed to `OnRejected` through the guarded `HandOver`. All spec-review findings S1–S10 are reflected in the code
and the feature file.

- Build: `dotnet build BookTranslator.slnx` — 0 warnings, 0 errors.
- Tests: `dotnet test BookTranslator.slnx` — 533 passed, 0 failed, 0 skipped.
- `.doc/rules-overview.md` regenerated: `StringTable.Salvage` ✅ (5 scenarios, 13 tests), counts of the touched rules
  updated, `Meta` scenarios green.

No logic error, leak or concurrency issue found. One Low finding in a test step (a silent-green path), the rest are
Nits.

**Verdict: ready to merge after F1 is fixed (one line) and the manual check (todo task 5) is done.** Task 5 is the
only proof that the real model's `[n~` / `[n>` answers are now salvaged; the tests prove it only against the fake LLM.

## 2. Spec compliance checklist

| Spec item | Status | Note |
|---|---|---|
| §2 `NumberedLines.cs`: `SalvagedLines`, `Salvage`, `Unclosed`, `Parse` unchanged | ✅ | `Parse` now uses the shared `SplitLines`; behaviour unchanged (S10). |
| §2 `StringTableSource.cs`: `Answer`, `Request(salvage)`, `AskBatchAsync`, `AskAloneAsync` | ✅ | |
| §2 doc comments of `TranslationSource.cs`, `RejectedAnswer.cs` | ✅ | Also `TranslationRun.cs` (`rejected` param), which §2 lists as "not touched": doc only, noted in todo task 3. |
| §2 `StringTable.feature`, `StringTableSteps.cs`, `rules-overview.md` | ✅ | |
| §2 `README.md`, `string-table.svg`, `plans-issues.md` | ✅ | README and SVG not looked at rendered (todo task 4). |
| §3.1 line count, `Line`/`Unclosed` order, number must be i, `TryParse` with `NumberStyles.None` | ✅ | `Unclosed` lookahead is `(?![0-9\]])`, spec says `(?![0-9])`: see F2. |
| §3.1 no gap → `null`; reason in line order joined by `; `; never throws | ✅ | |
| §3.2 `OnRejected` with `salvaged?.Reason ?? ex.Message`, then rethrow or return | ✅ | Guarded by `HandOver` (diagnostics F1), so a throwing hook undoes neither path. |
| §3.2 `EmptyResponseException`, cut-off not salvaged | ✅ | `Parse` throws `EmptyResponseException` before the `NumberedLinesException` catch. |
| §3.2 `AskBatchAsync`: broken ∪ mismatched in index order, reason joined | ✅ | |
| §3.2 `AskAloneAsync` `salvage: false`, `Lines[0]!` | ✅ | |
| §4 `[23 b` refused, no-prefix refused, wrong count refused | ✅ | Salvage examples rows 7–9. |
| §4 `[2` with nothing after counts as unclosed | ⚠️ | Built (the regex allows it), no example: F4. |
| §4 salvaged at a later attempt: rejected answers attempt 1 (refused) and 2 (salvaged) | ⚠️ | Retry count and notes pinned, the two rejected answers are not: F4. |
| §5 every Salvage example row, the three run examples | ✅ | |
| §5 BatchRetry, RejectedAnswer, Fallback, NumberedLines, ReviewSave examples | ✅ | |
| §5 rule wordings (Salvage new, BatchRetry and RejectedAnswer changed) | ✅ | Match the approved text. |
| §5 manual check | ❌ open | Todo task 5 (user). |

## 3. Findings

### F1 — Low — `the salvage reason is {}` passes silently when nothing was salvaged

`StringTableSteps.cs`, `ThenSalvageReason`:

```csharp
_salvaged?.Reason.Should().Be(reason.Value);
```

When `Salvage` returns `null`, the `?.` skips the whole assertion, so the step is green whatever reason the example
expects. Today the `the kept lines are` step in the same scenario catches it, because every salvage row keeps at least
one line. A future row where every line is broken (kept `(none)`, reason `"unclosed prefix in 1; …"`) would pass even
if `Salvage` returned `null`.

Fix: `(_salvaged?.Reason).Should().Be(reason.Value);` — then a `(null)` row asserts null and a non-null row fails on
null.

### F2 — Nit — `Unclosed` also excludes `]` after the number; spec §3.1 does not

The code has `^\s*\[([0-9]{1,9})(?![0-9\]])`, §3.1 has `(?![0-9])`. The code follows D1 ("not followed by a digit or
`]`"), and the `]` is unreachable in practice: a line starting `[n]` always matches `Line` first (`(.*)` matches the
empty rest). No behaviour difference. Recommendation: no code change; accept as built (or align the §3.1 regex text).

### F3 — Nit — Two doc comment lines exceed the line width

- `StringTableSource.cs`, the `BatchTranslator` summary: the second line runs to about 170 characters.
- `RejectedAnswer.cs`, the record summary: about 125 characters.

Recommendation: reflow both to the ~120 used elsewhere.

### F4 — Nit — Two §4 edge cases have no example

- `[2` with nothing after it (§4 "What counts as unclosed … or nothing"). After `SplitLines` the line is `[2`; it
  matches `Unclosed` and is salvaged. A row `"[1] a\n[2\n[3] c"` → `"1: a", "3: c"` / `"unclosed prefix in 2"` would
  pin it.
- Salvaged at a later attempt: the scenario "An answer salvaged on the second attempt ends the retries" checks the
  notes and the retry count, not the rejected answers. Adding
  `And the rejected answers are "0001_0001 attempt 1 of 3: missing 2", "0001_0001 attempt 2 of 3: unclosed prefix in 2"`
  pins D3 together with the retry loop.

Both values follow from the code as read; neither was run.

### Observations (no finding)

- `AskBatchAsync` now returns an empty reason when nothing is left to ask (before: `structural tokens differ`). The
  reason is only used when `alone.Count > 0`, so nothing visible changes.
- `mismatched.Contains(i)` is O(n²) over at most 40 lines: irrelevant.
- The salvaged path still counts `usage.Requests` once per batch request; the string asked alone adds its own. The run
  example "Only the line that lost its bracket is asked alone" pins `asked 2 times` and `0 retries`.

## 4. Recommended follow-ups

1. Fix F1 (one line in `StringTableSteps.cs`).
2. Optional: F3 reflow, F4 two examples.
3. Todo task 5: the RDR2 `german-translation` run with the new build (user).
4. Already parked, not part of this fix: the non-ASCII digit `FormatException` in `Parse` (`.doc/plans-issues.md`)
   and a prompt change against the `[n] ~z~` pattern break (issue file, "Not proven").

## 5. Diagrams (as built)

One batch attempt, as built. Matches spec §6; the only addition is that both `OnRejected` calls go through the guarded
`HandOver`.

```plantuml
@startuml
start
:ChatAsync(numbered lines);
if (NumberedLines.Parse) then (ok)
  :return Answer(lines, null);
  stop
else (NumberedLinesException)
  if (salvage?) then (batch)
    :Salvage(answer, count);
  else (single string)
    :salvaged = null;
  endif
  :HandOver → OnRejected(reason = salvage reason ?? refusal);
  note right: exceptions of the hook are swallowed
  if (salvaged?) then (yes)
    :return Answer(lines with gaps, reason);
    note right: no batch retry (D2)
    stop
  else (no)
    :rethrow;
    note right: RetryPolicy asks again,\nat most 3 attempts in all
    stop
  endif
endif
@enduml
```

`AskBatchAsync` after a successful attempt, as built:

```plantuml
@startuml
start
:answer = RetryPolicy(Request(salvage: true));
if (cut off?) then (yes)
  :ask all strings alone (reason: cut off);
  stop
endif
:mismatched = kept lines whose structural tokens differ;
:again = null lines ∪ mismatched (index order);
:translated[i] = line for every other i;
:reason = join("; ", salvage reason, "structural tokens differ" if any);
if (again empty?) then (yes)
  :no note;
else (no)
  :note "asking n string(s) one by one (reason)";
  :AskAloneAsync for each (salvage: false);
endif
stop
@enduml
```

The sequence diagram of spec §6 ("A batch with one unclosed prefix") matches the code without deviation.
