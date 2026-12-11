# Spec — Input formats, footnotes and table of contents

Request and decisions 1–12: `001 issue.md`. Rule drafts approved in Phase 1 (2026-12-11); decision 11 holds the four
additions found while writing this spec. Spec review findings F1–F23 (`spec-review.md`) are worked in, all as
recommended (F9: own number per reference; F18: text-box paragraphs are blocks of their own; F22: a reference at the
start of a paragraph is accepted as a known limit), approved 2026-12-11.

## 1. Context & Goal

Today a book project accepts `.epub` and `.pdf`. The reader turns either into a `Book` (title, authors, chapters of
plain paragraphs), which the chunker, the run and the writers use without knowing the source format. Footnotes and
the source's table of contents are lost: an EPUB reference number sticks to its word ("word1") and the note text
floats where the file had it; a DOCX would lose its notes entirely; the written EPUB has one TOC entry per chapter,
made of the first 60 characters of the chapter's first paragraph.

Goal:

- **New source formats:** `.docx` (BCL zip + XML), `.md` (Markdig) and `.txt`, with chapters from headings
  (DOCX, Markdown) or one chapter (TXT), title and authors from their metadata, strict UTF-8 for text files.
- **Footnotes (EPUB, DOCX, Markdown):** clickable in the output. A reference becomes the mark `[^n]` in its
  paragraph, the note one paragraph `[^n] text` at the end of the referring chapter. The convention lives in the
  chunk text: no new data model, no new chunk format. A translation whose marks differ from its source gets a
  warning.
- **Table of contents:** read from the source (EPUB `nav` / `toc.ncx`, DOCX and Markdown headings, PDF bookmarks),
  kept as a hierarchical list that targets paragraphs, and written as the output's nested `nav`. Labels equal to
  their target paragraph take its translation; the rest are translated in an extra label chapter.
- **Drift:** books get a `LayoutHash`, so a reader change that moves chunks of a started run is reported. A run file
  written before (no layout) is not compared.

Not changed: the chunk file format, the prompt, string tables, the queue, headings as `<h1>`–`<h6>` in the output
("Modest formatting" backlog item), TXT chapter detection.

## 2. Affected Files

Core — create:

- `src/BookTranslator.Core/Books/TocEntry.cs` — `TocEntry` record.
- `src/BookTranslator.Core/Books/EpubReader.cs` — EPUB reading moved out of `BookReader`, plus notes, ids and
  `nav` / `toc.ncx`.
- `src/BookTranslator.Core/Books/XhtmlBlocks.cs` — one XHTML page → blocks (text, ids, note references, note bodies).
- `src/BookTranslator.Core/Books/DocxReader.cs` — `.docx`.
- `src/BookTranslator.Core/Books/MarkdownReader.cs` — `.md` (Markdig), front matter.
- `src/BookTranslator.Core/Books/PlainTextReader.cs` — `.txt`.
- `src/BookTranslator.Core/Books/HeadingChapters.cs` — blocks with heading levels → chapters + TOC (DOCX, Markdown).
- `src/BookTranslator.Core/Books/FootnoteMarks.cs` — mark syntax: find marks, recognise a note paragraph, renumber.
- `src/BookTranslator.Core/Books/NoteCollector.cs` — moves note bodies to the end of the referring chapter, numbers
  them through the book, drops chapters left empty (EPUB, DOCX, Markdown).
- `src/BookTranslator.Core/Books/StrictText.cs` — reads a text file as strict UTF-8 / BOM-detected UTF-16.
- `src/BookTranslator.Core/Books/FrontMatter.cs` — line-based `title:` / `author:` reader.
- `src/BookTranslator.Core/Translation/FootnoteMarkCheck.cs` — the warning for differing marks.
- `src/BookTranslator.Core/Translation/OutputToc.cs` — resolves source TOC entries to translated labels and output
  positions (index in the written chapter list, index in the written chapter); returns `TocEntry`.

Core — modify:

- `src/BookTranslator.Core/Books/Book.cs` — `Book` gets `Toc`.
- `src/BookTranslator.Core/Books/BookReader.cs` — dispatch for `.docx`, `.md`, `.txt`; EPUB delegated to
  `EpubReader`; PDF reads bookmarks and remembers the first paragraph of each page. `HtmlToParagraphs` and
  `PdfTextToParagraphs` stay public (tests use them).
- `src/BookTranslator.Core/Books/EpubWriter.cs` — nested TOC, paragraph ids, footnote rendering.
- `src/BookTranslator.Core/Books/MarkdownWriter.cs` — note paragraphs as `[^n]: text`.
- `src/BookTranslator.Core/Translation/ChunkedBook.cs` — `BookSource`: label chapter, `LayoutHash`, mark check in
  `TranslateAsync` and `CheckEdit`; `OutputBuilder`: leaves the label chapter out of the body, passes the TOC.
