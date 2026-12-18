# Facts — PDF title

Fact pack for the design options (`bs-shortlist`). Measured 2026-12-18 with PyMuPDF (metadata, outline, font sizes)
and `pdftotext` on the sample PDFs, plus a metadata scan of a local e-book folder (83 files).

## Requirement

Backlog: "`SourceTitle.Resolve` should distrust a metadata title that is long or reads like a sentence, and fall back
to the first heading or the file name." The coordinator asked for the smallest design that fixes the measured case
without regressing the other books, language-independent (no misfire on Chinese titles or long real subtitles).

## How the title is resolved today

- `src/BookTranslator.Core/Books/SourceTitle.cs:8-17` — `Resolve(string? declared, string path)`: collapses
  whitespace (`:10`); an empty or placeholder title becomes the file name stem (`:12`); a catalogue string joined by
  ` -- ` keeps its first part (`:13`, `FirstPart` `:20-21`); a placeholder left after the cut gives the file name's
  first part (`:15`).
- `SourceTitle.IsPlaceholder` (`:24`, regex `:26-28`): whole title is `untitled`, `untitled document`, `untitled-N`,
  `unknown`, `no title`, `title` or `document`, case-insensitive.
- One function for every format. Callers:
  - PDF `src/BookTranslator.Core/Books/PdfBookReader.cs:32` — `doc.Information.Title` (PdfPig, the Info dictionary;
    XMP is not read).
  - EPUB `EpubReader.cs:28-29` — first `dc:title` in the OPF.
  - DOCX `DocxReader.cs:34,41` — `dc:title` in `docProps/core.xml`.
  - Markdown `MarkdownReader.cs:35` — front matter `title`.
  - Plain text `PlainTextReader.cs:10` — always the file name (`declared` is null).
- `src/BookTranslator.Core/Translation/TranslationRun.cs:189` uses `IsPlaceholder(source.Title)` to skip the title
  request.

## Where the book title goes afterwards

- **Not** the project name, slug or duplicate check: `ProjectStore.cs:137` makes the slug from the file name,
  `ProjectStore.cs:161` sets the project `Title` to the file name stem, `ProjectService.cs:111` (`IsTitleTaken`)
  compares project titles. A title change does not touch them.
- `ProjectService.cs:149,152` — heading of `source.md` and `SourceInfo.Title`, shown on the Source tab
  (`SourceTab.razor:146`, "**&lt;title&gt;**: N chapters ...").
- `TranslationRun.cs:183-194` — when the project has no translated title yet, the book title is sent to the model to
  translate; the answer is saved as `TranslatedTitle`. `TitleAnswer.cs:33` drops an answer longer than
  3 × the original (so a 125-character sentence allows a 375-character answer).
- `ChunkedBook.cs:173-174` — EPUB title = translated title, else the book title; output file stem
  `OutputName.Stem(code, translated, original = book title, fallback = file name)` (`OutputName.cs:40`):
  `<code> - <translated> (<original>)`, the bracket dropped when too long.
- `TranslationRun.cs:237-239` — `NoUsableTitle` note for a placeholder title ("Type it on the Source tab").

## Can the user fix a wrong title?

- The translated title is editable on the Source tab (`SourceTab.razor:17`, saved on leave/Enter); it drives the EPUB
  title and the main part of the output file name.
- The original (source) book title is **not** editable anywhere. A wrong one stays in `source.md`, on the Source tab
  and in the bracket of the output file name, and is what the model translates.
- A translated title already saved is never re-proposed (`TranslationRun.cs:186-187`); a fix does not change saved
  translated titles (same as the placeholder bug, `.doc/26-12-07 Placeholder title bug/`).

## Tests that touch it

- Rule `Reading.SourceTitle` (`tests/BookTranslator.Specs/Features/Reading.feature:1006-1080`): EPUB (12 rows), PDF
  (10 rows), DOCX, plain text and Markdown outlines. PDF rows build a one-page PDF with a metadata title
  (`tests/BookTranslator.Specs/Steps/SourceBookSteps.cs:39-54`, `PdfDocumentBuilder`); no bookmarks, one text line
  "Source 1." at 12 pt.
- Rule `Translation.Title` (`Translation.feature:284`), scenarios at `:353` (placeholder replaced by file name in the
  title request) and `:360` (no usable title → no request).
- Rules overview row: `.doc/rules-overview.md:142`.

## Measurements — sample PDFs

See the table in `001 issue.md`. Summary:

- Metadata title right in 7 of 8 books with a title; wrong only in b6 (Dream Yoga, Word 9.0 → Distiller 4.05).
- b6's wrong title: 125 characters, 21 words, two commas, no colon/dash/bracket, **no final period**. The first page
  is an image; page 2 has the real title at 16 pt (body 12 pt) and it is also the first outline entry.
- b2's right title: 140 characters, 22 words, has ": " and "(...)". Length alone cannot separate b2 from b6.
- Outline first entry is the title in 3 of 8 (b6, b4, b9); otherwise "Front Cover", "Contents" (b2, b5),
  "BuddhaNet Title Page", "Nissa Seeds COVER.jpg" (scan file name). Not a usable primary source.
- Largest text on the first pages is clean and right in about half: b1 letter-spaced, b5 split letters
  ("A ttention R evolution"), b4/b8/b9 have a 104.5 pt one-glyph decoration on page 1, b4/b8/b9 have garbled or
  private-use glyphs on later pages, b6 page 1 is an image. Not a usable primary source.

## Measurements — local e-book folder (83 files: 21 PDF, 53 EPUB, 9 DOCX)

- Titles of 35+ characters without a title separator (colon, spaced dash, bracket, ` -- `): 6, the longest
  56 characters ("Zhuangzi. Das Buch der daoistischen Weisheit. Gesamttext" — periods used as separators).
  None of 60+ characters. So "80+ characters and no separator" flags none of the 83, and flags b6 among the samples.
- Tool-made titles: 2 of 21 PDFs have "Microsoft Word - &lt;something&gt;" as title ("Microsoft Word - 261215 ...",
  "Microsoft Word - Joe Hill - A szív alakú doboz"); today they are used as they are.
- Commas and periods inside titles are common in real titles ("The turning point. Science, society, and ...",
  "More Than Allegory: On Religious Myth, Truth And Belief"): sentence punctuation alone is not a signal.
- No title equal to the author, no file-name-with-extension title, seen.

## False-positive risks (a right title judged wrong)

- A long title without any separator: none measured; plausible for sentence-case titles in some languages.
- Chinese/Japanese: no spaces, so word counts do not work; characters must be counted. 80 CJK characters is very
  long for a title; full-width colon `：` and brackets `（` `【` `《` must count as separators.
- What a false positive costs: the file name becomes the title (the same as a placeholder today). For a Calibre or
  Anna's Archive file name that is usually the title (the ` -- ` cut removes the rest); for a hash name
  (`70144510203e07be5c761643d4941d1bc640867e39.pdf` exists in the folder) it is useless, and the model translates it.
