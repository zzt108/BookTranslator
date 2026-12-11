# Small fixes — test review (Phase 5)

Scope: every scenario and step definition in `git diff main...HEAD` on `bug/small-fixes` (PR #20), checked with the
test quality checklist of the `test-review` skill (`process.md` §5). Only failing items are recorded. Findings that
are already in `review.md` are referred to, not repeated.

## 1. Summary & verdict

The new and changed scenarios can fail, use independent oracles and assert exact values. The non-ASCII digits are in
the feature file as real characters (checked byte by byte: `EF BC 91`, `D9 A1`, `EF BC 92`), not as `\u` text.
`.doc/rules-overview.md` matches the diff.

No `[BUG]` or `[HIGH]` finding. Three `[MED]` gaps on `StringTable.BentPrefix` (each one is a plausible wrong
implementation that would stay green), three `[LOW]` items.

**Verdict: good enough to merge. T1–T3 are worth a small loop (Phase 2 → 3, one task, only scenario rows).**

## 2. Findings

### T1 — [MED] — checklist 1 (can it fail): no example with leading whitespace before a bent prefix

`CloseBentPrefixes` takes the position of the bent character from the regex group (`bent.Groups[2].Index`), because
`Bent()` allows `^\s*`. Every row of "A bent bracket is closed only when it is proven" starts at column 0, so an
implementation that computes the position as `1 + digits.Length` would pass all nine rows and corrupt an indented
answer line (`  [2> b` → `  []> b`).
**Proposal:** one row `"[1] a\n  [2> b"` → `"[1] a\n  [2] b"`, closed `1`.

### T2 — [MED] — checklist 1: a used answer is the only one that writes the note

Spec Q2 and §3: the note `closed n broken prefixes` is written only when the answer is used (parsed or salvaged). No
scenario has a closed prefix in an answer that is then refused and asked again, so writing the note before `Parse`
(on every attempt) would stay green.
**Proposal:** a string asked alone, so `Salvage` is not used: texts "Alpha"; the model answers 3 times `"[1> "`. The
prefix is closed, then `Parse` refuses `empty text for 1` on every attempt → asked 3 times, batch 1 stored as
`"[1] Alpha"`, and no note contains `closed`. The exact expected notes are taken from the run in Phase 3.

### T3 — [MED] — checklist 12 (rule and scenarios agree): two sentences of the rule have no scenario under it

Same gap as `review.md` L2. The rule `StringTable.BentPrefix` says an edit on the Review tab and a stored batch are
never repaired. The edit case is proven by "An edit that loses the bracket of a prefix is refused" under
`StringTable.ReviewSave` (`StringTable.feature:599`), which still uses `[2~y` and so already pins it; the stored batch
case has no scenario anywhere. Because the status is derived from the scenarios under the rule, ✅ overstates the
coverage of these two sentences.
**Proposal (pick one, the user decides):** add a stored chunk scenario under `StringTable.BentPrefix` (a chunk file
with `[2~y` is skipped as edited outside the app), or mark the rule `@partial` with
`Gaps: a stored batch is never repaired (structural: one caller)`.

### T4 — [LOW] — checklist 1: the Salvage row with `[２]` cannot catch F2

The done note of task 1 says so: `Salvage` already read numbers with `TryParse`, so the row was green before the fix.
It is a valid guard for `Salvage` (keep it), but F2 itself is proven only by the two `NumberedLines` rows. No change
needed; recorded so the row is not mistaken for the F2 regression test.

### T5 — [LOW] — checklist 8 (near-duplicates): two of the three new `Projects.Storage` outlines differ only in data

"An empty file is refused" and "A book that cannot be read is refused" have the same `When` step and the same three
`Then` steps; only the content and the message differ. They could be one outline with columns `file | content |
message`. Kept apart they read well as two behaviours, so this is optional. "A book without text is refused" needs
its own step and stays separate.

### T6 — [LOW] — checklist 4 / test data

`review.md` N1 (`the project <slug> records the content <x>` always hashes an EPUB) and N2 (PDF test books are not
known to be byte-stable) apply here too. Neither can make a test silently green today: N1 would fail loudly on a PDF.

## 3. Vocabulary

Three new step phrases, each with a reason:

| Step | Reason given | OK |
|---|---|---|
| `When the book <file> without text is uploaded` | task 3 done note: no existing step can build a valid zip | ✅ |
| `When the bent prefixes of <response> are closed for <count> lines` | task 4: no existing step reaches the function | ✅ |
| `Then the closed answer is <text> with <closed> closed` | task 4: same | ✅ |

The step bodies call production code and assert; the EPUB and PDF builders in `ProjectSteps.cs` are test data, not
logic under test. The changed upload steps keep their phrases (the 40 upload lines of `Projects.feature` are
untouched).

## 4. Silent-green risks

- **Edge whitespace:** see T1. The empty upload is an explicit `""`; `[2> ` with no text is not in the pure table
  (spec §4 names it), but `empty text for n` is covered by `Parse` rows.
- **Null:** not applicable to the new steps; `batch 1 has the warning (null)` is written as `(null)`.
- **Culture:** the digit rows are culture-free (`NumberStyles.None`, invariant culture in `Salvage`; regex `[0-9]`).
- **Thinking block:** `CloseBentPrefixes` returns the lines without the thinking block when it closes something;
  no row has one. The outcome is the same because `Parse`/`Salvage` strip it anyway, so this is not a finding.
- **Gherkin escapes:** `[2\| b` in a table cell is unescaped by Gherkin to `[2| b`; the row would fail if it were not.

## 5. Declarative steps

The translation scenarios read as behaviour ("A closed prefix keeps the line", "A refused answer is handed over as it
came"). The pure-function outline reads as a call, the same style the existing `Parse` and `Salvage` outlines use;
accepted.

## 6. Rules overview

`.doc/rules-overview.md` matches the diff: 91 ✅ · 1 ◐;
`Projects.Storage` 11 scenarios / 16 examples (8/9 + three outlines with 3 + 2 + 2 rows);
`StringTable.NumberedLines` 3 / 19 (+2 rows); `StringTable.Salvage` 5 / 15 (+1 row);
`StringTable.BentPrefix` new, 6 / 14 (one outline of 9 rows + 5 scenarios). Rule wordings equal the approved texts of
`spec.md` §5.

## 7. Proposed follow-ups

1. T1: add the indented row (one line in the feature file).
2. T2: add the "refused answer writes no note" scenario.
3. T3: the user picks: a stored batch scenario, or `@partial` with a `Gaps:` line.
4. T5: optional merge of two outlines.
