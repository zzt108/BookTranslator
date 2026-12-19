# Spec — PDF endnotes linked to their marks

Status: Phase 1 done, spec review (`spec-review.md`, F1–F21) applied on 2026-12-18. Decisions of the user: option A
(`roast.md`); Q1 linked notes go to the end of the mark's chapter; Q2 the heading lines above a fully linked run are
dropped; Q3 superior-figure marks belong to the feature; D2 a pair under 5 needs a large pair nearby; D3 **two PRs**
(A: endnotes for raised marks, B: superior-figure marks); D4 a note before a label gap is not linked unless a vertical
gap shows the break. Example Mapping: yes, rule wording approved on 2026-12-18 (the examples added by the review, marked
"added", approved on 2026-12-18 too). Issue and evidence: `001 issue.md`, measurements: `facts.md`.
**Depends on** PR #33 (PDF page numbers): PR A is built after it is merged, because leaking page numbers would land in
the notes. `PdfReaderVersion` goes up by one from the value on `main` when each PR is rebased (3 → 4 or 4 → 5);
a rebase conflict on that line is expected and trivial.

## 1. Context & Goal

PDF footnote support (PR #32) pairs a mark only with a note on the **same page**. Books with endnotes (a notes list at
the end of the book or after each chapter) keep their marks as printed digits (`PdfFootnoteMarks.cs:60`) and have the
notes list cut into prose. Measured: Wallace 122 endnotes (running numbers), Schlütter 918 (9 chapters, numbering
restarts per chapter, marks are superior-figure glyphs the line model cannot see), Dream Yoga 92 (per chapter).

Goal: the reader links endnotes to their marks by the numbers alone (no heading words, language free): mark groups
(numbering restarts) are paired one to one, in order, with runs of note labels 1, 2, 3 … in the notes section; a pair is
accepted only when ≥ 80% of the group's marks find a note **and** ≥ 80% of the run's notes find a mark. Accepted: the
note lines leave their pages, the marks become reference slots, `NoteCollector` writes `[^n]` in the text and the note
as `[^n] text` at the **end of the mark's chapter**, exactly as for PDF footnotes. Everything unsure stays text.

- **PR A** — the endnote pairing for raised marks (the marks the mark step finds today): Wallace, Dream Yoga. All the
  risky logic.
- **PR B** — superior-figure marks (digits drawn raised by the font, body size, on the baseline): the glyph fields in the
  line model and the mark test; Schlütter. Needs A merged to have any effect.

Out of scope: bookmarks as a hint, PDF link annotations as a confirmer, other label forms (`[7]`, `7)`, circled
digits), 4-digit labels (books with 1000+ notes), stripping a back-link text ("[return]"), a "Notes" chapter at the end
with cross-chapter links, notes keyed by section title without marks (Magid), the two page-bottom footnotes of
Buddhist Pilgrimage (mark 0.78 of the body size, limit 0.75: separate backlog entry), cutting Dream Yoga into chapters.

Principle (unchanged): never delete text on a guess; a doubtful block stays text.

## 2. Affected Files

**PR A** (`src/BookTranslator.Core/Books`):
- `PdfEndnotes.cs` (new) — label runs, note extent, group/run pairing, the fit test, the section heading rule.
- `PdfFootnoteMarks.cs` — the pre-scan is a dry run of `Marked` with a recording `Pair` (digits only, never `*†‡`;
  marks a page note takes are left out of the groups). `Link` keeps its 4-argument signature and gets an overload with
  an optional `IEndnotePairing? endnotes = null`; its `Pair` asks the page notes first, then the endnote pairing.
  The 7 existing test calls stay as they are (`PdfFootnoteMarksTests.cs:60,73,88,101,112,123`,
  `PdfScaleInvarianceTests.cs:167`).
- `PdfFootnotes.cs` — guard: a page-footnote block also needs body-size lines (headings count) above it on its page,
  unless it continues an open note from the page before; `Label` becomes internal and is shared (digits-only through a
  group), not copied.
- `PdfBookReader.cs` — endnotes are `PdfNote`s with their own key prefix `e{page}:{label}:{k}`, kept in a separate list
  that `Link` never gets as page notes; `PdfText` gets `EndNotes` next to `Notes`; `Paragraphs` merges both into the
  dictionary for `NoteCollector`; `ReadNote` and `PdfReaderVersion` (+1 with its comment).
- Unchanged: `NoteCollector`, `HeadingChapters`, the writers.

