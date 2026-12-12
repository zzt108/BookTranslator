# Spec review — PDF reading

Phase 1b, 2026-12-12. Read: `001 issue.md`, `facts.md`, `roast.md`, `spec.md`, the code the spec names and every caller
found by grep (`BookReader.Read`, `PdfTextToParagraphs`, `RunFingerprint`, `ITranslationSource`, `EnsureSameLayout`,
`new BookSource`). Nothing was changed except this file.

## Summary & verdict

**Needs changes (small).** The design (S1 stitch, reader version in the fingerprint) is consistent with `001 issue.md`,
and the §2 file list is complete: there is no other caller of `BookReader.Read` or `PdfTextToParagraphs` (the App
project has none), no `ITranslationSource` fake in the tests, no other `new RunFingerprint`, and `Json` uses
`JsonSerializerDefaults.Web`, so a missing `pdfReader` property deserialises to `null` like `sourceLayout` did.
The problems are in the details: three examples in the §5 table do not produce the claimed result under the §3
algorithm, the 5-line fallback is circular, the interplay of headings with running headers can silently defeat the
whole feature, and a few mechanics of the drift part are unstated. None needs a redesign. Rule descriptions need no
change; every proposal below touches §2-§4 or the examples only (the example rows are not the Rule wording).

| # | Severity | Topic |
|---|---|---|
| 1 | medium | Examples that cannot produce the claimed result (single-line pages are never headings, short first line becomes a heading) |
| 2 | medium | A running header or footer is a "heading" and blocks the stitch |
| 3 | medium | The "fewer than 5 lines" fallback is circular and order-dependent |
| 4 | medium | `RunRestore`/`Diff` mechanics: direction, duplicate message, how a PDF source is recognised |
| 5 | low | `BookSource` needs the source file for `ReaderVersion`; `.pdf` test is case-insensitive in the reader |
| 6 | low | §4 says Repair is refused for old PDF projects; Repair exists only for string tables |
| 7 | low | `PdfParagraph.IsHeading` is public "for tests" but no test reads it |
| 8 | low | No limit on a stitch chain (list, poem, index pages) |
| 9 | low | `EndsSentence` Latin set lacks `)` `]` `»`; a page ending `…end.)` is joined |
| 10 | low | Test plumbing details (language for source-book steps, scenario placement, drift setup, diagram) |

## Findings

### 1. Examples that do not produce the claimed result (medium)

Walk-through with §3 steps 2 and 4 (heading = shorter than 50 % of full width; a page with fewer than 5 non-empty
lines uses its own 80th percentile when no other page has a width):

- A page with **one** non-empty line has `fullLen` = that line's length, so it is never shorter than 50 % of it. A
  one-line page can never hold a heading. §5 "heading at a page end ¦ text → 2" and the Chinese/English page-join
  rows are fine only as long as the pages with a heading have a second, longer line.
- "heading at a page end ¦ text → 2 paragraphs": a heading is never the only paragraph on a page (see above), so the
  page has at least one more paragraph. The result is 3 paragraphs, not 2 (page 1: body, heading; page 2: text).
- Chinese same-page example `"他说"` + `"了一句话。"` (lines joined without a space): lines of 2 and 5 characters,
  `fullLen` = 5, `"他说"` is at the page start, 2 < 2.5, no sentence end, so it is a **heading** and is not joined. The
  join example works only across pages (one line per page, `fullLen` = own length), or with full-width lines.
- The watermark example "a line of only `OceanofPDF.com` between two lines of one paragraph → one paragraph": the
  first line is at the page start; if it is shorter than half of the second one it becomes a heading. The two lines
  must have similar lengths.
- `"there were"` ¦ `"times that I felt."`: passes (each page uses its own width, 10 is not < 5), but only because a
  one-line page is never a heading. State it so nobody "improves" it.

Proposed change to the example column of §5 (concrete, in the existing step vocabulary; `L` = a line of about 48
characters ending in a word, `L.` = the same ending in a full stop):

