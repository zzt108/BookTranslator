# Facts — PDF endnotes

Fact pack for the design options (`bs-shortlist`). Measured 2026-12-18 on `main` (`a62a3f1`) with scratch probes
(the line model of `PdfLayoutReader`, raw PdfPig letters, `pdftotext -layout`). Book evidence in short: `001 issue.md`.

## Requirement

Backlog: "find the notes list at the end (per chapter, numbered again in each chapter?), link each entry to its mark,
and decide where the notes go in the translation." Task brief: never delete text on a guess — a doubtful block stays
text; language independent (`TextRules`, Chinese); say what happens to unmatched notes and marks.

## How the footnote pipeline works today

- `PdfBookReader.Read` (`src/BookTranslator.Core/Books/PdfBookReader.cs:29-56`): line model → `Paragraphs` → chapters
  (`HeadingChapters.Build` when headings with a level exist, else page groups through `NoteCollector.Collect`) → TOC from
  PDF bookmarks, else headings. `ReadNote` = `"PDF footnotes: {notes} notes, {linked} linked"` (`:55`), written to the
  job log only.
- `PdfReaderVersion = 3` (`:14`), part of the run fingerprint; a bump makes started PDF runs show drift. The running
  heads feature (in work, other agent) bumps it to 4.
- `Paragraphs` (`:105-158`), per page in this order:
  1. `CleanPage` + `PdfFootnotes.DetachMarks` (`:111`): a line of only small digits / `*†‡` is a raised mark; it is
     attached to the body line it overlaps (`PdfLine.Marks`) — `PdfFootnotes.cs:33-59`.
  2. `PdfPageZones.Clean` (`:112`): running heads and page numbers (being reworked by the running heads feature).
  3. `PdfFootnotes.SplitNotes` (`:114`, `PdfFootnotes.cs:77-113`): the block below the page's last clear gap, all lines
     smaller than 0.85 × body, first line starting with a label (`Label` regex `:24`: `*`, `†`, `‡`, or `\d{1,3}` +
     `.`/space) → `PdfNote`s keyed `p{page}:{label}:{k}`; the lines are removed from the page.
  4. `PdfFootnoteMarks.Link` (`:116-117`, `PdfFootnoteMarks.cs:28-43`), **per page with that page's notes only**: the
     k-th mark of a label pairs with the k-th note of that label on the page; the mark becomes
     `SourceBlock.ReferenceSlot` and the note key goes into `PdfLine.References`. **A mark without a note on its page is
     written back as its printed text** (`PdfFootnoteMarks.cs:60`). Marks = raised small digits inside a word
     (`IsRaisedDigit` `:114`: size < 0.75 × body, `PdfLetterInfo.MarkSizeRatio`), detached raised lines, glued `*†‡`.
  5. Drop caps, headings, `SplitPage`, page-end join. A note whose mark was not found is a *loose note*
     (`SourceBlock.LooseNotes`) of the last body block of its page (`:125`, `:154`).
- `NoteCollector.Collect` (`Books/NoteCollector.cs:12-50`): numbers references `[^1]…` through the book, writes each
  note as `[^n] text` at the **end of the chapter that refers to it**, loose notes after the block's own notes; a
  chapter left empty is dropped.
- `EpubWriter.Body` (`Books/EpubWriter.cs:92-93`): "a mark whose note is in the same chapter links to it"; a mark
  whose note is in another chapter stays plain text. So a clickable link needs the note in the mark's chapter.
- Line model (`Books/PdfLayout.cs`): `PdfLetterInfo(Value, Size, Font, Bold, Italic, Left, Baseline, Chars)` — no glyph
  box. Built in `PdfLayoutReader.cs:165-166` from PdfPig `letter.PointSize`, `BoundingBox.Left`, `StartBaseLine.Y`.
- Rules in `tests/BookTranslator.Specs/Features/Reading.feature`: `Reading.PdfFootnotes` (`:809`),
  `Reading.PdfFootnoteMarks` (`:921`), `Reading.Footnotes` (`:1188`), `Reading.PdfChapters` (`:645`).

## Where an endnote path would plug in

- After step 3 (`SplitNotes`, page footnotes first) and before step 4 (`Link`): a book-level step that finds the notes
  sections, cuts them into notes and removes the matched lines from their pages.
- Step 4 then needs a book-level fallback for a mark that has no note on its own page: today's `Pair` callback
  (`PdfFootnoteMarks.cs:33-39`) is per page; the endnote pairing must keep state over pages (which numbering group the
  mark is in).
- Superior-figure marks (Schlütter) need the glyph box in `PdfLetterInfo` (`PdfLayout.cs:9`, `PdfLayoutReader.cs:165`)
  and a second test in `IsRaisedDigit`.
- `ReadNote` gets the endnote counts; `PdfReaderVersion` goes up (the text is cut differently).

## Measurements per book

Wallace, `b5` (body 11 pt, pitch 15 pt, 223 pages):
- Marks: 122, every one a raised line of its own that `DetachMarks` attaches; numbers 1–122 in reading order, no
  restart. Other small digits on body pages are page numbers and running-head digits at the **start** of a line
  (`STAGE 1`), never glued after a word.
- Notes section pages 194–200 under a letter-spaced heading `N O T E S` (11 pt bold); next section `B I B L I O G R A
  P H Y` on page 202, entries without number labels. 122 labels, complete. Notes are body size (11 pt).
- Label form: number at the page's left text edge (45 or 63 pt, alternating odd/even pages), text indented +20 pt,
  continuation lines at the text indent (hanging indent).
