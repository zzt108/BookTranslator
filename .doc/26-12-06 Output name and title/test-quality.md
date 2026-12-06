# Test quality — Output file name with the language and the translated title

Phase 5, 2026-12-06. Branch `feature/output-name` (`999f53f`) against `main`. Scope: the scenarios added under
`Output.FileName`, `Output.Metadata`, `Output.Cleanup` (`Output.feature`), `Translation.TitleLanguage`,
`Translation.Title` (`Translation.feature`), and the step code in `OutputSteps`, `RunSteps`, `RunContext`,
`SourceBookSteps`, `TitleSteps`. Checklist: `process.md` §5 of the `test-review` skill; only failing items are
recorded. Findings from `review.md` are referred to, not repeated.

## 1. Summary

The scenarios are readable, use a per-scenario temporary folder, quote edge whitespace, write `(null)` for null and
assert exact values almost everywhere. No `[BUG]` or `[HIGH]` finding: every scenario can go red. The gaps are
**discriminating examples**. Several rules have an implementation that is plainly wrong in one direction and still
passes every example (only `To` compared, a fixed 30-character limit, a split PDF author, a case-only file-name
change). Those are the `[MED]` findings below.

| Severity | Count |
|---|---|
| [BUG] | 0 |
| [HIGH] | 0 |
| [MED] | 5 |
| [LOW] | 9 |

## 2. Findings per rule

### Output.FileName

- **T1 [MED] — item 4 (exact assertions).** "A title that is still too long is cut at a whole word" asserts
  `Length <= 150`, `EndWith("alpha")` and no `(`. Production is deterministic: 40 × `alpha` cut to 145 characters
  gives `"hu - "` + 24 × `alpha` (148 characters). An implementation that cuts far too much (to `hu - alpha`) still
  passes. The step `ends with a whole word of the title` also carries the check's logic in the step code (item 10).
  Recommended: `Then the output name is "hu - alpha alpha … alpha"` (exact, reusing the existing `the output name is`
  phrase), or a `consists of {} and the first {int} words of the translated title` assertion.
- **T2 [LOW] — gap.** No example for a whitespace-only translated title (`"   "` → counts as none, spec §3), for
  runs of whitespace inside a title (collapsed to one space), or for an original that is empty after cleaning
  (→ `fallbackTitle`). Each is a line in the existing Outline (the fallback one needs a step with the fallback, or
  goes through `Output.Metadata`, see F1 in `review.md`).

### Output.Metadata

- **T3 [MED] — item 1 (can it fail?).** "The author of a PDF source is listed" uses `"Ursula K. Le Guin"`, which has no
  `,` or `;`. The spec's decision "one author, not split on `;` or `,`" is not tested: a reader that splits stays
  green. Recommended: use `"Le Guin, Ursula K."` (or add an example with it) and expect exactly one `dc:creator`.
- **T4 [LOW] — gap.** Escaping is not covered: a title or author with `&` or `<`, and a translated title with `:`
  or `?` that the file name drops but `dc:title` keeps (spec §4, "Titles with `:` `?` `/`"). One scenario covers both
  the escaping and the "removed from the file name only" edge case.
- **T5 [LOW] — gap.** The EPUB `nav` title (spec §3: "the same title goes into ... the EPUB's `nav`") is not
  asserted; only `dc:title` and the Markdown heading are. Blank or padded `dc:creator` entries in the source
  (trimmed, skipped) are not covered either.

### Output.Cleanup

- **T6 [MED] — gap on a deliberate decision.** The done note of task 5 says paths are compared ignoring case "so a
  title that only changes case must not delete the file just written". On Windows the rebuilt file
  `hu - A Hobbit.epub` replaces `hu - A hobbit.epub` in place, and the directory listing may still return the old
  spelling; a case-sensitive comparison would then delete the new output. No scenario pins it. Recommended: output
  folder holds `"hu - A hobbit (The Hobbit).epub"`, the translated title becomes `"A Hobbit"`, rebuild → exactly the
  two new files, nothing reported as not deleted. Extensions in upper case (`.EPUB`) can be an extra row.
- **T7 [LOW] — item 6 (environment).** "A file open in another program" relies on Windows: `FileShare.None` blocks
  `File.Delete` only there. The app is Windows-only and the suite runs on Windows, so this is acceptable; a comment
  on the step (or a platform tag) would keep a future Linux CI run from failing for an obscure reason.

### Translation.TitleLanguage

- **T8 [MED] — item 1 (can it fail?).** The Outline changes only `To` (`"English"` → `"German"`) and the restore
  scenario also changes only `To`. An implementation of `WithLanguages` that compares only the target language
  passes everything, while the rule says "changing the source or target language". Recommended: an Outline row
  `| "German" | "Hungarian" | (null) |`.

### Translation.Title

