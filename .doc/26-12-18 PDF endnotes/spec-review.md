# Spec review — PDF endnotes (Phase 1b)

Reviewed 2026-12-18 against `main` (`a62a3f1`), working tree on `feature/pdf-title`; the footnote code is identical on
every branch. Read: `CLAUDE.md`, `001 issue.md`, `facts.md`, `roast.md`, `spec.md`, the dev-workflow skill (Phase 1b),
`.doc/26-12-18 PDF footnotes/spec.md`, the code (`PdfFootnoteMarks.cs`, `PdfFootnotes.cs`, `PdfLayout.cs`,
`PdfLayoutReader.cs`, `PdfBookReader.cs`, `NoteCollector.cs`, `SourceBlock.cs`, `HeadingChapters.cs`,
`PdfBookMetrics.cs`, `PdfPageStack.cs`), the tests (`Reading.feature` rules `Reading.PdfFootnotes` /
`Reading.PdfFootnoteMarks`, `Steps/PdfSteps.cs`, `Units/*`). PR #33 (PDF page numbers) was not reviewed, only the
dependency. Throwaway probes live in the session scratchpad (`enp`, `enp2`), never in the repo.

## Summary and verdict

**Verdict: needs changes before Phase 2.** The design (two-sided number match, all-or-nothing fit, text stays text)
is sound and the measured numbers in `facts.md` check out (Schlütter 918 superior digits found by glyph box; Wallace
and Dream Yoga marks as stated). But §3 is written as if the three books were cleaner than they are. Checking the
real line data of the sample PDFs found four things that would make the described algorithm fail on the very books it
is built for:

1. Dream Yoga's local flip `14 16 15` (b6 p29) splits a mark group under the rule "a group starts at any fall" (F1).
2. Wallace has stray one-glyph lines (`.`, `´`) between note lines (b5 p194, p200) that end a note under the F1 geometry
   rule and strand half of it as body text (F2).
3. Wallace p194 is in column order, not reading order, and one note's text is split into two lines in the wrong order
   (F3).
4. `Letter.GlyphRectangle` is `[Obsolete]` in PdfPig 0.1.16 and the repo builds with `TreatWarningsAsErrors`: it does
   not compile; `BoundingBox` gives the same numbers (F13).

Plus: the 80% test cannot protect a group or run of 1–3 (F4), several definitions are missing (label edge, run end,
section for the heading drop, signatures), and the test plan needs one new step column (`bold`). None of this changes
the chosen option A; all of it is wording and definitions for `spec.md`. Proposed splitting: yes, in two PRs (see
the last section).

Severity count: high 3, medium 10, low 8.

## Findings

### F1 — high — a group starts at "any fall": breaks on Dream Yoga's flip and on stray digits

Evidence: `spec.md` §3 step 3 and `roast.md` F3 ("a group starts at any fall in the numbering, a lone `1` included").
Probe `enp` `marks` on `b6.pdf` p27–31: `o13`, then p29 `o14 o16 o15`, then `o17 …` — the book's own mark order has one
flip (`facts.md` says so too). With the literal rule `15` after `16` is a fall, so chapter 3 (23 marks) becomes two
groups, `[1..14,16]` (15 marks) and `[15,17..23]` (8 marks). Against the 23-note run: 15/23 = 65% and 8/23 = 35% of the
notes have a mark, both under 80%, so **the whole chapter stays text** (or the first half pairs wrongly). The same
splitting happens for any small digit that is not a real mark inside a group (a `STAGE 1` style running-head digit that
survived `PdfPageZones`).

Proposed change (§3 step 3, §4):

```diff
-3. **Pre-scan:** the marks of the whole book, in reading order, with a group index; a group starts at any fall in the
-   numbering (a lone `1` included).
+3. **Pre-scan:** the marks of the whole book, in reading order, with a group index. A group starts at a *restart*: a
+   mark whose number is at most 2 while the mark before it is larger than 2, or a `1` right after a `1` (chapters with
+   one note). Any other fall (`14 16 15`, a small stray digit) stays inside the group. Marks with a duplicate number in
+   a group: the first one pairs, the others stay printed.
```

