# Facts — PDF running heads and page numbers

Fact pack for the design options (`bs-shortlist`). Measured on 2026-12-18 on current `main` (a62a3f1) with a scratch
runner that calls the real reader (`PdfBookReader.Read`, `PdfLayoutReader.Read`, and `PdfPageZones.Clean` by
reflection). The sample books are copies in the session scratchpad, not in the repo.

## Requirement

Backlog entry "Running heads and page numbers stay in the PDF text (2026-12-18)" (`.doc/plans-issues.md`): page
numbers and running heads must not stay in the translated text. Reported: `The Attention Revolution` (Wallace) keeps
66 paragraphs that are only a page number; `How Zen Became Zen` (Schlutter) keeps "ChaPteR #" 7 times;
`Ending the Pursuit of Happiness` (Magid) keeps 5 bare numbers.

## How the zone rule works today

Pipeline order (`src/BookTranslator.Core/Books/PdfBookReader.cs:110-121`): metrics → per page `CleanPage` (download
watermark) and `PdfFootnotes.DetachMarks` → **`PdfPageZones.Clean`** (all pages at once) → footnote split → marks →
drop caps → headings → `SplitPage` per page → page join.

`PdfPageZones` (`src/BookTranslator.Core/Books/PdfPageZones.cs`):

- `:68-82` `Zones`: the lines of a page are stacked by `Top` (`PdfPageStack`). A **clear gap** is a baseline distance
  larger than `PdfPageStack.GapPitches` = **1.5** line pitches (`PdfPageStack.cs:10`, `:27-31`).
  - Top zone = the lines above the **first** gap, if they are at most `MaxZoneLines` = **2** (`PdfPageZones.cs:15`, `:75-76`).
  - Bottom zone = the lines below the **last** gap, if at most 2 (`:78-79`).
  - No such gap → fallback `FirstLine` (`:88-97`): the first stack line; it goes on to the next line **only when the
    first line is a page number** (designed for "page number above a header").
- `:35` a zone line of digits only (`^\d{1,4}$`, `:20`) is a page number → dropped.
- `:50-59` a zone line whose key (digits → `#`, spaces collapsed, `:99-100`) stands in the same zone, in about the same
  size (`metrics.SizeTolerance`), on a page up to `HeaderReach` = **2** pages away (`:18`, `:104-108`) is a running
  head/foot → dropped. Two pages away covers heads that alternate on odd and even pages.
- A page without geometry (plain-text fallback) keeps the old text rule: a bare number goes anywhere (`:39-46`).

What happens to a number the zone rule misses (`PdfBookReader.cs:281-293`): a short line becomes its own paragraph
("short-line heading guess") **unless the next line starts in lower case**; then it is joined into the sentence. So a
missed page number either becomes a bare-number paragraph or is glued silently into the middle of a sentence.

## Why the thresholds are relative (commit 145251b)

Commit 145251b "derive PDF layout thresholds from the book, not from points" removed every fixed point value: sizes
are fractions of the book's body size (`PdfBookMetrics.BodySize`), the size tolerance is the book's own size wobble
(`SizeJitter`, floor 0.1 × body), distances are multiples of the book's median line pitch (`LinePitch`,
`PdfBookMetrics.cs:61`, `:104-115`). Scale-invariance tests run the same book at 9, 12 and 16 pt
(`tests/BookTranslator.Specs/Units/PdfScaleInvarianceTests.cs`). `GapPitches` (1.5 pitches), `MaxZoneLines` (2 lines)
and `HeaderReach` (2 pages) are already relative; any new threshold must be too.

## Geometry evidence per book

Page height in points; y grows upwards; "pitch" is the book's body line pitch.

| Book | What leaks | Where on the page | How often |
|---|---|---|---|
| Wallace (b5) | bare page number | top, 2nd line: head (7 pt, y 602), number (8 pt, y 590), body from y 568; gap number→body **1.468 pitch** (132 pages), 1.335 (16 pages) | ~153 numbers: 66 own paragraphs, the rest glued into a sentence ("within the 2 context of") |
| Magid (b1) | bare page number on chapter openers | bottom centre (y 40-51), then a clear gap (1.6-2.3 pitch), then the download stamp "Acquired at wisdompubs.org" (y 15) | 13: 11 glued into sentences ("countries of origin 15 and the relevance"), 2 own paragraphs (157, 185) |
| Schlutter (b2) | nothing from the zones | heads ("47  the Chan School and the Song State", one row, gap 2.3 pitch) are all dropped | "ChaPteR 1..7" are chapter labels on opener pages: real content |
| Dream Yoga (b6) | nothing | no heads, no page numbers (ebook-made PDF) | control book: must not change |
| Milarepa (b4) | page numbers as garbled glyphs ("uU") | bottom centre | not digits: glyph-mapping problem, out of scope |
| b3, b7 | — | scanned, no text layer | out of scope |