- **T9 [MED] — item 1 (can it fail?).** The length Outline uses the source `"Dune"` (limit `max(12, 30) = 30`).
  Every row tests the 30-character floor; nothing tests the `3 ×` factor. A fixed limit of 30 passes all rows. Note
  that `"The Hobbit"` (10 characters) would also give 30. Recommended: two rows with a source title of 20 characters
  (limit 60): an answer of 60 accepted, 61 dropped.
- **T10 [LOW] — item 12 (declarative), vocabulary.** The title scenarios use `the first model response is ...` for
  the title answer. That is a valid reuse (done note, task 6), but the scenario then reads correctly only for a
  reader who knows the title request comes first. A phrase such as `the model translates the title as {}` (same
  step code) would state the behaviour. Optional.
- **T11 [LOW] — item 7 (change detector).** "A failed title request does not fail the run" enqueues exactly 3
  failures, the current `RetryPolicy.Attempts`. If the attempt count changes, the scenario fails for a reason
  unrelated to the rule. Recommended: a step that fails the title request on every attempt (e.g. `the title request
  fails with {}`, or "the first {int} model requests" fed from `RetryPolicy.Attempts` in the step).
- **T12 [LOW] — gap.** Not covered: a resumed full run (chunk 1 already translated, title blank) asks before the
  first chunk it actually translates; a whitespace-only `TranslatedTitle` counts as none; the request carries the
  book title and the project's languages (no scenario looks at the request sent). Re-translation and the saved title
  of the same job are `review.md` F2 and F3; the empty source title is F1.
- **T13 [LOW] — cosmetic.** The length Outline's table columns are not aligned (the answer cells are wider than the
  header). Readability only.

### Shared step code

- **T14 [LOW] — vocabulary.** Two near-synonyms now exist: `the output name is {}` (`OutputSteps`, the result of
  `OutputName.Stem`) and `the output file name is {}` (`RunSteps`, the stem of the written EPUB). They assert
  different things; a reader cannot tell from the phrase. Recommended: rename the second to `the output EPUB is named
  {}` or document the difference in the step's summary. `RunContext`'s default `TranslatedTitle = "Könyv"` keeps the
  existing `Run` scenarios free of the title request; this is documented there and accepted.

## 3. Vocabulary, silent-green risks, declarative steps

- **Vocabulary:** every new phrase is justified in a done note (tasks 1, 3, 4, 6). Open points: T10, T14, and the
  assertion logic in the step of T1.
- **Silent-green cells:** edge whitespace is quoted (`"  dune "`, `" english "`), null is `(null)`, no culture- or
  number-format-dependent cells. The quote Outline uses `""A hobbit""`, whose outer pair is the cell quoting; it
  parses as intended (the scenario is green and would be red without unquoting). `“…”` and `»…«`, also supported by
  `TitleAnswer`, have no row (part of T12-level gaps; low risk).
- **Declarative steps:** the scenarios read as behaviour. Exception: T10. Rule descriptions and scenarios agree,
  except that `Translation.Title` promises "Re-translations ... leave the title alone" without a scenario
  (`review.md` F2); until then the rule could carry `@partial` with a `Gaps:` line.

## 4. Rules overview

`.doc/rules-overview.md` matches the diff: the five new rules are listed as ✅ with their feature files (scenarios /
examples: `Output.FileName` 3/7, `Output.Metadata` 5/5, `Output.Cleanup` 3/3, `Translation.TitleLanguage` 2/3,
`Translation.Title` 8/12), the totals went from ✅ 32 to ✅ 37, and the `Meta` scenarios are green in the full run
(172 passed).

## 5. Recommended follow-ups

1. T8, T9, T3: one Outline row each (cheap, closes the "passes while wrong" cases).
2. T6: the case-only rename scenario.
3. T1: exact expected name for the cut.
4. T11: decouple the failed-title scenario from `RetryPolicy.Attempts`.
5. Optional: T2, T4, T5, T12 gap rows; T10, T14 wording; T7 comment; T13 alignment.

---

# Test quality, round 2 — follow-up tasks 11–23

Phase 5, 2026-12-06. Branch `feature/output-name`: tasks 11–23 are uncommitted working-tree changes on top of
`999f53f`. Scope: the scenarios added or changed by tasks 11–20 in `Output.feature` and `Translation.feature`, and
the step code changed in `OutputSteps`, `RunSteps`, `RunContext`, `TitleSteps` (`git diff` of `tests/` against
`HEAD`). Checklist: `process.md` §5 of the `test-review` skill; only failing items are recorded. Round 1 findings
(T1–T14) and `review.md` findings are referred to, not repeated.

## R2.1 Summary

Every round 1 finding is closed as described in `todo.md` tasks 11–19, and the mutation checks recorded there
(tasks 14, 15, 17, 18, 19, 20) show that the new examples can go red. T6 is the known exception (`review.md` R4).
No `[BUG]`, `[HIGH]` or `[MED]` finding. What is left are small gaps and two step-code robustness points.

| Severity | Count |
|---|---|
| [BUG] | 0 |
| [HIGH] | 0 |
| [MED] | 0 |
| [LOW] | 5 |

## R2.2 Findings per rule