Add example to `Reading.PdfEndnoteGroups`: marks `1 2 3 5 4 6`, run `1..6` → all six link (a flip does not split a group).
Manual check: print the groups found per book (count and first/last number) — Wallace 1 group of 122, Schlütter 9,
Dream Yoga 6.

### F2 — high — stray one-glyph lines end a note and strand the rest as body text

Evidence: `enp dump` `b5.pdf` p200: line `"."` (L=95, sz 11, B=523) between notes 104 and 105; `"´"` L=84 B=514; note 114 is
`114 … Das, ed.,` (B=345), then `"."` (L=136, B=343), then `“Bodhipathapradıpa” …` (B=330) and `vv. 35–37.` (B=315). Same on
p194 (`´` L=84 B=202 inside note 8/9). These are diacritic fragments the layout analysis put on lines of their own.
Under `roast.md` F1 ("the first failing line ends the note"; continuation edge 83, the stray line is at 95/136/84)
note 114 ends after its first line and its remaining two lines stay in the body as an orphan paragraph. `roast.md`
critics never saw these lines.

Proposed change (§3 step 5):

```diff
-5. **Notes:** a label starts a note; the next lines join it only while they keep its geometry (size within the book's
-   size jitter, a continuation edge seen on that page, no vertical gap over 1.5 line pitch, not a bold-only or centred
-   line). The first failing line ends the note; the run ends at a page without labels or continuation lines.
+5. **Notes:** a label starts a note; the next lines join it only while they keep its geometry (size within the book's
+   size jitter, a continuation edge seen on that page, no vertical gap over 1.5 line pitch, not a bold-only or centred
+   line). A line without a letter or digit (a stray accent or dot, at most 2 characters) inside a run joins the note
+   it lies in and adds nothing to its text, whatever its left edge. The first other failing line ends the note.
```

Add example to `Reading.PdfEndnoteEnd`: a note line, a one-character line `.` at x=60, the note's last line → one
note with both text lines.

### F3 — high — page 194 is in column order, not reading order; one note's text arrives in the wrong order

Evidence: `enp dump` `b5.pdf` p194: lines are listed `1 2 3 4 5 6 7` (L=63), then all text lines (L=83) top to bottom,
then `8 9 10 11` (L=63, B=213/198/168/138) after the text. Label 6 is B=258, and its text is two lines on the **same**
baseline: `Sutta, in The Middle Length Discourses of the Buddha, p. 146.` (L=134) is listed *before*
`Satipatthana¯..` (L=83). F4 only says "rejoin a bare number to the line with the same baseline"; F1 assumes the lines
that follow a label are its continuation. Taken in page order, note 7's lines would be cut from the wrong place and
note 6 would read `Sutta, in … p. 146. Satipatthana..`.

Proposed change (§3 steps 4–5): cut notes over the page's lines sorted by baseline (`PdfPageStack.Order` already
sorts by `Top`), and put several lines on one baseline in left-to-right order with the existing
`PdfLineRows.InReadingOrder`:

```diff
-4. **Runs:** … Bare-number lines the layout analysis split into a column are
-   first rejoined to the line with the same baseline (within 0.3 line pitch).
+4. **Runs:** … The lines of a page are first put in reading order (top to bottom by baseline, lines on one baseline
+   left to right: `PdfPageStack.Order`, `PdfLineRows.InReadingOrder`). Bare-number lines the layout analysis split
+   into a column are then rejoined to the line(s) with the same baseline (within 0.3 line pitch); a bare number with
+   no text on its baseline is not a label.
```

Example (unit, hand-made `PdfLine`s, layout order as on p194): label lines `1`,`2` first, then their texts, then
`3`; expected notes `1`, `2`, `3` with the right texts. Wallace p194 must be a manual-check item (notes 1–12 read in
order).

