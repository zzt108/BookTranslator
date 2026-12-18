# Todo — PDF footnotes and layout model

Spec: `spec.md` (reviewed in `spec-review.md`). One PR, branch `feature/pdf-footnotes`. Feature file for every test
task: `tests/BookTranslator.Specs/Features/Reading.feature`. Tasks run in this order; each ends with a green
`dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx`.

Order idea: the footnote fix (the original bug) comes first and gets its own mid-way manual check; headings,
chapters and indent follow.

## Setup

- [x] **T1. PR marker.** Create `.version/pr-<N>` (empty) with the draft PR's number; it goes in with the first Phase 3
  commit. **Verification:** the file exists, the version display shows `v<major>.<N>` after a build.

## Test scaffolding and the line model

- [x] **T2. Step `Given a source PDF with the lines:`** in `Steps/PdfSteps.cs` (columns `page`, `line`, optional `size`
  (default 12), `gap`, `x`; `{1}` = raised 6 pt `1`), writes a real PDF with `PdfDocumentBuilder`, then `When the
  source book is read` as with the existing PDF steps. **Verification:** one new scenario under
  `Reading.PdfParagraphs` (rule P0, plain two-page text, same paragraphs as today through the old reader) is green.
- [x] **T3. Line model `PdfLayout.cs`:** `PdfLetterInfo`, `PdfWord`, `PdfLine`, `PdfPageLayout`, `PdfBookLayout` (spec
  3.1), no PdfPig types. **Verification:** builds; used by T4.
- [x] **T4. `PdfLayoutReader`:** `PdfDocument` → `PdfBookLayout` (Docstrum words/blocks, reading order, bold/italic
  from font name or flags, size-0 letters and null font name safe) with the per-page fallback to content-order text and
  a log line (spec 3.2). **Verification:** the T2 scenario reads through it; a unit check with a page whose analysis
  throws still reads the book (spec §5 "Fallback").
- [x] **T5. `PdfBookMetrics`:** `BodySize`, `LinePitch`, per page `SteadyLeft` (spec 3.3). **Verification:** unit
  checks on a hand-made `PdfBookLayout` (jittered sizes 10–11 pt → body 11 pt bin; ragged page → no `SteadyLeft`).

## Reader core

- [x] **T6. Reader on the line model.** Internal `Paragraphs(PdfBookLayout, TextRules) : List<SourceBlock>`; the public
  `PdfPagesToParagraphs(string…)` becomes the adapter over synthetic geometry-less lines; `Visible(text)` helper, `Join`
  slot-aware; `SourceBlock.Page`; `Read` uses the layout; `PdfReaderVersion` 2 → 3 (spec 3.7, F6, F7). Geometry-less
  input switches the new rules off. Note from T4: fallback lines have size 0 (no geometry); treat size 0 as body size. **Verification:** every existing PDF scenario (`Reading.PdfParagraphs`,
  `PdfHeadings`, `PdfPageJoin`, `PdfRunningHeaders`, `Toc`, drift scenarios) is still green, unchanged.
- [x] **T7. Loose notes in `NoteCollector`:** `SourceBlock.LooseNotes`; `Collect` writes them after the block's own
  notes with the next number and no mark (spec F1). **Verification:** all existing `Reading.Footnotes` scenarios are
  green; the new scenario F7 follows in T10.

## (a) and (d): zones, footnotes, marks

- [x] **T8. `PdfPageZones` (page numbers, running headers).** Zones above/below gaps with the first/last line fallback;
  digits-only page numbers; repeated header/footer by position (spec 3.4 steps 1–2). **Rule:** `Reading.PdfRunningHeaders`
  (R1–R7). **Verification:** scenarios R1–R7 green, the old running-header scenarios unchanged.
