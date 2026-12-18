# Todo — PDF page numbers that stay in the text

Spec: `spec.md` (spec review applied). Branch `feature/pdf-page-numbers`. Rule: `Reading.PdfPageNumbers` (new),
`Reading.PdfRunningHeaders` (description only). Feature file: `tests/BookTranslator.Specs/Features/Reading.feature`.
Scenarios use `Given a source PDF with the lines:` (columns `page`, `line`, `size`, `gap`, `x`), never the geometry-less
`Given a PDF page with the lines:`. Every scenario states the exact paragraph list. Filter for one rule:
`dotnet test tests/BookTranslator.Specs --filter "Name~PdfPageNumbers"` (check the count is not 0).

- [ ] **T1 (admin).** Open the draft PR (`gh pr create --draft`) after the first commit of this folder; create the empty
  marker `.version/pr-<N>` with the PR number; it goes in with the next commit.
  *Verification:* the PR exists and is a draft; `.version/pr-<N>` is in the working tree.
- [ ] **T2. Rule block and scenario 1 (red).** Add `Rule: Reading.PdfPageNumbers` with its approved description and the
  scenario "a tight head with a bare number second is dropped" (three numbered pages, head and number 1.468 line pitches
  above the body, sentence running over a page end; example 1 of spec §5).
  *Verification:* the scenario fails (the numbers stay or are glued); the other scenarios stay green.
- [ ] **T3. `PdfPageNumbers` and its wiring (scenario 1 green).** New `PdfPageNumbers.cs`: edge lines (first and last
  two of the position stack), anchors (bare number, or number at the start/end of a longer line separated by
  whitespace), offset = number − (list index + 1), decision "another page within `HeaderReach` has an anchor with the
  same offset"; `PdfPageZones.Clean` applies the drops after the zone rule and before the repetition rule; at most
  one drop per page (zone-rule drops on either edge block it; the top one wins a tie; a 3-line page's middle line
  counts once); text-level pages (no geometry) are skipped; `Clean` keeps its signature.
  *Verification:* scenario 1 green; the whole Reading feature green (`Description=Run` is the Run feature: use
  `Name~PdfPageNumbers` and the full suite).
- [ ] **T4. Scenario: a number above a repeated footer stamp (example 2).** Pages that continue the sequence, the
  number above a stamp that repeats (Magid opener) → number and stamp dropped.
  *Verification:* scenario green without further production changes, or the change it needs is recorded here.
- [ ] **T5. Scenarios: numbers that stay (examples 3, 4, 6).** A lone "12" whose neighbours do not continue it; a TOC
  page with "125" in an edge line; a neighbour with offset off by one. Each states whether the kept number is its own
  paragraph or joins the sentence (`PdfBookReader.cs:281-293`).
  *Verification:* the three scenarios green.
- [ ] **T6. Scenarios: at most one per page (example 5 and the tie).** Pages 1–3 with a real page number last
  (zone-dropped) and a verse number second whose numbers form their own sequence → verse kept; top wins a tie; a
  3-line page's middle line counts once; a page with fewer than 4 lines.
  *Verification:* the scenarios green, and each one fails when the "at most one" check is removed (try it once).
- [ ] **T7. Scenarios: sequence sources (example 7 and the shapes).** A head with a number ("Introduction 137") gives
  the sequence for a bare number on the next page; numbers on odd pages only (reach ±2); a numbering jump (plate
  section) keeps the numbers across the jump out of the sequence; the page's own anchor never confirms its own number.
  *Verification:* the scenarios green.
- [ ] **T8. Scale invariance.** `PdfScaleInvarianceTests`: the same pages at another body size drop the same numbers.
  *Verification:* the new case green; no other test in `tests/BookTranslator.Specs/Units` changes.
- [ ] **T9. Description, reader version, rules overview.** `Reading.PdfRunningHeaders` description says a number
  outside the zones is the other rule's job; `PdfReaderVersion` 3 → 4 with its comment (version 4: page numbers by
  sequence); regenerate `.doc/rules-overview.md` (project slot command); the `Meta` scenarios stay green.
  *Verification:* `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` green; overview diff only
  shows the new rule and the changed description; no test hardcodes the version.
- [ ] **T10. Backlog.** Remove the entry "Running heads and page numbers stay in the PDF text" from
  `.doc/plans-issues.md` (finished items are not kept there).
  *Verification:* the entry is gone, the related entries stay.
- [ ] **T11 (manual, with the user). Guided manual check.** Diagnostic runner (scratchpad `diag`) before and after on
  Wallace, Magid, Schlutter, Buddhist Pilgrimage (held-out, 13 number paragraphs before), Beyond Belief (control, 0
  before). Expected: Wallace ~153 → ~0, Magid 13 → 0, Schlutter unchanged, the control unchanged; read the first lines
  of ten random pages of the two new books for a swallowed verse or list number; look at the front matter of
  Buddhist Pilgrimage (pages 6–8, false sequences). Test data: copies in the scratchpad, never the originals.
  *Verification:* the numbers recorded in `manual-check.md` match the expectations; a mismatch is a finding.