### F4 — medium — the 80% fit test is meaningless for a group or run of 1–3; false accepts

Evidence: `roast.md` F3 deliberately admits a lone `1`. A body list `1 …`, `2 …`, `3 …` (Wallace p23 has `1–10`, p176 and
p186 `1–5`) after a stray group of 3 raised digits fits 100% both ways: three list items become notes and three digits
become marks. Wallace's own lists are protected only because a run must come after the group's last mark (§3 step 4),
not by the 80% test. Dream Yoga's copyright page `1 2 294 1 2 3 4 5 6` and numbered body lines are the same shape.

Proposal (needs a user decision, D2): a pair of size 1–2 is accepted only when at least one pair of size ≥ 5 was
accepted in the same book **and** the run starts within one page of where the previous accepted run ended (chapter-end
notes sit together); in a book with no accepted large pair, pairs under 5 stay text. A book of one-note chapters only is
then not linked: say so in §4.

```diff
+- A pair is accepted at size < 5 (marks or notes) only in a book where a pair of 5 or more was accepted, and only for a
+  run that starts within one page of the end of the previous accepted run.
```

Add examples to `Reading.PdfEndnoteGroups`: (a) one raised `1` in a book and a numbered list `1`,`2` later → stays text;
(b) two chapters with one note each next to a 5-note chapter → all link.

### F5 — medium — "the page's label edge" is never defined and `PdfBookMetrics.SteadyLeft` cannot supply it

Evidence: `PdfBookMetrics.SteadyLeftOf` (`PdfBookMetrics.cs:117-124`) looks only at lines whose size bin equals the body
size. Schlütter's notes are 9 pt on a 10 pt body: on a notes page no line is a body line, so `SteadyLeft(page)` is null.
Wallace alternates 45/63 pt per page; Schlütter has label 72 > continuation 54 (first-line indent); Dream Yoga has label
edge = continuation edge = body edge (72). `roast.md` F1 says "a continuation edge seen on that page" without a rule.

Proposed change (§3 step 4):

```diff
+   **Edges per page:** the label edge of a page is the most common left edge (within `EdgeToleranceRatio` × body size)
+   among its candidate label lines (at least 3 on the page, or 1 on the page of a run's last notes); the continuation
+   edge is the most common left edge of the other lines inside the run. Both are measured per page, not taken from
+   `SteadyLeft`. When the two edges are equal (Dream Yoga) the gap, bold and size tests carry the note end, and the
+   run ends when the next expected label is missing (F6).
```

### F6 — medium — run end and the false label "2 THE PRACTICE OF THE NIGHT"

Evidence: `roast.md` F1 "the run ends at a page without labels or continuation lines". In Dream Yoga the body edge
equals the label edge, so every body page "has continuation lines" and the rule never ends a run. `enp dump` `b6.pdf`
p21: after note 7 (`[return]`, B=419) comes `2 THE PRACTICE OF THE NIGHT` (bold, 12 pt, B=364, gap 55 pt = 4 pitches)
at the same left edge, matching `PdfFootnotes.Label` (`\d{1,3}\s+\S`). It is rejected only because the expected next
label is 8 — in a section with 1 or 2 notes before a chapter 3 heading (`3 …`) it would be taken as a note. Also the
chapter's own body text follows on the same page.

Proposed change (§3 steps 4–5):

```diff
-   … numbers going up from 1 (a gap of up to 2 is allowed).
+   … numbers going up from 1 (a gap of up to 2 is allowed). A label line has the same boldness and size as the first
+   label of its run and is not a heading line (`PdfHeadings`); a bold line starting with a number is not a label.
+   A run ends at the first page (or the first line below the last note) where the expected next label (k+1 … k+3) is
+   not found before a line that is not a continuation; the next page is never searched past that point.
```

Example for `Reading.PdfEndnoteEnd`: notes `1`,`2`, then a bold body-size line `3 NEXT CHAPTER` after a gap → the heading
stays text and note 2 is the last note.

