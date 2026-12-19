# Test quality — PDF endnotes, PR A (Phase 5, 2026-12-19)

Scope: the tests in `git diff main` (44 unit tests in `Units/PdfEndnotesTests.cs`, `PdfEndnotePairsTests.cs`,
`PdfStepsBoldTests.cs`, 7 new scenarios in `Reading.feature`, the `bold` column in `PdfSteps.cs`) and the 6 changed
production files. Build 0 warnings, 1271 tests green. Findings of `review.md` are not repeated.

## Summary & verdict

The tests are good where they exist: exact expected values, hand-made inputs, no shared paths, culture or clock, no
thinking-aloud comments, no element counting. The mutation checks of T5 and T7 (each rule removed once, the test fails)
and the red-first tests of T13 and T14 show the key tests can fail. **One structural gap:** the rule
`Reading.PdfEndnoteGroups` (approved in `spec.md` §5) does not exist as a `Rule:` block. Its seven examples, and most
examples of `Reading.PdfEndnoteEnd`, live only as unit tests, so `.doc/rules-overview.md` does not show them.

## Checklist findings (failures only)

| # | Item | Finding | Severity | Proposal |
|---|---|---|---|---|
| Q1 | 12, rule catalog | `Reading.PdfEndnoteGroups` is missing from the feature file and the overview; the pairing rules (restart, one to one, 80% both ways, size 5) have no `Rule:` the user owns. The unit tests state the rule numbers in comments (`Reading.PdfEndnoteGroups example 1...7`), pointing at a rule that does not exist | `[MED]` | Phase 1/2: draft the `Rule:` block (the approved wording of `spec.md` §5) with 2-3 end-to-end scenarios (two chapters, a lost label, a fit under 80%); keep the unit tests for the edge cases. The user approves the wording |
| Q2 | 12 | `Reading.PdfEndnoteEnd` has scenarios for the heading rule (example 3) only; examples 1, 2, 4, 5, 6 (sub-heading after the last note, a continuation line starting with a number, stray glyph line, bold `3 NEXT CHAPTER`, label gap with and without a vertical gap) and the two rules found by the manual check (row piece F1, paragraph indent F2) are unit tests | `[LOW]` | Add one end-to-end scenario for F1 and one for F2 (the two real bugs), as Gherkin examples under `Reading.PdfEndnoteEnd`; the rest may stay unit tests, because the rule text in the overview is what the user reviews |
| Q3 | 10 | The `bold` column is a new step phrase; the reason is in the T2 done note (no step showed boldness). Accepted | info | none |
| Q4 | 1 | No test pins the pairing choice **between two fitting runs** when the group's own run is damaged (backlog F3): the greedy behaviour is untested, so a later fix changes it without a red test. A "documents current behaviour" test would be a change detector | `[LOW]` | Add the test together with the F3 fix, not before |
| Q5 | 1, 6 | The library scan (14 books with linked endnotes) and the Suzuki/Bodhi comparison were done by the diagnostic runner, not by a test: nothing in the suite would catch a regression on a real book | `[LOW]` | Accept: PDFs are not committed (size, copyright). The numbers per book are in `manual-check.md` and `handoff.md` |

Silent-green risks: no edge-whitespace, null or culture cells are involved (the scenarios are PDF line tables with
numbers and quoted text); `TextRules.Spaced` is passed explicitly in the unit tests. No finding.

## Coverage

Command: `dotnet test BookTranslator.slnx --collect "Code Coverage;Format=cobertura" --results-directory <scratchpad>\cov`,
summary: `Get-CoverageSummary.ps1 -Base main`. `BookTranslator.Core` total: **92.1 % lines (5301/5757), 86.3 % branches
(3351/3881)**. The App has no coverage data (no test project references it) and has no changed file in this diff.

| File | Lines | Branches |
|---|---|---|
| `PdfEndnotes.cs` | 100.0 % | 95.0 % |
| `PdfEndnoteLinking.cs` | 100.0 % | 95.7 % |
| `PdfEndnotePairs.cs` | 100.0 % | 98.1 % |
| `PdfBookReader.cs` | 100.0 % | 96.8 % |
| `PdfFootnotes.cs` | 100.0 % | 94.0 % |
| `PdfFootnoteMarks.cs` | 97.6 % | 95.5 % |