- [x] **T9. `PdfFootnotes`, part 1: mark detaching and notes.** Detach raised marks before the zones; footnote block
  (gap, size, label), notes joined per label, continuation after an unfinished note (spec 3.4 step 3, 3.6 notes).
  **Rule:** `Reading.PdfFootnotes` (F1–F8), `Reading.PdfPageJoin` (J1). **Verification:** scenarios F1–F8 and J1 green;
  the same page with `Jung wrote{1} that` / `it was late.` joins into one sentence.
  Done: new step `When the source PDF is read with its notes` — `Read` does not pass the notes to `NoteCollector`
  before T13, so the step collects the reader's blocks and notes as one chapter itself (T13 can switch the scenarios
  to `When the source book is read`). Note texts are checked in `Units/PdfFootnotesTests` until T10 writes them.
- [x] **T10. `PdfFootnotes`, part 2: marks, pairing, loose notes, `ReadNote` counts.** Body marks (raised digit, `*`
  `†`), k-th mark ↔ k-th note per page, `[^n]` through `NoteCollector`, loose notes (spec 3.6). **Rule:**
  `Reading.PdfFootnoteMarks` (M1–M7), F7. **Verification:** scenarios M1–M7 and F7 green.
  Done: marks in `PdfFootnoteMarks`; `PdfText.Linked` is the linked count (notes found = `Notes.Count`). The step
  `Given a source PDF with the lines:` takes any digits as a mark (`{2}`), needed for M4. `Read` strips the slots
  and writes no notes until T13.
- [x] **T11. Mid-way manual check, with the user (the footnote fix only).** Copies of "Antwort auf Hiob" and "The
  Turning Point" as test books; check M1, M2 and M4 of spec §5 (sentence over the page end whole, notes at the chapter
  end, `holistic,[^n] and`, header and `38` gone). Thresholds (`FootnoteSizeRatio`, `GapPitches`, …) are tuned here.
  (manual, with the user) **Verification:** the notes and marks in the output and the log line `PDF footnotes: …` match
  `manual-check.md`; a mismatch is a finding and this task stays open.
  Since T13a the notes and marks flow through `Read` (page-group chapters, notes at the chapter end); the log line
  `PDF footnotes: …` comes with T15, so it can only be checked after T15 (moved to T18). Run 2 (build `646e40f`, 2026-12-18): M1 and M2 pass, see `manual-check.md`.
  Tuned after the first run (2026-12-18): `PdfFootnoteMarks.MarkRise` 1.0 → 0.5 pt (OCR marks raised by 0.95–1.0 pt);
  new `PdfLayoutReader.LineSplitRatio` 0.5 (a line whose words stand on baselines > 0.5 × its size apart is split;
  small mark words join the nearest part). Open: OCR marks on the baseline (rise 0) need a spec decision.

## (b), (c), (e): headings, chapters, indent

- [x] **T12. `PdfHeadings`:** size headings, level clusters, drop caps, body-size headings (spec 3.5).
  **Rule:** `Reading.PdfHeadings` (H1–H8). **Verification:** scenarios H1–H8 green; H7 shows today's scenarios
  unchanged.
  No fixed pt thresholds (2026-12-18): `ClusterWidth` 1 pt → `max(SizeJitter, 0.1 × BodySize)`; `MarkRise` -0.5 pt →
  `MarkDropRatio` 1/24 × body; `SizeBin` 0.5 pt → 1/24 × median letter size; `SteadyTolerance`/`EdgeTolerance` 2 pt →
  `EdgeToleranceRatio` 1/6 × body.
  T18 TOC noise: body-size headings get a level only when they stand like one (`PdfBodyHeadings`: not below body −
  cluster width, own row, no short-line neighbour); `PdfLineRows.SameRowPitchShare` 0.5 × pitch; heading rows read
  top-down; running headers must match in size (cluster width). Scenarios H9, H10, R8.
