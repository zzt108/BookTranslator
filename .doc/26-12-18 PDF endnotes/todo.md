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
- [x] **T4. Label runs (`PdfEndnotes`, part 1).** Reading order of a page lines, column rejoin (0.3 pitch), label lines
  (same boldness and size as the first label, not a heading, bold number lines are no label), edges per page, run end
  (expected next label k+1…k+3). Unit tests on hand-made `PdfLine`s; `Reading.PdfEndnotes` examples 3, 4, 5.
  *Verification:* the unit tests and the three examples green (column order of Wallace p. 194, Dream Yoga
  `2 THE PRACTICE OF THE NIGHT` is no label).
  *Done (T4):* `PdfEndnotes.FindRuns` in `PdfEndnotes.cs`, tests in `Units/PdfEndnotesTests.cs`; examples 3, 4, 5 are
  unit tests only (no end-to-end scenario before the T8 wiring; no `Rule:` block added yet).
- [x] **T5. Note extent.** Geometry (size jitter, continuation edge, gap 1.5 pitch, not bold-only or centred), stray
  one-glyph lines join the note, label gaps and the D4 rule (a note before a gap is linked only after a vertical gap).
  Rule `Reading.PdfEndnoteEnd` examples 1, 2, 4, 5, 6.
  *Verification:* the examples green; each of 4 and 6 fails when its rule is removed (try once).
  *Done:* same file; examples 1, 2, 4, 5, 6 as unit tests; 4 (stray rule off) and 6 (D4 off) each failed once, restored.
- [x] **T6. Groups and the pre-scan.** A dry run of `Marked` with a recording `Pair` (digits only, marks of page notes
  left out, lines inside a candidate run left out); restart rule (≤ 2 after > 2, a `1` after a `1`), duplicates.
  Unit tests; `Reading.PdfEndnoteGroups` example 5 (`1 2 3 5 4 6`).
  *Verification:* unit tests and example 5 green; the 7 existing `Link` test calls compile and pass unchanged.
  *Done:* `PdfFootnoteMarks.PreScan` (page-note pairing shared with `Link` through `PageNotePairing`, `Link` unchanged
  in signature and behaviour); `PdfEndnoteGroup`/`PdfEndnoteMark` in `PdfEndnotePairs.cs`; `PdfEndnotes.ReadingRows`
  gives a line its reading-order row (the numbering of `PdfEndnote.Row`). Tests in `Units/PdfEndnotePairsTests.cs`;
  example 5 is a unit test only (no end-to-end scenario before T8). The run-exclusion test failed once with the
  exclusion removed, restored. Full suite 1250 green.
- [x] **T7. Pairing.** One to one, in order, nearest following run, skip not use up, same page allowed, ≥ 80% both
  ways, size under 5 only with a large pair accepted nearby (within one page of the previous accepted run). Unit
  tests; `Reading.PdfEndnoteGroups` examples 1, 2, 3, 4, 6, 7.
  *Verification:* the examples green; example 6 and 7 fail when the size-5 rule is removed (try once).
  *Done:* `PdfEndnotePairs.Pair` in `PdfEndnotePairs.cs`, tests in `Units/PdfEndnotePairsTests.cs` (unit tests only, no
  end-to-end scenario before T8); examples 1-7 green. Decision 2026-12-18: a `1` after any mark restarts the group
  (`PdfEndnoteGroup.Restarts`), so example 1 (`1 2` then `1 2 3`) gives two groups; spec §3 point 5 updated. Size-5
  mutations, tried once and restored: D2 off (small pairs always accepted) fails example 6 (its `1 2` marks + list
  `1 2` shape; the literal `1` + list `1`, `2` is under 80% anyway) and the far small-pair test; the nearby exception
  off (small pairs never accepted) fails examples 1 and 7. Full suite 1261 green.
