# Spec — PDF footnotes and layout model

Status: Phase 1, spec review findings F1–F11 (`spec-review.md`) applied 2026-12-18; one PR. Design S5 (`roast.md`), scope B (a–e) as decided in `001 issue.md`. Rule wording approved in the chat
on 2026-12-18 (Hungarian drafts; the English wording below says the same and is the one that goes into the feature
files).

## 1. Context & Goal

`PdfBookReader` turns every PDF page into one string (`ContentOrderTextExtractor`) and throws away font sizes and
positions. A footnote at the bottom of a page therefore stays in the running text, between the two halves of a
sentence that runs over the page end, and blocks the page-end join. Seen on almost every page of "Antwort auf Hiob"
and on the `*` notes of "The Turning Point".

Goal: the PDF reader works on a **line model** (each text line with its words, letters, sizes, fonts and position)
instead of page strings, and uses it now for:

- **(a) Footnotes:** a footnote block leaves the running text; its reference marks become `[^n]`, its notes
  `[^n] text` at the chapter end, as `Reading.Footnotes` does for EPUB/DOCX/Markdown. A note continued on the next
  page is joined to its start.
- **(b) Headings by size:** a line clearly larger than the body is a heading with a level from its size; drop caps
  are joined to their word.
- **(c) Chapters and TOC from headings:** chapters start at the top heading level (`HeadingChapters`); the TOC is the
  PDF's bookmarks when it has any, else its headings. Without headings: page groups as today.
- **(d) Running headers, footers and page numbers by position** (zones above and below the body).
- **(e) Paragraph start by first-line indent** where the page's left edge is steady.

The line model holds everything PdfPig gives per line, so the planned format conversion can build on it.

Out of scope (backlog, 2026-12-18): bold/italic carried into the translation; tables and multi-column pages. Still
open from `.doc/26-12-12 PDF reading/`: a Chinese page ending inside a quote, German closing quotes, `)`/`]` at a page
end, a hyphen inside a line merged by the extractor.

Principle (unchanged): a split **between** sentences is harmless, a split **inside** one is damage. Every new rule
falls back to today's behaviour when its evidence is missing; nothing is deleted on a guess (a doubtful block stays
text).

## 2. Affected Files

Production (`src/BookTranslator.Core/Books`):
- `PdfLayout.cs` (new) — the line model: records `PdfLetterInfo`, `PdfWord`, `PdfLine`, `PdfPageLayout`,
  `PdfBookLayout`; no PdfPig types in it.
- `PdfLayoutReader.cs` (new) — the only code that calls PdfPig's layout analysis: `PdfDocument` → `PdfBookLayout`.
- `PdfBookMetrics.cs` (new) — book-level body size, line pitch; per page the steady left edge.
- `PdfPageZones.cs` (new) — per page: header zone, footer zone, page numbers, footnote block, body lines (d, a).
- `PdfHeadings.cs` (new) — size headings, levels, drop caps (b).
- `PdfFootnotes.cs` (new) — raised-mark detaching (before the zones), notes from footnote blocks, continuation, body
  marks, pairing, loose notes (a).
- `PdfBookReader.cs` — `Read` orchestrates the steps; one internal core `Paragraphs(PdfBookLayout, TextRules) :
  List<SourceBlock>` works on lines; the public `PdfPagesToParagraphs(IReadOnlyList<string>, …)` stays as the adapter
  for the string-level scenarios (it builds synthetic geometry-less lines and maps the blocks to `PdfParagraph`);
  `SplitPage`, `DropRunningHeaders`, `FullWidths`, `Join` keep their rules and work on lines; `Visible(text)` helper
  (text without reference slots); bookmark TOC takes block positions instead of `pageStarts`; `PdfReaderVersion` 2 → 3.
- `HeadingChapters.cs` — callable for PDF too (page-group fallback when no heading has a level); `Build` also returns
  the block positions (for the bookmark TOC); summary comment.
- `NoteCollector.cs` — collects `SourceBlock.LooseNotes` (notes without a mark in the text) after the block's own
  notes, same numbering; otherwise unchanged; used by the PDF path.
