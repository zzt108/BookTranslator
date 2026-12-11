# Input formats: Word, Markdown and plain text source files

Source: backlog entry "Word, Markdown and plain text source files (2026-12-06)" in `.doc/plans-issues.md`.

Request: accept `.docx`, `.md` and `.txt` files as the source book, next to EPUB and PDF.

Current state: `FileProjectStore` accepts `.epub`, `.pdf` and `.xml` (string tables); `BookReader` reads the EPUB
spine and PDF pages (PDF chapters are groups of pages).

Open questions (from the backlog):
- Chapters: from headings (`.docx` heading styles, `#` in Markdown)? A plain text file has none: one chapter, page
  groups like PDF, or blank-line / "Chapter N" detection?
- Paragraphs: blank line in `.md` / `.txt`, or every line break?
- Title and author: `.docx` core properties, Markdown front matter or first heading, the file name otherwise.
- Library for `.docx` (for example `DocumentFormat.OpenXml`); text encoding of `.txt` (UTF-8 only, or detect?).
- Overlaps with "Modest formatting in the output": keep bold / italic from `.docx` and `.md`?

## Decisions

(recorded during Phase 1)

1. **Scope and DOCX reading (2026-12-11):** all three formats in this feature. `.docx` is read with the BCL only
   (`ZipFile` + `XDocument`), like EPUB; no `DocumentFormat.OpenXml`. Headings are found by the style's built-in name
   in `word/styles.xml` (`heading 1`), or its outline level, never by the style ID (localized: `Cmsor1` in Hungarian
   Word).
2. **Chapters and paragraphs (2026-12-11):**
   - DOCX and Markdown: the top-most heading level used in the document starts a new chapter; the heading text stays
     the chapter's first paragraph. Text before the first heading is a chapter of its own. No headings: one chapter.
   - TXT paragraphs: a blank line separates paragraphs; line breaks inside a paragraph are joined with a space. A file
     with no blank line at all: every line is a paragraph.
   - TXT chapters: the whole file is one chapter. "Every N paragraphs" may come later; "Chapter N" line detection is
     parked (language-dependent).
3. **Title and author (2026-12-11):**
   - DOCX: `dc:title` and `dc:creator` from `docProps/core.xml`, through the existing `SourceTitle.Resolve` and
     `SourceAuthors.Usable`. Accepted risk: Word often writes the account name as creator; the Source tab edits it.
   - Markdown: YAML front matter only (`title`, `author`); the block itself is not translated. The first heading is
     never taken as the title.
   - TXT: the file name is the title; no authors.
4. **Markdown parsing (2026-12-11):** with the Markdig NuGet package (MIT, CommonMark), not regexes. Inline marks,
   links, list markers and quote markers are dropped, their text kept; images, code blocks and thematic breaks are
   left out.
5. **Text encoding (2026-12-11):** `.txt` and `.md` are strict UTF-8 (with or without BOM; UTF-16 by its BOM). Invalid
   bytes refuse the file at the drop with a clear message; no guessing of an ANSI code page.
6. **Footnotes (2026-12-11):** must have, for DOCX and EPUB, in this feature. Level 2 ("clickable"): a reference
   becomes a `[^n]` mark in the paragraph, the note a paragraph `[^n] text` at the end of its chapter; the mark count
   of a chunk is checked after translation (retry on mismatch); the EPUB writer renders links and notes
   (`epub:type="noteref"` / `"footnote"`), the Markdown output `[^n]`. No new data model for notes.
   Risk to handle in the spec: changed EPUB reading shifts the chunks of a half-translated project; books get a
   `LayoutHash`, and a run file without one must not count as drift.
7. **Table of contents (2026-12-11):** in this feature too (user: "TOC most!"), not a separate one.
8. **TOC sources (2026-12-11):** EPUB `nav.xhtml`, else `toc.ncx`, with its hierarchy (a link inside a file targets
   the paragraph that holds the id); DOCX and Markdown every heading level; PDF bookmarks (PdfPig `TryGetBookmarks`),
   targeting the first paragraph of the page; TXT none.
9. **TOC labels (2026-12-11):** a label equal to its target paragraph's source text (whitespace ignored) takes that
   paragraph's translation. The other labels go into one extra label chunk after the last body chunk, one label per
   paragraph, translated on the normal book path and checked by the paragraph count; it is never written into the body.
10. **Chapters and TOC are separate (2026-12-11):** a chapter stays the chunking unit and one output file; the TOC is a
    hierarchical list that targets paragraphs (the writer gives them an `id`). No source TOC: today's chapter list.
    Headings as `<h1>`–`<h6>` stay with the "Modest formatting" backlog item.
11. **Additions found while writing the spec (2026-12-11):** (1) Markdown footnotes follow the same `[^n]` convention
    (Markdig `UseFootnotes`; without it a `[^a]: …` definition is dropped as a link definition); (2) Word's own table
    of contents in a DOCX body (`toc N` styles, TOC `w:sdt`) is left out; (3) `Chunking.TocLabels`: the differing
    labels form an extra chapter, chunked like any chapter; (4) `Reading.DocxParagraphs`: footnotes follow
    `Reading.Footnotes`.
12. **Spec review (2026-12-11):** all findings of `spec-review.md` accepted as recommended. Footnote marks give a
    warning only, no retry (like the paragraph count; this replaces "retry on mismatch" in decision 6); a literal
    `[^n]` in the source is not escaped. A note referenced twice gets one number per reference. Text-box paragraphs in
    a DOCX are blocks of their own, read once. A reference at the start of a paragraph is a known limit. The
    half-translated-project risk is told to the user in `docs/user-guide.md`.