### F7 — medium — circular order of pre-scan and run search; marks of the same page as the notes

Evidence: §3 step 3 collects marks (all lines, including lines of the notes section), step 4 searches runs "on the pages
after a group's last mark". Two consequences: (a) Dream Yoga's introduction notes start mid-page on p14, **the same
page** as the last body text (`enp dump` `b6.pdf` p14: `April 23, 1991`, then `Notes To The Introduction`, then `1.`);
"pages after" would skip that page. (b) A raised digit inside a note's own text (nested reference) would be a mark of
the pre-scan and split or extend a group, because the run lines are only known later.

Proposed change: find runs book-wide once, first; collect marks excluding lines inside candidate runs; pair groups
and runs in reading order where a run must start after the group's last mark **in reading order** (same page allowed).

```diff
-3. **Pre-scan:** the marks of the whole book …
-4. **Runs:** on the pages after a group's last mark, lines that start with a number label …
+3. **Runs:** one pass over all pages: runs of labels (below). A run is a candidate only; nothing leaves its page yet.
+4. **Pre-scan:** the marks of the whole book in reading order, not counting lines inside a candidate run, with a group
+   index (F1). A run belongs to a group only when it starts after the group's last mark in reading order (the same
+   page counts).
```

This also settles the cost (F17): runs are found once, not once per group.

### F8 — medium — the pre-scan must be the same extraction as `Link`; signatures are not stated

Evidence: `PdfFootnoteMarks.Link` (`PdfFootnoteMarks.cs:28-43`) counts a mark only inside `Marked`/`AppendWithRaisedDigits`;
a second implementation in the pre-scan would drift (ligature words, `Marks` of detached lines, hyphen, `*†‡`). The
spec (F6 in `roast.md`) says "Pair asks the page notes first, then the endnote pairing" but §3 gives no signature
(skill: "classes, interfaces, signatures"). Existing callers of `Link`: `PdfBookReader.cs:117` and 7 test calls
(`PdfFootnoteMarksTests.cs:60,73,88,101,112,123`, `PdfScaleInvarianceTests.cs:167`) with the 4-argument form.

Proposed change (§3 + §2): the pre-scan is a dry run of `Marked` with a recording `Pair` (returns null), digits only
(`*†‡` never form groups), marks that a page note takes are flagged and left out of the groups. `Link` keeps its current
4-argument signature and gets an overload with an optional `IEndnotePairing? endnotes = null`; `Marked` is unchanged
except for the pair callback. State this and add: "the 7 existing test calls stay as they are".

### F9 — medium — endnote keys and the per-page note list

Evidence: `PdfBookReader.cs:117` passes `notes.Where(n => n.Page == numbers[i])` to `Link`; `:125` builds loose notes
from `notes.Where(n => n.Page == … && !linked.Contains(n.Key))`; `:41` does
`text.Notes.ToDictionary(n => n.Key, …)`. If an endnote becomes a `PdfNote` in the same `notes` list: (a) on a page where
a mark and the start of its notes section meet (Dream Yoga p14) page-pairing would steal the endnote by label, before
the endnote pairing; (b) key `p{page}:{label}:{k}` can equal a page footnote's key (a page with a bottom note `1` and an
endnote `1`) and `ToDictionary` throws `ArgumentException`; (c) `text.Notes.Count` mixes the two kinds.

Proposed change (§3): endnotes are `PdfNote`s with their own key prefix (`e{page}:{label}:{k}`) kept in a separate list
that `Link` never gets in `pageNotes`; `PdfText` gets `EndNotes` (count) next to `Notes`; `Paragraphs` merges both into
the dictionary for `NoteCollector`. Add to §4: "an accepted endnote key never collides with a page note key".

### F10 — medium — `ReadNote` format and the existing assertion

Evidence: `Reading.feature:999` asserts `"PDF footnotes: 2 notes, 1 linked"`; the spec's new format
`PDF footnotes: N notes, M linked; endnotes: X notes, Y linked` (§3 step 9) would break it unless the clause is
conditional. Nothing else asserts the text (`JobRunner.cs:96` only logs it).

