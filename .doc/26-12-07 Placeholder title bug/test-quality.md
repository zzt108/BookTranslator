# Test quality — Placeholder and catalogue titles in the source metadata

Phase 5, 2026-12-07. Branch `bug/placeholder-title` against `main` (working tree). Scope: the scenarios and steps in
the diff — `Reading.SourceTitle` (2 outlines, 21 examples), the two new `Translation.Title` scenarios, and the step
changes in `ReadingSteps.cs` and `SourceBookSteps.cs`. Checklist: `process.md` §5 of the `test-review` skill; only
failing items are recorded.

## 1. Summary

The tests are in good shape: exact string assertions, literal oracles, one outline per format, unique temp folders
through `RunContext` / `TempFolder`, and every example row added in tasks 1–8 was seen red against a mutant before it
was trusted. One real gap (T1, the re-check of F1 has an untested branch, confirmed with a surviving mutant), and a
few Low / nit items. No `[BUG]` or `[HIGH]`.

## 2. Findings

### T1 — [MED] — The file-name cut in the re-check is not covered (item 1: can it fail?)

`SourceTitle.Resolve`, after the catalogue cut, falls back to `FirstPart(fileName)` when the result is a placeholder.
The only example for this branch is `"Untitled -- Stanislaw Grof"` / `"Grof.pdf"`, whose file name has no ` -- `.
Mutant checked on 2026-12-07: `first = FirstPart(fileName)` replaced by `first = fileName` → all 33 `Reading` tests
still green (code restored afterwards).

Fix: one PDF row, `"Untitled -- Stanislaw Grof"` / `"The Holotropic Mind -- Stanislaw Grof.pdf"` →
`"The Holotropic Mind"`; add it to the spec §5 table.

### T2 — [LOW] — The title note is checked only for its fixed part (item 4: exact assertions)

`A book without a usable title gets no title request` asserts `the title note contains "no usable title"`. Spec §3
puts the book title into the note (`the source says "Untitled"`); a note that dropped or mangled the title would stay
green. Fix: a second line `And the title note contains "the source says \"Untitled\""` — or, if the escaping is
awkward in the `TextArg` cell, `And the title note contains "Untitled"`. Existing phrase, no new step.

### T3 — [LOW] — The PDF step can silently change the file name the scenario set (item 12: declarative)

Same as `review.md` F4, seen from the test side: `Given the source file is named "Grof.epub"` followed by
`a source PDF titled …` writes `book.pdf`, and a title example would then expect `Grof` and get `book`, with a
confusing failure. Today no scenario does this. Fix (optional): throw in `GivenSourcePdf` when the name was set
explicitly and does not end in `.pdf`, instead of overriding it.

### T4 — [LOW] — `GivenSourceFileName` accepts `(null)` and fails late (item 10: vocabulary / step logic)

`name.Value!` suppresses the null warning; `Given the source file is named (null)` would set a null `SourceFile`
and fail later with a `NullReferenceException` in an unrelated step. Fix: `name.Value ?? throw new
ArgumentException(...)` with a clear message. Nit-level; no scenario uses it.

### T5 — Nit — Example rows added in tasks 6–8 are not column-aligned (readability)

The rows appended to both outlines in `Reading.feature` do not line up with the header. Harmless for Gherkin, but the
table is the rule's documentation. Fix: realign the two `Examples:` tables.

## 3. Vocabulary

New phrases, all with a reason in `spec.md` §5 (the file name is rule input; the rule is about reading, so it is
checked at `BookReader`, not through a run):

- `Given the source file is named {}`
- `When the source book is read`
- `Then the book title is {}`

The two `Translation.Title` scenarios use existing phrases only. Steps hold no logic beyond setup, a call to
`BookReader.Read`, and an assertion (T3 is the one exception, inherited from the PDF step).

## 4. Silent-green risks

- **Edge whitespace:** `" untitled "` is quoted, so Gherkin trimming cannot hide it. Note: it is also a placeholder,
  and `IsPlaceholder` trims by itself, and `FirstPart` trims every part, so the `Trim()` in `Resolve` step 1 has no
  observable effect. Not a test finding; there is nothing to pin.
- **Inner whitespace:** `"The   Hobbit"` is quoted; the collapse mutant was seen red (task 7). A newline or tab is not
  in the examples; `\s+` covers them by construction, accepted.
- **Null:** `(null)` is used for the PDF title and the author; the EPUB step has no null title row (the EPUB writer
  always writes a `dc:title` element), the empty-string row covers the same branch.
- **Culture:** the regex is `CultureInvariant`; no row depends on the machine culture. A Turkish-`İ` row is not
  needed for the current list.
- **File system:** `" -- .pdf"` (leading space) is accepted by Windows, the row is green; no other environment
  dependence.

## 5. Declarative steps and rule agreement

The outlines read as behaviour (metadata + file name → book title). The `Reading.SourceTitle` description matches
its examples, except that the re-check of task 6 (a placeholder left after the cut gives the file name) is not stated
in the description. Proposed wording change, for the user to decide: append *"; a placeholder left after the cut
also gives the file name"* to the last clause. Not applied.

`Translation.Title`: the extended description and the two new scenarios agree.

## 6. Rules overview

`.doc/rules-overview.md` matches the diff: `Reading.SourceTitle` ✅ 2 scenarios / 21 examples (12 EPUB + 9 PDF),
`Translation.Title` ✅ 16 / 24 (was 14 / 22, +2 scenarios) with the new description. `Meta` green in the last full run
(241/241).

## 7. Recommended follow-ups

1. T1: one example row (+ spec §5 table). Recommended.
2. T2: one extra `Then` line. Recommended.
3. T5: realign the tables. Cheap, do together with T1.
4. T3, T4: optional.
5. §5 wording change: the user's call.