```diff
-| `Reading.PdfHeadings` | New | empty line, `"A New Section"`, long line → 2 paragraphs; heading at page start → own paragraph; short line ending in `-` after an empty line → not a heading |
+| `Reading.PdfHeadings` | New | page: `L.`, empty line, `"A New Section"`, `L.` → 3 paragraphs; page: `"A New Section"`, `L.` → 2 paragraphs (heading at the page start); page: `L.`, empty line, `"A short-"` → 2 paragraphs, the last is not a heading but is kept as is; a page of one short line → 1 paragraph (a lone line is never a heading) |
-| ... heading at a page end ¦ text → 2; ... Chinese `"他说"` ¦ `"了一句话。"` → `"他说了一句话。"`; ...
+| ... page 1: `L.`, empty line, `"A New Section"` ¦ page 2: `L.` → 3 paragraphs (a heading is not joined); ... Chinese, one line per page: `"他说"` ¦ `"了一句话。"` → `"他说了一句话。"` ...
```

and in `Reading.PdfParagraphs` the watermark example: lines `"First half of the sentence"`, `"OceanofPDF.com"`, `"second half of the sentence."`
(similar lengths) → one paragraph. Chinese "joined without space" on one page: use three lines of similar length.

### 2. A running header or footer is a heading and blocks the stitch (medium)

Evidence: `spec.md` §3 step 4 (heading = line after an empty line **or the page start**, < 50 %, no sentence end) and
step 5 (a heading is never stitched); `plans-issues.md:153` (running headers stay in the text, accepted).

A running header (book/chapter title on top of every page) is short, has no sentence end and is at the page start, so it
is detected as a heading and the first paragraph after it is a different paragraph than the continuation: **the
stitch never fires on that page**. A running footer after an empty line at the page bottom has the same effect on the
last paragraph. For a PDF with running headers the main goal (34 cuts) is not reached, silently. §4 lists the
headers as "Missed stitch: accepted", but does not say that they also make every page end unjoinable, nor does the
manual check measure it separately.

Not decidable from the repo (the Holotropic PDF is not on this machine). Proposed: make it visible, and gate on a
real look before Phase 3 (a smoke test, not a redesign).

```diff
 - **Missed stitch**: footnotes, running headers, a Chinese quote end (accepted, backlog).
+- **Running headers/footers**: a header at the page start (or a footer after an empty line) is short, has no
+  sentence end, so it counts as a heading and the page end next to it is not stitched. Books that repeat a title on
+  every page therefore keep most of their cuts. Before Phase 3, look at the first and last two lines of 20 pages of
+  the Holotropic PDF (Phase 2 task, `Verification`: the finding is written into `manual-check.md`); if it has
+  running headers, decide whether to detect equal repeated lines (>= 3 pages) as furniture in this feature.
```

and in the manual check "Measure": list the remaining unjoined page ends with their reason (heading, header, footnote,
list), not only the count.

### 3. The "fewer than 5 lines" fallback is circular (medium)

Evidence: `spec.md` §3 step 2: "a page with fewer than 5 non-empty lines uses the median of the other pages' full
widths, or its own value when there is none." Two things are undefined: which pages count as "other pages" (a
one-line page has no real width; two one-line pages would use each other), and whether the median is of pages after
cleaning (watermark, page numbers change the counts and lengths). It also changes today's behaviour for every page of
1-4 lines in a real book (today: own percentile) without an example.

```diff
-2. Full-line width per page = 80th percentile of its line lengths (as today); a page with fewer than 5 non-empty
-   lines uses the median of the other pages' full widths, or its own value when there is none.
+2. Full-line width per page = 80th percentile of its cleaned line lengths (as today), computed in a first pass over
+   all cleaned pages. A page with fewer than 5 non-empty lines uses the median of the widths of the pages that have
+   5 or more; when there is no such page it uses its own value. (The fallback never uses another sparse page.)
```

Add one example to `Reading.PdfPageJoin` or `Reading.PdfHeadings`: a book of one full page (5 lines) and a 2-line page
whose short first line is a heading by the book's width but would not be by its own.

### 4. `Diff`, `RunRestore`: direction, duplicate message, PDF detection (medium)

Evidence: `RunFingerprint.cs:25-41`, `RunRestore.cs:24` and `:32`, `RunManifest.cs:53`, `TranslationRun.cs:358`.