Tests (`tests/BookTranslator.Specs`): `Features/Reading.feature` (new rules `Reading.PdfEndnotes`,
`Reading.PdfEndnoteGroups`, `Reading.PdfEndnoteEnd`; changed `Reading.PdfFootnotes` and its description);
`Steps/PdfSteps.cs` — one new optional `bold` column (`true`/empty) choosing `Standard14Font.HelveticaBold` per line
(the reason: bold sub-headings and bold body-size headings cannot be built otherwise; everything else the existing
columns `page`, `line`, `size`, `gap`, `x` can do, a negative `gap` puts a row on the previous baseline for the label
column); `Units/` for the run, pairing and fit logic; `.doc/rules-overview.md` regenerated.

Docs: `docs/user-guide.md` lines 59 and 68 (PDF notes, what can go wrong); the rule descriptions of `Reading.PdfFootnotes`
and `Reading.PdfFootnoteMarks` say "same page" (the user owns the wording); `.doc/plans-issues.md` (remove "PDF endnotes
at the end of the book…", add the Pilgrimage footnote mark limit and the "Notes chapter at the end" idea).

**PR B** (`src/BookTranslator.Core/Books`):
- `PdfLayout.cs` (`PdfLetterInfo`) and `PdfLayoutReader.cs` — two **optional trailing** fields `GlyphRise` (box bottom −
  baseline) and `GlyphHeight`, read from `letter.BoundingBox` (`GlyphRectangle` is `[Obsolete]` in PdfPig 0.1.16 and the
  build treats warnings as errors). 0 = unknown: never a superior figure. The six construction sites compile unchanged
  (`PdfBookMetricsTests.cs:12`, `PdfFootnotesTests.cs:16`, `PdfHeadingsTests.cs:14`, `PdfLayoutReaderTests.cs:44`,
  `PdfPageZonesTests.cs:16`, `PdfScaleInvarianceTests.cs:30`); `PdfScaleInvarianceTests` scales the new fields with `k`.
- `PdfFootnoteMarks.cs` — `IsRaisedDigit`/`AppendWithRaisedDigits` get an `|| letter.IsSuperiorFigure` branch (the
  mark sits inside a word at body size; `DetachMarks` only moves whole lines of small digits and is not involved).
- `PdfBookReader.cs` — `PdfReaderVersion` +1.
- Tests: unit tests on `PdfLetterInfo` values (the in-memory builder cannot raise a glyph); `Reading.PdfFootnoteMarks`.

## 3. Architecture & Data Flow

**PR A**, order inside `PdfBookReader.Paragraphs` (all pages are prepared before `Link`, `PdfBookReader.cs:111-117`):
1. Clean pages, detach raised marks, drop running heads and page numbers (as today).
2. **Page footnotes** (bottom block), now with the guard above.
3. **Runs, found once for the whole book (a candidate only; nothing leaves its page yet).** The lines of a page are first
   put in reading order (top to bottom by baseline, lines on one baseline left to right: `PdfPageStack.Order`,
   `PdfLineRows.InReadingOrder`). Bare-number lines that the layout analysis split into a column are rejoined to the
   line(s) on the same baseline (within 0.3 line pitch); a bare number with no text on its baseline is not a label. A
   label line starts with a number going up from 1 (a gap of up to 2 is allowed), has the same boldness and size as the
   run's first label, and is not a heading line (`PdfHeadings`); a bold line starting with a number is not a label.
   **Edges per page:** the label edge is the most common left edge (within `EdgeToleranceRatio` × body size) among the
   page's candidate label lines (at least 3 on the page, or 1 on the page of a run's last notes); the continuation edge
   is the most common left edge of the other lines inside the run; both are measured per page, not taken from
   `SteadyLeft` (null on a notes page whose lines are not body size). Where the two edges are equal (Dream Yoga) the gap,
   bold and size tests carry the note end. A run ends at the first page (or first line below the last note) where the
   expected next label (k+1 … k+3) is not found before a line that is not a continuation; the next page is never
   searched past that point.
4. **Notes:** a note's following lines join it only while they keep its geometry (size within the book's size jitter, a
   continuation edge of that page, no vertical gap over 1.5 line pitch, not a bold-only or centred line). A line without
   a letter or digit (a stray accent or dot, at most 2 characters) inside a run joins the note it lies in and adds nothing
   to its text, whatever its left edge. A line on the baseline of the note's last line, to its right (within 0.3 line pitch), with the run's size and not bold, is a piece of that line (the layout analysis splits a printed line at an accent glyph): it joins the note and ends nothing. A note may hold several paragraphs: a line up to 2 body sizes right of the continuation edge (a first-line indent) continues it, and the centred test needs a line shorter than 85% of the text width (a full-width line with an indent has equal margins too). The first other failing line ends the note. A label gap in a run (k then k+2):
   the note before the gap may contain the missing note's text; it is linked only when a vertical gap over 1.5 line
   pitches lies right after its last line, otherwise it stays text with its mark (D4).