Proposed change (§3 step 9):

```diff
-9. `ReadNote`: `PDF footnotes: N notes, M linked; endnotes: X notes, Y linked`.
+9. `ReadNote`: `PDF footnotes: N notes, M linked` as today; when at least one endnote pair was accepted or rejected,
+   `; endnotes: X notes, Y linked, Z pairs rejected` is appended (the scenario at `Reading.feature:999` stays
+   unchanged). `N`, `M` count page notes only. A rejected pair is logged with its fit (e.g. `rejected 75%/100%`):
+   the all-or-nothing rule otherwise hides near misses (92 of 122 marks found = 75%: nothing links).
```

### F11 — medium — a lost label makes the previous note swallow the next one's text (silent wrong link)

Evidence: `facts.md`: Dream Yoga chapter four note 5 and Schlütter run 6 note 18 have no label in the line model. Dream
Yoga has a 2-pitch gap between notes (`enp dump` b6 p15: B=433 → 406), so the geometry rule cuts there and the unlabelled
lines stay as stray text. Wallace has **no gap** between notes and a hanging indent: a note without a label begins at the
continuation edge and joins the note before it. Mark 4 is then linked to the text `note 4 + note 5` and mark 5 stays a
digit: a wrong link, not "text stays text".

Proposal (decision D4): when the run has a label gap (k → k+2), the note before the gap is not linked (its lines stay
text, its mark stays printed), unless the geometry shows a clear break (a gap > 1.5 pitch) at the missing label.

```diff
+- A label gap in a run (`k` then `k+2`): the note before the gap may contain the missing note's text. It is linked only
+  when a vertical gap over 1.5 line pitches lies right after its last line; otherwise it stays text with its mark.
```

### F12 — medium — Test plan: what the in-memory builder can and cannot make

Checked against `Steps/PdfSteps.cs`:

| Needed | Builder today | Smallest addition |
|---|---|---|
| mark by size (raised small digit) | yes: `{1}` = 6 pt raised by 6 pt (`PdfSteps.cs:~120`) | none |
| notes page, label edge, hanging indent, centred line | yes: `page`, `line`, `size`, `gap`, `x` | none |
| label column on its own baseline | a negative `gap` puts a row on the previous row's baseline (the footnote scenario "Two tight note lines" uses `-5.6`): row 1 `"1"` x=25, row 2 text gap=`-size*1.2` x=60 | none for input, **but** the in-memory layout analysis may join `1  text` into one line; only a hand-made `PdfLine` unit test is certain (see F3). Phase 2 spike: try the PDF first. |
| bold-only / sub-heading line (F1, F6, F2 Q2) | **no**: one font (`Helvetica`) for all lines (`PdfSteps.cs:Write`) | an optional `bold` column (`true`/empty) choosing `Standard14Font.HelveticaBold` per line; `PdfLetterInfo.Bold` is set from the font name |
| superior-figure digit (body size, raised glyph box) | **no**: `PdfPageBuilder.AddText` cannot raise a glyph, and Standard-14 digit boxes are all equal | unit test building `PdfLetterInfo` with the new glyph fields directly (like `PdfFootnoteMarksTests.Line`), plus `PdfLayoutReaderTests` for the field values from a real letter |
| stray one-glyph line (F2) | yes: a line `"."` at `x=60` | none |

The spec §2 says "a new column or a new step phrase needs a reason": the reason is one `bold` column. Also add: new
letters in unit tests need the two new `PdfLetterInfo` fields; make them **optional trailing parameters** so the six
construction sites compile unchanged (`PdfBookMetricsTests.cs:12`, `PdfFootnotesTests.cs:16`, `PdfHeadingsTests.cs:14`,
`PdfLayoutReaderTests.cs:44`, `PdfPageZonesTests.cs:16`, `PdfScaleInvarianceTests.cs:30`) and scale the new fields with
`k` in `PdfScaleInvarianceTests` (the thresholds are ratios of the letter size).