- `Diff` is called as `stored.Diff(current)` in `RunManifest.Drift` and `OpenManifest`, but as
  `Create(...).Diff(was)` in `RunRestore.Matches` (receiver = new fingerprint). The new check
  `current.PdfReader is { } now && (PdfReader ?? 1) != now` is asymmetric: in `Matches` it never fires (other =
  `was`, null for an old run), which happens to be right (profile matching must not depend on the reader), but it is
  an accident. §3 should state the direction and that `Matches` ignores the field on purpose.
- §3 says `RunRestore` "adds" the message. When the layout also changed (a run that recorded a layout and a PDF
  reader change, the normal case from now on) `RunRestore.cs:32` already adds the same text: the list would hold it
  twice and the scenario `the restore reports <one text>` (`DriftSteps.cs` `ThenReports` uses `Equal`) would fail.
  Use one condition.
- `RunRestore.From` has no source; "is a PDF" must come from `restored.SourceFile`. §3 does not say, and says
  nothing for `RunFingerprint.Create`'s own test (case-insensitive, see 5).
- For a run with a recorded layout and a changed reader both `SourceLayout` and `PdfReader` appear in the changed
  list; the scenario table should say which of the two cases it pins down (the planned one, null layout, gives only
  `PdfReader`).

```diff
-- `RunRestore`: a changed reader version is reported as not restorable.
+- `RunRestore`: one condition for both reasons: the layout changed, or the restored project's source is a `.pdf` and
+  `(was.PdfReader ?? 1) != BookReader.PdfReaderVersion`; the text is added once. `Matches` (profile choice) calls
+  `Create(...).Diff(was)` with the new fingerprint as receiver, where the PDF check never fires; that is intended and
+  gets a comment.
+- `RunFingerprint.Diff` direction: receiver = stored fingerprint, argument = the current one (as in `RunManifest.Drift`
+  and `OpenManifest`).
```

### 5. `BookSource.ReaderVersion` and the `.pdf` test (low)

- `BookSource`'s constructor (`ChunkedBook.cs:17`) gets only `book` and `paths`; the version needs the source file
  name (or a precomputed `int?`). The private constructor and its single call (`:66`) belong in §2.
- `BookReader.Read` switches on `Path.GetExtension(path).ToLowerInvariant()`; `Create` must use the same
  case-insensitive test, or a `Book.PDF` run records no version. Put the test in one place
  (`BookReader.PdfReaderVersionFor(string sourceFile) : int?`) and use it from `Create`, `RunRestore` and
  `BookSource`.

```diff
-- `Translation/ChunkedBook.cs` — `BookSource.Load` passes `TextRules.For(project.From)` to `BookReader.Read`;
-  `BookSource` implements the new `ReaderVersion`.
+- `Translation/ChunkedBook.cs` — `BookSource.Load` passes `TextRules.For(project.From)` to `BookReader.Read`;
+  `BookSource` implements `ReaderVersion` from `BookReader.PdfReaderVersionFor(project.SourceFile)` (private
+  constructor and its one call change).
```

### 6. Repair is not affected (low)

Evidence: `spec.md` §4 first bullet ("Retranslate and Repair are refused"); `TranslationRun.cs:78-85` (`LoadRepairable`:
only an `ILineRepairer`, i.e. a string table); `ProjectService.cs:164`. A PDF project has no Repair.

```diff
-  after the update, Review, edits, output rebuild, Retranslate and Repair are refused until "Re-run from scratch".
+  after the update, Review, edits, output rebuild and Retranslate are refused until "Re-run from scratch".
```

### 7. `IsHeading` on a public record (low)

`PdfParagraph(Text, Page, IsHeading)` is public "for tests", but no scenario asserts a heading flag (the steps compare
`Text` only, §5). YAGNI: keep the flag in a private/internal working type, return `Text` and `Page`, and make the
record `internal` with `InternalsVisibleTo` only if the test project already has it (`BookReader.HtmlToParagraphs` is
public today, so a public `PdfPagesToParagraphs` returning `IReadOnlyList<string>`-compatible data is simpler: the
step needs only the texts).

```diff
-`public sealed record PdfParagraph(string Text, int Page, bool IsHeading)` (page 1-based; `IsHeading` is used only
-inside the stitch, kept public for tests).
+`public sealed record PdfParagraph(string Text, int Page)` (page 1-based); the heading flag lives in a private
+working type of the stitch. The page-join step compares `Text` only.
```

