# Todo — PDF page numbers that stay in the text

Spec: `spec.md` (spec review applied). Branch `feature/pdf-page-numbers`. Rule: `Reading.PdfPageNumbers` (new),
`Reading.PdfRunningHeaders` (description only). Feature file: `tests/BookTranslator.Specs/Features/Reading.feature`.
Scenarios use `Given a source PDF with the lines:` (columns `page`, `line`, `size`, `gap`, `x`), never the geometry-less
`Given a PDF page with the lines:`. Every scenario states the exact paragraph list. Filter for one rule:
`dotnet test tests/BookTranslator.Specs --filter "Name~PdfPageNumbers"` (check the count is not 0).

- [x] **T1 (admin).** Open the draft PR (`gh pr create --draft`) after the first commit of this folder; create the empty
  marker `.version/pr-<N>` with the PR number; it goes in with the next commit.
  *Verification:* the PR exists and is a draft; `.version/pr-<N>` is in the working tree.
- [x] **T2. Rule block and scenario 1 (red).** Add `Rule: Reading.PdfPageNumbers` with its approved description and the
  scenario "a tight head with a bare number second is dropped" (three numbered pages, head and number 1.468 line pitches
  above the body, sentence running over a page end; example 1 of spec §5).
  *Verification:* the scenario fails (the numbers stay or are glued); the other scenarios stay green.
- [x] **T3. `PdfPageNumbers` and its wiring (scenario 1 green).** New `PdfPageNumbers.cs`: edge lines (first and last
  two of the position stack), anchors (bare number, or number at the start/end of a longer line separated by
  whitespace), offset = number − (list index + 1), decision "another page within `HeaderReach` has an anchor with the
  same offset"; `PdfPageZones.Clean` applies the drops after the zone rule and before the repetition rule; at most
  one drop per page (zone-rule drops on either edge block it; the top one wins a tie; a 3-line page's middle line
  counts once); text-level pages (no geometry) are skipped; `Clean` keeps its signature.
  *Verification:* scenario 1 green; the whole Reading feature green (`Description=Run` is the Run feature: use
  `Name~PdfPageNumbers` and the full suite).
- [x] **T4. Scenario: a number above a repeated footer stamp (example 2).** Pages that continue the sequence, the
  number above a stamp that repeats (Magid opener) → number and stamp dropped.
  *Verification:* scenario green without further production changes, or the change it needs is recorded here.
- [x] **T5. Scenarios: numbers that stay (examples 3, 4, 6).** A lone "12" whose neighbours do not continue it; a TOC
  page with "125" in an edge line; a neighbour with offset off by one. Each states whether the kept number is its own
  paragraph or joins the sentence (`PdfBookReader.cs:281-293`).
  *Verification:* the three scenarios green.
- [x] **T6. Scenarios: at most one per page (example 5 and the tie).** Pages 1–3 with a real page number last
  (zone-dropped) and a verse number second whose numbers form their own sequence → verse kept; top wins a tie; a
  3-line page's middle line counts once; a page with fewer than 4 lines.
  *Verification:* the scenarios green, and each one fails when the "at most one" check is removed (try it once).
- [x] **T7. Scenarios: sequence sources (example 7 and the shapes).** A head with a number ("Introduction 137") gives
  the sequence for a bare number on the next page; numbers on odd pages only (reach ±2); a numbering jump (plate
  section) keeps the numbers across the jump out of the sequence; the page's own anchor never confirms its own number.
  *Verification:* the scenarios green.
- [x] **T8. Scale invariance.** `PdfScaleInvarianceTests`: the same pages at another body size drop the same numbers.
  *Verification:* the new case green; no other test in `tests/BookTranslator.Specs/Units` changes.
- [x] **T9. Description, reader version, rules overview.** `Reading.PdfRunningHeaders` description says a number
  outside the zones is the other rule's job; `PdfReaderVersion` 3 → 4 with its comment (version 4: page numbers by
  sequence); regenerate `.doc/rules-overview.md` (project slot command); the `Meta` scenarios stay green.
  *Verification:* `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` green; overview diff only
  shows the new rule and the changed description; no test hardcodes the version.
- [x] **T10. Backlog.** Remove the entry "Running heads and page numbers stay in the PDF text" from
  `.doc/plans-issues.md` (finished items are not kept there).
  *Verification:* the entry is gone, the related entries stay.
- [x] **T11 (manual, with the user). Guided manual check.** Diagnostic runner (scratchpad `diag`) before and after on
  Wallace, Magid, Schlutter, Buddhist Pilgrimage (held-out, 13 number paragraphs before), Beyond Belief (control, 0
  before). Expected: Wallace ~153 → ~0, Magid 13 → 0, Schlutter unchanged, the control unchanged; read the first lines
  of ten random pages of the two new books for a swallowed verse or list number; look at the front matter of
  Buddhist Pilgrimage (pages 6–8, false sequences). Test data: copies in the scratchpad, never the originals.
  *Verification:* the numbers recorded in `manual-check.md` match the expectations; a mismatch is a finding.

## Follow-ups from the QA review (`review.md`)

- [x] **T12. F1: non-ASCII digits crash the reader.** `PdfPageNumbers` regexes use `[0-9]` instead of `\d` (the lines
  are parsed with `int.Parse`). Scenario: a full-width page number ("１２") in an edge line is read without error and
  the number stays (it is no page number).
  *Verification:* the scenario green; it fails with `\d` (FormatException).
- [x] **T13. F3: rename the three-line scenario** to say what it shows (the middle line of a three-line page is dropped).
  *Verification:* scenario green under the new name; `.doc/rules-overview.md` regenerated.
- [x] **T14. F4: the two-line scenario.** Keep it but say in its title that it is a no-op for the sequence rule, or
  replace it by one the rule decides (a page with fewer than 4 lines whose second line is a confirmed number).
  *Verification:* the scenario fails when the sequence step is removed, or its title says it does not test it.
- [x] **T15. F5: missing spec cases.** Scenarios: an empty page between numbered pages keeps its index; "137
  Introduction" (number at the start of a line) gives the sequence; a 5-digit edge number stays.
  *Verification:* the scenarios green. (Text-level page: not added; no source PDF scenario can make the geometry-less fallback, and the unit tests of `Clean` do not cover the new step. Done note: T14 kept the scenario and renamed it, because a two-line page is all zone lines.)
- [x] **T16. Test review T1: a number outside the edge lines.** Scenario: a 6-line page whose third line is a bare number
  that continues the sequence stays. *Verification:* green; red with `EdgeLines = 3` (tried).
- [x] **T17. Test review T2: a TOC number in an edge line.** The old TOC scenario renamed (a number inside a long
  line); new scenario: a bare "125" in the second line of a TOC page between pages 11 and 13 stays.
  *Verification:* scenarios green.
- [x] **T18. Test review T4: title grammar** "The page's own numbers never confirm each other".
  *Verification:* the scenario green under the new name. T5 (keep `\d` in the zone rule) and T6 accepted by the user; Phase 6 skipped by the user.
