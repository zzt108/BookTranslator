# Issue — PDF footnotes

Source: backlog `.doc/plans-issues.md`, "Footnotes of a PDF book break sentences at page ends (2026-12-12)".
Started by the user on 2026-12-18 ("PDF lábjegyzetek phase 1").

**Actual:** a footnote at the bottom of a PDF page stays in the running text, between the two halves of a sentence
that runs over the page end; it ends a sentence, so the page-end join of `.doc/26-12-12 PDF reading/` cannot step over
it.

**Expected:** footnotes leave the running text (like `Reading.Footnotes` for EPUB/DOCX) and the sentence is whole.

Seen on almost every page of "Antwort auf Hiob" (`10. 1. c., 42, 3-6.`), and `*` footnotes in "The Turning Point"
(`C:\=Download\eBook\`). Open in the backlog entry: footnote block detection without geometry, matching the marks in
the text, where the notes go.

## Decisions

(none yet)
- 2026-12-18: design sketches S5 (full layout analysis), S3 (geometry + mark matching, notes at chapter end), S4
  (geometry, note stays in place) go to the critics.
- 2026-12-18: a clickable footnote link is required (`[^n]` mark + `[^n] text` note, as `Reading.Footnotes`).
- 2026-12-18: Example Mapping: yes.
- 2026-12-18: the user favours S5; format conversion is a planned future feature, so a better PDF model pays off
  beyond footnotes.
- 2026-12-18: critics done (`roast.md`): S3 and S4 dropped, S5 survives with fixes F1–F6. Chosen design: **S5**.
- 2026-12-18: a note whose mark is lost (OCR, e.g. `'` for a superscript `1`) goes to the chapter end without a link;
  the reader logs notes found and marks matched.
- 2026-12-18: the line model should hold everything PdfPig can give per line ("tudjon mindent amit lehet"); how much
  of it this feature uses beyond footnotes: see the open question in the chat (topic 11).
- 2026-12-18: a footnote continued on the next page is in scope (unlabelled small block below the gap, previous page
  ended with a note → appended to that note).
- 2026-12-18: no `brainstorm-roast`.
- 2026-12-18: topic 11 → **B**: the line model is used for everything it can improve now, not only footnotes
  (scope list to be agreed).
- 2026-12-18: rules `Reading.PdfFootnotes` (F1–F7), `Reading.PdfFootnoteMarks` (M1–M5) and the `Reading.PdfPageJoin`
  change (J1) approved as drafted in the chat.
- 2026-12-18: the note of a joined paragraph goes to the chapter where the paragraph starts.
- 2026-12-18: scope B agreed (topic 13): (a) footnotes and marks, (b) headings by size with drop caps joined,
  (c) chapters and TOC from those headings (page groups as fallback), (d) running headers, footers and page numbers by
  position too, (e) paragraph start by first-line indent where the page's left edge is steady. (f) bold/italic into
  the translation and (g) tables and multi-column pages go to the backlog.
- 2026-12-18: spec review (`spec-review.md`) done; F1–F11 applied to `spec.md`; one PR (F12); `ReadNote` is log only, not shown in `JobPanel` (F10, decided by Claude).
