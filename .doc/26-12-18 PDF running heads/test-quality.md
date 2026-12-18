# Test quality — PDF page numbers by numbering sequence (Phase 5)

Scope: the uncommitted working tree on `feature/pdf-page-numbers` (the merged PDF title work is out of scope):
rule `Reading.PdfPageNumbers` (17 scenarios) and the changed description of `Reading.PdfRunningHeaders` in
`tests/BookTranslator.Specs/Features/Reading.feature`, the new case
`PdfScaleInvarianceTests.ASequencePageNumberUnderATightHeadGoesAtAnyBodySize` (3 body sizes), and
`.doc/rules-overview.md`. QA findings F1–F8 are in `review.md`; F1, F3, F4, F5 were addressed in T12–T15.

Test run: `dotnet test BookTranslator.slnx` (with coverage) — 1218 passed, 0 failed, 0 skipped.

## 1. Verdict

**Accept.** Every positive scenario fails without `PdfPageNumbers`; every negative scenario is pinned by a named
mutation (table in §3). No new step phrase, no step logic, no culture or whitespace dependence. Coverage of the new
class is 100 % lines and branches. One medium gap: the clause "a number outside the two edge lines on each side
stays" has no example, so a wider edge (`EdgeLines = 3`) would stay green (T1).

## 2. Checklist failures (only failing items)