### F13 — medium — `Letter.GlyphRectangle` does not compile; use `BoundingBox`

Evidence: PdfPig 0.1.16 marks `Letter.GlyphRectangle` `[Obsolete("Use BoundingBox instead.")]`; `Directory.Build.props:5` sets
`TreatWarningsAsErrors`; my probe `enp2` built with `GlyphRectangle` gives warning CS0618 (an error in the repo). The same
numbers come from `BoundingBox` (existing code already uses `letter.BoundingBox.Left`, `PdfLayoutReader.cs:165`). Measured
on all digits of Schlütter (`enp2`): the 1948 digit letters inside marks have rise 0.24–0.28 × size and height 0.41–0.46 ×
size; the other 25 645 digits have rise ≤ 0.00 and height 0.66–0.75; nothing in between. The thresholds `0.15` and `0.55`
sit in the middle of that gap.

Proposed change (§2, §3):

```diff
-- `PdfLayout.cs` (`PdfLetterInfo`) and `PdfLayoutReader.cs` (letter reading) — the glyph box of each letter.
+- `PdfLayout.cs` (`PdfLetterInfo`) and `PdfLayoutReader.cs` (letter reading) — two optional trailing fields:
+  `GlyphRise` (box bottom − baseline) and `GlyphHeight`, read from `letter.BoundingBox` (`GlyphRectangle` is
+  `[Obsolete]` in PdfPig 0.1.16 and the build treats warnings as errors). 0 = unknown: never a superior figure.
+  Superior figure: digit, `GlyphHeight > 0`, `GlyphRise ≥ 0.15 × Size`, `GlyphHeight ≤ 0.55 × Size` (measured on
+  Schlütter: marks 0.24–0.28 / 0.41–0.46, all other digits ≤ 0.00 / ≥ 0.66).
```

### F14 — low — wording errors in §3 and §5 about superior-figure marks

- §3 step 1 "detach raised marks (superior-figure marks too)": superior marks sit **inside a word** at body size
  (`enp letters` b2 p14: word `it.1`, all letters size 10, baseline 371.1); `DetachMarks` only moves whole lines of small
  digits. They are found in `AppendWithRaisedDigits`/`IsRaisedDigit` (`PdfFootnoteMarks.cs:112-114`), which gets an
  `|| letter.IsSuperiorFigure` branch. Reword step 1.
- §5 example `Reading.PdfFootnoteMarks` (2) "`10⁶` after a digit → no mark": `⁶` is U+2076, not an ASCII digit, so
  it is never a mark anyway (`char.IsAsciiDigit`). The case meant is a superior digit glyph after a digit. Reword:
  "`10` followed by a digit with a raised glyph box → not a mark" **and** record the cost: a real mark after a number
  (`p. 45` + raised `2`) is not recognised either. Consider dropping the "right after a letter or punctuation"
  condition: the glyph box already separates raised from normal digits, and the condition loses marks after numbers.

### F15 — low — version bump timing

`PdfReaderVersion` is 3 on `main`, `feature/pdf-page-numbers` and `feature/pdf-title`; PR #33 will make it 4 but has not
changed the file yet. The spec says "4 → 5". If this PR merges first, or a second PDF PR merges in between, "4 → 5" is
wrong and the line conflicts.

```diff
-`PdfReaderVersion` then goes 4 → 5.
+`PdfReaderVersion` goes up by one from the value on `main` when this branch is rebased (3 → 4 or 4 → 5); the
+comment names the change. A rebase conflict on that line is expected and trivial.
```

### F16 — low — documents and rule descriptions that change

`docs/user-guide.md:59` ("a note at the bottom of a page …") and `:68` ("What can go wrong") describe PDF notes: §2 says "user
guide if it describes PDF notes" — it does; name the lines. The rule descriptions of `Reading.PdfFootnotes` ("A note
that no mark refers to is still written …") and `Reading.PdfFootnoteMarks` ("when the same page has a note … A mark
without a note stays as printed") say "same page"; both change with F5 and the endnote pairing (the user owns the
wording). `Reading.feature.cs` is gitignored (generated), nothing to edit.