- [x] **T13a (done early). `Read` wires `NoteCollector` and bookmark TOC positions.** Page-group chapters go through
  `NoteCollector.Collect` (notes at the chapter end, `[^n]` marks); a bookmark targets the first placed block starting
  on its page or later, at its position from `Positions` (no `pageStarts`). **Verification:** the footnote scenarios
  (F, M, J1) read through `When the source book is read`; the interim step `When the source PDF is read with its
  notes` is removed; Toc scenarios unchanged and green.
- [x] **T13. Chapters and TOC (rest).** `HeadingChapters.Build` returns the positions; `Read` chooses headings or page groups;
  bookmark TOC from `Positions` (page groups: done in T13a); summary comment (spec 3.8). **Rule:** `Reading.PdfChapters`
  (C1–C3), `Reading.Toc` (C4, C5). **Verification:** scenarios C1–C5 green; EPUB/DOCX/Markdown chapter scenarios
  unchanged.
- [x] **T14. Indent rule:** first-line indent starts a paragraph on a page with a steady left edge (spec 3.7).
  **Rule:** `Reading.PdfParagraphs` (P1–P5). **Verification:** scenarios P1–P5 green.

## Plumbing, UI hint, docs

- [x] **T15. `ReadNote`:** `Book.ReadNote`, `BookSource`, `TranslationRun` result (default null, every constructor
  call checked), `JobRunner` logs it as information (spec §2; log only). **Verification:** a scenario reads a PDF with
  two notes, one mark lost → `PDF footnotes: 2 notes, 1 linked`; a non-PDF gives null.
- [x] **T16. `SourceTab.razor`:** the "PDF pages per chapter" label/hint says it applies only to a PDF without
  headings. **Verification:** builds; the text shows in the app (checked in T18).
- [x] **T17. Rules overview.** Regenerate `.doc/rules-overview.md` (command in `CLAUDE.md`), `Meta` scenarios green.
  **Verification:** overview lists the new and changed rules; `dotnet test BookTranslator.slnx` all green.
- [x] **T18. Guided manual check, full (with the user).** M1–M5 of spec §5 on the two real books: chapters and TOC,
  0 page ends still cut by a footnote, reading time before/after (judge the cost of the layout analysis; if the
  import check is slow, make `EnsureBook` read only the first pages). (manual, with the user) **Verification:** all
  outcomes recorded in `manual-check.md`.
- [x] **T19. Docs.** `.doc/plans-issues.md`: close "Footnotes of a PDF book break sentences…", update "PDF
  leftovers"; add the backlog entries for bold/italic and tables/multi-column; user guide section on PDF sources if it
  describes chapters per N pages. **Verification:** the entries read right; no stale "pages per chapter" text.

## Follow-ups from the Phase 4 and 5 reviews (`review.md`, `test-quality.md`)

Same rules as above: each task ends with a green `dotnet build BookTranslator.slnx` and `dotnet test
BookTranslator.slnx`. Tasks T20-T24 come from `test-quality.md`; the Phase 6 findings (`dry-solid.md`) may add more.

- [x] **T20. Testable baseline split (Q1, C1).** Move the splitting of an analysed line whose words stand on two
  baselines out of `PdfLayoutReader.ToLines` into a pure function over `PdfWord` lists (no PdfPig `TextLine`), keep the
  behaviour (`LineSplitRatio`, small mark words join the nearest row). Add unit checks with hand-made words: two
  baselines, a raised mark between them, one baseline (no split). Fix the comment of the scenario `Two tight note lines
  read as one line are told apart by their baselines` so it says what it guards. **Rule:** `Reading.PdfFootnotes`.
  **Verification:** the new unit checks are green; with the split code removed they go red (break check, show the
  non-empty `git diff` first); coverage of `PdfLayoutReader.cs` lines 93-103 is no longer 0.
- [x] **T21. A mark inside a ligature word (C2).** Test first: a word whose letter list is shorter than its text (`fi`
  as one letter) with a raised `1` after it. Then decide with the user: align letters and characters (ligature table)
  or accept and count the loss. **Rule:** `Reading.PdfFootnoteMarks`. **Verification:** the scenario or unit check is
  green after the decision; `PdfFootnoteMarks.cs` lines 92-94 are covered or the acceptance is written in `spec.md`
  section 4.