- `src/BookTranslator.Core/Translation/TranslationSource.cs` — `LayoutHashOf` and `EnsureSameLayout` cover books;
  `LayoutHashOf` returns null when the book file is missing; the "null for a book" doc comments change; the
  `EnsureSameLayout` message names chunks, not batches.
- `src/BookTranslator.Core/Translation/RunFingerprint.cs` — `SourceLayout` is compared only when both sides have one.
- `src/BookTranslator.Core/Translation/RunRestore.cs` — the layout is compared only when the run has one; the message
  no longer names string tables only.
- `src/BookTranslator.Core/Projects/ProjectStore.cs` — extension list and refusal message.
- `src/BookTranslator.Core/BookTranslator.Core.csproj` — `Markdig` package reference.

App — modify:

- `src/BookTranslator.App/Components/Pages/Projects.razor` — `accept` lists (two places).
- `src/BookTranslator.App/Services/ProjectService.cs` — line 122, source Markdown: unchanged call, checked only
  (note paragraphs render as `[^n]: text` there too); `AnalyzeAsync` chunk count and `ReviewAsync` include the label
  chunks: checked only.
- `src/BookTranslator.App/Services/JobService.cs` — `Drift` / `RestoreSettings`: unchanged calls; the book is read
  only when the run has a layout (checked).

Docs:

- `docs/user-guide.md` — a short paragraph: finish or reset book runs started before this version (§4).

Tests:

- `tests/BookTranslator.Specs/Features/Reading.feature` — new rules `Reading.PlainTextParagraphs`,
  `Reading.MarkdownParagraphs`, `Reading.HeadingChapters`, `Reading.DocxParagraphs`, `Reading.SourceAuthors`,
  `Reading.Footnotes`, `Reading.Toc`; changed `Reading.SourceTitle`.
- `tests/BookTranslator.Specs/Features/Translation.feature` — new `Translation.FootnoteMarks`.
- `tests/BookTranslator.Specs/Features/Output.feature` — new `Output.Footnotes`, `Output.Toc`; changed `Output.Epub`.
- `tests/BookTranslator.Specs/Features/Chunking.feature` — new `Chunking.TocLabels`.
- `tests/BookTranslator.Specs/Features/Projects.feature` — changed `Projects.Storage`.
- `tests/BookTranslator.Specs/Features/Run.feature` — changed `Run.SettingsDrift`.
- `tests/BookTranslator.Specs/Steps/ReadingSteps.cs` — the `Reading.EpubParagraphs` examples also run through
  `XhtmlBlocks.Parse` (one scenario keeps the fallback); `DriftSteps.cs` — run files with a given source layout
  (the drift scenarios have no book file); `SourceBookSteps.cs`, `OutputSteps.cs`, `TranslationSteps.cs`,
  `ChunkingSteps.cs`, `ProjectSteps.cs`, `BookArgumentTransformations.cs` — new fixture builders (DOCX zip,
  Markdown / text files, EPUB with nav and notes) and the step phrases below.
- `.doc/rules-overview.md` — regenerated.

## 3. Architecture & Data Flow

### 3.1 Model

```
public sealed record Book(string Title, List<Chapter> Chapters, IReadOnlyList<string> Authors,
                          IReadOnlyList<TocEntry>? Toc = null);   // null or empty: the source has no TOC
public sealed record TocEntry(string Label, int Level, int Chapter, int Paragraph);  // 0-based target; Level from 1
// The same record carries source positions (Book.Toc) and output positions (OutputToc.Resolve).
```

`Chapter` stays `Chapter(List<string> Paragraphs)`. Footnotes are not modelled: they are text following the mark
convention (§3.3). This keeps `Chunker`, the chunk files, `ChunkStore` and the run untouched (Open/Closed: the
writers learn the convention, nothing else has to).

### 3.2 Reading

`BookReader.Read(path, pdfPagesPerChapter)` dispatches by extension to one static reader per format; each returns a
`Book`. Shared steps are their own classes, so every reader stays small (Single Responsibility):

- **`StrictText.Read(path)`** — `.txt` and `.md`. A UTF-16 BOM selects UTF-16; otherwise
  `new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)`, the UTF-8 BOM skipped.
  Invalid bytes throw `InvalidDataException("The file is not UTF-8 text; save it as UTF-8 and drop it again.")`.
  `\r\n` and `\r` become `\n`.