### F17 — low — Label regex and size limits shared with the page footnotes

`PdfFootnotes.Label` is private (`PdfFootnotes.cs:24`) and allows `\d{1,3}` plus `*†‡`. `PdfEndnotes` needs digits only and
the same shape (`7 text`, `7. text`). Share one definition (make it internal and digits-only through a group), not a
copy. A book with 1000+ endnotes (4-digit labels) is not linked: add to the "out of scope" list. A year such as
`1998. Smith` is not a label (4 digits); a 3-digit year-like `420. this passage` is handled by the edge test only where
the edges differ (Schlütter), not in Dream Yoga: sequence (k+1) is its only protection there.

### F18 — low — performance (918 notes)

No quadratic loop is needed, but §3 step 4 as written ("on the pages after a group's last mark") invites one run search per
group over the rest of the book. With F7 (runs found once) the work is one pass over the lines plus group×run fit tests
(G and R are at most a few hundred even for a bad book; each test is O(labels)). The existing
`notes.Where(n => n.Page == numbers[i])` per page (`PdfBookReader.cs:117,125`) is O(pages × notes) = 305 × 1 000 for
Schlütter: fine, but index endnotes by page if they ever go through it (F9 keeps them out). State both in §4.

### F19 — low — no geometry, empty book

`PdfPagesToParagraphs` builds a layout with lines without geometry and `BodySize` 0 (`PdfBookReader.cs:84-90`);
`Link` and `Block` already return early. Add to §4: the endnote step does nothing without geometry or body size (so the
string-level scenarios are unchanged).

### F20 — low — mixed footnote and endnote books, and small-print endnotes on a body page

Known limitation worth one line in §4: small-print endnotes at the end of a chapter on a page that still has body text
above them pass the F5 guard (body-size lines above) and are taken by the page-footnote step as loose notes, unlinked —
exactly today's behaviour, not a regression. Also `Reading.PdfFootnotes` scenarios all have body lines above the notes or
an open note (checked `Reading.feature:812-910`): F5 does not change any of them.

### F21 — low — heading drop (Q2) is under-specified, and Q2/Q3 are still unconfirmed

Evidence: `spec.md` status line: "Q2 and Q3 take the recommendations … (not yet contradicted by the user)". §3 step 7
and `roast.md` Q2: "dropped only when every note of that section was linked". What is the "section"? Schlütter p196:
`Notes` (18 pt italic) heads an abbreviations list that stays text, then `Introduction` (10 pt bold) precedes note 1; the
abbreviations list must keep its `Notes` heading. Wallace: `N O T E S` (11 pt bold, body size) over the run; the
bookmark `Notes` → p194 will then target the Bibliography heading (`PdfBookReader.AddBookmarks`). The §6 diagram has no
heading-drop step. Note: the notes' chapter assignment is not affected: a mark's chapter comes from the blocks around the
mark; `HeadingChapters` sees the notes-section headings only if they stay.

Proposed definition (§3 step 7): "the heading lines immediately above the first note of a run (no other text between
them) belong to the run's section; they are dropped only when every note of that run is linked." Add the step to the
diagram. This is D1 for the user (Q2 and Q3 are recommendations, not decisions).

## Checks that passed

- Caller list for `PdfLetterInfo`: only `PdfLayoutReader.cs:165` in `src`; no serialization of it anywhere.
- `PdfPig` 0.1.16 gives `Letter.BoundingBox` with the bottom and height used above; marks are inside words in the line
  model (`it.1`, `Song.2`).
- `Paragraphs` order matches §3 steps 1–2 and 8: `DetachMarks` → `PdfPageZones.Clean` → `SplitNotes` → `Link` → drop caps
  → headings → `SplitPage` (`PdfBookReader.cs:111-120`). Marks in headings are resolved by `Link` before the heading step
  (`NoteCollector.Resolve` already handles references in heading blocks); tables are unaffected.