### Output.Metadata

- **U1 [LOW] — item 1 (can it fail?), discriminating example.** "A source EPUB with a blank title falls back to the
  file name" uses `""`, so the source holds `<dc:title></dc:title>`. The fix in `BookReader.ReadEpub` trims first and
  then checks for empty; dropping the `.Trim()` keeps this scenario green, because `""` is empty either way. A title
  of `"   "` would pin the trim as well. Recommended: make it an Outline with the rows `""` and `"   "`.

### Output.FileName and Output.Metadata

- **U2 [LOW] — item 12 (description and scenarios agree).** Two new scenarios pin a fallback that neither rule
  description mentions: "An original title that is empty after cleaning gives the source file name"
  (`Output.FileName`) and "A source EPUB with a blank title falls back to the file name" (`Output.Metadata`). The
  descriptions say only "<original title>" and "the original title when there is none". The user owns the wording,
  so this is a proposal only:
  - `Output.FileName`: append "An original title that is empty after cleaning is replaced by the source file's name."
  - `Output.Metadata`: "... or the original title when there is none (the source file's name when the source has no
    title) ...".

  Alternative: leave the descriptions and treat the fallback as a detail of the examples.

### Translation.Title

- **U3 [LOW] — item 4 (exact assertions), gap against the rule text.** "A retry of the title request is counted in
  the run" asserts `RunResult.Retries` only. Since task 22 the spec says the title's retries are counted "in
  `RunResult.Retries` and the manifest"; the manifest count has no step. The production code uses one counter for
  both today, so the risk is low. Recommended (optional): a phrase such as `the run manifest counts {int}
  retry/retries`, or leave it and accept that the manifest is covered through the shared counter.
- **U4 [LOW] — item 10 (vocabulary), order dependence.** `the model translates the title as {}` enqueues the next
  answer of the fake model; it does not check that the request it answers is the title request. The step summary
  says so. The scenarios are correct today because the title is always the first request, but
  "A retry of the title request is counted in the run" depends on the order of two `Given` steps (`fails once`, then
  `translates the title as`), and a future scenario that queues a chunk answer first would hand the title answer to
  the wrong request without any error message. Recommended (optional): let the fake answer the title request by
  content (for example, a behaviour that applies only when the last message carries the book title), or keep the
  current form and accept the documented order. `review.md` R2 (the loose `the title request asks for {} in {}`
  check) is the same area and stays as it was decided.

## R2.3 Shared step code

- **U5 [LOW] — failure message.** `the output EPUB is named {}` reads `context.LastOutput!.Epub`. When nothing was
  written (a failed run, a trial, or a scenario that uses the phrase before `the book is translated` or
  `the output is rebuilt`), the step throws a `NullReferenceException` instead of an assertion that says no output
  was written. The scenario still goes red, so this is about diagnosis only. Recommended:
  `context.LastOutput.Should().NotBeNull()` before reading the name.

## R2.4 Vocabulary, silent-green risks, declarative steps

- **Vocabulary:** every new phrase has a reason in a done note (tasks 11, 15, 18, 19, 20). The phrase pair
  `the first model response is {}` / `the model translates the title as {}` shares one method, documented in its
  summary (U4). `the title request fails once with {}` goes beyond the task 20 text; its reason is in the done note.
  The deleted step `the output name has at most … ends with a whole word` removes the assertion logic flagged in T1.
  Remaining step logic: `the title request asks for {} in {}` normalises line endings and joins the messages
  (`review.md` R2).
- **Silent-green cells:** edge and inner whitespace are quoted (`"   "`, `"A   hobbit"`, `"  Neil Gaiman  "`), empty
  is `""`, null is `(null)`; no culture- or number-dependent cells. The length Outline's 60- and 61-character cells
  are long, but the columns are aligned and the row pairs differ by exactly one character.
- **Declarative steps:** the scenarios read as behaviour; the new title phrases (`the model translates the title as`,
  `the title request fails with`) replaced the request-order phrases flagged in T10 and T11. The `Translation.Title`
  description and its scenarios agree, including the new sentence on retries. The exceptions are U2.

## R2.5 Rules overview

`.doc/rules-overview.md` matches the diff. Scenario and example counts against the feature files:
`Output.FileName` 4 / 10 (Outline 7 rows + 3 scenarios), `Output.Metadata` 8 / 8, `Output.Cleanup` 5 / 5,
`Translation.TitleLanguage` 2 / 4 (Outline 3 rows + 1 scenario), `Translation.Title` 14 / 22. The
`Translation.Title` row carries the new description sentence. The `Meta` scenarios are green in the full run
(191 passed, `review.md` round 3).

## R2.6 Recommended follow-ups

All optional, none blocks the merge:

1. U1: add a `"   "` row to the blank-title scenario.
2. U5: assert `LastOutput` is not null in `the output EPUB is named {}`.
3. U2: decide on the two description additions (user's wording).
4. U3, U4: manifest retry step; fake model answering the title by content.
