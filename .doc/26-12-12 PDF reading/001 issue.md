# 001 — PDF reading package

Source: the backlog analysis of 2026-12-12 (item 1a), started by the user with "start phase 1".

## The request (as given, translated from Hungarian)

1a. The PDF reading package (value: high, effort: L)

- Why now: this is the only entry that produces wrong output. In the "Holotropic Mind" run 34 of the 121 chunk
  boundaries cut inside a sentence, and at least 8 of them show in the translation. Probably the same cause as the
  `Paragraph count` warning on 80 of the 120 chunks.
- Evidence: `BookReader.cs:61` calls `PdfTextToParagraphs` per page, so every page end closes a paragraph.
- What can go into one package: these live in the same two methods (`ReadPdf`, `PdfTextToParagraphs`):

```
ReadPdf ──► PdfTextToParagraphs (per page)
   │            ├─ page end = paragraph end        ← "PDF page end"
   │            ├─ only upper case/quote opens     ← "Chinese PDF"
   │            └─ heading merged into the text,
   │               OceanofPDF watermark            ← not in the backlog
   └─ bookmark → TOC                               ← "TOC for a PDF"
```

- Why L: the chunk layout changes, so existing PDF projects drift. To be decided in Phase 1.
- First step: new feature folder, Phase 1, starting from `analysis.md` F1.

## Backlog entries covered

- "A page end of a PDF breaks paragraphs and sentences" (`.doc/plans-issues.md`)
- "Paragraphs of a Chinese PDF merge into page-sized blocks"
- "Table of contents for a PDF without useful bookmarks"
- `.doc/26-12-12 Holotropic run analysis/analysis.md` F1, F2, F5

## Decisions

- 2026-12-12 Scope B: page end, Chinese PDF paragraphs, headings split from the text, watermark removed. TOC for a PDF
  stays in the backlog.
- 2026-12-12 Old PDF projects: a PDF reader version in the run fingerprint; a missing version counts as 1; a change is
  drift (reset needed). The old algorithm is not kept.
- 2026-12-12 Example Mapping: yes.
- 2026-12-12 Design: S1 (stitch at page ends, fixed version in `roast.md`). S2 dropped, S3 not chosen (left for a
  later TOC-from-headings feature with its own PDF corpus).
- 2026-12-12 Accepted leftovers, logged in the backlog: footnotes at a page bottom, running headers, a Chinese page
  ending inside a quote.
- 2026-12-12 Sketches sent to the critics: S1 (stitch at page ends), S2 (one stream for the whole book), S3 (geometry
  from PdfPig).
- 2026-12-12 Rule wording approved; Phase 1b spec review in a Sonnet subagent.
- 2026-12-12 Phase 1b findings 1–10 accepted (8 as a documented edge case, no chain limit).
- 2026-12-12 Heading rule reworded: a heading is a short line without a sentence end that starts a paragraph (also at
  a page bottom without an empty line before it).
- 2026-12-12 Scope A: running headers/footers are dropped (a first/last line repeated, digits ignored, on a page up to
  2 pages away; the user set the minimum to 2 pages). Footnotes and TOC are separate features (backlog).
- 2026-12-12 Test books: "The Turning Point" (headers, headings, footnotes, no bookmarks), "Antwort auf Hiob"
  (footnotes, soft hyphens, bookmarks), "The Holotropic Mind" (page-end cuts, old run drift).
- 2026-12-12 `Reading.PdfRunningHeaders` wording approved (repeat on a page up to 2 pages away). Phase 1 done.