- A mark's chapter is fixed by its block, so the notes leaving their pages cannot change chapter assignment
  (`HeadingChapters.Build`, `NoteCollector.Collect`).
- Dream Yoga: the next-chapter heading after the last note is separated by a gap of 4 pitches and is bold (geometry rule
  holds there). Wallace: p200 ends with note 122 (`enp dump` b5 p200); `B I B L I O G R A P H Y` (a spaced heading) follows
  directly in `pdftotext` order, so the last note must stop at it (bold or size test, not yet measured).
- Superior-figure thresholds have a wide margin on the one book measured (F13).
- Bare `1` chapter-number lines: a bare number with no text on its baseline is not a label (F3).

## Testability

Every rule has examples, but §5 states them as prose ("the list gone"). Reqnroll needs the exact paragraph list. Draft
for the first, to be approved by the user (rule wording stays theirs):

```gherkin
Scenario: A notes list after the chapter links to its marks
  Given a source PDF with the lines:
    | page | line                 | size | gap | x  | bold |
    | 1    | "Jung wrote{1} that" | 12   | 0   | 25 |      |
    | 1    | "it was late{2}."    | 12   | 0   | 25 |      |
    | 2    | "Notes"              | 12   | 0   | 25 | true |
    | 2    | "1 A letter."        | 12   | 20  | 25 |      |
    | 2    | "2 A talk, which"    | 12   | 0   | 25 |      |
    | 2    | "went on."           | 12   | 0   | 45 |      |
  When the source book is read
  Then the paragraphs are "Jung wrote[^1] that it was late[^2].", "[^1] A letter.", "[^2] A talk, which went on."
```

(expected output assumes D1 = heading dropped; without D1 the first paragraph list has `"Notes"` between.) Examples nobody
can state precisely today: `Reading.PdfEndnoteGroups` (4) "a fit under 80%" (give numbers: 3 of 5 marks have a note →
stays text, ReadNote `… 1 pair rejected`); the superior-figure examples (give the `PdfLetterInfo` values: size 10,
rise 2.5, height 4.5 → mark; rise 0, height 7 → no mark; height 0 → no mark). Open questions without a recommendation:
none; the unconfirmed ones are D1–D4 below.

## Scope and splitting

Nothing in the request is exceeded. Two parts are separable, and the join between them is thin: the glyph box and
superior-figure test (3 files, unit-level, Schlütter only) and the endnote pairing (new class, 3 changed files,
Wallace and Dream Yoga). Split proposal:

- **PR A — endnotes for raised marks:** F1–F12, F15–F21 and the `bold` column; manual check on Wallace (122) and Dream Yoga
  (92); Schlütter and Magid unchanged (control). Delivers 214 of the 1 132 notes and tests everything risky (groups,
  runs, geometry, the 80% fit, heading drop).
- **PR B — superior-figure marks:** F13, F14; the `PdfLetterInfo` fields, `IsRaisedDigit` branch, unit tests, Schlütter
  manual check (918, 9 groups). Needs PR A merged to show any effect (the marks are otherwise printed back unchanged).

Cost of two PRs: two version bumps, two Draft PRs, two manual checks; benefit: the large, risky review (PR A) does not
carry the font-metric work, and a wrong threshold in B cannot block A. Recommendation: **split**, A first. If the user
prefers one PR, order the tasks the same way (A tasks green first, then B) so the PR can be cut later.

## Decisions for the user

- **D1** Q2/Q3 are recommendations, not decisions: confirm "heading above a fully linked run is dropped" (F21) and
  "superior marks in the MVP" (or move them to PR B).
- **D2** F4: minimum size 5 for a pair unless a large pair was accepted nearby (a book of one-note chapters only is not linked).
- **D3** Split into PR A and PR B.
- **D4** F11: a note before a label gap is not linked unless a gap shows the break (safe, may lose a note).
