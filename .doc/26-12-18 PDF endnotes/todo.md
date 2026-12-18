# Todo — PDF endnotes linked to their marks

Spec: `spec.md` (spec review applied, rules and examples approved 2026-12-18). Two PRs: **PR A** (branch
`feature/pdf-endnotes`, raised marks: Wallace, Dream Yoga) and **PR B** (own branch and draft PR, cut after A is
merged: superior-figure marks, Schlütter). **Phase 3 of PR A starts only after PR #33 (page numbers) is merged**;
rebase `feature/pdf-endnotes` on `main` first and take the `PdfReaderVersion` value from `main`.
Rules: `Reading.PdfEndnotes`, `Reading.PdfEndnoteGroups`, `Reading.PdfEndnoteEnd` (new), `Reading.PdfFootnotes`
(changed), `Reading.PdfFootnoteMarks` (changed, PR B). Feature file:
`tests/BookTranslator.Specs/Features/Reading.feature`; logic units: `tests/BookTranslator.Specs/Units/`.
Scenario filter: `dotnet test tests/BookTranslator.Specs --filter "Name~PdfEndnote"` (check that the count is not 0).
Each scenario states the exact paragraph list.

## PR A — endnotes for raised marks

- [x] **T1 (admin).** Commit this folder, push `feature/pdf-endnotes`, open the draft PR (`gh pr create --draft`), create
  the empty marker `.version/pr-<N>` (goes in with the next commit).
  *Verification:* the PR exists and is a draft; the marker is in the working tree.
- [x] **T2. `bold` column in `PdfSteps`.** Optional column `bold` (`true`/empty) chooses `Standard14Font.HelveticaBold`
  per line; `PdfLetterInfo.Bold` follows from the font name. No other step change.
  *Verification:* a scenario row with `bold` gives a bold line (checked through a heading scenario); all existing
  scenarios green unchanged.
  *Done:* no existing step shows boldness in the paragraphs, so the check is a unit test
  (`Units/PdfStepsBoldTests.cs`: the step writes the PDF, `PdfLayoutReader` reads `Bold`); full suite 1221 green.
- [x] **T3. Page-footnote guard and shared label.** `PdfFootnotes`: a footnote block also needs body-size lines
  (headings count) above it on its page, unless it continues an open note; `Label` becomes internal, digits-only
  through a group, shared. Rule `Reading.PdfFootnotes`: the small-print page example.
  *Verification:* the new scenario red, then green; the scenarios at `Reading.feature:812-910` unchanged and green.
- [ ] **T4. Label runs (`PdfEndnotes`, part 1).** Reading order of a page lines, column rejoin (0.3 pitch), label lines
  (same boldness and size as the first label, not a heading, bold number lines are no label), edges per page, run end
  (expected next label k+1…k+3). Unit tests on hand-made `PdfLine`s; `Reading.PdfEndnotes` examples 3, 4, 5.
  *Verification:* the unit tests and the three examples green (column order of Wallace p. 194, Dream Yoga
  `2 THE PRACTICE OF THE NIGHT` is no label).
- [ ] **T5. Note extent.** Geometry (size jitter, continuation edge, gap 1.5 pitch, not bold-only or centred), stray
  one-glyph lines join the note, label gaps and the D4 rule (a note before a gap is linked only after a vertical gap).
  Rule `Reading.PdfEndnoteEnd` examples 1, 2, 4, 5, 6.
  *Verification:* the examples green; each of 4 and 6 fails when its rule is removed (try once).
- [ ] **T6. Groups and the pre-scan.** A dry run of `Marked` with a recording `Pair` (digits only, marks of page notes
  left out, lines inside a candidate run left out); restart rule (≤ 2 after > 2, a `1` after a `1`), duplicates.
  Unit tests; `Reading.PdfEndnoteGroups` example 5 (`1 2 3 5 4 6`).
  *Verification:* unit tests and example 5 green; the 7 existing `Link` test calls compile and pass unchanged.
