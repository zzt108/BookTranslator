# Input formats, footnotes and table of contents — tasks

Spec: `spec.md` (approved 2026-12-11, spec review F1–F23 worked in; rule texts and examples in §5).
Branch: `feature/input-formats`.

Every task ends with a green `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` (add
`-c Release` while the app is running: it holds the Debug DLLs). A task that changes a rule or its scenarios also
regenerates the overview:
`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.
A new step phrase gets its reason in the task's done note.

`.version/pr-<N>` is created right after the draft PR is opened and goes in with the commit of task 1.

The test project references only Core, so the App change (task 14) has no automated test and is checked by hand
(task 15).

A rule whose examples span several formats gets its rows task by task: the `Rule:` block is created by the first
task that has a row for it, and later tasks add their rows. The `.docx`, `.md` and `.txt` readers are reachable
through `BookReader.Read` from their own task; the drop accepts them only from task 13.

## Readers: paragraphs, titles, authors

- [ ] **1. Plain text.** `Books/StrictText.cs`, `Books/PlainTextReader.cs`, `.txt` in `BookReader.Read` (§3.2).
  `TextArg` converts the `\n` and `\r` escapes in a quoted cell. `Reading.feature`: `Reading.PlainTextParagraphs`,
  `Reading.SourceTitle` (`Hiob.txt`, description changed), `Reading.SourceAuthors` (TXT).
  **Verification:** the six paragraph rows pass; invalid UTF-8 and a UTF-32 BOM throw `InvalidDataException` with the
  §3.2 message (checked through `Projects.Storage` in task 13); the existing escape-free cells are unchanged; overview
  regenerated.

- [ ] **2. Markdown paragraphs and front matter.** `Markdig` package reference, `Books/FrontMatter.cs`,
  `Books/MarkdownReader.cs` (one chapter for now, no footnotes), `.md` in `BookReader.Read`. Rules
  `Reading.MarkdownParagraphs`, `Reading.SourceTitle` (MD rows), `Reading.SourceAuthors` (MD rows).
  **Verification:** every paragraph row passes; `title:` and the three `author:` forms pass; `# Chapter 1` without
  front matter gives title `book`; overview regenerated.

- [ ] **3. Headings: chapters and TOC model.** `Books/TocEntry.cs`, `Book.Toc`, `Books/HeadingChapters.cs`; Markdown
  uses it (top-level blocks only). Rules `Reading.HeadingChapters` (Markdown rows) and `Reading.Toc` (MD row, TXT
  none), with a TOC table step.
  **Verification:** the Markdown and setext rows pass; empty blocks do not shift TOC indices; every existing
  `new Book(...)` call still compiles; overview regenerated.

