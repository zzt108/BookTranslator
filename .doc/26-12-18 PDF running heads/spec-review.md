# Spec review — PDF page numbers that stay in the text

Phase 1b, fresh-eyes review of `spec.md` against the code and the tests (2026-12-18). Nothing was changed outside this
file. Rule wording stays the user's: every proposal below is a proposal.

## Summary and verdict

**Needs changes before Phase 2 — small ones.** The design (sequence of printed numbers, "number minus page index
constant") holds up against the code and against six real books. No finding breaks it. But:

- two points need a user decision (version bump, long-line anchors stay or go),
- the examples are not yet precise enough to become scenarios (no exact output, example 5 would not test what it
  claims),
- §3 has two wording gaps (own-page anchor, tie-break) and one simplification the code allows (the first line is
  always a zone line already).

Prototype used for the numbers below: a throwaway console project in the scratchpad (`proto`) that reads the raw
layout of each sample book (`PdfLayoutReader.Read`) and applies the §3 anchor and decision steps. It runs on the raw
layout, before `CleanPage`, `DetachMarks` and the zone rule, so it **over-counts** drops (it cannot tell which ones the
zone rule already makes today). It proves the existence of anchors and sequences, not the final drop counts.

| Book | Bare numbers in edge lines | Would pass the sequence check | Offsets seen (number − page) |
|---|---|---|---|
| Magid (b1) | 18 | 16 | −18 ×16, two strays |
| Schlutter (b2) | 285 | 284 | −13 ×284 |
| Wallace (b5) | 172 | 159 | −17 ×159, four strays |
| Dream Yoga (b6) | 3 | 0 | three different offsets (control: nothing dropped) |
| De Silva (b8) | 0 | 0 | — |
| Buddhist Pilgrimage (b9) | 302 | 301 | −6 ×150, −5 ×76, −7 ×75 (offset jumps: plates/sections), one stray |

## What checked out

- `PdfPageLayout.Number` is the **physical** 1-based page index (`PdfPig page.Number`, `PdfLayoutReader.cs:62,69`),
  not the printed number. Empty pages keep their `Number` (`ReadPage` returns the empty layout, `:35-47`); fallback
  pages (`ContentOrder`) keep it too and have no geometry. The text-level adapter uses `i + 1`
  (`PdfBookReader.cs:~85`). The spec's reading of "empty pages count" is right. Wording: call it the *page index*, not
  the "printed-page index" (§2).
- Callers of `PdfPageZones.Clean`: exactly three — `PdfBookReader.cs:112`, `PdfPageZonesTests.cs:25`,
  `PdfScaleInvarianceTests.cs:146`. §2 lists all of them. All test layouts number their pages `i + 1`.
- Anchors from running heads are **essential**, not a luxury: in Magid 14 of the 16 numbers pass only because of
  heads like "2 • Ending the Pursuit of Happiness" on the neighbour pages (prototype, bare-only anchors would leave 2).
  In Wallace, Schlutter and Buddhist Pilgrimage bare anchors alone are enough (0 drops need a long-line anchor).
- Offset jumps (b9) are no problem: every page still has a same-offset neighbour within ±2 on its own side of the
  jump. Numbers on odd pages only work (±2 reaches the next odd page).
- No year-like anchor produced a false sequence in the six books (3 long-line anchors with a 4-digit year or a leading
  number: none shared an offset with a bare number).

## Findings

### F1 (high for Phase 2: testability) — examples have no exact expected output, example 5 does not test its rule

§5 states outcomes as "dropped" / "kept", but a Reqnroll scenario needs the exact paragraph list (`Then the paragraphs
are ...`). Examples 3, 4, 6 ("kept") are the weakest: what does a kept lone "12" turn into — its own paragraph, or
glued into the sentence (`PdfBookReader.cs:281-293`: short line → own paragraph unless the next line starts in lower
case)? Phase 2 must write the exact text; the spec should say it. Also:

- **Example 5 is built wrong.** A verse number in the second line is kept anyway when its offset differs from the
  neighbours' offsets. To exercise rule 3.4 the verse number must itself form a same-offset sequence (verse n on page
  n + c on neighbour pages) *and* the page must have a real page number dropped by the zone rule at the other edge.
  Otherwise the scenario passes with or without the "at most one" rule.