Checked and **not** a running-head leak:

- Wallace "I N T E R L U D E" (8×): the label of each interlude's opener page, in one row with its title
  ("LOVING-KINDNESS"), mid-page (y 508). Real heading. The spaces between letters come from letter-spaced type.
- Wallace "REFLECTIONS ON THE PRACTICE" (10×), "THE PRACTICE:", "AN ATTENTIVE WAY OF LIFE": section headings repeated
  in every chapter, mid-page. Real headings.
- Wallace "THE BEGINNING STAGES: MINDING THE BREATH 24": not in today's output; the spaced head is dropped by the
  repetition rule on every page. The string came from another extraction (`b5.txt`).
- Wallace's 15 "empty" paragraphs: an ornament "•••" (3 × U+2022, 18 pt) beside stage titles. Decoration, not page
  furniture.

## Root causes

1. **Tight head block (Wallace).** The head block sits 1.468 pitches above the body: not more than `GapPitches` 1.5,
   so there is no clear gap. The fallback zone is the first line only, and it extends only when the *first* line is a
   page number; here the head comes first and the number second (`PdfPageZones.cs:75-77`, `:88-97`).
2. **Two-block footer (Magid openers).** The bottom zone is only the block below the *last* gap
   (`PdfPageZones.cs:78-79`). The stamp is that block; the page number is in the block before it, outside the zone.
3. **Silent glue.** A missed number before a lower-case line is joined into the sentence (`PdfBookReader.cs:281-293`),
   so the bare-number paragraph count underestimates the damage.

## Page-number sequence (measured, scratch prototype)

The printed number minus the PDF page index is constant over long runs: Wallace −17, Magid −18 (chapter opener p33
"15", next page's head "16 · Ending the Pursuit of Happiness"), Schlutter −13. Prototype: take the first 2 and last 2
stack lines of each page ("edge lines"); every number at the start or end of an edge line is an anchor (offset =
number − page index); a bare-number edge line counts as a page number when a page within ±2 has an anchor with the
same offset.

| Book | Bare edge numbers with support | Without support (kept) |
|---|---|---|
| Wallace | 159 | 3: two TOC page references, one note number |
| Magid | 16 | 2: TOC page references |
| Schlutter | 284 (already dropped today) | 1: index page |
| Dream Yoga, Milarepa | 0 | 0 |

No supported number was something other than a page number in this sample.

## False positives a too aggressive filter would cause

- A note number alone on its line (Wallace notes p191, p194: "1".."12" at the left margin) → the note loses its
  number; footnote linking reads them.
- TOC page references alone on their line (Wallace p8-9, Magid p8-9).
- A numbered list item or a table of numbers whose cell is a bare number.
- A poem or a text with line or verse numbers in the margin.
- A chapter label or title that repeats only a few times far apart ("Chapter 1" … "Chapter 2", already covered by
  `Reading.PdfRunningHeaders` "Chapter openers far apart are kept"), and section headings that repeat in every chapter
  (Wallace "REFLECTIONS ON THE PRACTICE").
- A TOC page: many short lines ending with numbers.

## Constraints

- Language-independent: no word lists ("Chapter", "Page"); Chinese books use `TextRules.Chinese`
  (`src/BookTranslator.Core/Books/TextRules.cs:32`), so no rule may depend on spaces or Latin letters.
- `BookTranslator.Core` has no Windows or UI dependency.
- Thresholds are relative to the book (body size, line pitch, line counts, page distances), never absolute points.
- Pages without geometry keep today's text-level rule.
- Existing rule `Reading.PdfRunningHeaders` (`tests/BookTranslator.Specs/Features/Reading.feature:227`) and its
  scenarios must keep passing; `GapPitches` is shared with the footnote block (`PdfPageStack` doc comment), so
  changing it moves footnote detection too.
- PdfPig 0.1.x exposes no page labels (`/PageLabels` is present in b1, b2, b5 but has no API; only a token name).
