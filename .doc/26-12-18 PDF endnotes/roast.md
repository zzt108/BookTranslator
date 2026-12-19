# Roast — PDF endnotes

Design options for linking PDF endnotes to their marks (`bs-shortlist`, 2026-12-18). Facts: `facts.md`. Phase 1 ran in
a subagent, so nobody could pick the sketches for the critics: the 3 recommended ones went (A, B, C).

## Words used here

- **Mark**: the small number in the body text that points to a note (`within.7`).
- **Notes section**: the list of notes, at the end of the book (Wallace, Schlütter) or after each chapter (Dream Yoga).
- **Label**: the number at the start of a note in that list (`7 See B. Alan Wallace …`).
- **Group**: a stretch of marks numbered 1, 2, 3 … until the numbering falls back (a new chapter starts again at 1).
- **Run**: a stretch of note labels 1, 2, 3 … in the notes section.
- **Line model**: what the PDF reader knows about each text line (text, size, position, letters); see `facts.md`.

## Sketches

| # | Axis | Gist | Fate |
|---|---|---|---|
| S1 (A) | Structure only, language free | Match mark groups and label runs by their numbers and position | **Survives, with fixes** |
| S2 (B) | Where the knowledge comes from: PDF outline | The "Notes" bookmark gives the page range of the notes section | Survives as a weaker option; best as a later hint for A |
| S3 | Heading words | A heading "Notes / Anmerkungen / 注释 …" starts the notes section | Not sent: needs a word list per language; Wallace's heading is letter-spaced (`N O T E S`) |
| S4 | Exact source: PDF link annotations | Internal links from mark to note | Not sent: only e-book-made PDFs have them (Dream Yoga 234; Wallace and Schlütter 0). Later extension: a confirmer |
| S5 (C) | Simplest: tidy, don't link | One paragraph per note, marks as visible `[7]`, nothing moves | Dropped after critique (no link) |

## A — two-sided number match (recommended)

**What it is.** The reader looks at both ends: the marks in the body and the numbered notes in a list later in the
book. It links them only when the two sides agree by their numbers. No heading words, no outline: it works the same in
any language whose notes use digits.

**How it works in this repo.**
1. Marks: today's mark step finds raised marks (Wallace, Dream Yoga). A new test finds *superior-figure* digits —
   digits drawn raised by the font itself, at body size on the body baseline (Schlütter). For that the line model keeps
   each letter's glyph box: `PdfLetterInfo` (`PdfLayout.cs:9`) gets two numbers from PdfPig in `PdfLayoutReader.cs:165`.
2. A mark-only pre-scan collects the mark numbers of the whole book in reading order and splits them into groups where
   the numbering falls back.
3. Runs: on the pages after a group's last mark, lines that start with a number label at the page's label edge, numbers
   going up from 1 (a gap of up to 2 is allowed: a lost label). Bare-number lines that the layout analysis split off
   into a column (Wallace page 194) are first rejoined to the text line on the same baseline.
4. Each label starts a note; the lines after it join it only while they look like the same note (size, continuation
   edge of that page, no big gap, not a bold or centred line). The first line that does not ends that note.
5. Pairing: groups and runs are paired one to one, in order; each group takes the nearest following run that fits.
   A pair is accepted only when at least 80% of the group's marks find a note with the same number and at least 80%
   of the run's notes find a mark. A run that does not fit is skipped and stays text.
