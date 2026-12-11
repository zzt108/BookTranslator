# Test Quality — Translation check

Phase 5 test review of `feature/translation-check` (draft PR #19), 2026-12-11, against the checklist in the
`test-review` skill (`process.md` §5). Scope: `git diff main...HEAD -- tests .doc/rules-overview.md`, i.e. 30 new scenarios
(21 example rows under `StringTable.SuspectLines`) in `StringTable.feature`, the new steps in `StringTableSteps.cs` and
`RunSteps.cs`, and the `\u00A0` escape in `BookArgumentTransformations.cs`.

## 1. Summary & Verdict

The scenarios are exact (`Equal` on ordered lists, exact stored text, exact model-call counts), use quoted cells and
`(null)` / `(none)` throughout, and every refusal step fails on a null message, so a missing refusal goes red. The
riskiest one, "A semicolon inside a warning does not split it", can fail: a plain `; ` split would leave a part without
`line n: ` that `Parse` drops, so the stored warning would change.

**Verdict: good enough to merge.** No `[BUG]` or `[HIGH]`. One `[MED]` (an invisible no-break space in the feature file),
the rest `[LOW]`. The scenario gaps in `review.md` F5 still stand and are not repeated here.

| # | Severity | Finding |
|---|---|---|
| T1 | MED | The two no-break-space examples hold a literal U+00A0, invisible in the file; the `\u00A0` escape added for them is unused. |
| T2 | LOW | "An unreadable accepted lines file is not overwritten" does not check that the file is unchanged. |
| T3 | LOW | "An empty line is refused" saves a single space, not an empty text. |
| T4 | LOW | `StringTable.SuspectLines`: the "three or more words" bound of `repeated` has no example at exactly 3 words. |
| T5 | LOW | `StringTable.StoredCheck`: a missing batch (file gone) has no scenario; only a batch with a line missing does. |

## 2. Findings

**T1 [MED] Invisible no-break space (checklist 11, silent-green cells).** `StringTable.feature` line 716
(`"Ich habe es geschworen ..."`, source side) and line 737 (scenario "A no-break space does not part equal sentences",
second translation) contain a raw U+00A0. In an editor, line 737 reads exactly like the scenario above it, "Three lines
with one sentence are repeated" (line 733). If an editor, a formatter or a copy-paste turns the character into a plain
space, both examples still pass, but they no longer test D10, and nobody can see that it happened. The task added
`.Replace("\\u00A0", "\u00A0")` to `Unescape` for exactly this, but no cell uses it.
Suggested: write `\u00A0` in both cells (`"Ich habe es geschworen\u00A0..."`, `"Ich nem\u00A0kérdeztelek téged."`).

**T2 [LOW] Name vs assertion (checklist 3).** The title promises the file is not overwritten; the `Then` only checks the
refusal message `accepted.json cannot be read`. A version that refuses after writing would pass.
Suggested: add `And the accepted lines file holds "x"` as a `Then` (a new phrase, or rename the scenario to
"An unreadable accepted lines file refuses an acceptance").

**T3 [LOW] Name vs data (checklist 3).** "An empty line is refused" saves `" "`. It covers whitespace-only, which is the
stronger case, but the empty text `""` itself is not tried.
Suggested: turn it into a Scenario Outline with `""` and `" "`, which also takes in the line-break and XML refusals of
`review.md` F5.

**T4 [LOW] Missing boundary.** The rule says "three or more words and three or more lines". The negative rows use 2 lines
(4 words) and 1 word (3 lines); the positive rows use 4 words. A row with three lines of a 3-word sentence (suspect) and
one of a 2-word sentence (not suspect) would pin the word bound; the line bound is pinned already (2 vs 3).

**T5 [LOW] Gap against the rule text.** The `StoredCheck` description says "a batch that is missing or unreadable is
left out". "A batch with a line missing is left out" covers unreadable; a deleted chunk file is not tried.

## 3. Checklist per scenario (failures only)

| Scenario | Fails | Note |
|---|---|---|
| SuspectLines outline, row `"Ich habe es geschworen ..."` | 11 | T1 |
| A no-break space does not part equal sentences | 8, 11 | T1; reads as a duplicate of the scenario above it |
| An unreadable accepted lines file is not overwritten | 3 | T2 |
| An empty line is refused | 3 | T3 |

All other scenarios pass items 1–12. Items 5 and 6 hold for the whole diff: every scenario works in its own `TempFolder`
(`context.Paths`), the clock is `SkippingTimeProvider`, and no step reads the culture, the registry or the current
directory.

## 4. Vocabulary

New phrases, each named in its `todo.md` task (1, 5, 6, 14, 18, 19; task 5's done note gives the reason for the one
not planned, `the check is refused with {}`):

- `the translations {} of the string table texts {} are checked`, `the suspect lines are {}`
- `the stored translation is checked`, `the check is refused with {}`, `batch {int} has the stored warning {}`
- `the open lines are translated again`
- `suspect line {int} of batch {int} is accepted`, `the acceptance of line {int} of batch {int} is taken back`,
  `the accepted lines file holds {}`, `the acceptance is refused with {}`
- `line {int} of batch {int} is saved as {}`, `the line is refused with {}`

Reused: `the model was asked {int} times`, `batch {int} is stored as {}`, `batch {int} is edited to {}`,
`batch {int} has the warning {}`, `the notes are {}`, `the run counts {int} retries`, `a chunk holds at most {int} word`.

Steps stay thin adapters. Two of them format the result for comparison: `WhenSuspectsChecked` writes
`line <n>: <reason>`, `WhenStoredChecked` adds `, accepted` / `, translation failed`. That is presentation only, not a
second implementation of the check, so it passes item 10.

## 5. Silent-green risks

- **Edge whitespace:** quoted cells throughout; `" Ich bin gleich zurück. "` keeps its edge spaces and
  `"Ich gehe  jetzt los."` its double space. Only the no-break space is at risk (T1).
- **Null vs empty:** `(null)` for warnings, `(none)` for an empty suspect list.
- **Culture:** not involved; word counts and line numbers use the invariant culture in production.
- **Refusals:** `_checkRefusal`, `_acceptRefusal` and `_lineRefusal` start null and `Should().Contain` fails on null, so a
  step that is not refused goes red.

## 6. Declarative steps

The scenarios read as behaviour: "the stored translation is checked", "the open lines are translated again", "suspect
line 1 of batch 1 is accepted". `Given` after `When` (for example "When the book is translated / Given batch 1 is stored
as …") is used to set up stored state after a run; it is the existing style of the file, not a script of calls. Each
`Rule:` description agrees with its scenarios; T5 is the one clause without one.

## 7. Rules overview

`.doc/rules-overview.md` matches the diff: six new rules, all ✅, scenarios/examples `SuspectRetry` 4/4,
`StoredCheck` 5/5, `Repair` 7/7, `SuspectLines` 5/21, `Accepted` 6/6, `LineEdit` 4/4; the total goes from ✅ 84 to ✅ 90.
The `Meta` scenarios are green (`review.md` §1: 581 passed).

## 8. Recommended Follow-ups

1. T1: switch both cells to `\u00A0` (one-line change each, no new step).
2. T2, T3, T4, T5 together with `review.md` F5 as one test task in `todo.md`, if accepted.