- **`PlainTextReader`** — paragraphs split at lines that are empty or whitespace-only; the lines of a paragraph are
  trimmed and joined by one space. No blank line in the whole file: one paragraph per non-empty line. One chapter.
  Title from `SourceTitle.Resolve(null, path)`, no authors, no TOC.
- **`MarkdownReader`** — `FrontMatter.Parse` reads a leading `---` … `---` block line by line: `title: x`,
  `author: x`, or `author:` followed by `- x` lines; one pair of surrounding quotes is removed; anything else in the
  block is ignored. The block is cut off before parsing. Markdig (`UseFootnotes`) parses the rest; footnote references and definitions become note references and bodies for `NoteCollector`; only top-level blocks of the document count as headings. Text is collected from
  inline nodes: emphasis, links (text kept), code spans (text kept), HTML inlines dropped, line breaks → space.
  Images, fenced and indented code blocks, thematic breaks and HTML blocks are left out. List items and quote
  paragraphs become paragraphs. The blocks then go to `HeadingChapters`.
- **`DocxReader`** — opens the zip; reads `word/styles.xml` once into `styleId → heading level` (built-in name
  `heading N`, case-insensitive, or `w:outlineLvl` N-1; the `Title` style and `toc N` styles are not headings). Walks
  `w:body` in document order: each `w:p` (also inside tables) is a block; its text is the `w:t` of its own runs (also
  inside `w:hyperlink`, `w:smartTag`, `w:fldSimple`, non-TOC `w:sdt`), not of nested paragraphs; field codes
  (`w:instrText`) and `mc:Fallback` are skipped; the paragraphs of a text box (`w:txbxContent`) are blocks of their
  own, after the paragraph that holds it, read once; `w:tab` and `w:br` → space, `w:del` / `w:delText` skipped, `w:ins` kept. Paragraphs styled `toc N` and the content
  of an `w:sdt` whose `w:docPartGallery` is `Table of Contents` are skipped. `w:footnoteReference` /
  `w:endnoteReference` add a reference to the block; `word/footnotes.xml` and `word/endnotes.xml` give the note
  bodies (types `separator`, `continuationSeparator`, `continuationNotice` ignored). Title and authors from
  `docProps/core.xml` (`dc:title`, `dc:creator`). Blocks → `HeadingChapters`, then `NoteCollector`.
- **`HeadingChapters.Build(blocks)`** — the smallest heading level present starts a chapter; text before the first
  such heading is a chapter of its own; no headings: one chapter. Every heading of any level becomes a `TocEntry`
  targeting its own paragraph. Empty blocks are dropped before indices are counted.
- **`EpubReader`** — container → OPF → spine as today. Each spine page goes through `XhtmlBlocks.Parse(xhtml)`:
  named HTML entities other than the five XML ones are replaced by their characters, then the page is parsed with
  `XDocument` (DTD processing ignored); a page that is still not well-formed XML falls back to today's
  `HtmlToParagraphs` with no ids and no notes. For a page without notes the blocks give the same paragraphs as
  `HtmlToParagraphs`. Each block records the `id`s of itself and its descendants; an id on an element that contains
  blocks belongs to its first block; an id outside every block belongs to the next block (the page's last block if
  none follows). A note reference is an `a` with `epub:type` `noteref` or
  `role="doc-noteref"`, or an `a` whose text is 1–4 digits or a symbol (`*`, `†`, `‡`) inside or around a `sup`,
  pointing to an element in the book. A note body is the element with `epub:type` `footnote` / `endnote` /
  `rearnote`, `role` `doc-footnote` / `doc-endnote`, or the block holding the target id of a reference; its leading
  back link is dropped. Then `NoteCollector`, then the TOC: `nav.xhtml` (manifest item with `properties="nav"`, its
  `nav[epub:type=toc]` nested `ol`), else the NCX (`spine/@toc`, nested `navPoint`). Hrefs are resolved like spine
  hrefs; `file#id` targets the paragraph holding the id, `file` its first paragraph. An entry with no target in the
  book is dropped and its children move up one level.
- **`NoteCollector.Collect(chapters with references and bodies)`** — numbers references 1, 2, … through the book in
  reading order; the reference becomes `[^n]` in its paragraph (no space before it); each referenced body becomes the
  paragraph `[^n] text` (several paragraphs joined by a space) appended to the end of the referring chapter in mark
  order; a body referenced twice is written once per reference, each with its own number. A body no one refers to
  stays a plain paragraph where it was (EPUB) or is dropped (DOCX). Chapters left without paragraphs are dropped (a
  notes file with a heading keeps that heading as a one-paragraph chapter); TOC targets are computed after this step;
  a TOC entry whose target moved as a note is dropped.