Uncovered ranges and partly covered branches, assessed by reading the code:

| Location | What the code does | Risk if wrong | Severity | Proposal |
|---|---|---|---|---|
| `PdfFootnoteMarks.cs:168-170` | a word whose letters do not add up to its text keeps the word as text (no mark detection) | a mark in such a word stays a printed digit; nothing is lost | `[LOW]` | Accept: this code is from an earlier feature (`git blame`: `ddab8669`, not this diff), a safe fallback; the guard is a protection against a library quirk |
| `PdfEndnotes.cs:118`, `PdfFootnotes.cs:71,140`, `PdfFootnoteMarks.cs:56,81`, `PdfBookReader.cs:107` | `HasGeometry` guards and the `EndNotes is null` branch (lines without geometry, books without endnotes) | the string-level adapter would crash or link something on lines without geometry | `[LOW]` | Accept: the endnote step does nothing without geometry by spec (§3); the same guard exists in earlier code |
| `PdfEndnotes.cs:88` | page width unknown (`pageWidths` shorter than the pages) | the centred test gets width 0 and treats nothing as centred; a sub-heading could join a note | `[LOW]` | Accept: `Paragraphs` always passes real page widths (T8); a short list happens only in hand-made tests |
| `PdfEndnotes.cs:192,210,258,272,306,309` | `Linkable` after a label gap, a note's first line, a label edge from a short page, the vertical gap test | a wrong run end or a note linked that should stay text (D4) | `[MED]` | Branches of one condition each, the other side is covered; the D4 and gap examples are tested both ways. Accept, and re-check with the next real book that shows a label gap |
| `PdfEndnoteLinking.cs:112,116` | the heading lines above a run: rows before the first note, stop at the first non-heading line | a heading kept or dropped wrongly | `[LOW]` | Accept: the heading rule has scenarios both ways (fully linked: dropped; one note unlinked: kept) |
| `PdfEndnotePairs.cs:87` | a run with no notes or one that does not start after the group is skipped | a run lying before the group would be taken | `[LOW]` | Accept: the "run before the group" case is covered by the same-page and far-small-pair tests, the empty-run side is a guard |

No changed file without coverage data. No percentage gate; baseline for the next review: the numbers above.

## Overview

`.doc/rules-overview.md` was regenerated in this PR (`Reading.PdfEndnotes`, `Reading.PdfEndnoteEnd` appear;
`Reading.PdfFootnotes` and `Reading.PdfFootnoteMarks` have the changed wording). It matches the diff, except for the
missing `Reading.PdfEndnoteGroups` (Q1). The `Meta` scenarios are green.

## Proposed follow-ups

1. Q1 and Q2 as a small Phase 1/2 step: the user approves the `Reading.PdfEndnoteGroups` wording, then 3-5 end-to-end
   scenarios (two for F1 and F2). This is the only item that touches the rule catalog.
2. Everything else is accepted with the reasons above.

## Update after the follow-up (2026-12-19)

- **Q1 corrected:** the rule `Reading.PdfEndnoteGroups` was never a separate `Rule:` block: the approved wording of the
  groups and the pairing (restart, nearest following run, 80% both ways, size 5) is part of the description of
  `Reading.PdfEndnotes`. The finding was a missing end-to-end scenario for the pairing, not a missing rule. Added under
  `Reading.PdfEndnotes`: *Two chapters with their own numbering are linked each to its own notes* (two groups of 5 marks,
  two lists, each mark gets the note of its own chapter). The unit-test comments no longer name `Reading.PdfEndnoteGroups`.
- **Q2 (F2 done, F1 not possible):** added *An indented paragraph inside a note stays part of that note* (red with
  `ParagraphIndentMaxBodySizes` = 0, mutation tried once, restored). A scenario for F1 (the line split by an accent glyph) was
  written and **dropped**: the test PDF writer puts the two pieces on one baseline and the layout analysis reads them as
  one line, so the scenario stayed green with the fix removed (checklist item 1). F1 stays covered by the unit test
  `ALineOnTheBaselineOfTheNoteLineToItsRightIsPartOfThatLine`.
- `.doc/rules-overview.md` regenerated; build 0 warnings; 1273 tests green.
