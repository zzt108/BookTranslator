# Roast — PDF running heads and page numbers

`bs-shortlist` run of 2026-12-18. Facts: `facts.md`. The user was not available to pick sketches, so the three
recommended ones went to the critics (one critic each, then one fix check for S1 and S2).

## Sketches

| # | Axis | Gist | Critics? |
|---|---|---|---|
| S1 | smallest change, in place | Patch `PdfPageZones`: a page number second in the fallback zone, and a number block next to a zone, join the zone. | yes |
| S2 | numbering decides, not position | A bare number near a page edge is a page number when nearby pages continue the same sequence (number − page index constant). | yes |
| S3 | geometry learned from the whole book | Learn the book's recurring top/bottom baselines (odd/even pages); lines in those bands are zone lines, gap or not. | yes |
| S4 | tune the threshold | Make the zone gap book-relative or lower than 1.5 pitches. | no: fixes Wallace by luck (1.468), not Magid; `GapPitches` is shared with the footnote block. |
| S5 | reuse PDF metadata | Read `/PageLabels` from the catalog and drop edge lines equal to the page label. | no: PdfPig has no page-label API; labels are often missing or differ from the printed numbers. |

## S1 — patch the zone rule — survives with fixes

Idea: (1) fallback zone = first stack line, plus the second when it is a bare number; (2) a block of bare numbers
next to a zone block joins the zone. Drop rules, `GapPitches`, text-level pages unchanged.

Critic findings:

- **Serious, holds:** rule 1 drops "1984" in `Reading.feature:368` ("A line of digits in the middle of a page stays");
  the fallback is the common path on body pages, so any list or verse number in line 2 would go.
- **Serious, holds:** rule 2 drops a chapter numeral below a "CHAPTER" label (label = top zone, numeral = next block).
- Serious, **does not hold:** "Magid gap above the number is unmeasured". Measured: 1.8 pitch above, 1.6–2.3 below.
- Minor: `FirstLine` is shared by top and bottom; the new branch must be mirrored on purpose.
- Minor: Wallace: 148 of ~153 pages measured at 1.468/1.335 pitch; the rest have a gap and work today.
- Minor: two patches keyed to one book each; the silent glue path stays for anything else the zones miss.

Fix: (a) the second line joins only when it is a bare number **and** the first line is dropped as a repeated running
head; (b) exactly one bare-number line joins only when the zone block it borders is itself dropped as repeated (the
download stamp). Fix check: **holds**. Conservative misses remain: a 1–2 page chapter (head not repeated), a head that
changes on every page. Needs two passes (decide "repeated" first, then widen). The stamp is on every Magid page and is
dropped today as a repeated footer, so (b) fires. Remaining risk: a lone figure or axis number right above a repeated
footer.

## S2 — page-number sequence — survives with fixes

Idea: new `PdfPageNumbers`, called from `PdfPageZones.Clean`. Edge lines = first 2 and last 2 stack lines. Anchors =
numbers at the start or end of edge lines; offset = number − page index. A bare-number edge line goes when a page
within ±2 has an anchor with the same offset.

Critic findings:

- **Serious, holds partly:** a book with one verse/koan per page (verse n on page n + c) has a constant offset, so the
  verse numbers look like page numbers. Today the zone rule already drops such a number when it is the first line
  (`PdfPageZones.cs:35`); S2 widens that to the second line.
- Serious: tuned on the books that motivated it; no held-out PDF. Accepted: the Phase 3 manual check should add one
  or two more books from the library.
- Serious, out of scope: decorated numbers ("– 47 –", "47 / 312", roman numerals) are not bare and still leak. None
  seen in the sample; can be added later (anchor and bare-number pattern).
- Minor: anchors also come from body lines on short pages ("in 1998"); a collision needs the same offset on two
  pages, so it is noise.
- Minor: `Clean` gets no page numbers today; it must receive them, not assume index + 1. Tests calling `Clean`
  (`PdfPageZonesTests.cs:25`, `PdfScaleInvarianceTests.cs:146`) change.
- Minor: 2-up scans (two printed numbers per PDF page) get no support → today's behaviour. Isolated numbers (no
  numbered neighbour within ±2) stay.
- Minor: two "bare number" drop paths with different rules; `PdfPageStack` built twice unless shared.
- Minor: it fixes numbers, not heads; but only numbers leak in the sample.

Fix: at most one page number per page: the zone-rule drop stays as today; the sequence rule adds a drop only when the
page has no other page number, and of several candidates only the one nearest the page edge goes. `Clean` receives the
page numbers. Fix check: **half holds**: it protects a verse number on a page that also has a real page number, not a
verse-per-page book **without** printed page numbers. That case stays lost, as it already is when the verse is the
page's first line.

## S3 — book-learned edge bands — dropped

- **Fatal:** the Magid fix is a coincidence. Opener numbers spread over y 40–51 (11 pt); a ¼-pitch band is ~4 pt;
  13 openers are far below the 30% share, so they form no band of their own.
- **Serious:** the bands are mostly body lines (first and last baselines of a grid-set page), also in the control
  book; every body line in a band becomes a zone line, so bare note numbers, TOC references and verse numbers there
  go (`PdfPageZones.cs:35`) and the repetition rule can eat a refrain or "* * *".
- Serious: metrics are built before `CleanPage`/`DetachMarks` (`PdfBookReader.cs:110-111`), so the band count sees
  lines the zones never see. Absolute y positions break on mixed page sizes and crop boxes; parity by PDF index is
  flipped against the printed page (Wallace offset −17).
- Minor: zones may exceed `MaxZoneLines`; a second geometry model with its own clustering, tests and docs.

## Comparison of the survivors

| | S1 patched zones | S2 page-number sequence |
|---|---|---|
| Fixes Wallace (153 numbers) | yes, where the head repeats | yes (159 supported) |
| Fixes Magid openers (13) | yes (stamp repeated) | yes (16 supported) |
| Changes on Schlutter, Dream Yoga, Milarepa | none expected | none (Schlutter's numbers already dropped) |
| New false-positive risk | a lone number right after a repeated head or above a repeated footer | a verse-per-page book without printed page numbers (second line) |
| Cost | small: one class, two branches, two-pass zone | medium: new class, `Clean` signature, new Rule |
| Generalises to the next book | weak: each branch is one layout | strong: any layout where the numbers run in sequence |

## Recommendation

**S2.** The measured failures are all page numbers, not heads, and the sequence is the one property every page
number has whatever the layout; S1 adds two layout-specific branches that the next book will need a third of. S2
also leaves the TOC references and note numbers alone in the sample, which S1 can't tell apart from page numbers
except by position. S1 stays the cheaper fallback if the user wants the smallest diff.
