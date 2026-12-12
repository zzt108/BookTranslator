# Facts — PDF reading

Fact pack for the design options (`bs-shortlist`). Critics read this file, not the repo.

## Requirements

- From `001 issue.md`: a paragraph (and a sentence) that runs over a PDF page end must stay one paragraph. In the
  "Holotropic Mind" run 34 of 121 chunk boundaries cut inside a sentence (26 inside a chapter, 8 at a chapter
  boundary); at least 8 read visibly wrong in the Hungarian output (words said twice, new capital mid-sentence).
- Same package, if the user agrees: Chinese PDF paragraphs (today only empty lines separate them), headings merged into
  the running text, the `OceanofPDF.com` watermark in the output, a table of contents for a PDF without useful
  bookmarks.
- The chunk layout of existing PDF projects changes. How to treat them is a Phase 1 decision.

## Analysis evidence (`.doc/26-12-12 Holotropic run analysis/analysis.md`)

- 167 of 779 source paragraphs end without closing punctuation, 146 start with a lower-case letter (headings and lists
  included, so not all are page breaks).
- Output: 721 paragraphs for 779 source paragraphs; the model merges the fragments, and each merge raises a
  `Paragraph count` warning (80 of 120 chunks).
- Headings merge into the following text (`Egy új szakasz kezdődik Bármilyen …`). The book has one bookmark ("Start").

## Code today

`src/BookTranslator.Core/Books/BookReader.cs` (PdfPig 0.1.16, `ContentOrderTextExtractor`):

- `ReadPdf` (47–74): per page `current.AddRange(PdfTextToParagraphs(ContentOrderTextExtractor.GetText(page)))` (61).
  Every `pagesPerChapter` pages (project setting `PdfPagesPerChapter`) the paragraphs so far become a `Chapter` (62–67).
  `pageStarts` records each page's first paragraph index, used to place bookmarks (`AddBookmarks`, 80–93).
- `PdfTextToParagraphs(string pageText)` (102–143), public, tested directly:
  - drops lines that are a bare 1–4 digit number (page numbers);
  - "full line" = 80th percentile of the page's line lengths;
  - a paragraph ends before a line when: the previous line ends with `[.!?…:”"’]`, the previous line is shorter than
    75 % of the full line, and the line starts with `[\p{Lu}"“‘'\-–—]`; an empty line always ends a paragraph;
  - de-hyphenation: `trans-` + lower-case `lation` → `translation`; else lines are joined with a space.
  - Chinese: no upper case, no `。！？` in the sentence-end set → only empty lines split.
- Rule `Reading.PdfParagraphs` (`tests/BookTranslator.Specs/Features/Reading.feature:56`): 4 scenarios on one page
  (page number dropped, hyphen joined, short sentence-end line ends paragraph, full-width one does not). Nothing on
  page ends, headings or Chinese.

Chunking (`src/BookTranslator.Core/Translation/ChunkedBook.cs`, `BookSource.Load` 44–65): `Chunker.Split` per chapter,
by `project.ChunkWords`; chunk id = `<chapter>_<index>` (e.g. `0002_0003`). Stored translations live in
`chunks\<id>.md` and are mapped back to source chunks only by id, i.e. by cutting the source again.

## Drift protection today

- `RunFingerprint` (`src/BookTranslator.Core/Translation/RunFingerprint.cs`) has `PdfPagesPerChapter` and
  `SourceLayout` (hash of the chunk layout, `ChunkedBook.cs:25`). `Diff` reports `SourceLayout` only when **both** the
  stored and the current value are non-null (37–39): "a run written before books recorded a layout has none; that is
  no change" (rule `Run.SettingsDrift`).
- `TranslationSources.EnsureSameLayout` (`TranslationSource.cs:79–84`) refuses touching stored chunks when the layout
  hash differs; `LayoutHashOf` (114–121) reads a book only when the run recorded a layout.
- Reset (`RunManifest.Reset`) moves `chunks\` and `run.json` into `archive\<timestamp>\`; nothing is deleted.
- "Restore previous settings" (`RunRestore.cs`) brings back profile/glossary/settings; it cannot bring back an old
  reader algorithm.

## Existing projects on this machine (`%USERPROFILE%\OneDrive\Documents\BookTranslator`, 2026-12-12)

- PDF projects: `the-holotropic-mind-…` and `holotropic-task7-copy` (both have a `run.json` with
  `"sourceLayout": null` — the run started 2026-12-07, before layouts were recorded), `afg-relseombevillingafaktivitet`,
  `antwort-auf-hiob-…`, `eboks-1`, `hidden-i-ching-…` (Chinese), two GUID-named ones.
- Consequence: for a `null`-layout run a changed reader is **not** detected; stored chunk `0002_0003` would be shown and
  written next to a different source chunk, silently.

## Decisions already made (user, 2026-12-12)

- Scope B: page end + Chinese sentence ends/paragraphs + headings split from the running text + `OceanofPDF.com`
  watermark removed. A table of contents from headings / the printed contents page is **not** in scope.
- Old projects, option B: the run fingerprint gets a PDF reader version; a PDF run without one counts as version 1.
  A different version is reported as drift by the existing drift machinery (refused until "Re-run from scratch",
  which archives the old chunks). The old algorithm is not kept.
- Example Mapping: yes.

## Constraints

- `BookTranslator.Core` has no Windows/UI dependency; PdfPig is already referenced.
- Tests: Reqnroll scenarios under `Rule:` blocks; `PdfTextToParagraphs` takes plain text lines today (the step
  "a PDF page with the lines" feeds it). A geometry-based reader would need a different test seam (generated PDFs or
  a line/word model).
- EPUB, DOCX, Markdown, text readers are not affected and must not change.
- `TextRules.For(project.From)` already exists per source language (word counting for Chinese).