- Example 7 (head with a number gives the sequence for a bare number on the next page): say which pages carry what;
  see F2.
- Missing examples: the offset-1 near miss in (6) needs concrete numbers; "numbers on odd pages only"; an offset
  jump (plate section); a page with fewer than 4 lines (F5); a front-matter page with a roman folio and an arabic
  bare number (F7); a Chinese-text page (needs a CJK font, the step skips the scenario on a machine without one).

Proposed change (§5, example 5 and a new example 8, wording a draft):

```diff
-(5) a page whose real page number the zone rule already dropped, plus a verse number in the second line → verse number kept.
+(5) pages 1-3: a real page number at the bottom (dropped by the zone rule) and a verse number n in the second line,
+    verse numbers continue 1, 2, 3 on the three pages (their own same-offset sequence) → real numbers dropped, verse
+    numbers kept ("at most one per page").
+(8) front matter: page 1 has a roman folio "vi" as last line and a bare "1" above it, pages 2-4 carry arabic
+    numbers with the same offset as that "1" → state the intended result (kept, or dropped) before Phase 2.
```

### F2 (medium) — §3.3: does a page's own head anchor count?

"A bare-number edge line is a page number when a page within ±2 has an anchor with the same offset." Read literally,
the page itself is "within ±2", so a page with a head "Introduction 137" and a bare "137" (a note, a repeated
number) would confirm itself. Magid-style heads ("2 • Ending ...") plus a bare "2" on the same page would be dropped
with no sequence at all. The prototype assumed "another page".

```diff
-3. **Decision.** A bare-number edge line is a page number when a page within ±2 (`PdfPageZones.HeaderReach`) has an
-   anchor with the same offset.
+3. **Decision.** A bare-number edge line is a page number when **another** page within ±2 (`PdfPageZones.HeaderReach`)
+   has an anchor with the same offset. The page's own anchors never confirm it.
```

### F3 (medium) — step support: all examples can be written, with these limits

`Given a source PDF with the lines:` (`PdfSteps.cs:33-70`) lays lines top-down from y = 760; the `gap` column is
**extra space above that line**, added to `size × 1.2` (`PdfSteps.cs:68`). `When the source book is read` / `Then the
paragraphs are` exist (`Reading.feature` ~line 224). Checked against each example:

| Need | Writable? | How |
|---|---|---|
| Tight head + number (Wallace, 1.468 pitch) | yes | body 12 pt gives pitch 14.4. Head 7 pt, number 8 pt, first body line `gap` = 6.74 (14.4 × 1.468 = 21.14 = 14.4 + 6.74). The pitch is the **median of body-size lines**, so every page needs several body lines at the most common size, or `LinePitch` is wrong. |
| Footer stamp below a number | yes | the stamp is the last line with a large `gap` (> 1.5 pitch, e.g. 30) |
| Head with a number | yes | the text "Introduction 137" |
| Empty page | yes | a page number with no row is an empty page (`ReadingSteps.cs:35`; `PdfSteps.cs:62`) |
| No-geometry page | **no, other step** | only `Given a PDF page with the lines:` (`ReadingSteps.cs:35-49`) builds geometry-less lines; those scenarios cannot test the new rule, only that it stays silent. Existing `Reading.PdfRunningHeaders` scenarios use that step, so they are unaffected. |
| Chinese text | yes, conditional | `NeedsCjk()` embeds a Windows CJK font; the scenario is skipped (not failed) without one |

Not missing: no new step is needed. What the spec should add to §2/§5: scenarios of the new rule use the **source PDF**
step (not the "PDF page" step), need ≥ 3 pages and ≥ 5 body lines per page, and the gap values above.

```diff
-- `Steps/PdfSteps.cs` — no new step expected: `Given a source PDF with the lines:` (columns `page`, `line`, `size`,
-  `gap`, `x`) already writes a real PDF with chosen gaps.
+- `Steps/PdfSteps.cs` — no new step expected: `Given a source PDF with the lines:` (columns `page`, `line`, `size`,
+  `gap`, `x`; `gap` is extra space above the line) already writes a real PDF with chosen gaps. The scenarios of the new
+  rule use this step, not `Given a PDF page with the lines:` (no geometry). Each page needs several body lines so the
+  book's line pitch is the body pitch.
```

