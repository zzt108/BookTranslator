# Facts — PDF footnotes

Fact pack for the design options (`bs-shortlist`). Measured 2026-12-18 with a scratch PdfPig 0.1.16 probe.

## Requirement

Backlog (`001 issue.md`): "footnotes leave the running text (like `Reading.Footnotes` for EPUB/DOCX) and the sentence
is whole." Open points named there: block detection "without geometry", matching the marks in the text, where the
notes go.

## How the PDF reader works today

- `src/BookTranslator.Core/Books/PdfBookReader.cs:28` — each page becomes one string via
  `ContentOrderTextExtractor.GetText(page)`; geometry and font sizes are thrown away at this point.
- `PdfPagesToParagraphs(IReadOnlyList<string> pageTexts, TextRules)` (`:72`) is the testable core: `CleanPage` (drops
  bare-number lines `^\d{1,4}$` and the watermark), `DropRunningHeaders`, `FullWidths`, `SplitPage` (paragraphs and
  headings per page), then the page-end join (`:84-90`): the last paragraph of a page is joined with the first of the
  next page unless it ends a sentence or a heading is involved.
- Chapters = groups of `pagesPerChapter` pages by the page where a paragraph starts (`:30-33`). A joined paragraph
  belongs to the page where it starts.
- `PdfReaderVersion = 2` (`:14`) is part of the run fingerprint; raising it marks existing PDF runs as drift (their
  chunks stay until "Re-run from scratch").
- Tests: rules `Reading.PdfParagraphs`, `Reading.PdfRunningHeaders`, `Reading.PdfHeadings`, `Reading.PdfPageJoin` in
  `tests/BookTranslator.Specs/Features/Reading.feature`; the step `Given a PDF page with the lines:` (`page`, `line`
  columns) builds page strings and calls `PdfPagesToParagraphs` (`tests/BookTranslator.Specs/Steps/ReadingSteps.cs:35-50`).
  No test opens a real PDF.

## Footnote convention elsewhere

- `Reading.Footnotes` (`Reading.feature:615`): a reference becomes `[^n]` in its paragraph, numbered from 1 through the
  book; the note becomes one paragraph `[^n] text` at the end of the chapter that refers to it; a chapter left empty is
  dropped. Implemented for EPUB/DOCX/Markdown by `NoteCollector.Collect` (`Books/NoteCollector.cs`) over `SourceBlock`s
  with `References` and `NoteKey`.
- `FootnoteMarks` (`Books/FootnoteMarks.cs`): `[^n]` regex helpers.
- `EpubWriter.Body` (`Books/EpubWriter.cs:90-120`): a mark whose note is in the same chapter links to it (`<aside
  epub:type="footnote">`); a mark without a note, or a note without a mark, stays plain text.
- `FootnoteMarkCheck` (`Translation/FootnoteMarkCheck.cs`): warns when a translated chunk has other `[^n]` counts than
  its source; never retries. Backlog: a DOCX book lost its `[^n]` marks in 2 of 2 real-model runs (cause unknown).

## Measured on the real PDFs

"Antwort auf Hiob" (145 pages, scanned with an OCR text layer, German, Fraktur-free):
- Body lines 10.6 pt, line pitch ~13 pt. Footnote lines 8.4–8.5 pt, at the page bottom, below a gap of ~29 pt
  (p20: last body line y=104, first note line y=75). Page number below (y=39, 9.6–10.6 pt, already dropped as a bare
  number line).
- Notes start with `n.` (`1. Sach. 4, 10. …`, `2. Ps. 89 …`, `3. Satan ist …`); a note can wrap over several lines;
  numbering seems to run on through the book or chapter (p20 has 1, p22 has 2 and 3).
- Reference marks in the body are superscript digits in a much smaller size: p22 `2` at 4.8 pt (its own baseline,
  1 pt above the body line; in the content-order text it may come out as a separate bare `2` line, which `CleanPage`
  then drops as a page number), `3` at 6.5 pt inline (`Zweifelsgedanken 3, beeinflussen`). On p20 the OCR turned the
  mark into `'` (`schweifen“'`) — no digit, no small size: the mark cannot be matched there.
- In the content-order text the note lines come after the last body line and before the page number, so today they
  sit between the two halves of the sentence that runs over the page end.

"The Turning Point" (Bantam 1984, OCR text layer, English):
- Body 12 pt; footnotes 9 pt at the page bottom, starting with `* ` (p40: `* The term "holistic," …`), wrapping over
  2–3 lines. At least 13 pages with `*` notes (p32, 40, 45, 57, 75, 93, 105, 108, 112, 117, 118, 120, 125, …).
