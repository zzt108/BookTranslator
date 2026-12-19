# Issue — PDF endnotes

Source: backlog `.doc/plans-issues.md`, "PDF endnotes at the end of the book are not linked to their marks
(2026-12-18)". Phase 1 started 2026-12-18.

**Actual:** the PDF footnote support (`.doc/26-12-18 PDF footnotes/`) reads notes only at the bottom of the page that
holds their mark. Books with *endnotes* — a notes list at the end of the book or at the end of each chapter — report
`PDF footnotes: 0 notes, 0 linked`. The mark in the body stays a stray digit glued to the word (`...comes from
within.7`), and the notes list is read as ordinary prose: notes run together into one paragraph, or the note numbers
come out as paragraphs of their own.

**Expected:** an endnote is linked to its mark like a footnote: the mark becomes `[^n]` in its paragraph and the note
becomes a `[^n] text` paragraph (the `Reading.Footnotes` convention). A note or mark that cannot be matched for sure
stays text, as today.

## Evidence per sample book

Six PDFs from a Calibre library, measured 2026-12-18 with a scratch probe over the current `main` line model and with
`pdftotext`. Page numbers are PDF pages (1-based), not printed page numbers.

- **The Attention Revolution (B. Alan Wallace), `b5`** — endnotes: yes. One "NOTES" section at the end of the book,
  pages 194–200 (printed 177–183; PDF bookmark "Notes" → 194). 122 notes, numbered 1–122 straight through the book
  (no restart per chapter), label = plain number at the left edge, hanging indent for the following lines. Body marks:
  122 raised small digits, all found by today's mark step as raised lines of their own, in order 1–122.
- **How Zen Became Zen (Morten Schlütter), `b2`** — endnotes: yes, scholarly. One "Notes" section at the end of the
  book, pages 196–251 (bookmark "Notes" → 196), with a sub-heading per chapter ("Introduction", "Chapter 1: …",
  "Conclusion") and a running head "Notes to Pages 1–8". 918 notes in 9 groups; numbering restarts at 1 in every
  chapter (27, 94, 127, 85, 169, 103, 136, 153, … notes). Label `n.` with a first-line indent, notes in 9 pt (body
  10 pt). Body marks: 918 superscript digits, but drawn as **superior-figure glyphs in the body font at body size on
  the body baseline**: only the glyph box shows they are raised (box bottom 2.5 pt above the baseline, height 4.5 pt
  against ~6.5 pt for a normal digit). Today's line model does not keep the glyph box, so it sees no mark at all.
- **Dream Yoga (Namkhai Norbu), `b6`** — endnotes: yes, per chapter. A "Notes To Chapter One" section right after each
  chapter (6 sections, each a bookmark), 92 notes, numbering restarts per chapter (16, 7, 23, 23, 14, 9), label `n.` at
  the same left edge as the body text, each note ending with a `[return]` link text (the PDF was made from an e-book).
  Body marks: 92 raised small digits, all found by today's mark step. The PDF also has 234 internal link annotations.
- **Ending the Pursuit of Happiness (Barry Magid), `b1`** — notes: yes, but **without marks**. A "NOTES" section
  (pages 181–190) with a sub-heading per chapter and unnumbered paragraphs, each starting with the section title it
  refers to ("Why Are We (Really) Meditating?: …"). Nothing in the body points to them, so there is nothing to link.
- **Beyond Belief (De Silva), `b8`** — no notes. The only "notes" hit is prose.
- **Buddhist Pilgrimage, `b9`** — no endnotes. It has 2 **page-bottom footnotes** (pages 26 and 28) that today's
  footnote reader misses: the mark is 14 pt against an 18 pt body (0.78), above the mark size limit of 0.75. That is a
  footnote issue, not this feature (backlog candidate).

## Root cause

The footnote reader pairs a mark only with a note on the same page (`PdfFootnoteMarks.Link`, called per page in
`PdfBookReader.Paragraphs`); a mark without a note on its page is written back as its printed digits. Nothing looks
for a notes list elsewhere in the book, so the notes section stays body text, cut into paragraphs by the prose rules.
In one of the three endnote books (Schlütter) the marks are not even seen, because the line model keeps a letter's
size and baseline but not its glyph box.

## Decisions

(none yet)
