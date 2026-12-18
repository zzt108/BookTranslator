# Spec — PDF page numbers that stay in the text

Status: Phase 1, design S2 chosen by the user on 2026-12-18 (`roast.md`); Example Mapping: yes, rule wording approved
2026-12-18; spec review F1–F10 applied the same day (`spec-review.md`), decisions: bump `PdfReaderVersion`, keep
long-line anchors, no new `Clean` argument, no roman-folio case. Issue and evidence: `001 issue.md`, measurements: `facts.md`.

## 1. Context & Goal

Printed page numbers stay in the text of some PDF books, as paragraphs of their own or glued into the middle of a
sentence ("within the 2 context of a wider set"). Measured on `main`: Wallace ~153 numbers, Magid 13. The running
heads themselves are already dropped; the zone rule (`PdfPageZones`) misses the numbers when the head block is tight
(head and number closer than `PdfPageStack.GapPitches` = 1.5 line pitches) or when a page number stands above a
repeated footer stamp.

Goal: a bare number in the top or bottom lines of a page is dropped as a page number when the pages around it
continue the same numbering (number minus page index stays constant). The sequence is the one property every page
number has, whatever the layout. Everything else stays as today: the zone rule and its drops, heads, notes, headings.

Out of scope (backlog items): letter-spaced headings, the "•••" ornament paragraph, chapter label and title split,
flattened TOC pages, glyph mapping, endnotes. Decorated numbers ("– 47 –", "47 / 312", roman numerals) are not bare
and stay as today.

## 2. Affected Files

Production (`src/BookTranslator.Core/Books`):
- `PdfPageNumbers.cs` (new) — finds the page numbers of a book by the numbering sequence.
- `PdfPageZones.cs` — `Clean` keeps its signature (the printed-page index of a page is its list index + 1 everywhere
  `Clean` is called), asks `PdfPageNumbers` for the extra drops and applies them after the zone rule; the rest is
  unchanged.
- `PdfBookReader.cs:14` — `PdfReaderVersion` 3 → 4 (the reader cuts paragraphs differently, as its comment
  requires). Decided by the user on 2026-12-18. Consequence: a started PDF run is refused with "reset the run"
  (`TranslationSource.cs:91`, `RunRestore.cs:34`); finished books are untouched; no test hardcodes the version.

Tests (`tests/BookTranslator.Specs`):
- `Features/Reading.feature` — new rule `Reading.PdfPageNumbers`; `Reading.PdfRunningHeaders` description says that a
  number outside the zones is the other rule's job (no scenario changes expected).
- `Units/PdfPageZonesTests.cs`, `Units/PdfScaleInvarianceTests.cs` — no change (`Clean` keeps its signature).
- `Steps/PdfSteps.cs` — no new step: `Given a source PDF with the lines:` (columns `page`, `line`, `size`, `gap`,
  `x`) writes a real PDF. `gap` is extra space above that line, added to `size × 1.2` (`PdfSteps.cs:68`): the tight
  head of Wallace is a body line with a small extra gap, a footer stamp is a last line with a big one. The new
  scenarios must use this step; `Given a PDF page with the lines:` has no geometry.
- `.doc/rules-overview.md` — regenerated.

Docs: `.doc/plans-issues.md` (close the entry "Running heads and page numbers…", add the related findings as their own
entries), `manual-check.md` of this feature.

## 3. Architecture & Data Flow

`PdfPageNumbers.Find(pages, metrics)` (the page index is the list index + 1) returns, per page, the index of at most one extra line to drop.

1. **Edge lines.** In the position stack of a page (top first), the first two and the last two lines. Pages without
   geometry (text-level adapter) are not looked at: they keep the text-level rule.