### F4 (medium) — simplification: the first line of a page is always a zone line, so the rule only matters from the second line

`Zones` (`PdfPageZones.cs:68-82`) takes `stack.Take(gaps[0])` when that is ≤ 2 lines, else `FirstLine`; both include
stack index 0. The bottom side is symmetric. So a bare number at the very first or last line is **already dropped** by
the zone rule today (`:35`). The only line the sequence rule can newly drop is the second line from an edge that the
zone does not cover (Wallace tight case, Magid number above a stamp). Anchors still read the first two lines, the
drop target is one line per edge. Effects:

- §3.1 "first two and last two lines" can read "the second line from the top and from the bottom" for **drops**, and
  the "fewer than 4 lines, edge lines overlap" problem shrinks to a 3-line page (F5).
- §3.4's tie rule ("nearest the page edge") becomes trivial: the only candidates are top-2nd and bottom-2nd.

```diff
-1. **Edge lines.** In the position stack of a page (top first), the first two and the last two lines. Pages without
-   geometry (text-level adapter) are not looked at: they keep the text-level rule.
+1. **Edge lines.** In the position stack of a page (top first), the first two and the last two lines give **anchors**.
+   Only the second line from the top and the second line from the bottom can be **dropped**: the first and last line are
+   zone lines already, and a bare number there goes by the zone rule. Pages without geometry (text-level adapter) are
+   not looked at: they keep the text-level rule.
```

### F5 (medium) — pages with fewer than 4 lines, tie-break, and "dropped by the zone rule" scope

- On a 3-line page the middle line is the second line from both edges. A 2-line page: its second line is the last
  line, a zone line already (F4). A 1-line page: both. State the rule: "a line that is the second line from both edges
  counts once".