5. **Pre-scan:** the marks of the whole book in reading order, not counting lines inside a candidate run, with a group
   index. A group starts at a *restart*: a mark whose number is at most 2 while the mark before it is larger than 2, or a
   `1` after any mark (a chapter starts with note 1; decided 2026-12-18, so marks `1 2` then `1 2 3` are two groups). Any other fall (`14 16 15`, a small stray digit) stays inside the group.
   A duplicate number in a group: the first pairs, the others stay printed.
6. **Pairing:** groups and runs pair one to one, in order; a run belongs to a group only when it starts after the group's
   last mark in reading order (the same page counts); a group takes the nearest following run that fits; a run that does
   not fit is skipped, not used up. ≥ 80% both ways, else both stay text. A pair of size under 5 (marks or notes) is
   accepted only in a book where a pair of 5 or more was accepted, and only for a run that starts within one page of the
   end of the previous accepted run (D2).
7. Accepted: the note lines leave their pages, the marks become reference slots. The heading lines immediately above the
   first note of an accepted run (no other text between) belong to the run's section; they are dropped only when every
   note of that run is linked (Q2).
8. Paragraphs, headings and the page-end join as today; `NoteCollector` writes `[^n]` and the notes at the chapter end.
9. `ReadNote`: `PDF footnotes: N notes, M linked` as today (N, M count page notes only); when at least one endnote pair
   was accepted or rejected, `; endnotes: X notes, Y linked, Z pairs rejected` is appended (`Reading.feature:999` stays
   unchanged). A rejected pair is logged with its fit (e.g. `rejected 75%/100%`).

No geometry or no body size (the string-level adapter `PdfPagesToParagraphs`): the endnote step does nothing.

**PR B:** superior figure = a digit, `GlyphHeight > 0`, `GlyphRise ≥ 0.15 × Size`, `GlyphHeight ≤ 0.55 × Size`
(measured on Schlütter: the 1948 mark digits have rise 0.24–0.28 and height 0.41–0.46 of the size; the other 25 645
digits ≤ 0.00 and ≥ 0.66; the thresholds sit in the gap). Constants, relative to the letter size, not points. The
"right after a letter or punctuation" condition of the first design is dropped: the glyph box already separates raised
from normal digits, and the condition would lose a mark after a number (`p. 45` + raised `2`). A superior digit after
a digit is therefore a mark too (cost recorded in §4).

Language: digits only; no heading words. Chinese uses digit labels the same way.

## 4. Edge Cases & Risks

- A note swallowing the next sub-heading or chapter title: the geometry rule; the heading stays text.
- A false run (a numbered list in the body, Wallace p. 186 `1–5`, p. 23 `1–10`; Dream Yoga's copyright page): a run must
  come after the group's last mark in reading order and fit; a small pair needs a large one nearby (D2); it is skipped,
  not used up, so it never blocks the real run.
- A body list `1 2 3` after three raised digits in a book with no accepted large pair stays text. A book of one-note
  chapters only is therefore not linked (accepted, D2).
- Dream Yoga's mark order has a flip (`14 16 15`): it stays one group (restart rule). A `1` after a `1` starts a group.
- A lost label (Dream Yoga chapter 4 note 5, Schlütter run 6 note 18): Wallace has no gap between notes, so the note
  before the gap would swallow the next one's text: not linked unless a gap shows the break (D4: may lose a note, never
  a wrong link).
- Stray one-glyph lines (`.`, `´`, Wallace p. 194, 200): see step 4. Page 194 comes in column order: step 3.
- Two groups of the same size (Dream Yoga 23 + 23): each takes its nearest following run.
- Dream Yoga's notes start on the same page as the last body text (p. 14): the same page counts for a run.
- A raised digit inside a note's own text (a nested reference) is not counted in the pre-scan (lines inside a candidate
  run are excluded).
- Endnote keys never collide with page-note keys (prefix `e…`, own list).
- A label such as `2 THE PRACTICE OF THE NIGHT` (bold, a heading) is not a label; a 3-digit year-like `420. this passage`
  is protected by the edge test only where the edges differ (Schlütter); in Dream Yoga the sequence (k+1) is its only
  protection.
- A small-print endnote section on a page that still has body text above it passes the guard and is taken by the
  page-footnote step as loose notes, unlinked: today's behaviour, not a regression. Mixed footnote + endnote books are
  not measured; a failing fit leaves everything as today.
- Thresholds (80%, gap 2, size 5, glyph ratios) are tuned on three books: no held-out PDF. The manual check names a
  fourth.
- Performance: runs are found once; group×run fit tests are O(labels) with G and R at most a few hundred; no quadratic
  loop (`notes.Where(n => n.Page == …)` is O(pages × notes) = 305 × 1000 for Schlütter and keeps page notes only).