- The reference is a plain `*` glued to the word in body size: `holistic,* and nonlinear.`
- The same page has a table in 9 pt (`YIN YANG` … 8 rows) just above the footnote: small font alone does not mark a
  footnote.
- Running header in 10 pt (`CRISIS AND TRANSFORMATION`), page number 10 pt.

## Limits and decisions already made

- Core has no Windows or UI dependency; PdfPig is already referenced by Core.
- The PDF reading feature accepted leftovers (backlog "PDF leftovers after the page-end fix"); footnotes were moved out
  of its scope into this feature.
- A split **between** sentences is harmless for translation, a split **inside** one is damage (`.doc/26-12-12 PDF
  reading/spec.md` §1). The page-end join steps over nothing today.
- Any change in how a PDF is cut into paragraphs must raise `PdfReaderVersion`.

## PdfPig layout analysis (measured for S5)

`NearestNeighbourWordExtractor` → `DocstrumBoundingBoxes` (page segmenter: groups lines into blocks) →
`UnsupervisedReadingOrderDetector`, PdfPig 0.1.16, no extra package:
- Hiob p20: 5 blocks — body (10.6), OCR junk `li` (9.8), body (10.6), **footnote block alone** (8.4, 2 lines), page
  number. p22: body (32 lines), **footnote block alone** (8.5, both notes 2 and 3 in one block), page number.
- Turning Point p40: 3 blocks — the running header **merged into the body block** (10 pt line inside a 12 pt block),
  the 9 pt table **and the 9 pt footnote merged into one block**, page number. So blocks alone do not separate a
  footnote from a same-size table above it; line-level checks (gap, first line starts with a mark) are still needed.
- A block does not split paragraphs inside the body (p22: one 32-line block); the paragraph heuristics of `SplitPage`
  stay needed.
- Every line keeps its words, letters, `PointSize`, `FontName` and bounding boxes.

## User direction (2026-12-18)

- Critics for S5, S3, S4. A clickable link is required (`[^n]` mark + note, like DOCX).
- The user strongly favours S5: "baromira zavar a rossz PDF konverzio. Az app jovobeli funkcioja formatum konverzio is
  lesz." (the bad PDF conversion bothers them a lot; format conversion will be a future feature of the app). So a
  better PDF model has value beyond footnotes.
- Example Mapping: yes.

## Whole-book layout statistics (for scope B, measured 2026-12-18)

Per text line (words grouped by baseline): dominant size rounded to 1 pt, dominant font, left edge rounded to 5 pt.

"Antwort auf Hiob":
- Sizes: 10 pt 3130 lines, 11 pt 1626 (body 10.6 falls on both sides of the rounding), 9 pt 334, 8 pt 262 (notes),
  12 pt 15, larger only on title pages and single letters.
- Fonts carry style: Times-Roman 5356 lines, Times-Italic 60, Times-Bold 4, Helvetica 18.
- **Drop caps**: single big letters at the start of a chapter (p7 `M` 31 pt, p13 `D` 29 pt, p125 `I` 29 pt) — the rest of
  the word is on a body line.
- Chapter numbers in roman at 13 pt (p123 `XX`).
- Left edges alternate between odd and even pages (25 and 55 pt); a first-line indent is ~+11 pt (p20: 60 → 71).

"The Turning Point":
- Sizes: 12 pt 11345 lines, **10 pt 3979 and 11 pt 3457** — the OCR layer's sizes are noisy; many body lines come out
  at 10–11 pt (≈ 0.83–0.92 × body). Notes 9 pt. Headings 17–20 pt, title pages up to 59 pt.
- **One font only: `GlyphLessFont`** (the invisible OCR text layer): no bold or italic information at all.
- Left edges are noisy too: continuation lines of one paragraph at x 58, 71, 77 (p40), so a first-line indent cannot be
  told from OCR jitter.
- Running header at 10 pt on top of the page (`CRISIS AND TRANSFORMATION`).

Consequences:
- Size thresholds must be relative to a body size taken over the book (or many pages), not one page, and tolerate
  OCR jitter; the footnote test cannot rely on size alone (gap + label stay required).
- Bold/italic exist only in PDFs with real fonts; OCR-layer PDFs give none.
- Today's chapters are page groups (`pagesPerChapter`); `Books/HeadingChapters.cs` already cuts chapters at headings
  for other formats.
