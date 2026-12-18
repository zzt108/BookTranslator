# Issue — PDF running heads and page numbers

Source: backlog `.doc/plans-issues.md`, "Running heads and page numbers stay in the PDF text (2026-12-18)".
Started on 2026-12-18 (Phase 1).

**Actual:** page numbers stay in the text of some PDF books, as paragraphs of their own or glued into the middle of a
sentence. **Expected:** printed page numbers and running heads never reach the translated text; real headings,
chapter labels, note numbers and TOC entries stay.

## Evidence (current `main`, a62a3f1)

- `The Attention Revolution` (Wallace): ~153 page numbers stay: 66 as bare-number paragraphs, the rest glued into a
  sentence ("within the 2 context of a wider set"). The running heads themselves are dropped.
- `Ending the Pursuit of Happiness` (Magid): 13 page numbers of chapter-opener pages stay: 11 glued into sentences
  ("countries of origin 15 and the relevance"), 2 as paragraphs ("157", "185").
- `How Zen Became Zen` (Schlutter): no leak. "ChaPteR 1..7" are the chapter labels of the opener pages (real content;
  the odd case comes from small-caps glyphs). Its running heads ("The Chan School and the Song State 47") are dropped.

Not running heads, despite the backlog wording: Wallace "I N T E R L U D E" (interlude opener label),
"REFLECTIONS ON THE PRACTICE" (section heading in every chapter), the 15 "empty" paragraphs (an ornament "•••").
"THE BEGINNING STAGES: MINDING THE BREATH 24" does not appear in today's output. Details: `facts.md`.

## Root causes

1. **Tight head block (Wallace).** Head and page number sit 1.468 line pitches above the body, not more than
   `PdfPageStack.GapPitches` = 1.5 (`src/BookTranslator.Core/Books/PdfPageStack.cs:10`, `:27-31`). Without a clear gap
   the top zone falls back to the first line only (`PdfPageZones.cs:75-77`), and `FirstLine` goes on to the second
   line only when the first line is a page number (`PdfPageZones.cs:88-97`); here the head is first, the number second.
2. **Two-block footer (Magid chapter openers).** Page number, clear gap, download stamp. The bottom zone is only the
   block below the last gap (`PdfPageZones.cs:78-79`): the stamp. The number is outside the zone.
3. **Silent glue.** A missed number before a line that starts in lower case is joined into the sentence instead of
   becoming a short paragraph (`PdfBookReader.cs:281-293`), so counting bare-number paragraphs hides most of the damage.

## Related findings, not in this feature (candidates for the backlog)

- Letter-spaced type comes out as single letters: "I N T E R L U D E", "S TA G E 1 : …", "C O N T E N T S" (Wallace).
- An ornament line ("•••") becomes a paragraph of its own (Wallace, 15×).
- A chapter label and its title become two paragraphs ("ChaPteR 2" / "The Chan School and the Song State").
- TOC pages are flattened into one paragraph of titles and numbers (Schlutter, Magid).
- Scanned PDFs without a text layer (two sample books) read as empty books without a warning.
- Milarepa's page numbers are garbled glyphs ("uU"): part of the existing glyph-mapping backlog item.

## Decisions

(none yet)
- 2026-12-18: `bs-shortlist` run without the user's pick (S1–S3 to the critics); S3 dropped, S1 and S2 survive with
  fixes (`roast.md`). Recommendation: S2. Waiting for the user's choice.