| # | Test | Item | Finding | Severity |
|---|---|---|---|---|
| T1 | rule `Reading.PdfPageNumbers` (all scenarios) | 1 Can it fail? / 12 rule and scenarios agree | The description says a number outside the two edge lines on each side stays, but no scenario has a bare, sequence-continuing number in the third line from an edge of a page of 5+ lines. Every page in the rule has at most 5 lines; on a 5-line page `EdgeLines = 3` still yields the same edge set as far as the scenarios can see (the tie scenario's middle line is text). Mutation `EdgeLines = 3` (or any larger) keeps all 17 scenarios and the scale test green. | `[MED]` |
| T2 | `A number in a table of contents page whose sequence is another one stays` | 12 rule/spec agree | Spec §5 example 4 is "a TOC page with 125 in an edge line, offset differs → kept". The scenario's TOC page has `125` only inside a long line ("Chapter One 125"), which is never a candidate; what it actually tests is that the TOC anchor (offset 123) does not confirm a bare `125` on the next page (offset 122). That is an off-by-one case, the same mutation as example 6. A bare TOC number in an edge line whose offset differs from its neighbours is not tested. | `[LOW]` |
| T3 | `A page of two lines loses its first-line number to the zone rule, not to the sequence` | 1 Can it fail? / 3 name matches assertion | Renamed per F4; still green without `PdfPageNumbers`. "Not to the sequence" is not observable (on a 2-line page every line is a zone line). It is a zone-rule regression guard, which the name now says. Accept. | `[LOW]` (F4) |
| T4 | `The page own numbers never confirm each other` | 3 name | Grammar: "The page's own numbers…" (or "A page's own numbers…"); an apostrophe in a title is fine for the `Name~` filter, which uses the PascalCase method name. | `[LOW]` |
| T5 | `A full-width number in an edge line is read without error and stays` | 12 rule and scenarios agree | The scenario pins "full-width digits are no page number" (F1 fix: `[0-9]`), but the description says "a bare number of one to four digits", which a reader takes to include `１２`. The zone rule (`PdfPageZones.IsPageNumber`, `\d`) still drops a full-width digits-only zone line, so the two rules disagree on what a digit is. Proposal for the user (owner of the wording): "one to four digits 0–9", or make both rules agree. | `[LOW]` |
| T6 | — (F5 remainder) | 1 Can it fail? | "A page without geometry is not looked at" (spec §3.1, `PdfPageNumbers.cs:27-29`) is executed by other PDF scenarios (branch covered, §5) but no `Reading.PdfPageNumbers` scenario asserts that a text-level page neither gives nor takes anchors. | `[LOW]` |

Checked and passing for every scenario: exact assertions (full chapter text), independent oracle (literal expected
text), no shared paths (the step writes a per-scenario PDF), no environment dependence, no change detectors, no
near-duplicates worth an Outline (each scenario has a different page shape), no thinking-aloud comments.

Unit test `ASequencePageNumberUnderATightHeadGoesAtAnyBodySize`: fails without the new code (the numbers stay, count
5); `Count == 4` plus `NotContain` of the head and the three numbers is exact enough (the remaining four lines are the
body lines by construction). The last body line differs per page by a letter, not a digit, so the repetition rule
(digits ignored) cannot drop it. No failure.

## 3. Silent-green risks

| Scenario | Fails when | Repetition pitfall (digits ignored, ±2 pages) |
|---|---|---|
| A tight head with a bare number second is dropped | `PdfPageNumbers` removed (numbers stay); page join asserted ("…end of the page and carries on…") | head repeated on purpose; first/last body lines differ |
| A number above a repeated footer stamp is dropped with the stamp | `PdfPageNumbers` removed | stamp repeated on purpose (gap 40 makes it the only bottom zone line); body lines differ |
| A lone number whose neighbours do not continue it stays | `other != page` removed (own anchor confirms) | none |
| A number in a table of contents page… stays | offset tolerance ±1 (see T2) | none |
| A number whose neighbour is off by one stays | offset tolerance ±1 | none |
| A verse number next to a real page number stays | the "zone rule already dropped one" check removed | last lines are digits only and dropped by the zone rule anyway |
| Two numbers on a page: the one nearer the top goes | `break` removed (last candidate wins) | "First/Second/Third" words keep top and bottom lines distinct |
| The middle line of a page of three lines is dropped… | `PdfPageNumbers` removed | none |
| A page of two lines loses its first-line number to the zone rule… | zone rule broken only (T3) | none |
| A head with a number gives the sequence… | `AtEnd` anchor removed | head on one page only |
| Numbers on odd pages only are dropped | reach reduced to 1 | none |
| A numbering jump keeps the numbers across it out of the sequence | any offset tolerance ≥ 17, or `PdfPageNumbers` removed (pages 1–2) | none |
| The page own numbers never confirm each other | `other != page` removed | single page |
| A full-width number in an edge line is read without error and stays | `\d` back in the regexes (throws, F1) | none |
| An empty page between numbered pages keeps its place in the numbering | empty pages removed from the page list (index shift: offset 11 vs 10) | none |
| A number at the start of a head line gives the sequence… | `AtStart` anchor removed | head on one page only |
| A number of five digits is no page number | `{1,4}` widened to `{1,5}` | none |

- Edge whitespace: the step's cells are quoted; `Trimmed` (`PdfStrings.Visible` + `Trim`) is applied to candidates
  and anchors alike. No scenario has a number with surrounding spaces, but PDF extraction does not produce them. No risk.
- Culture: `int.Parse` runs only on `[0-9]{1,4}` matches, which parse the same in every culture. No risk.
- Null: not applicable (text comes from the PDF; empty lines are excluded by `PdfPageStack.Order`).
- The mutation column is reasoned from the code, not run (no production file was edited in this review); `review.md`
  "Checked and fine" reports the same mutations for the scenarios that existed then.

## 4. Vocabulary, declarative steps, overview

- Steps: only existing phrases (`Given a source PDF with the lines:`, `When the source book is read`,
  `Then the chapters are …`). `tests/BookTranslator.Specs/Steps/` is not in the diff. Pass.
- Declarative: every scenario states pages, lines and the resulting text; no call scripts. Pass.
- Traceability (spec §5 → scenario):

| Spec example | Scenario |
|---|---|
| 1 tight head, bare number second (Wallace) | A tight head with a bare number second is dropped (+ scale test) |
| 2 number above a repeated footer stamp (Magid) | A number above a repeated footer stamp is dropped with the stamp |
| 3 lone "12", neighbours do not continue | A lone number whose neighbours do not continue it stays |
| 4 TOC page, offset differs | A number in a table of contents page whose sequence is another one stays (partial, T2) |
| 5 verse number next to a real page number | A verse number next to a real page number stays |
| 6 neighbour off by one | A number whose neighbour is off by one stays |
| 7 heads with numbers give the sequence | A head with a number gives the sequence…; A number at the start of a head line gives the sequence… |
| extra: odd pages only | Numbers on odd pages only are dropped |
| extra: numbering jump | A numbering jump keeps the numbers across it out of the sequence |
| extra: page with fewer than 4 lines | The middle line of a page of three lines…; A page of two lines… |
| extra: scale invariance | `PdfScaleInvarianceTests.ASequencePageNumberUnderATightHeadGoesAtAnyBodySize` |
| beyond the spec | tie (top wins), own numbers, full-width (F1), empty page, five digits |

  Gaps: the "outside the two edge lines" clause (T1); a text-level page (T6).
- `Reading.PdfRunningHeaders`: only the description changed; its 14 scenarios are unchanged and green.
- `.doc/rules-overview.md` matches the feature file: `Reading.PdfPageNumbers` row with the same description, 17
  scenarios / 17 examples; `Reading.PdfRunningHeaders` description updated; total ✅ 135. The `Reading.SourceTitle`
  row (39 → 40 examples) comes from the merged title work. `Meta` scenarios green in the run.

## 5. Coverage

Command: `dotnet test BookTranslator.slnx --collect "Code Coverage;Format=cobertura" --results-directory <scratchpad>\cov`,
summarised with `Get-CoverageSummary.ps1 -Base main`.

| Assembly | Lines | Branches |
|---|---|---|
| BookTranslator.Core | 91.5 % (4936/5392) | 85.5 % (3055/3573) |

Changed production files:

| File | Lines | Branches | Partly covered |
|---|---|---|---|
| `src/BookTranslator.Core/Books/PdfPageNumbers.cs` (new) | 100 % (35/35) | 100 % (24/24) | — |
| `src/BookTranslator.Core/Books/PdfPageZones.cs` | 100 % (68/68) | 97.7 % (43/44) | line 83 (1/2), not a changed line |
| `src/BookTranslator.Core/Books/PdfBookReader.cs` | 100 % (180/180) | 97.4 % (148/152) | lines 68, 69 (bookmarks), not changed lines; the change is the version constant |

Risk table (in scope: `PdfPageNumbers.cs` and `PdfPageZones.cs:7,50-58`): no uncovered line or branch. Covered but not
asserted by this rule:

| Location | What the code does | Risk if it is wrong | Severity | Proposal |
|---|---|---|---|---|
| `PdfPageNumbers.cs:27-29` (no-geometry branch) | a text-level page gives no edges and no anchors | a text-level page could drop a body number or confirm one on a geometry page | `[LOW]` | scenario under `Reading.PdfPageNumbers` if the step can build a page without geometry; else accept (text-level pages are rare, the zone rule's own fallback covers them) |
| `PdfPageNumbers.cs:48-49` (`EdgeLines`) | limits candidates to two lines per edge | a wider edge drops verse or list numbers from the body | `[MED]` | scenario T1 |
| `PdfPageZones.cs:56-57` (`Top/Bottom.Remove`) | removes a sequence-dropped line from the zones | none in practice (dead, F2) | `[LOW]` | see F2 |

Changed files without coverage data: none (`BookTranslator.App` is not in the diff).

## 6. Recommended follow-ups

1. T1 `[MED]`: add a scenario with a page of 6 lines whose third line is a bare number continuing the sequence of its
   neighbours → it stays.
2. T2 `[LOW]`: either reword the TOC scenario's title to what it tests (a TOC anchor that is off by one) or add a bare
   TOC number in an edge line whose offset differs.
3. T5 `[LOW]`: user decision on the description ("digits 0–9") and on the zone rule's `\d`.
4. T4 `[LOW]`: fix the title grammar.
5. T6 `[LOW]`: text-level page scenario, or accept with the reason above.