2. **Anchors.** A number in an edge line: the whole line when it is a bare number of 1–4 digits (the same pattern as
   `PdfPageZones.IsPageNumber`), or the number at the start or end of a longer line ("Introduction 137", "137
   Introduction"). The number is separated from the rest of the line by whitespace. Its **offset** is the number
   minus the page's printed-page index (the list index + 1; empty pages count, as in `PdfLayoutReader`). Long-line
   anchors are kept (decided 2026-12-18: 14 of the 16 Magid drops need them). A roman folio is no anchor.
3. **Decision.** A bare-number edge line is a page number when **another** page within ±2
   (`PdfPageZones.HeaderReach`) has an anchor with the same offset; the page's own anchors never confirm it.
4. **At most one per page.** The zone rule runs first and stays as it is: the lines it drops (also a second bare
   number it takes in `FirstLine`) do not count against the limit. The sequence rule adds at most one drop per page,
   and only when the zone rule dropped no page number on that page, at either edge. With a confirmed bare number
   second from the top and another second from the bottom, the top one goes. On a page of three lines the middle
   line is second from both edges and counts once. So a verse or note number next to a real page number is kept.
   (The first and last line of a page are zone lines already, so the new rule only decides the second line from each
   edge.)
5. **Order in `Clean`:** zone drops, sequence drops, then the repetition rule works on the zones that are left (a
   dropped number is no zone line, so a head under it is found as today).

Scale and language: positions are counted in lines of the stack, not in points; digits only, so the rule holds for
every `TextRules` language including Chinese. The repetition rule's size tolerance is not involved.

## 4. Edge Cases & Risks

- **Verse or koan per page, no printed page numbers:** verse n sits on page n + c, a constant offset, so a verse
  number in an edge line looks like a page number. Accepted: the zone rule already drops such a number when it is the
  first line; the sequence rule widens that to the second. A verse above a real page number is protected by 3.4.
- **No held-out PDF:** the rule was tuned on Wallace, Magid, Schlutter. Mitigation: two more books in the manual
  check (§5).
- **Front matter:** a roman folio is no anchor, so a bare arabic number there can form a false sequence (seen in
  Buddhist Pilgrimage, pages 6–8). Accepted (the roman-folio case is out of scope, user decision 2026-12-18); the
  manual check looks at it.
- **Isolated numbers** (no numbered neighbour within ±2), a 1–2 page chapter, a book with page numbers only on some
  pages: no sequence, the number stays (today's behaviour).
- **TOC references and note numbers** in an edge line stay, because their offset differs from the page offset
  (none matched in the sample books).
- **Two-up scans** (two printed numbers per PDF page): no support, today's behaviour.
- **Anchors from body text** on a short page ("in 1998"): one collision does not make a sequence, it needs the same
  offset on a second page; treated as noise.
- **Empty and missing pages:** an empty page keeps its place in the index; a page the fallback reads (no geometry)
  gives no anchors.
- **Silent glue:** after the drop, the sentence joins without the number (`PdfBookReader.cs:281-293` is unchanged).
- Numbers over 4 digits and numbers with letters are not page numbers (as today).
- No concurrency or memory risk: pure functions over the page lists, run once per book.

## 5. Verification Strategy — Rules & Examples

Example Mapping (wording a draft; the user owns it):

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Reading.PdfPageNumbers` | New | (1) head, then a bare number second, on three numbered pages, tight gap (Wallace) → numbers dropped, head dropped by the zone rule, sentence not glued. (2) bare number above a repeated footer stamp on pages that continue the sequence (Magid opener) → number dropped, stamp dropped. (3) a lone "12" in the second line, neighbours do not continue it → kept. (4) a TOC page with "125" in an edge line, offset differs → kept. (5) pages 1–3: a real page number as the last line (dropped by the zone rule) and a verse number in the second line whose numbers continue 1, 2, 3 on the three pages (their own same-offset sequence) → real numbers dropped, verse numbers kept ("at most one per page"). (6) pages with offsets that differ by one on a neighbour → kept. (7) heads with numbers ("Introduction 137") give the sequence for a bare number on the next page → dropped. | none (decided: one per page, the top one wins a tie; no roman-folio example, a roman folio is unsupported) | `Reading.feature` |
| `Reading.PdfRunningHeaders` | Changed (description only) | Existing: "1984" in the middle of a page stays. Description says: a number outside the zones is handled by `Reading.PdfPageNumbers`. | none | `Reading.feature` |

Automated tests (filter `Description=Run` for the feature; scenario filter `Name~`): the scenarios above under their
rule, each stating the exact paragraph list (a kept lone number is its own paragraph unless the next line starts in
lower case, `PdfBookReader.cs:281-293`; Phase 2 writes the exact text); further scenarios: numbers on odd pages only,
a numbering jump (plate section), a page with fewer than 4 lines; `PdfScaleInvarianceTests` gets one case (the same
pages at another body size drop the same numbers). The `Meta` scenarios stay green; the rules overview is regenerated.

Guided manual check (with the user): run the diagnostic runner (`scratchpad\diag`) before and after on Wallace, Magid,
Schlutter and **two more books from the Calibre library** (`J:\My Drive\Dharma`): `Buddhist Pilgrimage` (Chan Khoon San, 12 bare
numbers and 13 number paragraphs before the change: a held-out book that has the problem) and `Beyond Belief`
(A. L. De Silva, 0 leaks before: a control that must not lose anything), compare "pagenum-only paragraphs" and the glued numbers. Expected: Wallace ~153 →
~0, Magid 13 → 0, Schlutter unchanged, the new books without new losses (read the first lines of ten random pages for
a swallowed verse or list number). Test data: copies in the scratchpad, never the originals.

## 6. Diagrams

```plantuml
@startuml
start
:Page lines (reading order + positions);
:Zone rule: page numbers and repeated heads/footers;
if (page already lost a page number?) then (yes)
  :keep the rest of the edge lines;
else (no)
  :bare numbers in the first 2 / last 2 lines;
  if (a page within ±2 has an anchor\nwith the same offset?) then (yes)
    :drop the one nearest the page edge;
  else (no)
    :keep (today's behaviour);
  endif
endif
:Paragraphs, joins and notes as today;
stop
@enduml
```