- **Page 194: the layout analysis puts the labels 1–12 in a column of bare-number lines of their own**, then the text
  lines; the label and its text share a baseline. From page 195 on, the label is inline (`13 Sutra of …`).
- Today's output of the section: `N O T E S`, then paragraphs `1`, `2`, … `7`, the note texts without numbers, leaked
  page numbers `178`…`183`, and from page 197 several notes run together in one paragraph (`101 Majjhima … 102 …`).
- False-positive candidates: a numbered list 1–10 on page 23 (after marks 1–3), lists 1–5 on pages 176 and 186, list
  items 1–6 on pages 68–71; all at a left edge, all with labels of the same form as notes.

Schlütter, `b2` (body 10 pt, pitch 12 pt, 305 pages):
- Marks: in today's line model **none** (0 raised digits). The raw letters show superior-figure glyphs: `ever.27` — `2`
  and `7` have `PointSize` 10 and the body baseline, but glyph box bottom 505.6 vs baseline 503.1 and height 4.5 pt.
  A test "glyph bottom > 0.15 × size above the baseline and glyph height < 0.55 × size, digit" finds **918** marks on
  pages 14–195, in 9 groups restarting at 1 (27, 94, 127, 85, 169, 103, 136, 153, …), and none elsewhere.
- Notes section pages 196–251: heading `Notes` 18 pt italic, an abbreviations list (two columns, no labels), then a
  sub-heading per chapter in 10 pt bold (`Introduction`, `Chapter 1: Chan Buddhism in the Song`, …). Notes 9 pt (0.9 ×
  body: not small enough for the footnote block test, 0.85). Label `n.` at a first-line indent (72 pt), continuation
  lines at 54 pt. Running head `Notes to Pages 1–8` with a glued page number (`184Notes to Pages 1–8`).
- Labels at the 72 pt indent: 917 of 918, in 9 runs of 1..N; one label (run 6, note 18) is missing from the line model
  (merged into another line). Lines at the 54 pt continuation edge that start with a number: 32 (`420. this passage …`,
  `4`, `26`, `1`…) — **all false labels**; a left-edge test removes every one of them.
- After the notes: Glossary (page 252), Bibliography (264), Index (290); none has number labels at the note indent.

Dream Yoga, `b6` (body 12 pt, pitch 13.8 pt, 65 pages):
- Marks: 92, every one a raised line of its own; 6 groups restarting at 1 (16, 7, 23, 23, 14, 9); one local order flip
  (`14 16 15` on page 29).
- Notes: after each chapter, heading `Notes To Chapter One` (12 pt bold, the same size as body: no size heading), label
  `n.` at the **same left edge as the body text** (72 pt), notes in body size, each ending with `[return]`.
- Labels found: the 6 runs, with one label missing (chapter four, note 5) and false candidates at the same edge: a
  continuation line `42…`, stray `1`, `2`, `3`, `4`, `5` from numbered body lines near the sections, and `1 2 294 1 2 3 4
  5 6` on page 2 (copyright page and contents).
- 234 internal link annotations (GoTo); Wallace and Schlütter have none.
- Today the whole book is one chapter (`ch=1`): there are no size headings.

Magid, `b1`: notes without marks (paragraphs keyed by section title, no numbers). Nothing to link; out of scope.
De Silva, `b8`: no notes. Buddhist Pilgrimage, `b9`: no endnotes (2 page footnotes, missed for a mark ratio of 0.78).

PDF bookmarks (outline): `Notes` → 194 (b5), `Notes` → 196 (b2), `Notes To …` × 6 (b6), `Notes` → 181 (b1); b8 and b9
have bookmarks but no notes entry. The titles are English words.

## Constraints and decisions already made

- `Reading.Footnotes` convention: reference `[^n]` in its paragraph, numbered from 1 through the book; the note is one
  paragraph `[^n] text` at the end of the chapter that refers to it. Chosen for PDF footnotes too (`.doc/26-12-18 PDF
  footnotes/001 issue.md`, decision "a clickable footnote link is required").
- Never delete text on a guess: a candidate block that fails any test stays body text (footnotes F2).
- A note whose mark is lost goes to the chapter end without a link; the reader logs notes found and marks matched
  (footnotes decision 2026-12-18).
- Core has no Windows or UI dependency; PdfPig 0.1.16 is already referenced.
- Any change in how a PDF is cut into paragraphs raises `PdfReaderVersion` (started PDF runs must then be reset).
- Running heads and page numbers inside the notes section are the running heads feature's job
  (`.doc/26-12-18 PDF running heads/`, in work): until it lands, a page number can leak into a note text.
- Tests: string-level scenarios through `PdfPagesToParagraphs` (no geometry) and real in-memory PDFs built with
  PdfPig's `PdfDocumentBuilder` through `PdfBookReader.Read` (footnotes F4).

## False-positive list (what must not become a note or a mark)

- Numbered lists in the body (Wallace p23 1–10, p176, p186; Dream Yoga list items) — same label form as notes.
- The table of contents (`1. Mental Aspects … 11`) — comes before the marks.
- Continuation lines that start with a number (`420. this passage …`, `1127) scroll`, years `1890/1958`).
- Bibliography, glossary, index and abbreviation lists after the notes (no number labels at the note indent; index
  numbers are at the line end).
- Page numbers and running-head digits (`STAGE 1`, small folios at the line start), copyright-page numbers.
- Superscripts that are not marks (`m2`, `10⁶`) — a mark follows a word or punctuation and is a digit run.
- A label column split from its text (Wallace p194) must not become notes `1`…`12` with empty texts.