### 8. No limit on a stitch chain (low)

Evidence: §3 step 5. Pages whose last paragraph has no sentence end and whose first is not a heading chain: a list,
an index, a poem without punctuation, a table of contents page set. The result can be one paragraph the size of the
section; `Chunker` marks it oversized (it never splits inside a paragraph) and the model is asked for one huge
paragraph. Before this feature the damage was bounded by the page. Accept, but say so and add the Phase 4 look.

```diff
+- **Long chains**: a run of pages that never ends a sentence (index, list, poem, table) is stitched into one
+  paragraph and the chunk is marked oversized. Accepted; the manual check lists the longest paragraph of the book
+  (in words).
```

### 9. Sentence end set for a stitch (low)

Evidence: `BookReader.cs:129` regex `[.!?…:”"’]$`, copied into `TextRules.EndsSentence`. A page ending `… end.)`,
`… end.]`, `… end.»`, `… end.*` or a closing `)` after a footnote call is not a sentence end, and the next page is
joined: the "mild" harm of the principle, but a false join, not a cut. Cheap to add for the stitch and for the
short-line rule; or accepted as is (then say so).

```diff
-- `EndsSentence(string line)`: Latin `[.!?…:”"’]$` (as today); ...
+- `EndsSentence(string line)`: Latin `[.!?…:”"’)\]»›]$` (today's set plus closing `)`, `]`, `»`, `›`); ...
```

(The existing intra-page short-line rule changes only for a short line ending in one of the four new characters.)

### 10. Test plumbing details (low)

- `ReadingSteps.cs:70` and `:79` (source-book steps) can pass `TextRules.For(context.Project.From)` instead of
  `Spaced`, so a later Chinese PDF scenario works without another change. `ProjectSteps.cs:69` the same with
  `project.From`. `:64` (EPUB) stays `Spaced`.
- The bookmark-on-continuation scenario tests PDF bookmarks, whose rule is `Reading.Toc`
  (`Reading.feature:447`, `:560`, `:578`); put it there. The chapter example ("Runs" ¦ "on." ¦ "Next.") checks out
  (page 1 "Runs" and page 2 "on." join to `Runs on.`; chapters `["Runs on."]`, `["Next."]`) and belongs to
  `Reading.PdfPageJoin` or `Reading.Toc` (it uses "the chapters are").
- Bookmark examples check out under the new `pageStarts` rule (existing "One."/"Two." scenarios: every line ends a
  sentence, nothing is stitched; the empty-page scenario still gives `Part` at 1/2 and drops `End`). §3 step 4 should
  say that `pageStarts` has one entry per page of the document including empty ones: `PdfPagesToParagraphs` gets
  one (possibly empty) text per page.
- Drift scenarios need a PDF source before the run step: `Given a source PDF with the pages:` (so `LayoutHashOf`
  reads it and the project is `book.pdf`), then `a run was started with these settings` (layout null, because no
  manifest exists yet), then `the run was read by the first PDF reader` (removes `pdfReader` from `run.json`, as
  `GivenOldRunFile` does for `sourceLayout`; it must assert the property was there). `rebuilding the output is not
  refused` after "the run is reset" exists (`OutputSteps.cs:221`).
- Diagram 2 shows only Review; the Run tab (`RunSettings.Drift` -> `RunFingerprint.Diff`) shows the field through the
  other path. Optional: one more arrow, `Diff` reports `PdfReader`.
- Checked and fine: JSON read of an old `run.json` and of string-table/EPUB runs (`null`, never reported);
  `EnsureSameLayout` for `StringTableSource` (`ReaderVersion => null`); `ProjectStore.EnsureBook` with `Spaced` (only
  needs "has text"); new fingerprint only for runs started after the update (`OpenManifest` keeps an existing run's
  fingerprint).

## Scope and simplicity

Nothing beyond the request. One simplification is available but not recommended: since 2026-12-12 runs record a
layout, `SourceLayout` alone would already report a PDF text change for them, so `PdfReader` is needed only for runs
without a layout (Holotropic, `holotropic-task7-copy`, other pre-12-07 PDF runs; `facts.md`). It stays justified: those
are exactly the user's real projects, and `EnsureSameLayout` cannot protect them otherwise.