6. Accepted: the matched note lines leave their pages; the marks become reference slots; `NoteCollector` writes `[^n]`
   in the text and the note as `[^n] text` at the end of the mark's chapter — exactly as for PDF footnotes and DOCX.
   An unmatched note stays where it was, as text; an unmatched mark stays its printed digits (today's behaviour).
7. `ReadNote`: `PDF footnotes: N notes, M linked; endnotes: X notes, Y linked`. `PdfReaderVersion` goes up.

Classes: new `PdfEndnotes` (runs, notes, pairing), `PdfFootnoteMarks` (pre-scan; `Link`'s `Pair` falls back to the
endnote pairing), `PdfFootnotes.Block` (guard, F5), `PdfLayout`/`PdfLayoutReader` (glyph box), `PdfBookReader.Paragraphs`
(one call between `:114` and `:116`, and the log line). `NoteCollector`, `HeadingChapters` and the writers stay as they
are.

**What the translator sees.** `…comes from within.[^7]` in the body, and `[^7] See B. Alan Wallace, Genuine Happiness …`
at the end of that chapter. The numbers are renumbered through the book (Schlütter's chapter-3 note 27 becomes, say,
`[^148]`), as for DOCX. In the EPUB the mark is a clickable link.

**Cost.** Medium-large: one new class, two changed mark classes, a line-model field, about 15–20 Reqnroll examples,
in-memory PDFs for the geometry tests. Every started PDF run must be reset after the version bump.

Critic findings (checked against the facts) and outcome:

| # | Finding | Severity | Outcome |
|---|---|---|---|
| 1 | The last note of a run swallows the next sub-heading or chapter (Dream Yoga and Schlütter sub-headings are body size) | Fatal | Fixed (F1) |
| 2 | A false run (Wallace list p186) is paired first, rejected, and blocks the real run | Fatal | Fixed (F2) |
| 3 | Pairing by index cascades: one split run shifts every later group | Serious | Fixed (F2, F3) |
| 4 | Marks are resolved per page; endnotes need a book-wide view | Serious | Partly wrong: all pages are prepared before `Link` (`PdfBookReader.cs:111-117`). Fixed (F6) |
| 5 | Wallace p194 label column: the next "label" is the next line | Serious | Fixed (F4) |
| 6 | Leftover `Notes` heading and sub-headings stay as near-empty chapters; the "Notes" bookmark points to the Bibliography | Serious | Open question Q2 |
| 7 | Superior-glyph thresholds measured on one book; test PDFs may not reproduce real fonts | Serious | Accepted, mitigated (F7) |
| 8 | A lone `1` (a chapter with one note) would be called stray | Minor | Fixed (F3) |
| 9 | Page numbers leak into notes until the running heads feature lands | Minor | Fixed by ordering (F8) |
| 10 | Dream Yoga is one chapter today, so all 92 notes land at the end of the book | Minor | Kept: chapter cutting is another feature |
| 11 | A small-print notes section (8 pt) is taken as page footnotes first (found by the B critic) | Serious | Fixed (F5) |

Fixes (second critic: they hold after the two corrections folded in below):
- **F1** A note's following lines join it only while they keep its geometry: size within the jitter of the label line,
  left edge at a continuation edge seen on that page (Wallace alternates 45/63 pt by page side), no vertical gap over
  1.5 × line pitch, not a bold-only or centred line. The first failing line ends *the note*, not the run; the run ends
  at a page without labels or continuation lines. Running heads and page numbers are gone by then (`PdfPageZones`).
- **F2** Groups and runs pair one to one, in order; a group takes the nearest following run that fits; a run that does
  not fit is skipped, not used up. (Correction: "two equal runs → none" would drop Dream Yoga's two 23-note chapters.)
- **F3** A group starts at any fall in the numbering, a lone `1` included; a pair needs ≥ 80% of the group's marks with
  a note and ≥ 80% of the run's notes with a mark.
- **F4** Bare-number lines at the label edge are rejoined to the text line with the same baseline (within 0.3 × pitch)
  before notes are cut.
- **F5** A page-footnote block also needs body-size lines (headings count) above it on its page, unless it continues an
  open note from the page before. A notes page in small print is then left to the endnote step.
- **F6** The pre-scan and `Link` share one mark list with a group index per mark; `Pair` asks the page notes first,
  then the endnote pairing.
- **F7** Superior test: a digit run inside a word, right after a letter or punctuation; thresholds are constants; unit
  tests on `PdfLetterInfo` values; checked by hand on the Schlütter PDF in the manual check.
- **F8** Built after the running heads feature merges; `PdfReaderVersion` 4 → 5.

Flaws left: thresholds (80%, gap 2, glyph ratios) are tuned on three books; mixed footnote + endnote books are not
measured (a fit then fails and everything stays as today, which is safe but unlinked).

```plantuml
@startuml
start
:clean pages, detach raised marks, drop running heads;
:page footnotes (bottom block, guard F5);
:pre-scan marks without a page note -> groups;
:find label runs after each group (F1, F4);
if (group and run fit? (>= 80% both ways)) then (yes)
  :notes leave their pages;
  :marks -> reference slots;
else (no)
  :both stay text (today);
endif
:paragraphs, headings, page-end join;
:NoteCollector: [^n] marks, notes at chapter end;
stop
@enduml
```

## B — outline first

**What it is.** The PDF's own bookmarks say where the notes are: a bookmark titled "Notes", "Endnotes", "Notes to …"
gives the pages of the notes section. Inside those pages notes are cut and paired as in A.

**Consequences.** Fewer false runs (lists in the body are never looked at). But it needs a word list per language
(Chinese gets nothing at first), and books without bookmarks (scans, many converted PDFs) get nothing. Sample: all 3
endnote books have such a bookmark; scans were not measured.

Critic findings: the same pairing cascade as A (fixed the same way); sub-headings inside the range swallowed (fixed
as F1); bookmarks give whole pages only, and Dream Yoga's notes share a page with chapter text, so the range starts in
body text; "next bookmark" over a bookmark tree can cut a range short (`PdfBookReader.cs:62-77`); language dependent
(serious, not fixable inside B); page footnote step runs first (fixed as F5).

**Cost.** A little smaller than A (no run search), plus the word list. **Best at:** books with a clean outline.
**Verdict:** it survives, but every fix makes it A plus a page filter. Its real value is as a later *hint* for A: a run
inside a "Notes" bookmark range may get a lower fit threshold.

## C — tidy, don't link (dropped)

**What it was.** No pairing. Each note becomes its own paragraph with its printed number, the label column is rejoined,
and a body mark becomes a visible `[7]` instead of a glued `7`. Nothing moves.

Why dropped: no clickable link, which the user required for footnotes (fatal unless the user waives it); `[7]` is not
the `[^n]` convention, so the translation check does not protect it and a model may translate, move or drop it; with
per-chapter numbering (Schlütter, 9 × "7") a reader cannot tell which note 7 is meant; the "3 labels in a row" test
cuts body lists into paragraphs, so it acts on a guess. Its useful parts (label column join, one paragraph per note)
live on inside A.

## MVP versus later

MVP (A): numbered endnotes with ASCII digit labels (`7`, `7.`), at the end of the book or after each chapter, numbering
through the book or restarting per chapter; raised marks and superior-figure marks; notes to the chapter end; counts in
the log; everything unsure stays text.

Later: bookmarks as a confidence hint (B); PDF link annotations as a confirmer (S4); other label forms (`[7]`, `7)`,
circled `①` common in Chinese books); stripping a known back-link text (`[return]` in Dream Yoga); notes kept in a
"Notes" chapter at the end with cross-chapter EPUB links (needs `EpubWriter` and `NoteCollector` changes); notes
without marks (Magid: keyed by section title) — not linkable, stay prose.

## Example Mapping (suggestion)

Needed: yes — the feature adds new rules with many edge cases, and each fix above is a testable rule. Draft rule IDs:

- `Reading.PdfEndnotes` — a run of numbered notes after the marks becomes linked notes.
  Examples: marks 1–3 in the body, a later list `1 …`, `2 …`, `3 …` → `[^1]`–`[^3]` at the chapter end, list gone;
  a numbered list 1–5 in the middle of the book (Wallace p23) and notes 1–122 later → only the later run links;
  label column split from its text → each note keeps its text.
- `Reading.PdfEndnoteGroups` — numbering that restarts per chapter.
  Examples: marks 1–2, 1–3 and two runs 1–2, 1–3 → each mark links to its own chapter's note; two groups of the same
  size (Dream Yoga 23 and 23) → each pairs with its nearest run; one label lost in a run → the other notes still link,
  the lost one's mark stays a digit.
- `Reading.PdfEndnoteEnd` — where a note stops.
  Examples: last note followed by a body-size bold sub-heading → the heading stays text; a continuation line starting
  with a number at the continuation edge (`420. this passage`) → part of the note, not a new note.
- `Reading.PdfFootnoteMarks` (changed) — superior-figure digits.
  Examples: `ever.27` with raised glyph boxes → a mark; `10⁶` after a digit → no mark; a body-size digit on the
  baseline → no mark.
- `Reading.PdfFootnotes` (changed) — guard F5.
  Example: a page of small-print notes with no body text above → not taken as page footnotes.

## Open questions for the user

- **Q1 Where do the linked notes go?** Recommendation: the end of the mark's chapter (`Reading.Footnotes`), because it
  reuses `NoteCollector`, the EPUB link works, and PDF footnotes do the same. The alternative — keep a "Notes" chapter at
  the end — is closer to the printed book but needs cross-chapter links in `EpubWriter`; park it as a later option.
- **Q2 What happens to the emptied notes section's headings** (`NOTES`, `Chapter 1: …`)? Recommendation: drop the
  heading lines only when every note of that section was linked (then the section is certain); otherwise keep them.
  Keeping them always is the zero-risk choice but leaves near-empty chapters and a "Notes" TOC entry that points to the
  Bibliography.
- **Q3 Superior-figure marks (Schlütter) in the MVP?** Recommendation: yes. Without them one of the three endnote books
  links nothing, and the same test also helps page footnotes printed that way. Cost: a line-model field and a version
  bump, which the feature needs anyway.