- `SourceBlock.cs` — `Page` (1-based, PDF only) so chapters and bookmarks can be placed by page; `LooseNotes` (note
  keys of the block's page that no mark refers to).
- `Book.cs` — optional `ReadNote` (one line, e.g. `PDF footnotes: 42 notes, 38 linked`), null for other formats.

Production (`src/BookTranslator.Core/Translation`, `Jobs`):
- `ChunkedBook.cs` — `BookSource` carries `Book.ReadNote`.
- `TranslationRun.cs` — the result carries `ReadNote` (as `TitleNote`); every place that constructs the result record
  is checked (new positional parameter, default null).
- `Jobs/JobRunner.cs` — logs `ReadNote` as information, next to `TitleNote`. Log only: `JobPanel.razor` does not show
  it.

App (`src/BookTranslator.App`):
- `Components/ProjectTabs/SourceTab.razor` — the "PDF pages per chapter" field says it applies only to a PDF without
  headings (label or hint text).

Tests (`tests/BookTranslator.Specs`):
- `Features/Reading.feature` — new rules `Reading.PdfFootnotes`, `Reading.PdfFootnoteMarks`, `Reading.PdfChapters`;
  changed `Reading.PdfParagraphs`, `Reading.PdfRunningHeaders`, `Reading.PdfHeadings`, `Reading.PdfPageJoin`,
  `Reading.Toc`.
- `Steps/PdfSteps.cs` — new step `Given a source PDF with the lines:` (columns `page`, `line`, optional `size`,
  `gap`, `x`; `{1}` in a line is a raised small `1`), writing a real PDF with `PdfDocumentBuilder`.
- `Steps/ReadingSteps.cs` — `Given a PDF page with the lines:` keeps using the string adapter.
- `.doc/rules-overview.md` — regenerated.

Docs: `.doc/plans-issues.md` (close the backlog entry, update "PDF leftovers"), user guide section on PDF sources if
it describes chapters per N pages.

## 3. Architecture & Data Flow

### 3.1 Line model (`PdfLayout.cs`)

- `PdfLetterInfo(char Value, double Size, string Font, bool Bold, bool Italic, double Left, double Baseline)`.
- `PdfWord(string Text, IReadOnlyList<PdfLetterInfo> Letters, double Left, double Right, double Baseline)`.
- `PdfLine(string Text, IReadOnlyList<PdfWord> Words, double Size, string Font, bool Bold, bool Italic, double Left,
  double Right, double Top, double Bottom, double Baseline)` — `Size`/`Font` are the dominant ones of its letters.
- `PdfPageLayout(int Number, double Width, double Height, IReadOnlyList<PdfLine> Lines)` — lines in reading order.
- `PdfBookLayout(IReadOnlyList<PdfPageLayout> Pages)`.

Immutable records, no PdfPig types: the classifier code and its tests do not need a PDF.

### 3.2 Reading the layout (`PdfLayoutReader.Read(PdfDocument) : PdfBookLayout`)

Per page: `NearestNeighbourWordExtractor` → `DocstrumBoundingBoxes` blocks → `UnsupervisedReadingOrderDetector`
order → each block's `TextLines` → `PdfLine`. A raised small digit that PdfPig puts on its own line is kept as its own
`PdfLine` (the mark step attaches it before the zones, 3.6). Empty pages stay as pages without lines (page numbers
count). `PdfPageLayout.Lines` are in reading order (right for body text); the zone step sorts a copy by position
(`Top` descending) because gaps are measured on the page's vertical stack.
**Fallback:** if the analysis of a page throws or finds no line, that page is read with `ContentOrderTextExtractor`: one
`PdfLine` per text line, no geometry (size = body, no zones, marks or notes), and a log line names the page. This keeps
`EnsureBook` (import check, `ProjectStore.cs:93`) from refusing a book that imports today.
Bold/italic come from the font name (`Bold`, `Italic`, `Oblique`) or the letter's font flags; an OCR layer
(`GlyphLessFont`) gives neither.

### 3.3 Metrics (`PdfBookMetrics`)

- No rule threshold is a fixed number of points: each is derived from the book's own sizes or is a share of
  `BodySize` / `LinePitch`, so the same page scaled to another body size reads the same.
- `BodySize`: the most common letter size of the book, by letter count: letters are binned in bins of 1/24 of the
  book's median letter size (`SizeBinRatio`; 0.5 pt at 12 pt), and the body size is the median letter size of the
  fullest bin. Book-wide, not per page (OCR size jitter, "The Turning Point": many body lines at 10–11 pt for 12 pt).
- `SizeJitter`: how much one printed size wobbles in this book's extraction: half the spread of the central 80 % of
  the letter sizes within `HeadingSizeRatio` of `BodySize` either way (0 for a PDF with one exact body size; "The
  Turning Point" 1 pt, "Antwort auf Hiob" 0.45 pt).
- `LinePitch`: median distance between baselines of consecutive body-size lines.
- Per page `SteadyLeft`: the most common left edge of the page's body lines when at least 80 % of them lie within
  `EdgeToleranceRatio` (1/6) × `BodySize` of it (2 pt at a 12 pt body); otherwise none (ragged OCR page).

### 3.4 Zones (`PdfPageZones`) — rules (d) and (a)

Runs after the raised marks are detached (3.6 step 1), so the line stack holds only real lines. Per page, bottom-up
and top-down:
1. **Page number:** a line in the top or bottom zone that holds only digits (1–4) is dropped. Zones = the lines
   above the first and below the last gap > 1.5 × `LinePitch` in the page's line stack, limited to two lines each;
   **without such a gap the zone is the page's single first or last line** (today's behaviour as the fallback, so a
   tight layout keeps working). Roman numerals are not page numbers. A digits-only line in the middle of a page is no
   longer dropped (it was before; a list number or a table cell stays text).
2. **Running header/footer:** a zone line whose text, digits ignored, is a zone line of the same zone on a page up to
   two pages away is dropped (today's rule, judged by position instead of first/last extracted line). The repeat must
   be about the same size: sizes at most the cluster width of 3.5 apart (T18: "The Turning Point" p17 `PREFACE` 16 pt
   above the 10 pt running headers `PREFACE` of p18-19 stays; so do `NOTES`, `BIBLIOGRAPHY`, `INDEX`).
3. **Footnote block:** the bottom lines below a gap > 1.5 × `LinePitch`, size < 0.85 × `BodySize`, first line
   starting with a label (`*`, `**`, `†`, `‡`, `n.`, `n ` with n = 1–3 digits). Without a label: a continuation only
   when the previous page with text ended with a footnote block **whose last note does not end a sentence** (or ends
   hyphenated) (else body: a caption or a complete note followed by a small block stays text). Labels outside this
   list (`①`, `[1]`, `(1)`) are not recognised; such a block stays text.
4. **Body:** everything else, in reading order.

The thresholds are named constants (`FootnoteSizeRatio`, `GapPitches`, …); Phase 3 checks them on both real books.

### 3.5 Headings (`PdfHeadings`) — rule (b)

- A body line with `Size` > 1.2 × `BodySize` is a heading line; consecutive heading lines of one level form one
  heading.
- Levels: heading sizes are clustered: from the largest down, a size at most the cluster width below the smallest
  size of the cluster before joins it. Cluster width = `max(SizeJitter, MinClusterWidthRatio × BodySize)`, with
  `MinClusterWidthRatio` = 0.1 (data-driven: an OCR book whose sizes wobble more gets wider clusters; a clean PDF
  still joins sizes within a tenth of the body size, 1.2 pt at 12 pt). Clusters found on at least two pages are
  levels 1, 2, … from the largest down. A cluster found on one page only (title page) gets the lowest level + 1.
  If no cluster spans two pages (a short PDF), the clusters are levels 1, 2, … from the largest down.
- Drop cap: a heading line of 1–2 letters, ≥ 2 × `BodySize`, whose vertical span overlaps the next body line(s) — it
  is prepended to the first word of the next body line without a space and is no heading.
- The lines of one heading are read in rows from the top down, each row from left to right (`PdfLineRows`): the
  layout analysis can misorder a title over several rows (T18: "The Turning Point" p101 gave `Ill Thought The
  Influence of Cartesian-Newtonian`, p190 `of Economics 7-The Impasse`). Two lines share a row when their baselines
  are less than `SameRowPitchShare` (0.5) × `LinePitch` apart.
- Body-size headings: today's short-line rule (`SplitPage`) stays: such a line is a paragraph of its own. It gets the
  lowest level + 1 only when the book has size headings **and** it stands like a heading (`PdfBodyHeadings`, T18): it is
  not smaller than `BodySize` − cluster width (the book's own size wobble), no other line shares its row, and neither
  the line above nor the line below it is such a short line. Else level 0 (no chapter or TOC effect, as in a book
  without size headings). T18 evidence, "The Turning Point": 61 of 89 TOC entries were level-4 short lines: the 9 pt
  yin/yang table (p40, a run of short lines), the 7 pt colophon (p6, `Q175.C246`, `SOI`, `81—16584` share one row),
  the 10 pt blurb attributions (p3 `— Los Angeles Times` shares the row of `science."`), the 10 pt notes and index
  (two columns), 8 pt figure labels (p85 `SPIN UP` / `SPIN DOWN`).

### 3.6 Footnotes and marks (`PdfFootnotes`) — rule (a)

- Step 1, before the zones (3.4): **detach raised marks.** A line whose letters are all < 0.75 × `BodySize`, are digits
  or `*†‡`, and which overlaps a body line vertically is removed from the line stack and attached to that body line
  (with its horizontal position). Only lines above the footnote block can carry marks: a note's own label (`1.` at
  the start of a small line below the gap) is never a mark.
- Notes: in a footnote block each label line starts a note; lines are joined with the page-join rules (de-hyphenate,
  `SentenceGlue`). A continuation block is joined to the last note of the page before. Key: `p{page}:{label}:{k}` (k-th
  note with that label on the page).
- Marks: in body lines, (1) a run of digits whose letters are < 0.75 × `BodySize` and whose baseline is not more than
  `MarkDropRatio` (1/24) × `BodySize` below the line's baseline (0.5 pt at a 12 pt body), so an OCR mark sitting on the baseline counts too, or a separate raised-digit line overlapping a body line vertically, attached at its horizontal
  position; (2) a `*`, `**`, `†`, `‡` glued to the end of a word — but only when the same page has a note with that
  label. The k-th mark of a label pairs with the k-th note of that label on the page. The mark is replaced by
  `SourceBlock.ReferenceSlot` and its key is added to the block's `References` in slot order.
- A mark without a note stays its printed text. A note without a mark is a **loose note**: its key goes into
  `LooseNotes` of the last body block of its page (the first body block after it when the page has none); the
  `NoteCollector` writes it at the end of that block's chapter with the next number and no mark in the text. A raised
  digit that is no mark (an exponent `x²`, or any small non-raised digit run) can pair wrongly when the page has a note with that label; accepted.
- Counts for `Book.ReadNote`: notes found, notes linked.

### 3.7 Paragraphs and page join (`PdfBookReader`)

- `SplitPage` runs over the body lines (text with slots); new: with a `SteadyLeft`, a line indented by 0.5–4 ×
  `BodySize` starts a paragraph when the previous line ends a sentence and the next line is back at `SteadyLeft`
  (within `EdgeToleranceRatio` × `BodySize`, the tolerance of 3.3) (rule e). Headings from 3.5 are paragraphs of their own.
- `EndsSentence`, `EndsHyphenated`, `ContinuesIn`, `FullWidths` see `Visible(text)`, the text **without** reference
  slots. `Join` removes the hyphen before any trailing slots (the slot stays, `References` stay in step) and glues
  with `SentenceGlue` after them.
- Geometry-less input (the string adapter, a fallback page) switches the size, zone, footnote, heading-by-size and
  indent rules off; the string-level scenarios behave as today.
- Page join as today, over body paragraphs only: footnote blocks are not in the body, so the join steps over them.
  Joining two blocks concatenates text and `References`.
- Each `SourceBlock` gets `Page` (where it starts) and `HeadingLevel`.

### 3.8 Chapters, notes, TOC

- Some block has `HeadingLevel` > 0 → `HeadingChapters.Build(blocks, notes)` (chapters at the top level used,
  `NoteCollector` inside). `Build` returns `(Chapters, Toc, Positions)`; `Positions` is what `Collect` gives.
- Else → page groups of `pagesPerChapter` by `Page`, then `NoteCollector.Collect(groups, notes)` (its `Positions`).
- TOC: PDF bookmarks when there are any — a bookmark targets the first block starting on its page or later (from
  `Positions`, no more counting of paragraphs); else the heading entries of `HeadingChapters`.
- A note goes to the chapter of the paragraph that holds its mark (a joined paragraph: the chapter where it starts);
  a loose note to the chapter of the last body block of its page.

### 3.9 SOLID notes

- SRP: PdfPig access in one class (`PdfLayoutReader`); each rule family in its own static class over the model; the
  reader only orchestrates.
- DIP/testability: classifiers take `PdfBookLayout`/`PdfPageLayout`, so they are testable without PDF bytes; the
  feature files still go through real PDFs (`PdfDocumentBuilder`) to cover `PdfLayoutReader`.
- OCP: format conversion later adds consumers of the model (bold/italic, tables) without touching the classifiers.
- Reuse: `SourceBlock`, `NoteCollector`, `HeadingChapters`, `FootnoteMarks` — the PDF output follows the same
  conventions as DOCX/EPUB; the EPUB writer and `FootnoteMarkCheck` need no change.

## 4. Edge Cases & Risks

- **OCR size jitter** ("The Turning Point": body lines at 10–11 pt for 12 pt): body size is book-wide; the footnote
  test needs gap **and** label **and** size; heading needs > 1.2 × body; level clusters span the book's size jitter, at least 0.1 × body.
- **Lost marks** (Hiob p20: superscript `1` read as `'`): the note is kept without a link; counted in `ReadNote`.
- **A 9 pt table above a 9 pt footnote** (Turning Point p40): only the lines below the last big gap with a label are
  the block; the table stays text. A table directly on a note without a gap → the whole run fails the label test at
  its first line → stays text (today's behaviour).
- **A block quote in a smaller size** in the middle of a page: not at the page bottom below a gap → body.
- **A page of notes only / no body lines:** no body size problem (book-wide); a note block on such a page is a note
  only when its first line has a label or it continues one.
- **Several `*` per page:** paired by order; `*` in text without a `*` note on the page stays text.
- **Labels restart per page or chapter** (Hiob 1, then 2, 3): keys are page-scoped; numbering `[^n]` runs through the
  book (`NoteCollector`).
- **Mark on the page before the note's page** (a paragraph joined across pages keeps marks from both pages): each mark
  pairs on its own page.
- **Table, list, colophon, attribution in body size** (T18): short lines without a sentence end that stand in a run,
  share a row with another line or are clearly smaller than the body are paragraphs without a level, not TOC entries.
  A body-size heading set right below another short heading line (two short heading lines in a row) loses its level
  too; accepted (a book with size headings rarely sets body-size headings back to back).
- **Right-aligned attribution on its own row** (T18, "The Turning Point" p138 `— Lewis Thomas, President,` above a
  longer line): passes the tests and stays a level-4 entry; accepted.
- **Drop cap** wrongly taken as a heading would make a one-letter chapter: needs 1–2 letters, ≥ 2 × body, vertical
  overlap with the next body line.
- **Title page sizes** (59 pt once): single-page clusters never become level 1, so they cannot make the whole book one
  chapter.
- **A book with no size headings:** chapters by page groups, TOC by bookmarks — today's result except for footnotes,
  zones and indents.
- **Ragged left edge:** indent rule off for that page.
- **Chinese PDFs:** the size, zone and footnote rules are script-neutral; indent rule uses `BodySize` units; the
  existing `TextRules` keep the Chinese sentence ends and joining.
- **Bookmarks + headings:** bookmarks win for the TOC; chapters still from headings.
- **Drift:** `PdfReaderVersion` 3 marks every existing PDF run as drift; its chunks stay until "Re-run from scratch"
  (existing behaviour, `Run.SettingsDrift`). Chapter numbers of a PDF run change.
- **Performance:** Docstrum + word extraction is slower than content-order text; `ProjectStore.EnsureBook`
  (`ProjectStore.cs:93`) reads the whole book at import to validate it (`pdfPagesPerChapter: 1`). Phase 3 measures the
  145- and ~400-page books; if the import gets slow, the check reads the first pages only.
- **Layout analysis fails or misorders a page:** per-page fallback to content-order text (3.2); import is never
  refused because of it.
- **Tight layouts:** no big gap above a page number or header: the page's first/last line is the zone (3.4), as today.
- **Several marks and notes of one label, counts differ:** paired in order; extra marks stay text, extra notes are
  loose notes. **Exponent `x²`** on a page with note `2`: may pair wrongly; accepted.
- **Complete note, then a small unlabelled block on the next page:** stays text (caption); only an unfinished note is
  continued.
- **Chapter heading on the page where the previous chapter's last note stands:** the note goes with the body block it
  belongs to (previous chapter).
- **Drop cap paragraph and the indent rule:** the first line of a chapter is indented by the drop cap, not by a
  paragraph start; the drop cap is joined first (3.5), then the indent rule runs.
- **Label forms outside the list** (`①`, `[1]`, `(1)`): not recognised, the block stays text.
- **Memory:** the model of a whole book is held during `Read` (letters included); for a 400-page book a few MB. The
  model is not kept after `Read`.
- **Null safety:** PdfPig may give letters with size 0 or a null font name: size 0 letters are ignored for metrics,
  a null font name is "".

## 5. Verification Strategy — Rules & Examples

Automated: Reqnroll scenarios in `tests/BookTranslator.Specs/Features/Reading.feature`, under the rules below.
Geometry scenarios write a real PDF (`Given a source PDF with the lines:`; `page`, `line`, optional `size` (default
12), `gap` (extra space before the line, default 0), `x` (left edge, default the margin); `{1}` = a raised 6 pt `1`)
and read it with `When the source book is read`. The existing string-level scenarios stay and must stay green.

### Rule wording

- **Reading.PdfFootnotes** (new): A footnote of a PDF page leaves the running text: the lines at the bottom of the page
  that are clearly smaller than the book's body text, stand below a clear gap and start with a note label (`*`, `†`,
  a number with or without a point). Each label line starts a note; a note of several lines is joined. The note
  becomes one paragraph `[^n] text` at the end of the chapter, as in `Reading.Footnotes`. A small block below the gap
  without a label continues the last note of the page before, when that page ended with a note that is not yet a
  complete sentence. A block that fails any of these tests stays in the running text. A note that no mark refers to
  is still written, at the end of the chapter, without a link.
- **Reading.PdfFootnoteMarks** (new): A footnote reference in the body of a PDF page — a clearly smaller digit (raised, or on the
  baseline in a scan),
  or a `*` or `†` right after a word — becomes the mark `[^n]` when the same page has a note with that label; the
  k-th mark of a label goes with the k-th note of that label on the page. The numbers run through the book. A mark
  without a note stays as printed.
- **Reading.PdfPageJoin** (changed, one sentence added): … Footnotes do not count: the join steps over them.
- **Reading.PdfHeadings** (changed): A line clearly larger than the book's body text is a heading: a paragraph of its
  own, never joined; consecutive heading lines of one size are one heading. Its level follows its size: the largest
  size found on at least two pages is level 1, the next level 2; sizes that differ by no more than the book's own
  size wobble (at least a tenth of the body size) are one level. A size found on one page only is a heading of the
  lowest level; where no size is found on two pages, the sizes are levels from the
  largest down. A drop cap (one or two large letters at the start of a paragraph) is no
  heading: it is joined to the first word beside it without a space. The lines of a heading printed over several rows
  are read from the top row down, each row from left to right. A single short line without a sentence end …
  (today's wording) is a heading. Where the book has larger lines, such a short line is also a level below theirs,
  but only when it stands like a heading: it is not smaller than the body text by more than the book's own size
  wobble, no other line stands beside it in its row, and the lines right above and below it are no such short lines.
  The short lines of a table or a list, small print and an attribution beside a quote are no level.
- **Reading.PdfChapters** (new): A PDF whose headings have levels starts a new chapter at the top level it uses, as in
  `Reading.HeadingChapters`; text before the first such heading is a chapter of its own. A PDF without such headings
  has a chapter every N pages (the "PDF pages per chapter" setting).
- **Reading.Toc** (changed): … PDF bookmarks, or the PDF's headings when it has no bookmarks.
- **Reading.PdfRunningHeaders** (changed): The zones above and below a page's body are set apart by a clear gap. A
  zone line whose text, digits ignored, stands in the same zone and in about the same size (within the book's own
  size wobble) on a page up to two pages before or after it is a running header or footer and is dropped from both
  pages; a chapter title above a smaller running header of the same words stays. A zone line of digits only is a page number and is
  dropped. Position decides, not the line's place in the extracted text. Where the page has no such gap, its first and
  last line count as the zones.
- **Reading.PdfParagraphs** (changed, added): Where the lines of a page share a steady left edge, a clearly indented
  line starts a paragraph when the line before it ends a sentence and the line after it is back at the edge. On a
  page with a ragged left edge only the other rules apply.

### Example Mapping

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| Reading.PdfFootnotes | New | F1 p1 `Jung wrote{1} that` · gap · 8 pt `1. Letter.` / p2 `it was late.` → `Jung wrote[^1] that it was late.`, `[^1] Letter.` · F2 note `1. Sach. 4,` + `10.` → `[^1] Sach. 4, 10.` · F3 9 pt table, then gap + 9 pt `* The term` → table stays text, note leaves · F4 small block below gap, no label, no note on the page before → text · F5 p1 note `* The term` / p2 bottom, no label: `of smaller units.` → `[^1] The term of smaller units.` · F6 9 pt quote mid-page → text · F7 note without mark → `[^1] …` at chapter end, no mark in text · F8 p1 note `1. Sach. 4, 10.` (complete), p2 small unlabelled block `Fig. 3` → text | — | Reading.feature |
| Reading.PdfFootnoteMarks | New | M1 `holistic,* and` + `* The term` → `holistic,[^1] and` · M2 two `*` marks, two `*` notes → in order · M3 `*` in text, no `*` note → `*` stays · M4 raised `2` on its own extracted line → a mark, not a page number · M5 `{1}` on p1 and p2 → `[^1]`, `[^2]` · M6 two marks, one note of that label → first pairs, second stays text · M7 hyphenated line end `trans-{1}` / `lation` → `trans[^1]lation`: hyphen removed, mark kept once | — | Reading.feature |
| Reading.PdfPageJoin | Changed | J1 p1 `there were` + note at bottom / p2 `times.` → `there were times.`, then the note | — | Reading.feature |
| Reading.PdfHeadings | Changed | H1 18 pt `Chapter One` + 12 pt body → heading paragraph · H2 18 pt `THE TURNING` + `POINT` → `THE TURNING POINT` · H3 20 pt on 2 pages, 14 pt on 3 → levels 1, 2 · H4 17 and 18 pt at a 12 pt body → one level · H5 31 pt `M` + body `it diesem Buch` → `Mit diesem Buch` · H6 59 pt on p1 only, 18 pt on 5 pages → level 1 = 18 pt, title lowest · H7 no larger lines → today's scenarios unchanged · H8 3-page PDF, 18 pt heading on p1, 14 pt on p2 and p3 each once → levels 1, 2 · H9 (T18) `Short end.` then 12 pt `YIN` / `FEMININE` / `CONTRACTIVE`, 18 pt chapters → TOC only the chapters · H10 (T18) `Carl Rogers` in the row of `Short end.`, 7 pt `Q175.C246` → TOC only `Chapter One` · H11 (T18, unit only) title rows misordered by the layout analysis → read top-down: PdfPig orders the generated PDF right, so no scenario reproduces it | — | Reading.feature |
| Reading.PdfChapters | New | C1 18 pt headings on p1 and p3 → 2 chapters starting with them · C2 body before the first heading → own chapter · C3 no headings → page groups | — | Reading.feature |
| Reading.Toc | Changed | C4 headings, no bookmarks → TOC from headings with levels · C5 bookmarks and headings → TOC from bookmarks, chapters from headings | Bookmark wins: decided 2026-12-18 | Reading.feature |
| Reading.PdfRunningHeaders | Changed | R1 10 pt `CRISIS AND TRANSFORMATION` on top of p1 and p2 below a gap → dropped · R2 `58` below the last body line (`… Discourse on the` / `58`) → gone, sentence joins the next page · R3 `in 1912` at a body line end → stays · R4 chapter heading on top of a page, not repeated → stays · R5 `XX` on top of a page → stays · R6 tight layout, `58` as the last line at normal pitch, no gap → gone · R7 digits-only line in the middle of a page → stays · R8 (T18) 16 pt `PREFACE` on p1, 10 pt `PREFACE` header on p2 and p3 → title stays, headers go | — | Reading.feature |
| Reading.PdfParagraphs | Changed | P1 x=60 full line ending `.`, x=71 `Da der …`, x=60 → new paragraph · P2 previous line ends `,`, next indented → same paragraph · P3 block quote, all lines x=71 → not one paragraph per line · P4 ragged edge (x 58/71/77) → indent ignored · P5 drop cap on the first line of a chapter → joined, no paragraph split from the indent | — | Reading.feature |

Other automated checks:
- `ReadNote`: a scenario reads a PDF with two notes, one mark lost → `PDF footnotes: 2 notes, 1 linked`; non-PDF →
  null.
- `PdfReaderVersion` is 3 (existing drift scenarios use the constant).
- Fallback: a page whose layout analysis throws is read as content-order text; the book still reads (unit check on
  `PdfLayoutReader` with a fake that throws, or a damaged page; no PdfPig type in the test).
- Loose note: `LooseNotes` is written at the chapter end with the next number (covered by F7).
- Regenerate `.doc/rules-overview.md`; the `Meta` scenarios stay green.

### Guided manual check (with the user)

Proves on real books what generated PDFs cannot: PdfPig's layout analysis on scanned/OCR pages, the thresholds, and
the chapter split. Test data: copies of "Antwort auf Hiob" and "The Turning Point" PDFs as new test books in
`Documents\BookTranslator\` (new `slug`/`title`), never the originals; queue checked empty first.
- M1 Hiob: on p20 (book page 18) and p22 the sentence over the page end is whole; notes 1–3 are at the chapter end;
  note 2 and 3 linked, note 1 unlinked (OCR mark).
- M2 Turning Point p40: `holistic,[^n] and`; the YIN/YANG table stays text; the header `CRISIS AND TRANSFORMATION`
  and `38` are gone.
- M3 Chapters: both books split at chapter headings; the TOC matches the printed contents (bookmarks if the PDF has
  any).
- M4 Count of page ends still cut by a footnote over both books: 0 expected; the log line `PDF footnotes: …` per book.
- M5 Reading time of each book before and after (log timestamps), to judge 3.2's cost.
Expected outcomes are recorded in `manual-check.md`.

## 6. Diagrams

Main flow of `PdfBookReader.Read`:

```plantuml
@startuml
start
:PdfLayoutReader: pages to lines\n(words, letters, size, font, position);
:PdfBookMetrics: body size, line pitch,\nsteady left edge per page;
:PdfFootnotes: detach raised marks\nfrom the line stack;
:PdfPageZones: page numbers, running headers,\nfootnote block, body lines;
:PdfHeadings: size headings, levels,\ndrop caps joined;
:PdfFootnotes: notes per page,\ncontinuations, marks paired,\nloose notes;
:SplitPage + page join over body lines\n(reference slots, indent rule);
if (some heading has a level?) then (yes)
  :HeadingChapters.Build\n(NoteCollector inside);
else (no)
  :page groups of N pages;
  :NoteCollector.Collect;
endif
if (PDF has bookmarks?) then (yes)
  :TOC from bookmarks\n(block positions);
else (no)
  :TOC from headings;
endif
:Book (chapters, TOC, ReadNote);
stop
@enduml
```

Components and reuse:

```plantuml
@startuml
package "Books (Core)" {
  [PdfLayoutReader] as LR
  [PdfLayout model] as M
  [PdfBookMetrics] as BM
  [PdfPageZones] as Z
  [PdfHeadings] as H
  [PdfFootnotes] as F
  [PdfBookReader] as R
  [HeadingChapters] as HC
  [NoteCollector] as NC
}
[PdfPig] as PP
PP <-- LR
LR --> M
R --> LR
R --> BM
R --> Z
R --> H
R --> F
BM ..> M
Z ..> M
H ..> M
F ..> M
R --> HC
R --> NC
HC --> NC
note right of NC : existing code,\nsame output as DOCX/EPUB
@enduml
```

A footnote over a page end (data flow on one example):

```plantuml
@startuml
rectangle "p1 body: 'Jung wrote¹ that'" as B1
rectangle "p1 footnote block: '1. Letter.'" as N1
rectangle "p2 body: 'it was late.'" as B2
rectangle "block: 'Jung wrote<slot> that it was late.'\nReferences = [p1:1:1]" as J
rectangle "notes: p1:1:1 = 'Letter.'" as NS
rectangle "chapter: 'Jung wrote[^1] that it was late.'\n'[^1] Letter.'" as OUT
B1 --> J : page join
B2 --> J
N1 --> NS : PdfFootnotes
J --> OUT : NoteCollector
NS --> OUT
@enduml
```
