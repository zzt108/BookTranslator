# Roast — PDF reading

`bs-shortlist` results, 2026-12-12. Facts: `facts.md`. Scope B and drift option B were decided before the critics ran.

## Sketches

| # | Axis | Gist | Sent to critics |
|---|---|---|---|
| S1 | smallest change | Per page as today, then stitch the page's last paragraph to the next page's first | yes |
| S2 | where the data lives | Strip page furniture, then one line stream for the whole book, one paragraph pass | yes |
| S3 | reuse a library (boldest) | Paragraphs and headings from PdfPig geometry: gaps, indent, font size | yes |
| S4 | where it runs | Merge pass on the finished paragraph list, independent of pages | no — a general form of S1 with more false merges |
| S5 | build vs reuse a tool | calibre `ebook-convert` PDF → EPUB, then the EPUB reader | no — an external program dependency in Core |

## Principle found during the round

A split **between** two sentences is harmless for translation (the model sees two whole sentences); a merge of two real
paragraphs is mildly harmful (structure lost, one `Paragraph count` warning). Only a split **inside** a sentence
damages the output. So the reader should join only where a sentence is clearly unfinished, and otherwise keep today's
break.

## S1 — stitch at page ends (survives, fixed)

### Critic findings (round 1)

- Serious, fixed: stitching into the previous chapter conflicts with the chapter flush and `pageStarts`
  (`BookReader.cs:60–67`); a page that is all continuation leaves a bookmark without a target (`PositionOf`, 95–100).
  → Fix 5: chapters and `pageStarts` are built after stitching.
- Serious, fixed: the Chinese stitch rule is greedy; the heading rule ("short, no sentence end") also matches other
  lines. → Fix 3: a heading is never stitched; fix 4: no lower-case test, only "does not end a sentence".
- Serious, fixed: the lower-case test misses a continuation with a capital ("I", a name). → Fix 4.
- Serious, fixed: lines are joined with a space (`BookReader.cs:136–137`), wrong for Chinese. → Fix 2.
- Serious, reduced: running-header detection is unreliable (per-chapter headers, odd/even, order with page numbers).
  → Dropped from this feature; only page numbers (as today) and the watermark token are removed.
- Serious, fixed: full-line width per page is useless on sparse pages (`BookReader.cs:112`). → Fix 2: fallback.
- Serious, accepted: signature churn — `ReadPdf` has no language; `PdfTextToParagraphs` is public and tested.
  → `BookReader.Read(path, pagesPerChapter, rules)`; the 4 scenarios run through a one-page call.
- Minor: the whole PDF text is held in memory (two passes). Accepted: plain text of one book.
- Minor: the `PdfReader` constant needs a manual bump on every later tweak; must not drift non-PDF runs. → Fix 6.
- Minor: every existing PDF project needs "Re-run from scratch". Accepted by decision B.

### Fixed version (sent to a fix critic)

1. Read all pages into per-page paragraph lists. Furniture: bare page numbers (as today); the `OceanofPDF.com` token is
   removed from its line, not the whole line. No running-header detection.
2. Per-page split as today with the language sets from `TextRules` (Chinese sentence ends `。！？…」』`; a caseless
   script skips the upper-case start test); CJK lines joined without a space; a page with fewer than 5 non-empty lines
   uses the book's median full width.
3. Heading: a single-line paragraph, shorter than 50 % of full width, no sentence end. Never stitched.
4. Stitch page n's last paragraph to page n+1's first when the former does not end a sentence and neither is a heading.
   No lower-case test. De-hyphenation as today. Empty pages skipped.
5. Chapters and `pageStarts` built after stitching, by the page of a paragraph's first line.
6. `RunFingerprint.PdfReader`, set only for PDF books; a stored PDF run without it counts as 1.
7. Test seam `PdfPagesToParagraphs(pageTexts, rules)`; guided manual check on a Holotropic copy (34 cut boundaries
   before).

### Fix critic

Holds. Remaining points:
- The `PdfReader` diff must fire before any stored chunk is touched (`EnsureSameLayout` reads the book only when a
  layout was recorded, `TranslationSource.cs:114–121`). → Spec: drift check order.
- The heading rule keeps a few cuts (a one-line chapter ending, a short list item) and must exclude a line ending in a
  hyphen. → Spec.
- Median fallback for a book with no full page: undefined. → Spec: then the page's own value.
- Chinese: a page ending on `」` inside a quote splits; accepted.
- All callers of `BookReader.Read` (tests included) get the new parameter. → §2 Affected Files.
- Known, accepted: footnotes at a page bottom still separate the halves of a sentence; running headers stay.

## S2 — one stream for the whole book (dropped)

- Serious, not fixable within the idea: dropping the page boundary loses real paragraph breaks — a paragraph that ends
  with a full-width line at a page bottom merges with the next page's first paragraph, because the "short line" guess is
  the only break left (`BookReader.cs:130`). Reintroducing page awareness turns S2 into S1.
- Serious: headings at a page top lose the empty line before them, so chapter headings are missed.
- Serious: footnotes land between the halves of a sentence in the middle of the stream.
- Serious: one book-wide 80th percentile is skewed by contents pages, poems and tables.
- Serious: fingerprint scope (same as S1, fixable).
- Minor: chapter loop over blank pages, test seam misses extraction, memory.

Reason dropped: its core move (no page boundary) is what causes its main flaws; fixing them converges on S1.

## S3 — geometry from PdfPig (survives, open flaws, not fixed)

No fatal flaw. Serious, left open (the fixes are a project of their own):
- Many thresholds (6 %, 30 %, 1.15×, 1.5×, 75 %) with no corpus to calibrate them; Gherkin tables and generated PDFs
  cannot show real-book behaviour.
- Each threshold tweak or PdfPig upgrade needs a `PdfReader` bump, which forces every PDF project to re-run.
- False positives: drop caps as headings, block quotes/poetry/lists split per line, mirrored margins, multi-line
  headings, footnotes inside the 6 % band or not.
- Two-column pages, tables, rotated pages: own baseline grouping replaces `ContentOrderTextExtractor`'s reading order
  — a regression.
- Chinese: `GetWords()` splits on spaces; letters would be needed.
- The page-end rule is undefined for block-style (non-indented) paragraphs: the gap rule cannot cross pages.
- Minor: bold by font name, two-pass read, rule rewrite, overall cost high.

Best at: headings and Chinese paragraphs from real layout, and a base for a later TOC-from-headings feature.
