# Test quality — PDF footnotes and layout model (Phase 5)

Reviewed 2026-12-18 on the diff against `main`: `Reading.feature` (new rules `Reading.PdfFootnotes`,
`Reading.PdfFootnoteMarks`, `Reading.PdfChapters`; changed `PdfParagraphs`, `PdfRunningHeaders`, `PdfHeadings`,
`PdfPageJoin`, `Toc`), `Steps/PdfSteps.cs`, `Steps/ReadingSteps.cs`, and the seven `Units/Pdf*Tests.cs` files
(63 test methods). Checklist from `test-review` `process.md` §5; only failures are recorded. `review.md` is not
repeated.

## Summary & verdict

**The suite is good; one scenario is silent green and one block of production code is not run by any test.**
1182 tests green. The new scenarios read as behaviour, use only the agreed step phrases, quote their cells, and the
unit tests assert exact values. `PdfScaleInvarianceTests` (the same page at 9, 12, 16 pt) is the strongest part: it
guards the "no fixed points" principle that the code comment and the spec promise.

Findings: 1 `[HIGH]`, 2 `[MED]`, 3 `[LOW]`. The `[HIGH]` and one `[MED]` come out of the coverage numbers (§Coverage).

## Checklist findings

**Q1 `[HIGH]` — checklist 1 (can it fail?) — `Two tight note lines read as one line are told apart by their baselines`
(`Reading.feature`, rule `Reading.PdfFootnotes`).** The scenario is meant to guard `PdfLayoutReader.ToLines`, which splits
a layout-analysis line whose words stand on two baselines (the Turning Point p40 case). Its comment says the analysis
merges the two lines; but PdfPig reads the generated PDF correctly, so the merged line never appears and the split
code never runs (coverage: `PdfLayoutReader.cs:95` is not executed, see Coverage). Delete `ToLines` and the scenario
stays green. The same scenario is therefore green for any note-block code, not for the split. Proposal in Coverage C1.

