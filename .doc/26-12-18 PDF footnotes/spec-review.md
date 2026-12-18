# Spec review — PDF footnotes and layout model

Phase 1b. Reviewed: `001 issue.md`, `spec.md` (as of 2026-12-18 07:43), and the code the spec names
(`PdfBookReader.cs`, `SourceBlock.cs`, `HeadingChapters.cs`, `NoteCollector.cs`, `Book.cs`, `ProjectStore.cs`,
`ReadingSteps.cs`, `PdfSteps.cs`, `JobPanel.razor`). Nothing was changed in `spec.md`: rule wording stays the user's,
all proposals below are proposals.

## Summary & verdict

**Needs changes before Phase 2.** The design (S5, line model, scope a–e) is coherent and the diagrams match §3. Three
findings would break Phase 3 if left as they are: the spec says `NoteCollector` stays unchanged, but it cannot emit a
note without a mark (F1); the order "zones → marks" lets a raised digit be taken as a page number or break the gap
measure (F2); `HeadingChapters.Build` does not return the positions the bookmark TOC needs (F3). The rest are
medium/low gaps in fallbacks, API shape and examples.

| # | Finding | Severity |
|---|---|---|
| F1 | A note without a mark cannot be emitted by `NoteCollector` | High |
| F2 | Raised-digit lines are handled after the zone step | High |
| F3 | Bookmark TOC needs positions that `HeadingChapters.Build` does not return | Medium |
| F4 | New zone rules drop today's fallbacks (page numbers, running headers without a gap) | Medium |
| F5 | No fallback when PdfPig's layout analysis fails or misorders a page | Medium |
| F6 | Public `PdfPagesToParagraphs` string adapter vs internal `SourceBlock` output | Medium |
| F7 | `Join`/`ContinuesIn` and reference slots at line edges | Medium |
| F8 | A footnote continuation is accepted even when the previous note is complete | Medium |
| F9 | Heading levels when no size cluster spans two pages | Low |
| F10 | `ReadNote` plumbing misses `JobPanel.razor`; `ProjectStore` description is wrong | Low |
| F11 | Missing examples | Low |
| F12 | Scope size: one PR or two | Info |

## Findings

### F1 — A note without a mark cannot be emitted (High)

Spec §3.6 and §4 say a note without a mark is still a note (chapter end, no link) and F7, the lost OCR mark on Hiob
p20, and `ReadNote` ("2 notes, 1 linked") all rely on it. §2 says `NoteCollector.cs` is "unchanged code". But
`NoteCollector.Collect` only writes a note when a block's reference slot asks for it (`Resolve` → `markOf` →
`collected.Add`). A note nobody references is never output, and `referenced` only covers `NoteKey` bodies (EPUB).