- [x] **T22. Delete dead code (C3).** Remove `PdfBookMetrics.IsBodySize` and, if nothing else uses them, `Bin` and
  `_binWidth`. **Verification:** build and all tests green; `Grep` finds no use of the removed names.
- [x] **T23. Chinese geometry scenario (Q2).** One scenario with Chinese lines on a generated PDF under
  `Reading.PdfFootnotes`: a note below a gap and a sentence over a page end; or, if the user decides to accept the gap,
  write the reason in `spec.md` section 4 and skip the scenario. **Verification:** scenario green, or the reason is
  written.
- [x] **T24. Rename a scenario (Q3).** `A note without a mark leaves the text` -> `A note without a mark is written at
  the chapter end, unlinked`; regenerate `.doc/rules-overview.md` if it lists scenario titles. **Verification:** build and
  tests green, `Meta` scenarios green.

## Refactorings from the Phase 6 review (`dry-solid.md`, D1-D4)

Behaviour does not change; the existing tests (`Reading.feature`, `PdfScaleInvarianceTests`, `Units/Pdf*Tests.cs`) are the
protection. Each task ends with a green `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx`. Order:
T25 together with T22 first, then T26, T27, and T28 after T20 (its seam).

- [x] **T25. One size tolerance in `PdfBookMetrics` (D4).** Add `PdfBookMetrics.SizeTolerance`
  (`max(SizeJitter, MinClusterWidthRatio * BodySize)`) and move `HeadingSizeRatio` and `MinClusterWidthRatio` next to
  it; the callers (`PdfPageZones`, `PdfBodyHeadings`, `PdfHeadings`) stop passing the `(BodySize, SizeJitter)` pair;
  `PdfBookMetrics` no longer reads `PdfHeadings`. Do T22 (delete `IsBodySize`) in the same change. **Verification:**
  `PdfBookMetricsTests`, `PdfHeadingsTests`, `PdfScaleInvarianceTests` and the `Reading.PdfHeadings` scenarios green,
  unchanged; `PdfBookMetrics.cs` references no other `Pdf*` class.
- [x] **T26. Move the text helpers out of `PdfBookReader` (D2).** New internal `PdfStrings` with `Visible`, `Join`,
  `Collapsed`, `EndsHyphenated`, `WithoutWatermark`; `NoteCollector.Clean` uses its slot removal, `HeaderKey` and
  `AddBookmarks` use `Collapsed`; the `Pdf*` classes depend on `PdfStrings`, not on the reader. Rename the direct calls
  in the unit tests. **Verification:** all tests green; no `Pdf*` class other than `PdfBookReader` references
  `PdfBookReader`.
- [x] **T27. One page stack and gap test (D1).** New `PdfPageStack` built from `(lines, linePitch)` with `Order` and
  `Gaps`; `PdfPageZones.Zones` and `PdfFootnotes.Block` use it; `GapPitches` moves into it. **Verification:**
  `PdfPageZonesTests`, `PdfFootnotesTests`, `Reading.PdfFootnotes` and `Reading.PdfRunningHeaders` scenarios green,
  unchanged.
- [x] **T28. One "small letters" predicate (D3), after T20.** One predicate on the line model (letters smaller than
  `MarkSizeRatio` x size); `PdfFootnotes.IsMarkLine`, `PdfLayoutReader.IsSmall` and `PdfFootnoteMarks.IsRaisedDigit` call
  it, and the layout reader stops reading a constant from the footnote class. **Verification:** `PdfFootnotesTests`,
  `PdfFootnoteMarksTests`, `PdfLayoutReaderTests` (with the T20 unit checks) and `Reading.PdfFootnoteMarks` green.
