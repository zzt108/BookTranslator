# Test quality — Output file name limited by the full path length

Phase 5, 2026-12-06. Scope: the scenarios and step definitions in the working-tree diff against `feature/output-name`
(`795093f`): rule `Output.PathLength` in `tests/BookTranslator.Specs/Features/Output.feature` (6 scenarios, 8
examples), the new steps in `Steps/OutputSteps.cs`, `RunContext.Paths` made settable. Checklist: `process.md` §5 of
the `test-review` skill; only failing items are recorded. Build and test results: see `review.md` §1 (200 passed).

## 1. Summary

The pure scenarios (limit lookup, name in a folder) are solid: exact literal expectations, independent of the
production formula, covering the cap (50 → 150), the normal case (114 → 118) and the floor (210 → 30). The weak
spots are in the rebuild scenarios: one cannot fail when the rule breaks, and two use "at most" / "contains" where
the result is deterministic. No `[BUG]` or `[HIGH]` finding.

## 2. Findings per scenario

| # | Scenario | Item | Severity | Finding |
|---|---|---|---|---|
| T1 | A rebuild with the shorter name removes the old long files | 1 Can it fail? | `[MED]` | Green without the fix (also `review.md` F3). It never checks that the new name is shorter, so it tests `Output.Cleanup` again, under `Output.PathLength`. |
| T2 | A folder too long for any name still gets the files and a warning | 4 Exact assertions | `[LOW]` | `the output name has at most 30 characters`: the result is deterministic (`hu - alpha alpha alpha alpha`, 28 characters). |
| T3 | A folder too long for any name still gets the files and a warning | 4 Exact assertions | `[LOW]` | `a path warning is reported` checks only `Contain("too long")`; the length in the note (246) is not checked. |
| T4 | A rebuild in a long output folder stays within the path limit | 2 Independent oracle | `[LOW]` | The `Then` computes the temp path as `GetFullPath(markdown) + AtomicFile.TempExtension`, the same formula as `OutputBuilder.PathNoteFor`. A test and a production bug in that formula would agree. |
| T5 | the three rebuild scenarios (step `the project's output folder is {int} characters long`) | 6 Environment | `[LOW]` | The padding depends on the length of `%TEMP%`. A temp path over ~106 characters makes the 114 scenarios fail. The step fails loudly with a clear message, so it is not silent. |

Details and recommendations:

- **T1.** Add `And the output name has at most 118 characters` (or the exact expected name, as in T2). This makes the
  scenario red without the limit call, so it guards the reported case (old 149/150-character file in the OneDrive
  folder), not just the cleanup. Without such a line it is a near-duplicate of the `Output.Cleanup` scenarios.
- **T2.** Assert the exact name, e.g. `Then the output EPUB is named "hu - alpha alpha alpha alpha"` (the existing
  phrase). This catches a cut that is too eager or not at a whole word. "At most 30" is the rule's wording, but the
  rule is already covered by the outline row 210 → 30; this scenario can be exact. The floor itself is guarded by
  that outline row: with no floor, `MaxLengthFor` would return 22 and the row would be red.
- **T3.** Assert the number too: `Then a path warning of 246 characters is reported` (new phrase, or keep the
  current phrase and check `Contain("246")`). Cheap, and it pins the measured length that the user will read in the
  log.
- **T4.** Use a literal: count the expected length from the parts (`114 + 1 + 118 + ".md.tmp".Length`) as an exact
  `Then the full path of the temporary Markdown file is 240 characters`, or at least use `".tmp"` as a literal in
  the step instead of `AtomicFile.TempExtension`. The `Then` step is the only place that knows the temp name; if
  `AtomicFile` changes its naming (e.g. `.<guid>.tmp`), both would move together and stay green.
- **T5.** Acceptable. Optional: build the padding under a short root (e.g. the drive root of the temp folder) only if
  it starts failing on another machine. Not worth doing now.

## 3. Vocabulary

Twelve new step phrases, all justified in the task 2 done note of `todo.md`. Checked against the existing list in
`OutputSteps.cs`:

- `the output folder holds only the EPUB and Markdown just written` is close to the existing `the output folder holds
  exactly the files {}`. The new one is needed: the file names are computed, not literal. Fine.
- `the output name is built in that folder …` (two phrases) mirrors the existing pair `the output name is built for
  the language …` (literal title / "that translated title"). Consistent.
- `the output name has at most {int} characters`: if T2 becomes exact, the existing `the output EPUB is named {}`
  covers it and this phrase can go.
- Step logic: `the project's output folder is {int} characters long` computes padding and replaces `RunContext.Paths`.
  This is test setup, not production logic, and it self-checks (`Output.Length.Should().Be(length)`). Its ordering
  constraint is noted in `review.md` F4.

## 4. Silent-green risks

- **Edge whitespace / null:** text cells are quoted (`"hu"`, `"A hobbit"`, `"The Hobbit"`), no `(null)` needed.
  The long expected name in "A long title is cut…" is a quoted literal with single spaces. No risk found.
- **Culture:** no culture-dependent formatting; lengths are UTF-16 counts. No risk.
- **Numeric cells:** the outline uses `{int}` cells; a malformed cell fails the binding. No risk.
- **Pending steps:** `reqnroll.json` has `missingOrPendingStepsOutcome: Error`, so a typo in a new phrase fails the
  run.
- **Break check:** the task 2 done note records that two of the three rebuild scenarios were red with the limit call
  removed; T1 is the third.

## 5. Declarative steps

All scenarios read as behaviour ("the name limit for an output folder of 114 characters is looked up", "the output is
rebuilt"). The `Rule:` description and the scenarios agree: limit by folder, cut like the 150 case, floor 30, files
still written plus a warning. The three rebuild scenarios repeat the same five `Given` lines; a `Background` under the
`Rule:` would also run for the three pure scenarios that do not need them, so the repetition is acceptable.

Not covered (refers to `review.md`): the `Stem` guard for `maxLength < 30` (F2) and the App warning logs (F5).

## 6. Overview

`.doc/rules-overview.md` matches the diff: `Output.PathLength` with the approved description, ✅, 6 scenarios, 8
examples (outline of 3 + 5 scenarios); totals ✅ 38 · ◐ 1. `Output.FileName` unchanged (4 / 10).

## 7. Recommended Follow-ups

1. T1 — add the name-length (or exact name) assertion to the old-files scenario. `[MED]`
2. T2, T3 — exact name and the length in the warning for the 210-character scenario. `[LOW]`
3. T4 — literal `.tmp` (or an exact 240) in the temp-path assertion. `[LOW]`
4. `review.md` F2 — optional scenario for the `maxLength` guard. `[LOW]`