- [ ] **4. DOCX.** `Books/DocxReader.cs` (styles, body, text boxes, Word's TOC left out, `core.xml`), `.docx` in
  `BookReader.Read`; a DOCX zip fixture builder. Rules `Reading.DocxParagraphs`, `Reading.HeadingChapters` (`Cmsor1`,
  `outlineLvl`), `Reading.SourceTitle` and `Reading.SourceAuthors` (DOCX rows).
  **Verification:** every DOCX row passes, the text box text once; a `Title` style starts no chapter; overview
  regenerated.

## Footnotes

- [ ] **5. Marks and notes for DOCX and Markdown.** `Books/FootnoteMarks.cs` (`Find`, `NoteNumber`),
  `Books/NoteCollector.cs`; `DocxReader` reads `footnotes.xml` / `endnotes.xml`, `MarkdownReader` enables
  `UseFootnotes`. Rule `Reading.Footnotes` (DOCX and MD rows).
  **Verification:** rows pass: numbering through the book, separator notes ignored, multi-paragraph note joined, a
  note referenced twice written twice, an unreferenced DOCX note dropped; TOC targets are computed after the notes
  moved; overview regenerated.

- [ ] **6. EPUB reading through XHTML blocks.** `Books/EpubReader.cs` (moved out of `BookReader`),
  `Books/XhtmlBlocks.cs` (text, ids, named entities, fallback to `HtmlToParagraphs`). No notes, no TOC yet.
  `ReadingSteps`: the `Reading.EpubParagraphs` examples also run through `XhtmlBlocks.Parse`; one scenario keeps the
  fallback.
  **Verification:** every existing `Reading.EpubParagraphs` example gives the same paragraphs on both paths; a page with
  `&nbsp;` is parsed, not fallen back; all existing tests green; overview regenerated.

- [ ] **7. EPUB footnotes.** Note references and note bodies in `XhtmlBlocks` / `EpubReader`, through
  `NoteCollector`; an EPUB-with-notes fixture. Rule `Reading.Footnotes` (EPUB rows).
  **Verification:** rows pass: noteref + aside, `sup` link to a Notes file with and without a heading, `&nbsp;` page,
  unreferenced note stays in place, back link dropped; overview regenerated.

## Table of contents from EPUB and PDF

- [ ] **8. EPUB TOC.** `nav.xhtml`, else `toc.ncx`; hrefs and ids to paragraph targets (§3.2); nav fixtures. Rule
  `Reading.Toc` (EPUB rows).
  **Verification:** rows pass: hierarchy, id on a paragraph / inner span / wrapping section / empty anchor, NCX
  fallback, dropped entry with its child moved up, entry on a moved note dropped; overview regenerated.

- [ ] **9. PDF bookmarks.** `TryGetBookmarks` in the PDF branch; fixture with `PdfDocumentBuilder.Bookmarks`. Rule
  `Reading.Toc` (PDF rows).
  **Verification:** page 5 with 1 page per chapter → chapter 5, paragraph 1; a bookmark on a page without text → the
  next paragraph; overview regenerated. If the builder cannot produce the fixture, stop and report.

## Translation and output

- [ ] **10. Footnote mark check.** `Translation/FootnoteMarkCheck.cs`; `TranslateAsync` and `CheckEdit` join both
  warnings with `"; "`. `Translation.feature`: `Translation.FootnoteMarks`.
  **Verification:** the six rows pass with the exact warning texts; no retry happens; overview regenerated.

- [ ] **11. Label chapter and book layout.** `ChunkedBook.cs`: per-chunk source paragraph indices, label chapter,
  `LayoutHash`, `EnsureSameLayout` in `CheckEdit` and `OutputBuilder.Write`; `OutputBuilder` leaves the label chapter
  out of the body; `TranslationSource.cs`, `RunFingerprint.cs`, `RunRestore.cs` (§3.5); `DriftSteps` writes run files
  with a given layout. Rules `Chunking.TocLabels` and `Run.SettingsDrift`.
  **Verification:** every row of both rules passes: no extra chapter for equal, cut and footnoted labels; an old run
  file reports no drift and no restore message; a missing source file gives no error; existing chunk counts of the
  `EpubWriter` fixtures are unchanged; overview regenerated.

- [ ] **12. Output TOC and footnotes.** `Translation/OutputToc.cs`, `EpubWriter` (nested nav, paragraph ids, noteref
  links, footnote asides, optional `toc` parameter), `MarkdownWriter` (`[^n]: text`). `Output.feature`: `Output.Toc`,
  `Output.Footnotes`, changed `Output.Epub`.
  **Verification:** every row of the three rules passes, split and untranslated chunks included; the written chapter
  pages parse as XML with unique ids; existing `Output.Epub` scenarios unchanged and green; overview regenerated.

## Acceptance, UI and docs

- [ ] **13. Accept the new formats.** `ProjectStore.cs` extension list and refusal message. `Projects.feature`:
  changed `Projects.Storage` (description and examples).
  **Verification:** every row passes, the encoding rows included; the refusals carry the exact §3.6 messages; overview
  regenerated.

- [ ] **14. UI and user guide.** `Projects.razor` `accept` lists (both places); `docs/user-guide.md`: the new formats,
  footnotes, TOC, and "finish or reset book runs started before this version". Check `ProjectService.cs` and
  `JobService.cs` as listed in §2.
  **Verification:** build green with no new warnings; both `accept` lists name `.docx`, `.md`, `.txt`; the guide has the
  paragraph.

- [ ] **15. Manual check in the app (user).** Drop one DOCX with footnotes and headings, one `.md`, one `.txt` and one
  EPUB with notes; translate a small one; open the output EPUB: TOC nested and translated, footnote links work both
  ways.
  **Verification:** the user confirms; findings go to `review.md` (Phase 4).