- Every started PDF run must be reset after each version bump (`TranslationSource.cs:91`, `RunRestore.cs:34`).
- PR B: a superior digit after a digit (`10` + raised `6`) is a mark; a real mark after a page number is recognised.
  Dream Yoga stays one chapter, so its 92 notes land at the end of the book (chapter cutting is another feature).

## 5. Verification Strategy — Rules & Examples

Example Mapping (wording approved 2026-12-18, including the rows marked "added" that came from the spec review):

| Rule ID | New / Changed | Examples (input → expected) | Feature file |
|---|---|---|---|
| `Reading.PdfEndnotes` | New (PR A) | (1) marks 1–3 in the body, a later list `1 …`, `2 …`, `3 …` → `[^1]`–`[^3]` at the chapter end, the list gone. (2) a numbered list 1–5 in the middle and notes 1–122 later → only the later run links. (3) a label column split from its text → each note keeps its text. (4, added) label lines listed before their texts (column order) → notes 1, 2, 3 with the right texts. (5, added) a bare number with no text on its baseline → not a label. | `Reading.feature` |
| `Reading.PdfEndnoteGroups` | New (PR A) | (1) marks 1–2, 1–3 and runs 1–2, 1–3 → each mark links to its own chapter's note. (2) two groups of the same size → each pairs with its nearest run. (3) one label lost in a run → the other notes link, the lost one's mark stays a digit. (4) a fit under 80% → everything stays text. (5, added) marks `1 2 3 5 4 6`, run `1..6` → all six link (a flip does not split a group). (6, added) one raised `1` in a book and a numbered list `1`, `2` later → stays text. (7, added) two chapters with one note each next to a 5-note chapter → all link. | `Reading.feature` |
| `Reading.PdfEndnoteEnd` | New (PR A) | (1) the last note followed by a body-size bold sub-heading → the heading stays text. (2) a continuation line starting with a number at the continuation edge (`420. this passage`) → part of the note. (3) a notes section fully linked → its heading lines are dropped; one note unlinked → they stay. (4, added) a note line, a one-character line `.` at x=60, the note's last line → one note with both text lines. (5, added) notes `1`, `2`, then a bold body-size line `3 NEXT CHAPTER` after a gap → the heading stays text, note 2 is the last. (6, added) a label gap (note `k`, then `k+2`) without a vertical gap → the note before the gap stays text with its mark; with a gap over 1.5 pitches → it links. | `Reading.feature` |
| `Reading.PdfFootnotes` | Changed (PR A) | A page of small-print notes with no body text above → not taken as page footnotes. | `Reading.feature` |
| `Reading.PdfFootnoteMarks` | Changed (PR B) | (1) `ever.27` with raised glyph boxes → a mark. (2) a body-size digit on the baseline → no mark. (3, reworded) `10` followed by a digit with a raised glyph box → a mark (cost recorded); a digit `⁶` (U+2076) is never a mark. | unit tests + `Reading.feature` |

Automated tests: the examples above, each stating the exact paragraph list; unit tests for the run end, the label edges,
the 80% / size-5 pairing and (PR B) the glyph test with hand-made `PdfLetterInfo` values; the `Meta` scenarios stay green;
the rules overview is regenerated.

Guided manual check (with the user), per PR: the diagnostic runner (scratchpad `diag`, plus a note counter that prints
the groups found per book: count and first/last number) before and after.
- **PR A:** Wallace (1 group of 122; read notes 1–12 of page 194 in order), Dream Yoga (6 groups, 92 notes), Schlütter
  and Magid unchanged (controls), Beyond Belief (control) and **one more book with endnotes** from
  `J:\My Drive\Dharma`, found in the check. Read ten notes in each book against the page images: right text, right mark.
- **PR B:** Schlütter (9 groups, 918 notes), ten notes against the page images; the other books unchanged.
A mark linked to the wrong note is a finding. Test data: copies in the scratchpad, never the originals.

## 6. Diagrams

```plantuml
@startuml
start
:clean pages, detach raised marks, drop running heads;
:page footnotes (bottom block, guard);
:find label runs once (reading order, edges per page);
:cut notes (geometry, stray glyph lines, label gaps);
:pre-scan marks outside the runs -> groups (restart rule);
if (group and run fit? (>= 80% both ways, size >= 5 or nearby large pair)) then (yes)
  :notes leave their pages;
  :marks -> reference slots;
  if (every note of the run linked?) then (yes)
    :drop the heading lines above the run;
  endif
else (no)
  :both stay text (today);
endif
:paragraphs, headings, page-end join;
:NoteCollector: [^n] marks,\nnotes at the chapter end;
stop
@enduml
```