- [x] **T8. Wiring.** `Link` overload with `IEndnotePairing?`; endnotes as `PdfNote`s with keys `e{page}:{label}:{k}` in
  their own list; `PdfText.EndNotes`; `Paragraphs` merges both for `NoteCollector`; `ReadNote` appends
  `; endnotes: X notes, Y linked, Z pairs rejected` only when an endnote pair was accepted or rejected, rejections
  logged with their fit. Rule `Reading.PdfEndnotes` examples 1, 2.
  *Verification:* the examples green with `[^n]` marks and the notes at the chapter end; `Reading.feature:999` and
  the whole Reading feature green.
  *Done:* `PdfEndnoteLinking.cs` (Build = runs + pre-scan + pairing; `ForPage(i)` is the `IEndnotePairing` of a page;
  `Finish` makes the `e{page}:{label}:{k}` notes of the marks actually consumed and takes their lines off the pages);
  `Link` 5-argument overload (the 4-argument one is unchanged and calls it); `PdfNote` prefix parameter;
  `PdfText.EndNotes`/`EndnoteReport`/`AllNotes`; real page widths from `PdfPageLayout.Width`. Only linked notes leave
  their page (a note without a mark or before a label gap stays text). Rejections are logged in the read note after the
  counts: `(rejected 60%/100%)`. Scenarios in the new rule `Reading.PdfEndnotes` (example 1 with 5 marks, because a
  pair under 5 needs a large pair nearby; example 2; a read-note and a rejection scenario). Full suite 1267 green.
- [x] **T9. Section heading rule (Q2).** The heading lines immediately above the first note of an accepted run are
  dropped only when every note of the run is linked; the diagram step. Rule `Reading.PdfEndnoteEnd` example 3.
  *Verification:* the example green both ways (fully linked: dropped; one note unlinked: kept).
  *Done:* the drop is in `PdfEndnoteLinking.Finish` (reading-order rows above the run's first note, heading size by
  `PdfHeadings`); scenarios in the new rule `Reading.PdfEndnoteEnd`. Full suite 1267 green.
- [x] **T10. Version, docs, overview.** `PdfReaderVersion` +1 with its comment; `docs/user-guide.md` lines 59 and 68; the
  descriptions of `Reading.PdfFootnotes` and `Reading.PdfFootnoteMarks` ("same page"): propose the wording, the user
  approves; regenerate `.doc/rules-overview.md`; `Meta` green.
  *Verification:* `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` green.
  *Done:* `PdfReaderVersion` 5 with its comment; `docs/user-guide.md` new "Endnotes" bullet and the "what can go wrong"
  line; build 0 warnings, 1267 green. No feature file changed, so no overview run. **Open sub-item (user):** the new
  wording of the `Reading.PdfFootnotes` and `Reading.PdfFootnoteMarks` descriptions (proposed in the T10 report).
- [x] **T11. Backlog.** Remove "PDF endnotes at the end of the book are not linked to their marks"; add "Buddhist
  Pilgrimage page footnotes missed: mark at 0.78 of the body size, limit 0.75" and "Notes chapter at the end with
  cross-chapter links".
  *Verification:* the entries in `.doc/plans-issues.md`.
  *Done:* endnotes entry removed; three entries added (Pilgrimage mark limit, Notes chapter, Dream Yoga lost label).
- [x] **T13. Row piece (manual check F1, Wallace).** A line on the baseline of the note's last line, to its right
  (within the column rejoin tolerance), has the run's size and is not bold, is part of that line: it joins the note's
  text and does not end the run. `PdfEndnotes.IsRowPiece`; unit test
  `ALineOnTheBaselineOfTheNoteLineToItsRightIsPartOfThatLine` (red before, green after); spec §3 point 4 to be updated.
  *Done:* Wallace (The Attention Revolution) now 122 notes, 122 linked, notes 1, 13, 25, 37 (`Satipatthana¯.. Sutta.`),
  49, 61, 73, 85, 97, 109 read against their marks; full suite 1268 green.
