# Roast — PDF footnotes

Design options for footnote handling in PDF books (`bs-shortlist`, 2026-12-18). Facts: `facts.md`.

## Sketches

| # | Axis | Gist | Fate |
|---|---|---|---|
| S1 | No geometry | Last page lines that start with a note label whose label also occurs in the body | Not picked by the user |
| S2 | Geometry, drop | Smaller-size bottom block with a label is deleted | Not picked (S4 dominates it; content lost) |
| S3 | Geometry for notes only, chapter end | String pipeline stays; geometry finds note lines and marks, text matching removes/replaces them in the page string | Dropped after critique |
| S4 | Placement: in place | As S3, but the `[^n] note` stays right after the paragraph holding the page's last body line | Dropped after critique |
| S5 | Boldest: layout model | Line model (text, size, position) from PdfPig replaces the page string; notes and marks classified on it; reuses `SourceBlock` + `NoteCollector` | **Survives, with fixes** |

User picks for the critics: S5, S3, S4 (2026-12-18). Link required; user favours S5 (future format conversion).

## S3 — dropped

Critic findings (checked against the facts):
- **Serious, root cause:** marks and note lines are found in `page.Letters`, then must be located in the
  `ContentOrderTextExtractor` string by text matching. That string has its own spacing, hyphenation and line order;
  repeated words and `*` match in the wrong place. A failed match silently leaves the note in the text — today's bug.
- Serious: a raised digit that the extractor puts on its own line is dropped by `CleanPage` (`PdfBookReader.cs:116`)
  as a page number unless the placeholder logic runs before it.
- Serious: a placeholder in the text is seen by `EndsSentence`, `EndsHyphenated`, `FullWidths` and `Join`
  (`PdfBookReader.cs:101`, `:123`), changing paragraph splitting.
- Serious: the 9 pt table above the 9 pt note on Turning Point p40; Hiob p20 mark OCR'd as `'`.
- Minor: the geometry half is untested; not reusable for the planned format conversion.

Why dropped: the only fix for the root cause is to stop working on the page string, which turns S3 into S5.

## S4 — dropped

Critic findings:
- **Serious:** the same letters-to-string alignment problem as S3 (S4 also edits the `ContentOrderTextExtractor`
  string).
- **Serious:** notes in the middle of the text break the `Reading.Footnotes` convention (chapter end, `NoteCollector`):
  two conventions for one output; translation chunks put a note next to unrelated text, where the model may merge or
  drop it (the DOCX run already lost marks in 2 of 2 runs).
- Minor: a note emitted after a joined paragraph sits a page away from where it was printed, which defeats its own
  rationale; the page-end join must skip note paragraphs; bookmark `pageStarts` shift.
- Not a flaw: `EpubWriter.Body` links a mark to a note anywhere in the same chapter.

Why dropped: its distinct axis (placement) loses to the chapter-end convention, and its detection shares S3's root
flaw. Fixing that flaw makes it S5 with a worse placement.

## S5 — survives

Idea: per page a line model from PdfPig (`NearestNeighbourWordExtractor` → `DocstrumBoundingBoxes` blocks → their
`TextLines` in `UnsupervisedReadingOrderDetector` order); each line has text, dominant letter size and vertical
position. Body size = the most common letter size of the page. Footnote block = the bottom lines (above the page
number) below a gap > 1.5 × line pitch, size < 0.9 × body, first line starting with a label (`*`, `†`, `n.`, `n `);
each label line starts a new note. Body marks = raised small digits, or a `*`/`†` glued to a word. Output is
`SourceBlock`s (reference slot, `References`, `NoteKey`) through `NoteCollector.Collect`, so marks become `[^n]` and
notes `[^n] text` at the chapter end, as for DOCX/EPUB. The existing string heuristics (`SplitPage`, running headers,
page-end join) run over the body lines only. `PdfReaderVersion` → 3.

Critic findings and what happened to them:

| # | Finding | Severity | Outcome |
|---|---|---|---|
| 1 | A paragraph joined over a page end must merge two blocks' references; labels repeat per page | Serious | Fixed (F1) |
| 2 | Heuristic thresholds on two books; a misclassified line "vanishes" | Serious | Partly wrong: a note is moved, not deleted. Fixed (F2) |
| 3 | OCR'd marks (`'` on Hiob p20) stay unmatched, so no link | Serious | Accepted as a residual flaw (F6), user to confirm |
| 4 | Several `*` per page; legitimate asterisks | Serious | Fixed (F3) |
| 5 | Scope: rewrites `Read` and the test step; the PdfPig layer has no test | Serious | Fixed for tests (F4); the scope is the price of the option |
| 6 | Bookmark targets shift | Minor | Fixed (F5) |
| 7 | Docstrum is slower than content-order text | Minor | Kept; measure in Phase 3 |
| 8 | `PdfReaderVersion` 3: every PDF run shows drift | Minor | Kept (by design) |
| 9 | Model fields for future conversion are YAGNI now | Minor | Kept: model holds only what this feature uses |

Fixes (checked by a second critic: all hold, with the notes below):
- **F1** Note keys are page-scoped (`p{page}:{label}:{k}`). The reference stays the one-char `SourceBlock.ReferenceSlot`
  in the text, so the page-end join stays string concatenation; `References` are concatenated in slot order;
  `EndsSentence`/`EndsHyphenated` test the text with slots removed. Check: the slot must survive `CleanPage`,
  `SplitPage`, the header detector and `FullWidths`; `[^n]` appears only after `Collect`, as today.
- **F2** Nothing is deleted: a note without a matched mark still goes to the chapter end; a candidate block failing any
  test stays body text (today's behaviour). The reader logs per book: notes found, marks matched.
- **F3** A body `*`/`†` is a mark only when the same page has a footnote block with that label; the k-th mark of a
  label pairs with the k-th note of that label on the page.
- **F4** Specs build small real PDFs in memory with PdfPig's `PdfDocumentBuilder` (exists in 0.1.16, verified in the
  NuGet cache) and read them through `PdfBookReader.Read`; one test has a table above a footnote. The string-level
  scenarios stay (body size by default).
- **F5** Bookmarks use the block positions returned by `NoteCollector.Collect`. The note's chapter is the chapter of its
  mark's paragraph.
- **F6** An unmatched note (mark lost by OCR) is at the chapter end without a link; the count is in the log.

Open risks raised by the fix check (for spec §4):
- A footnote that continues on the next page (its continuation has no label).
- A page that holds only notes (no body size).
- A body line at about 0.9 × body size (a block quote) — protected by the gap and label tests, needs an example.