**Q2 `[MED]` — checklist 1/12 — no scenario or unit test with a real Chinese PDF geometry.** The spec (§4, "Chinese
PDFs") says the size, zone and footnote rules are script-neutral and the indent rule uses body-size units. The only
Chinese PDF scenario is the old string-level one (`A short Chinese line that ends a sentence ends the paragraph`), which
runs with geometry off. Nothing runs the new rules on Chinese text, so "script-neutral" is a claim, not a check.
Proposal: one geometry scenario with Chinese lines under `Reading.PdfFootnotes` (a `*` or number note below a gap, a
sentence over a page end), as a Phase 2 task, or accept with the reason that no Chinese book has been tried (as the
user guide says).

**Q3 `[LOW]` — checklist 3 (name matches assertion).** `A note without a mark leaves the text` asserts the note is
written at the end as `[^1] A note.`, with no mark in the body. The title says only half of it. Proposal: rename to
`A note without a mark is written at the chapter end, unlinked` (the IDs stay; scenario titles may change).

**Q4 `[LOW]` — checklist 7/9 — the real-book thresholds have no regression fixture.** Hiob 57 of 143 linked and
Turning Point 40 of 41 are verified by the manual check only; the numbers live in `manual-check.md`. A later threshold
change can lower them without a red test. Accepted by design (the real PDFs are copyrighted and 43 MB); the
proposal is to keep the two numbers in `manual-check.md` and re-run it after any change to the constants.

## Vocabulary, silent-green risks, declarative steps

- **Vocabulary:** the new phrases are `Given a source PDF with the lines:` (T2), `Then the read note is {}` and `Then
  the book has no read note` (T15). Each has its reason in `todo.md`; no other new phrase. ✅
- **Cells:** text cells are quoted; `gap`, `size`, `x` columns are numbers; the negative `gap` (-5.6) is explained by
  the comment above its scenario. `(null)` is not needed. ✅
- **Silent green:** edge whitespace is covered by quoted cells. Culture: PDF reading is culture-neutral in the new
  code (`CultureInvariant` regexes, no `ToString` of numbers). ✅ Q1 above is the one silent-green scenario.
- **Declarative steps:** all new scenarios are `Given lines / When read / Then paragraphs`; the step definition
  writes a real PDF (`PdfDocumentBuilder`) and calls the reader only. ✅
- **Near-duplicates (item 8):** none worth merging; the examples differ in the geometry that the rule is about.
- **Shared paths (item 5):** `PdfSteps` writes into the scenario's own `context.Paths.SourceFolder`; no shared global
  path. ✅
- **Rules overview:** `.doc/rules-overview.md` was regenerated in this diff (9 insertions, 6 deletions) and the `Meta`
  scenarios are green, so it matches the feature files. ✅ No rule is `@partial`, `@defect` or `@deprecated`.

## Coverage

Command (green run, 1182 tests):

```powershell
dotnet test BookTranslator.slnx --collect "Code Coverage;Format=cobertura" --results-directory <scratchpad>\cov
pwsh -File <skill>\templates\coverage\Get-CoverageSummary.ps1 -Path <scratchpad>\cov -Base main
```

Totals (first measurement of this feature, no earlier baseline): `BookTranslator.Core` lines 91.4 % (4864/5322),
branches 85.4 % (2995/3507). `BookTranslator.App` has no coverage data (no test project references it).
All new PDF classes are at 95.8–100 % lines; the branch rate is lowest in `PdfBodyHeadings` (83.3 %), `PdfLineRows`
(85.7 %), `PdfLayoutReader` (85.8 %) and `NoteCollector` (81.6 %).

Risks (uncovered ranges and branches of the changed files):

| Id | Location | What the code does | Risk if it is wrong | Severity | Proposal |
|---|---|---|---|---|---|
| C1 | `PdfLayoutReader.cs:93-103` (`ToLines`, the `rows.Count > 1` path; line 95 not run, branches 108–148 half covered) | Splits one analysed line whose words sit on two baselines into two lines; small mark words join the nearest row | The fix for Turning Point p40 (T11, run 2) can break unseen: the note line is read as one body line again, the note is not detached, `holistic,[^n]` is lost. Nothing in the suite would go red (Q1) | `[HIGH]` | Seam: move the splitting into a pure function over `PdfWord` lists (`SplitByBaselines(words, size)`, no PdfPig `TextLine`), unit-test it with hand-made words (two baselines, a raised mark between them), and let the scenario keep guarding the whole path. |
| C2 | `PdfFootnoteMarks.cs:92-94` (`AppendWithRaisedDigits`, letter count ≠ text length) | A word whose text does not match its letters one by one is taken as printed, so a raised digit inside it is not seen | A ligature (`fi`, `fl` = one letter, two characters) or an expanded character in the word that holds the mark: the mark stays printed text and the note is unlinked. Real fonts (Hiob: Times) have ligatures | `[MED]` | Scenario or unit test: a word `fi` + raised `1` where the letter list is shorter than the text; decide in Phase 2 whether to align by index with a ligature table or accept with a count in `ReadNote`. |
| C3 | `PdfBookMetrics.cs:61` (`IsBodySize`) | No caller anywhere in `src` or `tests` | Dead code: it reads like a rule (size bin equals body bin) that nothing uses; it can drift from `PdfHeadings`/zones, which use their own comparison | `[MED]` | Delete it (and `Bin` / `_binWidth` if nothing else uses them). Dead code is a Phase 6 (DRY, YAGNI) item too. |
| C4 | `PdfHeadings.cs:93` (`LevelOf`, `return 0` after the cluster loop) | A heading-size line that falls in no cluster gets level 0 | Defensive: the clusters are built from the same lines, so the case should not occur | `[LOW]` | Accept: unreachable by construction. |
| C5 | `JobRunner.cs:95,97` (title note and read note log lines) | Writes `PDF footnotes: n notes, m linked` to the log after a run | The read note is the only place the counts are shown (the UI does not); a wrong or missing line goes unseen. No test starts a `JobRunner` run on a PDF | `[LOW]` | Accept: logging only, the `ReadNote` value itself is tested (`The read note counts the notes and the linked ones`). |
| C6 | `JobRunner.cs:54`, `TranslationRun.cs:175`, `MarkdownReader.cs:87-88` | Rejected-answer log, a guard against re-running a full run from scratch, Markdown autolinks | Not part of this feature (lines were not changed here); pre-existing gaps in changed files | `[LOW]` | Out of scope; the suite audit can pick them up. |
| C7 | `src/BookTranslator.App/Components/ProjectTabs/SourceTab.razor` (no coverage data) | The label and tooltip "PDF pages per chapter (no headings)" | A wrong string or a broken Razor attribute: the page still builds, the hint is wrong | `[LOW]` | Accept: one attribute text, compiled by the build; the manual check of the label is open in `review.md` F3. |

Changed files without coverage data: `SourceTab.razor` only (C7).

## Recommended follow-ups (candidate Phase 2 tasks)

1. C1 + Q1: extract the baseline split into a testable function, unit-test it, then the scenario's comment can say what
   it really guards.
2. C2: a test for a mark inside a ligature word; then decide fix or accept.
3. C3: delete `IsBodySize` (and its helper if unused).
4. Q2: Chinese geometry scenario, or accept with the written reason.
5. Q3: rename the scenario.

Not break-checked: I did not mutate production code to prove a scenario can fail (checklist 1 was judged by reading
and by coverage); Q1 comes from coverage, which is stronger evidence than a guess.