- [x] **T14. Paragraph indent inside a note (manual check F2, Dream Yoga).** A note may contain several paragraphs: a
  line indented up to 2 body sizes right of the continuation edge continues the note (`ParagraphIndentMaxBodySizes`),
  and a full-width line is no centred line (`CentredMaxWidthShare` 0.85 of the text width: equal margins alone are
  not enough). Unit tests `AnIndentedParagraphInsideANoteContinuesIt`, `AnIndentedLineAfterAClearGapOrAWideIndentEndsTheNote`,
  `AFullWidthIndentedLineIsNoCentredLine` (the last one red when the share rule is off).
  *Done:* Dream Yoga 92 notes, 92 linked, 0 pairs rejected (was 39); Wallace and the controls unchanged; full suite
  1271 green.
- [x] **T12 (manual, with the user). Guided manual check, PR A.** Diagnostic runner plus note counter (groups per book,
  first/last number): Wallace (1 group, 122 notes; notes 1–12 of p. 194 read in order), Dream Yoga (6 groups, 92),
  Schlütter and Magid unchanged, Beyond Belief control, one more book with endnotes from `J:\My Drive\Dharma`. Ten
  notes per book against the page images. Test data: copies in the scratchpad.
  *Verification:* counts in `manual-check.md` as expected; a wrong link is a finding.

## PR B — superior-figure marks (after PR A is merged; own branch and draft PR)

- [x] **B1 (admin).** Branch from `main`, commit this todo state, draft PR, marker `.version/pr-<N>`.
- [x] **B2. Glyph fields.** `PdfLetterInfo` gets optional trailing `GlyphRise`, `GlyphHeight` (0 = unknown) read from
  `letter.BoundingBox` in `PdfLayoutReader`; the six construction sites compile unchanged; `PdfScaleInvarianceTests`
  scales them with `k`.
  *Verification:* build without warnings (warnings are errors); existing tests green; a reader test sees the fields.
  *Done:* `PdfLetterInfo.GlyphRise`/`GlyphHeight` (trailing, default 0); reader test `TheReaderGivesTheGlyphBoxOfEveryLetter`; scale test letters carry them scaled with `k`.
- [x] **B3. Superior-figure mark.** `IsSuperiorFigure` (digit, `GlyphHeight > 0`, `GlyphRise ≥ 0.15 × Size`,
  `GlyphHeight ≤ 0.55 × Size`) and the branch in `IsRaisedDigit`/`AppendWithRaisedDigits`. Unit tests with hand-made
  letters; `Reading.PdfFootnoteMarks` examples 1, 2, 3.
  *Verification:* the unit tests and the examples green.
  *Done:* `PdfLetterInfo.IsSuperiorFigure` and its branch in `IsRaisedDigit`; unit tests in `PdfFootnoteMarksTests` (examples 1, 2, 3 and the thresholds); no `Reading.feature` scenario, because the in-memory PDF builder cannot raise a glyph; removing the branch fails two tests.
- [x] **B4. Version, overview.** `PdfReaderVersion` +1; regenerate `.doc/rules-overview.md`; full suite green.
  *Done:* `PdfReaderVersion` 6; the rules overview is unchanged (no feature file change); full suite 1280 green.
- [x] **B5 (manual, with the user).** Schlütter (9 groups, 918 notes), ten notes against the page images; the other books
  unchanged. Record in `manual-check.md`.
  *Done (2026-12-19):* Schlütter 918/918 linked, 0 pairs rejected (was 0 notes); ten notes compared with the page images by the user: ok. Wallace, Dream Yoga, Magid and Beyond Belief read identically on v5 and v6 (`manual-check.md`).
- [x] **B6. Review findings F1, F2, F6.** Tighter reader glyph test, boundary and guard tests for `IsSuperiorFigure`, doc comments reworded.
  *Done:* each new or tightened test fails with its mutation (Top instead of Bottom; `>` instead of `>=`; digit and size guards removed), then restored; full suite 1282 green. Phase 5 skipped by the user's decision.