- **PDF** — as today, plus `TryGetBookmarks`: each bookmark node with a page number becomes a `TocEntry` (level =
  depth) targeting the first paragraph read from that page, or the next paragraph that exists; bookmarks without a
  page target are dropped.

`FootnoteMarks` (Books) is the one place that knows the syntax:

```
public static IReadOnlyList<int> Find(string text);          // every mark in the text, a leading note mark included
public static int? NoteNumber(string paragraph);             // n for "[^n] text", otherwise null
```

### 3.3 Chunking and translation

`BookSource.Load` chunks the chapters as today and keeps, per chunk, the source paragraph index of each chunk
paragraph (a paragraph split by the chunker: its first piece; later pieces have none). It then compares each
`TocEntry.Label` with its target paragraph (`[^n]` marks removed, whitespace runs collapsed, trimmed, ordinal). A
label ending in `…` or `...` whose rest is a prefix of the target counts as equal. The labels that differ form one extra chapter, number
`chapters.Count + 1`, one label per paragraph, chunked like any chapter; no differing label, no extra chapter.

`LayoutHash` of a book = SHA-256 over every chunk (label chunks included) of its id and text, each followed by `\0`
(the `StringBatcher.Hash` pattern), lower-case hex.

`BookTranslator.TranslateAsync` and `CheckEdit` add `FootnoteMarkCheck.Check(sourceText, translatedText)` to the
paragraph count warning; two warnings are joined with `"; "`. The check compares the multisets of `[^n]` marks of
the whole chunk, the leading mark of a note paragraph included, as counts per number (order free): `"Footnote marks: missing [^2]"`, `"Footnote marks: [^1] twice"`, `"Footnote marks: extra [^3]"`,
several findings joined by `", "`. It warns; it never retries (`Translation.ParagraphCountCheck` style).

The label chapter is translated on the normal path, so the paragraph count warning covers it.

`BookSource.CheckEdit` and `OutputBuilder.Write` call `EnsureSameLayout` first, like `StringTableSource`.

### 3.4 Output

`OutputBuilder.Write` leaves the label chapter out of the body chapters and asks `OutputToc.Resolve` for the output
TOC:

```
public static IReadOnlyList<TocEntry> Resolve(BookSource source, ChunkStore store);  // output positions, 0-based
```

A source target is mapped to (chunk, index in chunk) through the per-chunk paragraph indices of §3.3, then to the
output position: the chapter's index among the written chapters, and the paragraph's index in the written chapter
(the translated paragraph counts of the earlier present chunks of that chapter + the index in the chunk). When that chunk's translation has the source's paragraph count, the
target is the same index in it; otherwise the chunk's first paragraph. A label equal to its target takes the
translated target paragraph, on a count mismatch only when the target is the chunk's first paragraph (otherwise its
source label); a differing label takes its line of the translated label chapter when that chunk's
paragraph count matches, otherwise its source label. An entry whose chunk is not translated yet is left out. No source
TOC: today's one entry per chapter. A label taken from a translated paragraph drops its `[^n]` marks; a cut label
(`…`) is cut the same way as the source label.

`EpubWriter.Write(path, title, langCode, authors, chapters, IReadOnlyList<TocEntry>? toc = null)` (optional, so
`RunSteps.cs`, `OutputSteps.cs` and the fixtures keep their calls; `Books` does not depend on `Translation`):

- every paragraph targeted by the TOC gets `id="p{chapter}-{paragraph}"` (output positions, 1-based);
- `nav.xhtml` is a nested `ol` built from the levels (a level jump of more than one nests once);
- per chapter, a mark `[^n]` whose note paragraph `[^n] text` is in the same chapter is written as
  `<a epub:type="noteref" href="#fn{n}" id="ref{n}">{n}</a>`; the note paragraph becomes
  `<aside epub:type="footnote" id="fn{n}"><p><a href="#ref{n}">{n}</a> text</p></aside>`; the package gets the
  `xmlns:epub` namespace on chapter pages. A mark without a note and a note without a mark stay plain text.
- text escaping as today.

`MarkdownWriter.ToMarkdown` writes a note paragraph as `[^n]: text`; marks stay as they are.

### 3.5 Drift