Also open: which chapter such a note goes to (spec 3.8 says "the chapter of the paragraph that holds its mark" and
there is no mark), what its number is (numbers come from `Collect`'s running `number`), and whether
`FootnoteMarkCheck` complains about a `[^n]` note with no mark in the text (not checked in the spec).

Proposal: say that `NoteCollector` changes. Smallest shape: `SourceBlock` gets `LooseNotes` (list of note keys, "this
block's page has a note that nobody refers to"); `Collect` appends them to `collected` after the block's own marks,
numbered with the same counter, no slot. The loose note then goes to the chapter of the last body block on the note's
page. Check `FootnoteMarkCheck` behaviour in Phase 2 and add one scenario (F7 already covers the text). A page with a
note and no body block: the note goes with the next block (state it).

```diff
-- `NoteCollector.cs` — unchanged code; used by the PDF path.
+- `NoteCollector.cs` — collects `SourceBlock.LooseNotes` (notes without a mark) after the block's own notes, same
+  numbering; used by the PDF path.
+- `SourceBlock.cs` — `Page` (1-based, PDF only); `LooseNotes` (note keys without a mark in the text).
```

### F2 — Raised-digit lines are handled after the zone step (High)

§3.2 keeps a raised small digit that PdfPig put on its own line as its own `PdfLine`; §3.6 attaches it to the body
line "overlapping vertically". But §3.4 runs first and looks at the line stack: a digits-only line in the top or bottom
zone is a page number (rule 1), and gaps are measured between "consecutive lines" (a raised digit line overlaps its
body line, so the gap is negative or tiny and shifts the zone borders). The diagram also shows Zones before Footnotes.
M4 tests exactly the case, but at the wrong layer.

Proposal: detach raised-digit lines first (a line whose letters are all < 0.75 × `BodySize`, digits or `*†‡`, overlapping
a neighbour vertically) and attach them to their body line as in 3.6(1) before 3.4 runs; zones and gaps then see only
real lines. Move that step in §3 and in the first diagram (new step between Metrics and Zones). Note that the same
rule must not take a footnote's own label (`1.` at the start of a small line below the gap) as a mark: only lines
above the footnote block can carry marks.

### F3 — The bookmark TOC needs positions that `HeadingChapters.Build` hides (Medium)

§3.8: chapters via `HeadingChapters.Build(blocks, notes)`, TOC from bookmarks "a bookmark targets the first block
starting on its page or later (`Positions` from `Collect`)". `Build` returns `(Chapters, Toc)`; `positions` is a local
variable inside it. The page-group path calls `Collect` directly, so only there are positions available. §2 lists
`HeadingChapters.cs` only as "callable for PDF too; summary comment".

Proposal: change `HeadingChapters.Build` to also return the positions (or take an optional bookmark list and build the
bookmark entries itself). Add it to §2. `AddBookmarks`/`PositionOf` in `PdfBookReader` then take block positions
instead of `pageStarts` + paragraph counts (the old paragraph-index counting goes away, as §3.8 says).

### F4 — The zone rules drop today's fallbacks (Medium)

Today `CleanPage` removes every digits-only line (1–4 digits) on the page, and `DropRunningHeaders` removes the first
or last line when a neighbour page has the same one, with no gap needed. The new rules (§3.4) need a gap > 1.5 ×
`LinePitch` to define a zone. A tight layout where the page number or header sits at normal line pitch loses its
rule: the number stays as a paragraph or glues into the page-end sentence. That is a regression against the principle
"falls back to today's behaviour when evidence is missing". Also a digits-only line in the middle of a page (a list
number alone on a line, a table cell) was dropped before and now stays: intended? Probably yes, but say so.

Proposal: zone = lines above the first / below the last big gap **or**, without such a gap, the single first/last line
of the page. Then every case that works today still works, and the gap only adds cases. State in rule
`Reading.PdfRunningHeaders` that a digits-only line as the first or last line is a page number even without a gap.

### F5 — No fallback when the layout analysis fails (Medium)

PdfPig's Docstrum/reading-order detector can throw or give odd order on unusual pages (scans with a rotated page,
pages with one huge image, very few words). Two consequences:
- `ProjectStore.EnsureBook` (`ProjectStore.cs:93`) reads the whole book at import and turns any exception into "The
  book cannot be read": a book that imports today could be refused after this change.
- The zone code needs vertical order, the paragraph code needs reading order; §3 does not say which is which. "lines in
  reading order" (§3.1) is the Docstrum order, which is the right one for body text but not for the gap measure.

Proposal: (1) zones and gaps work on lines sorted by position (`Top` descending), the body on reading order, state
that in §3.4; (2) if the layout of a page fails, that page falls back to `ContentOrderTextExtractor` text, one `PdfLine`
per text line with no geometry (size = body, no zones, no marks); log it. (3) Add a scenario or a unit check for the
fallback (a page the analyser cannot read).

### F6 — Public string adapter vs internal block output (Medium)

`PdfPagesToParagraphs(IReadOnlyList<string>, TextRules)` is public, returns `List<PdfParagraph>`, and
`ReadingSteps.cs:49` uses it for the string-level scenarios. §2 says it "works on `PdfPageLayout`" with the string
overload as adapter, and §3.7 says the output is `SourceBlock`s (internal, class). The two return types do not meet.
Also the adapter has no geometry: size, left edge and gaps are unknown, so heading-by-size, zones, marks and indent
must be neutral there or the existing scenarios (H7, "must stay green") change.

Proposal: one internal core `Paragraphs(PdfBookLayout, rules) : List<SourceBlock>`; the public string method builds a
layout with synthetic lines (all one size, no gaps, no left edge) and maps blocks to `PdfParagraph(Text, Page)`. Say in
§3.7 that geometry-less input switches size, zone, footnote and indent rules off.

### F7 — `Join` and `ContinuesIn` see reference slots (Medium)

§3.7: `EndsSentence`, `EndsHyphenated`, `ContinuesIn`, `FullWidths` see text without slots. But `Join` does
`text[..^1] + next` (cuts the last char) and `rules.SentenceGlue`; if the text ends `holistic-<slot>` the cut removes
the slot instead of the hyphen (references then run out of step with slots, and `Resolve` pairs marks by index). A line
that starts with a slot (a mark at the very start, e.g. a raised digit line attached to the first word) fails
`ContinuesIn` (`0xE000` is not lower case). `FullWidths`/`SplitPage` use `Length` of lines; slots count as characters.

Proposal: in §3.7, a helper `Visible(text)` that strips slots; the checks use it and `Join` removes the hyphen before
trailing slots (or moves the slot). Add one scenario: a mark at the end of a hyphenated line.

### F8 — A continuation is taken when the previous note is complete (Medium)

§3.4(3) and F5: an unlabelled small block below the gap continues the last note when the previous page "ended with a
footnote block". If that last note already ends a sentence (`... Sach. 4, 10.`), a small unlabelled block on the next
page is more likely a caption or a new unlabelled note than a continuation, and gluing it is damage (a split inside a
sentence is the worse error; the opposite, a continuation left in the text, is a split between sentences, harmless).

Proposal: a continuation only when the previous note does not end a sentence (`rules.EndsSentence`) or ends hyphenated.
Add F8 example: previous note complete → the small block stays text.

### F9 — Heading levels when no size cluster spans two pages (Low)

§3.5: clusters on at least two pages are levels 1, 2…; a one-page cluster gets "the lowest level + 1". A short PDF
(say 3 pages, chapter heading once per page of 18 pt) has clusters on one page each, or an excerpt with 1 heading page
only: no level 1 exists, "lowest level" is undefined, and the title-page rule makes everything level 1 or 0 by
accident. Also body-size headings "lowest + 1 when the book has size headings": with no size headings they are level 0,
so a PDF with headings only at body size never gets chapters (as today; fine, but say it).

Proposal: if no cluster spans two pages, the largest cluster is level 1 and the others follow in order. Add an
example H8.

### F10 — `ReadNote` plumbing and the `ProjectStore` remark (Low)

- §2 adds `ReadNote` to `ChunkedBook`, `TranslationRun`, `JobRunner`, but `JobPanel.razor:95` shows
  `Result.TitleNote` in the app; a "PDF footnotes: …" line is probably wanted there as well, or the spec says log only.
  `TranslationRun`'s result record gets a new positional parameter: every `new TranslationRun…`/test that constructs it
  needs a look (add as a task).
- §4 says `ProjectStore` "reads a source to find its title" at line 93. It is `EnsureBook`, a full-read validation at
  import (`pdfPagesPerChapter: 1`, `TextRules.Spaced`), not a title read. The cost question is the same, the reason
  is different: the whole book is parsed and laid out at import, so import of a 400-page PDF gets slower and must not
  fail (F5).

Proposal: fix the sentence; decide whether `ReadNote` is worth the plumbing or only a log line in `PdfBookReader.Read`
is enough (simpler; the guided manual check needs only the log).

### F11 — Missing examples (Low)

- More marks than notes (or notes than marks) of the same label on one page: which pairs, which stays text (M2/M3 cover
  `*` only).
- A raised digit that is not a mark (exponent `x²`) on a page whose note label is `2`: pairs wrongly; accept and say so
  in §4, or add a size/position test.
- A chapter heading on the same page as the previous chapter's last note (note goes to the previous chapter).
- Label forms outside the list (`①`, `[1]`, `(1)`): out of scope? say so.
- Indent rule (P1–P4) next to a drop cap paragraph (the first line of a chapter is indented by the drop cap).

### F12 — Scope size (Info)

Scope B was decided, so this only records the risk: five rule families, a new model, three new rules and five changed
ones in one PR, with thresholds that only real books can settle. An option the user may prefer: PR A = line model +
zones + footnotes/marks (a, d), PR B = headings, chapters, TOC, indent (b, c, e). It would give the footnote fix
earlier and keep the chapter renumbering drift (§4) out of it. Not a finding against the design.

## Checked and fine

- §2 lists the callers it needs: `BookReader.cs`, `ChunkedBook.cs:50`, `RunFingerprint.cs`, `RunRestore.cs`
  (through `PdfReaderVersionFor`), `ReadingSteps.cs:49`.
- `Reading.PdfHeadings`, `Reading.PdfPageJoin`, `Reading.PdfRunningHeaders`, `Reading.PdfParagraphs`, `Reading.Toc` exist
  in `Reading.feature`; `Reading.PdfChapters` is new as stated.
- `PdfSteps.cs` has `a source PDF with the pages:` and `the PDF bookmarks:` built with `PdfDocumentBuilder`; the new
  step `a source PDF with the lines:` fits next to them.
- Diagrams match §3 apart from the order change in F2.
- `HeadingChapters.Build` already handles "text before the first heading is its own chapter" (C2) and drops empty
  blocks.

## Proposed spec changes (summary)

1. §2/§3.6/§3.8: `NoteCollector` and `SourceBlock` change for loose notes (F1).
2. §3 and diagram 1: raised-digit detach step before zones (F2).
3. §2/§3.8: `HeadingChapters.Build` returns positions; bookmark TOC uses them (F3).
4. §3.4 and `Reading.PdfRunningHeaders`: first/last line fallback without a gap (F4); zones on position order (F5).
5. §3.2/§4: per-page fallback to content-order text (F5).
6. §2/§3.7: one internal core, string adapter maps synthetic lines to `PdfParagraph` (F6); `Visible(text)` helper (F7).
7. §3.4(3) and `Reading.PdfFootnotes`: continuation only after an unfinished note (F8). Rule wording: user decides.
8. §3.5: level when no cluster spans two pages (F9).
9. §2/§4: `JobPanel.razor` or log-only decision; fix the `ProjectStore` sentence (F10).
10. §5: examples from F8, F9, F11.