- [ ] **T7. Pairing.** One to one, in order, nearest following run, skip not use up, same page allowed, ≥ 80% both
  ways, size under 5 only with a large pair accepted nearby (within one page of the previous accepted run). Unit
  tests; `Reading.PdfEndnoteGroups` examples 1, 2, 3, 4, 6, 7.
  *Verification:* the examples green; example 6 and 7 fail when the size-5 rule is removed (try once).
- [ ] **T8. Wiring.** `Link` overload with `IEndnotePairing?`; endnotes as `PdfNote`s with keys `e{page}:{label}:{k}` in
  their own list; `PdfText.EndNotes`; `Paragraphs` merges both for `NoteCollector`; `ReadNote` appends
  `; endnotes: X notes, Y linked, Z pairs rejected` only when an endnote pair was accepted or rejected, rejections
  logged with their fit. Rule `Reading.PdfEndnotes` examples 1, 2.
  *Verification:* the examples green with `[^n]` marks and the notes at the chapter end; `Reading.feature:999` and
  the whole Reading feature green.
- [ ] **T9. Section heading rule (Q2).** The heading lines immediately above the first note of an accepted run are
  dropped only when every note of the run is linked; the diagram step. Rule `Reading.PdfEndnoteEnd` example 3.
  *Verification:* the example green both ways (fully linked: dropped; one note unlinked: kept).
- [ ] **T10. Version, docs, overview.** `PdfReaderVersion` +1 with its comment; `docs/user-guide.md` lines 59 and 68; the
  descriptions of `Reading.PdfFootnotes` and `Reading.PdfFootnoteMarks` ("same page"): propose the wording, the user
  approves; regenerate `.doc/rules-overview.md`; `Meta` green.
  *Verification:* `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` green.
- [ ] **T11. Backlog.** Remove "PDF endnotes at the end of the book are not linked to their marks"; add "Buddhist
  Pilgrimage page footnotes missed: mark at 0.78 of the body size, limit 0.75" and "Notes chapter at the end with
  cross-chapter links".
  *Verification:* the entries in `.doc/plans-issues.md`.
- [ ] **T12 (manual, with the user). Guided manual check, PR A.** Diagnostic runner plus note counter (groups per book,
  first/last number): Wallace (1 group, 122 notes; notes 1–12 of p. 194 read in order), Dream Yoga (6 groups, 92),
  Schlütter and Magid unchanged, Beyond Belief control, one more book with endnotes from `J:\My Drive\Dharma`. Ten
  notes per book against the page images. Test data: copies in the scratchpad.
  *Verification:* counts in `manual-check.md` as expected; a wrong link is a finding.

## PR B — superior-figure marks (after PR A is merged; own branch and draft PR)

- [ ] **B1 (admin).** Branch from `main`, commit this todo state, draft PR, marker `.version/pr-<N>`.
- [ ] **B2. Glyph fields.** `PdfLetterInfo` gets optional trailing `GlyphRise`, `GlyphHeight` (0 = unknown) read from
  `letter.BoundingBox` in `PdfLayoutReader`; the six construction sites compile unchanged; `PdfScaleInvarianceTests`
  scales them with `k`.
  *Verification:* build without warnings (warnings are errors); existing tests green; a reader test sees the fields.
- [ ] **B3. Superior-figure mark.** `IsSuperiorFigure` (digit, `GlyphHeight > 0`, `GlyphRise ≥ 0.15 × Size`,
  `GlyphHeight ≤ 0.55 × Size`) and the branch in `IsRaisedDigit`/`AppendWithRaisedDigits`. Unit tests with hand-made
  letters; `Reading.PdfFootnoteMarks` examples 1, 2, 3.
  *Verification:* the unit tests and the examples green.
- [ ] **B4. Version, overview.** `PdfReaderVersion` +1; regenerate `.doc/rules-overview.md`; full suite green.
- [ ] **B5 (manual, with the user).** Schlütter (9 groups, 918 notes), ten notes against the page images; the other books
  unchanged. Record in `manual-check.md`.