- §3.4 "only the one nearest the page edge goes" is undefined for equal distance and for a candidate at the top vs one
  at the bottom. With F4 it becomes: if both the top-2nd and the bottom-2nd are bare confirmed numbers, drop the **top**
  one, keep the other (or, as the spec's open question, allow both). Needs the user's one-line decision, recommendation
  below.
- "the page has no page number dropped by the zone rule" means on either edge. `FirstLine` can also drop two bare
  numbers (page number first, then the next bare number is a zone line, `:88-97`); that is today's behaviour and
  outside the "at most one" rule, which only limits the sequence rule. Say so, or a reader will expect the limit to
  hold globally.

```diff
-4. **At most one per page.** ... among several candidates only the one nearest the page edge goes.
+4. **At most one per page.** ... the sequence rule adds at most one drop per page: with a confirmed bare number second
+   from the top and another second from the bottom, the top one goes. Numbers the zone rule drops (including a second
+   bare number it takes in `FirstLine`) are not counted against this limit. On a page of three lines the middle line is
+   second from both edges and counts once.
```

### F6 (medium, **needs a user decision**) — `PdfReaderVersion` 3 → 4

Where it lives: `PdfBookReader.cs:14`; stored in the run fingerprint (`RunFingerprint.cs:24,42,50`), the chunked
book (`ChunkedBook.cs:70`), checked in `TranslationSource.EnsureSameLayout` (`:91`, throws "The PDF reader changed since
the run started (new app version); reset the run.") and `RunRestore.cs:34` ("reset the run"). A run recorded without a
version reads as version 1 (`RunFingerprint.cs:50`). Consequence of the bump: **every started PDF run must be reset**
(translated chunks lost), existing finished books are untouched. Tests: none hardcode the number
(`Run.feature:86,115` use the changed-setting name `PdfReader`; `DriftSteps.cs:53-56` removes the field), so no test
changes.

Precedent: version 3 arrived in `9d7a96b`, and the seven later reader changes of the same day (zones, footnotes,
headings, thresholds, `8f2d1c3`) did not bump it. The code comment says to bump when the reader cuts paragraphs
differently, which this change does. If v3 never reached a user, a bump costs nothing; if a started run exists, the
bump forces a reset, while no bump leaves `SourceLayout` (chunk hash) as the only guard.

Recommendation: bump (the comment's rule, honest fingerprint), **if** the user has no started PDF run they want to
keep. The user should answer that. Add the consequence to §2:

```diff
-- `PdfBookReader.cs:112` — passes the page numbers to `Clean`; `PdfReaderVersion` 3 → 4 (the reader cuts paragraphs
-  differently, as its comment requires).
+- `PdfBookReader.cs:112` — passes the page numbers to `Clean`; `PdfReaderVersion` 3 → 4 (the reader cuts paragraphs
+  differently, as its comment requires). Consequence: a started PDF run is refused with "reset the run"
+  (`TranslationSource.cs:91`, `RunRestore.cs:34`); no test hardcodes the version.
```

### F7 (medium) — false sequences from other bare numbers (front matter, notes, chapter numerals)

The spec's "none matched in the sample books" for TOC and note numbers is not fully supported:

- Buddhist Pilgrimage front matter (physical pages 6-8): a bare "1" sits above a roman folio "vi" (second line from the
  bottom) and shares offset −5 with the arabic "3" of page 8; the prototype lets it pass. It is probably a detached
  note or list number (prototype runs before `DetachMarks`, so it may disappear in the real order), but it shows the
  mechanism: **roman folios are not anchors, so a stray arabic number next to one is checked against a different
  numbering run.** Needs an eye in the manual check (pages 6-8 of b9) and example 8 (F1).
- A chapter numeral on its own line ("7") on an opener, in a book where chapter n opens on printed page n, or a verse
  book with verse n on page n + c (§4 already accepts the latter). Narrow, accept, keep in §4.
- Anchors from long lines: "21 Nov-5 Dec 1997" (b9 p153) and "7 . Pilgrimage Groups from 1991-2001" (p152) start
  with a number; they only matter if a bare number nearby has the same offset (none did).

No change to the rule proposed, since a stricter check (two matching neighbours) would lose the first and last page of
every section and Magid's sparse sequence. Add the b9 front matter to the manual check and extend §4:

```diff
+- **Roman folios in front matter:** a roman page number is no anchor, so an arabic bare number (note, list item) next to
+  it is checked against the arabic run only. Seen in Buddhist Pilgrimage pages 6-8; checked in the manual check.
```

### F8 (medium, **needs a user decision**) — long-line anchors: keep (recommended)

§3.2 lets "Introduction 137" / "137 Introduction" give an anchor. The prototype shows they are required: 14 of 16 drops in
Magid depend on them (running head "2 • Ending the Pursuit of Happiness" on neighbours, bare number on the opener).
Without them Magid would keep 12 of its 13 numbers, the book that motivated the stamp case. Keep. The risk is the
single collision per §4 ("one collision does not make a sequence"), which is covered only if the confirming anchor must
sit on **another** page (F2). State the evidence in the spec so the user can decide with it:

```diff
-2. **Anchors.** ... or the number at the start or end of a longer line ("Introduction 137", "137 Introduction").
+2. **Anchors.** ... or the number at the start or end of a longer line ("Introduction 137", "137 Introduction"). The
+   long-line anchors are needed: without them 14 of 16 numbers in Magid stay (measured, Phase 1b).
```

### F9 (low) — `Clean` needs no new argument

`PdfPageLayout.Number` equals the list index + 1 in every producer (`PdfPig` sequential pages, the adapter, all
tests, F-list above). `Clean(pages, metrics)` can use the list index as the page index; no signature change, no edit of
`PdfPageZonesTests.cs:25` and `PdfScaleInvarianceTests.cs:146`, no `numbers` plumbing. The existing local
`numbers` (`PdfBookReader.cs:113`) is built after `Clean` and needs no move either. Trade-off: it relies on an
invariant that the layout builders keep. If the user prefers explicitness, keep the argument as in §2. Recommendation:
drop the argument, document the invariant in the XML summary of `Clean`.

```diff
-- `PdfPageZones.cs` — `Clean` receives the printed-page index of every page (`PdfPageLayout.Number`), asks
-  `PdfPageNumbers` for the extra drops and applies them after the zone rule; the rest is unchanged.
-- `PdfBookReader.cs:112` — passes the page numbers to `Clean`; ...
+- `PdfPageZones.cs` — `Clean` uses the list index of a page as its page index (the pages list is parallel to
+  `layout.Pages`, whose `Number` is the sequential page index), asks `PdfPageNumbers` for the extra drops and
+  applies them after the zone rule; the signature stays.
+- `PdfBookReader.cs:112` — unchanged call; ...
-- `Units/PdfPageZonesTests.cs:25`, `Units/PdfScaleInvarianceTests.cs:146` — call `Clean` with the new argument.
+- `Units/PdfPageZonesTests.cs`, `Units/PdfScaleInvarianceTests.cs` — no change (add one scale case, §5).
```

### F10 (low) — order of rules in `Clean` and the `FirstLine` fallback (§3.5): correct, say why

Checked: the zone sets are computed before any removal, from stack indices; removal happens last
(`PdfPageZones.cs:61-62`). A sequence drop is a **second-line** number (F4), so it is never in the zone list the
repetition rule reads (the zone is index 0 only, or index 0-1 when a gap sits below index 1 — then index 1 is a zone line
and the zone rule already took the bare number). So the zone lines are not changed by the new drops, and
`FirstLine` is not affected: it continues past index 0 only when index 0 is a bare number, which the zone rule drops
itself. Wallace tight case: stack [head, number, body]: no gap → `FirstLine` = [head]; head dropped by repetition,
number by the sequence. Magid opener: stack [..., number, (gap) stamp]: bottom zone = [stamp]; number outside the zone,
dropped by the sequence. Both flow as §3.5 says. The sentence in §3.5 can name this: "the zones are computed first
and the sequence drop is only ever outside them".

```diff
-5. **Order in `Clean`:** zone drops, sequence drops, then the repetition rule works on the zones that are left (a
-   dropped number is no zone line, so a head under it is found as today).
+5. **Order in `Clean`:** the zones and the sequence candidates are both found on the stack of the **unchanged** page, the
+   drops are applied together at the end. A sequence drop lies outside the zones (second line, not covered by the zone),
+   so the repetition rule sees the same zone lines as today.
```

### F11 (low) — scope and simplicity

- Nothing beyond the request. The new class `PdfPageNumbers` is justified (a second algorithm over the book; keeps
  `PdfPageZones` from growing past ~200 lines). An in-place alternative: `Zones()` could treat a confirmed second-line
  number as part of the zone — rejected, it needs the whole book's anchors, which `Zones` (per page) does not have.
- `PdfPageStack.cs` change in §2 is optional and a pure refactor; with F4 the second line from each edge is
  `Order[1]` and `Order[^2]`, so a second `new PdfPageStack` is cheap. Recommend: no refactor, say so.
- Out of the §4 list: anchors only from digits; Chinese or no-space text is fine (digits-only), null or empty lines are
  already filtered by the stack (`Text.Length > 0`, `PdfPageStack.cs:25`). A number glued into a CJK line ("第3章") has
  no leading or trailing digits after whitespace split — it is no anchor, as intended. State "start or end after a
  white-space boundary" so `Introduction137` or `第3` is not read.

```diff
-2. ... or the number at the start or end of a longer line ("Introduction 137", "137 Introduction").
+2. ... or the number at the start or end of a longer line, separated from the rest by white space ("Introduction 137",
+   "137 Introduction"); "Introduction137" and "第3章" give no anchor.
```

## Open questions: recommendations

| Question (spec §5) | Recommendation |
|---|---|
| "At most one per page" or allow top and bottom (two-up)? | **One.** Two-up pages have two numbers per page and the offset drifts (a page number steps by 2), so the sequence never confirms them anyway (§4). Add a note. |
| Bump `PdfReaderVersion`? (F6) | Bump, unless a started PDF run must be kept. **User decides.** |
| Keep long-line anchors? (F8) | Keep; measured need in Magid. **User decides**, with the numbers. |
| Top and bottom both candidates: which wins? (F5) | The top one. |

## Needs a user decision

1. F6 — bump `PdfReaderVersion` 3 → 4 (started PDF runs must be reset) or not.
2. F8 — keep the long-line anchors (Magid needs them).
3. F9 — drop the `Clean` argument (list index = page index) or keep it explicit.
4. F1/F5 — approve the new wording of examples 5 and 8 and the "top one goes" tie rule (rule wording is the user's).