`TranslationSources.LayoutHashOf` loads books too (null when the book file is missing). Callers that compare with a
run (`JobService.Drift`, `RestoreSettings`) read the book only when the run has a `SourceLayout`, so old runs and
projects without a run never pay. `RunFingerprint.Diff` compares `SourceLayout` only when both sides have one.
`EnsureSameLayout` passes when the stored layout is null; its message becomes "The chunks of the source changed since
the run started; reset the run." `RunRestore` compares the layout only when the run has one. A run started after this version
stores the book's layout; a changed reader or a changed chunking then shows `SourceLayout` among the changed settings.
`RunRestore`: "The chunks of the source changed (new app version); reset the run."

### 3.6 Acceptance

`FileProjectStore.Extensions` = `.epub`, `.pdf`, `.docx`, `.md`, `.txt`, `.xml`; refusal
`"Unsupported format (only .epub, .pdf, .docx, .md, .txt and .xml)."`. `EnsureBook` is unchanged: a reader error
becomes `"The book cannot be read: …"` (so the encoding refusal reads "The book cannot be read: The file is not
UTF-8 text; …"), a book without chapters `"No text found in the book …"`.

## 4. Edge Cases & Risks

- **Half-translated projects made before this version:** their run file has no layout, so a reader change is not
  detected. An EPUB with footnotes or a differing TOC gets shifted chunks; finishing the run mixes old and new chunk
  boundaries. Mitigation: `docs/user-guide.md` says to finish or reset such runs; the label chapter only adds chunks at
  the end and is harmless. Accepted risk (decided in Phase 1).
- **Cost of `LayoutHashOf` for books:** the drift check now reads the book (a large PDF takes seconds). It runs where
  string tables already pay it (drift display, restore, edits). Measure in Phase 4 on the largest local PDF; cache by
  source hash + settings if it is noticeable.
- **EPUB XHTML that is not XML:** fallback to today's reading for that page (no notes, no ids there); a TOC entry
  pointing into it targets its first paragraph.
- **False note references:** a superscript number linking inside the book that is not a note (a cross reference "see
  2") would be taken as a note. Limited to 1–4 digits or a symbol inside `sup`; the target must exist.
- **Literal `[^1]` in a source text:** read as a mark. Not escaped (decision 12).
- **Marks lost by the model:** warning only; the note stays as a plain paragraph, the link is missing. The edit dialog
  can fix it.
- **Label chapter count mismatch:** its labels fall back to source text; no wrong link.
- **TOC target in a chunk with a paragraph count mismatch:** points to the chunk's first paragraph.
- **DOCX style IDs are localized** (`Cmsor1`): headings found by built-in name or outline level only.
- **DOCX account name as author:** accepted; editable on the Source tab.
- **Empty inputs:** whitespace-only `.txt`, `.md` with only an image, `.docx` without text → "No text found".
  `"not a book"` as `.md` / `.txt` is valid text.
- **Encoding:** UTF-8 BOM, UTF-16 LE/BE BOM, invalid UTF-8 refused; no code page guessing. Culture: all comparisons
  ordinal, `ToLowerInvariant` for style names.
- **Big TOCs:** the label chapter is chunked like a chapter, so 300 differing labels do not make one oversized chunk.
- **Memory:** readers stream nothing new; a DOCX is held as `XDocument`s like an EPUB page. Zip entries are disposed
  per read.
- **Concurrency:** none new; readers are pure functions of the file.
- **Label chunks in the UI:** the chunk count of the Source tab and the Review tab include them (chapter N+1).
  Intended.
- **Reference at the start of a paragraph** (DOCX / Markdown, rare): the paragraph reads as `[^1] text` and is taken
  for a note paragraph. Accepted known limit.
- **UTF-32 BOM** (`FF FE 00 00`, `00 00 FE FF`): refused like invalid UTF-8.
- **Named HTML entities** (`&nbsp;`) in EPUB 2 pages: replaced before parsing, so the page keeps its notes and ids.
- **Ids on wrappers and empty anchors** (`<section id>`, `<a id="page_12"/>`): target the first contained / next
  block, so such TOC entries are kept.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes. Rule descriptions as approved in Phase 1, with the spec review wording changes (F4, F5, F8,
F10, F20) approved on 2026-12-11. New step phrases expected: multi-line text cells
(`\n` escape in a quoted cell, converted by `TextArg`), DOCX / Markdown / text fixture builders, EPUB nav and note
fixtures, a TOC table assertion, a footnote mark check step. Each gets its reason in the task's done note.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Reading.PlainTextParagraphs` | New | `"a\nb\n\nc"` → `"a b"`, `"c"`; `"a\nb\nc"` → `"a"`, `"b"`, `"c"`; `"a\r\n\r\nb"` → `"a"`, `"b"`; `"a\n   \nb"` → `"a"`, `"b"`; `"  a  \n\n\n\n b "` → `"a"`, `"b"`; `"   "` → (none) | — | `Reading.feature` |
| `Reading.MarkdownParagraphs` | New | `"**bold** and _it_"` → `"bold and it"`; `"see [docs](http://x)"` → `"see docs"`; `"![cover](c.png)"` → (none); `"- one\n- two"` → `"one"`, `"two"`; `"> quoted"` → `"quoted"`; `"a\nb"` → `"a b"`; `"x <i>y</i>"` → `"x y"`; `"snake_case_name"` → same; `"\*not bold\*"` → `"*not bold*"`; code block → (none); front matter → left out | — | `Reading.feature` |
| `Reading.HeadingChapters` | New | `"# A\nx\n# B\ny"` → [A, x] [B, y]; `"## A\nx\n## B\ny"` → [A, x] [B, y]; `"# A\n## A1\nx\n# B"` → [A, A1, x] [B]; `"intro\n# A\nx"` → [intro] [A, x]; `"x\n\ny"` → [x, y]; setext `"Title\n=====\nx"` → [Title, x]; DOCX style `Cmsor1` named `heading 1` → new chapter; DOCX `outlineLvl 0` → new chapter | DOCX `Title` style is not a heading (decided) | `Reading.feature` |
| `Reading.DocxParagraphs` | New | runs `"Hel"` + `"lo"` → `"Hello"`; `"a"` `<w:br/>` `"b"` → `"a b"`; empty `<w:p/>` → (none); `<w:del>old</w:del><w:ins>new</w:ins>` → `"new"`; table cells `"x"`, `"y"` → `"x"`, `"y"`; a `toc 1` paragraph → (none); text box in `mc:Choice` + `mc:Fallback` → its text once | — | `Reading.feature` |
| `Reading.SourceTitle` | Changed | existing rows kept; DOCX `dc:title` `"The Hobbit"` → `"The Hobbit"`; `"Untitled"` in `book.docx` → `"book"`; no `core.xml` → `"book"`; MD front matter `title: Dune` → `"Dune"`; MD `"# Chapter 1\nx"` without front matter → `"book"`; `Hiob.txt` → `"Hiob"` | — | `Reading.feature` |
| `Reading.SourceAuthors` | New | DOCX `dc:creator` `"Tolkien"` → `"Tolkien"`; no creator → (none); MD `author: C. G. Jung` → `"C. G. Jung"`; MD `author:\n  - A\n  - B` → `"A"`, `"B"`; MD `author: "A, B"` → `"A, B"`; TXT → (none) | — | `Reading.feature` |
| `Reading.Footnotes` | New | EPUB noteref + footnote aside → `"Jung[^1] wrote."` … `"[^1] Letter."`; `sup` link to a Notes file without a heading → note at the referring chapter's end, Notes chapter gone; Notes file with `<h1>Notes</h1>` → a one-paragraph chapter `"Notes"` stays; page using `&nbsp;` with a noteref → `"Jung[^1] wrote."`; one note referenced twice → `[^1]`, `[^2]` and two notes; DOCX `footnoteReference` id 2 → `"Jung[^1] wrote."` … `"[^1] Letter."`; DOCX separator notes → left out; two references → `[^1]`, `[^2]`; note of `"A"`, `"B"` → `"[^1] A B"`; unreferenced EPUB note → plain paragraph in place; MD `"x[^a]\n\n[^a]: Note."` → `"x[^1]"`, `"[^1] Note."` | — | `Reading.feature` |
| `Reading.Toc` | New | nav `Part I` › `Ch 1` → (`Part I`, 1), (`Ch 1`, 2); href `c2.xhtml#s2`, id on 3rd paragraph (or inner `span`) → chapter 2, paragraph 3; no nav, NCX → from NCX; href outside the spine with a child → dropped, child one level up; MD `"# A\nx\n## B\ny"` → (A, 1), (B, 2); href `c2.xhtml#ch2`, id on a `<section>` around 3 paragraphs → chapter 2, paragraph 1; href `c2.xhtml#pg12`, `<a id="pg12"/>` between paragraphs 2 and 3 → paragraph 3; PDF bookmark page 5, 1 page per chapter → chapter 5, paragraph 1; bookmark on a page without text → next paragraph; TXT → (none) | — | `Reading.feature` |
| `Translation.FootnoteMarks` | New | `"a[^1] b[^2]"` → `"x[^1] y[^2]"` ok; → `"y[^2] x[^1]"` ok; → `"x[^1] y"` `"Footnote marks: missing [^2]"`; `"a[^1]"` → `"x[^1] y[^1]"` `"Footnote marks: [^1] twice"`; `"a"` → `"x[^3]"` `"Footnote marks: extra [^3]"`; `"a[^1]\n\n[^1] Note."` → `"x[^1]\n\nNote."` `"Footnote marks: missing [^1]"` | warning, no retry (decided) | `Translation.feature` |
| `Output.Footnotes` | New | `"Jung[^1] írta."` → `Jung<a epub:type="noteref" href="#fn1" id="ref1">1</a> írta.`; `"[^1] Levél."` → `<aside epub:type="footnote" id="fn1"><p><a href="#ref1">1</a> Levél.</p></aside>`; `"x[^7]"` without note → `x[^7]`; Markdown `"[^1] Levél."` → `"[^1]: Levél."` | — | `Output.feature` |
| `Output.Toc` | New | label `"Chapter 1"` = target, translated `"1. fejezet"` → `"1. fejezet"`; label `"Chapter  1"` → `"1. fejezet"`; label `"Chapter One"`, target `"I."` → label chapter translation; label chapter with wrong count → source label; no source TOC → one entry per chapter; chapter 1 not translated, entry targets chapter 2 → link to `ch001.xhtml#p…`; paragraph 1 split by the chunker, entry targets paragraph 2 → id on the translated paragraph 2; entry whose chunk is not translated → left out; levels 1, 3 → the level-3 entry nested once under the level-1 entry | — | `Output.feature` |
| `Output.Epub` | Changed | "one table of contents entry per chapter" → "a table of contents as `Output.Toc` gives it"; existing scenarios kept (no source TOC) | — | `Output.feature` |
| `Chunking.TocLabels` | New | all labels match → no extra chunk; `"Chapter One"`, `"Notes"` differ → extra chapter with one chunk `"Chapter One"`, `"Notes"`; labels over the chunk size → two chunks; label `"Word word…"`, target `"Word word word word"` → no extra chapter; label `"Introduction"`, target `"Introduction[^1]"` → no extra chapter | — | `Chunking.feature` |
| `Projects.Storage` | Changed | accepted `.docx`, `.md`, `.txt`; `book.rtf` → refused `"only .epub, .pdf, .docx, .md, .txt and .xml"`; empty `a.docx`, `a.md`, `a.txt` → `"The file is empty."`; `a.docx` `"not a book"` → `"The book cannot be read"`; `a.docx`, `a.md` (image only), `a.txt` (spaces) → `"No text found in the book"`; bytes `EF BB BF 41` → `"A"`; `C3 A1` → `"á"`; `FF FE 41 00` → `"A"`; `E1` → refused `"not UTF-8 text"`; `FF FE 00 00 41 00 00 00` → refused `"not UTF-8 text"` | — | `Projects.feature` |
| `Run.SettingsDrift` | Changed | run started with another source layout, book → `"SourceLayout"`; old run file, `SourceLayout` null, book → (none); old run file, book → restore reports nothing; run with another source layout → rebuilding the output and saving an edit are refused with "reset the run"; no source file, run file with layout → (none), no error | — | `Run.feature` |

Rule descriptions (as approved; the user owns them):

- `Reading.PlainTextParagraphs` — Plain text is split into paragraphs at blank lines; the lines of one paragraph are
  joined by a space and trimmed. A line holding only whitespace is blank. A text with no blank line at all has one
  paragraph per line. The whole file is one chapter.
- `Reading.MarkdownParagraphs` — Markdown becomes plain paragraphs: emphasis, link, list and quote marks are dropped
  and their text kept; images, code blocks, thematic breaks, HTML tags and the front matter are left out; a line
  break inside a paragraph becomes a space.
- `Reading.HeadingChapters` — In a DOCX or Markdown source the top-most heading level the document uses starts a new
  chapter; the heading's text stays the chapter's first paragraph. Text before the first such heading is a chapter
  of its own. A document without headings is one chapter. A DOCX heading is known by its style's built-in name or
  outline level, not by its style ID.
- `Reading.DocxParagraphs` — Every DOCX body paragraph with text is a paragraph; its text runs are joined, tabs and
  line breaks become spaces. Table cells are read in document order. Deleted tracked changes are left out, inserted
  ones kept. Word's own table of contents is left out. Headers, footers and comments are not read; footnotes follow
  `Reading.Footnotes`.
- `Reading.SourceTitle` — The book's title is the title in the source metadata (EPUB `dc:title`, PDF document title,
  DOCX `dc:title`, Markdown front matter `title`). A plain text source, and a Markdown source without a front matter
  title, has the file name as its title. *(rest unchanged)*
- `Reading.SourceAuthors` — The source's authors: EPUB `dc:creator` entries, the PDF author, DOCX `dc:creator`, the
  Markdown front matter `author` (one name or a list). A plain text source names none.
- `Reading.Footnotes` — A footnote or endnote reference in an EPUB, DOCX or Markdown source becomes the mark `[^n]` in its
  paragraph, numbered from 1 through the book in reading order. The note's text becomes one paragraph `[^n] text` at
  the end of the chapter that refers to it; a note of several paragraphs is joined by spaces, and its back link is
  dropped. A chapter left empty by moving its notes away is dropped.
- `Reading.Toc` — The source's table of contents: EPUB `nav`, else `toc.ncx`; every DOCX and Markdown heading; PDF
  bookmarks. Each entry has a label, a level and a target paragraph. A link into a file targets the paragraph holding
  that id (an id around several paragraphs: the first; an id between paragraphs: the next), a link to a file its
  first paragraph. An entry whose target is not in the book is dropped, its children
  kept one level up. A plain text source has none.
- `Translation.FootnoteMarks` — A translated chunk should hold the same footnote marks as its source, each as many
  times; the order may change. A missing, extra or doubled mark gives a warning.
- `Output.Footnotes` — The EPUB output renders a `[^n]` mark as a link to its note and a `[^n] text` paragraph at a
  chapter's end as that note, with a link back. A mark without a note, or a note without a mark, stays plain text.
  The Markdown output writes notes as `[^n]: text`.
- `Output.Toc` — The EPUB table of contents follows the source's, nested by level. A label equal to its target
  paragraph's source text (whitespace ignored) is that paragraph's translation; any other label is its translation
  from the label chunk. Without a source table of contents, every chapter gets one entry, as before.
- `Chunking.TocLabels` — The table of contents labels that differ from their target paragraph (footnote marks
  ignored; a label cut with an ellipsis matches the paragraph it begins) form an extra chapter after the last one, one label per paragraph, chunked like any chapter. When every label matches, there is no extra
  chapter. The extra chapter is never written into the body.
- `Projects.Storage` — *(changed parts)* …only `.epub`, `.pdf`, `.docx`, `.md`, `.txt` or an `.xml` string table…
  A `.md` or `.txt` file that is not UTF-8 text (or UTF-16 with its byte order mark) is refused.
- `Run.SettingsDrift` — *(added)* A book's chunk layout is part of the run's settings; a run file written before
  books had one counts as unchanged.

## 6. Diagrams

Reading: every format ends in the same `Book`; notes and TOC are resolved before chunking.

```plantuml
@startuml
skinparam componentStyle rectangle
package "BookReader.Read (by extension)" {
  [EpubReader] --> [XhtmlBlocks]
  [DocxReader] --> [HeadingChapters]
  [MarkdownReader] --> [HeadingChapters]
  [MarkdownReader] --> [FrontMatter]
  [MarkdownReader] --> [StrictText]
  [PlainTextReader] --> [StrictText]
  [PDF (in BookReader)] as Pdf
}
[EpubReader] --> [NoteCollector]
[HeadingChapters] --> [NoteCollector]
[NoteCollector] --> [Book]
[PlainTextReader] --> [Book]
Pdf --> [Book]
note right of [Book] : Title, Authors,\nChapters (with [^n] marks and notes),\nToc entries -> paragraphs
@enduml
```

Translation of one chunk: the footnote check sits next to the paragraph count check and only warns.

```plantuml
@startuml
start
:BookSource.Load: chunk the chapters;
if (some TOC label differs from its target?) then (yes)
  :add label chapter after the last chapter;
endif
:translate chunk on the normal path;
:ParagraphCountCheck;
:FootnoteMarkCheck;
if (any finding?) then (yes)
  :store chunk with warning\n(joined by "; ");
else (no)
  :store chunk;
endif
stop
@enduml
```

Output: the label chapter feeds the TOC only; the writers turn the mark convention into links.

```plantuml
@startuml
participant OutputBuilder
participant OutputToc
participant EpubWriter
participant MarkdownWriter
OutputBuilder -> OutputBuilder : EnsureSameLayout, body chapters\n(label chapter left out)
OutputBuilder -> OutputToc : Resolve(source, store)
OutputToc --> OutputBuilder : TocEntry list in output positions\n(translated label, level, target)
OutputBuilder -> EpubWriter : Write(chapters, toc)
note right of EpubWriter : [^n] -> noteref link\n"[^n] text" -> footnote aside\nnested nav, p ids
OutputBuilder -> MarkdownWriter : ToMarkdown(chapters)
note right of MarkdownWriter : "[^n] text" -> "[^n]: text"
@enduml
```
