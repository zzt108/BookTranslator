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

- [x] **1. Plain text.** `Books/StrictText.cs`, `Books/PlainTextReader.cs`, `.txt` in `BookReader.Read` (§3.2).
  `TextArg` converts the `\n` and `\r` escapes in a quoted cell. `Reading.feature`: `Reading.PlainTextParagraphs`,
  `Reading.SourceTitle` (`Hiob.txt`, description changed), `Reading.SourceAuthors` (TXT).
  **Verification:** the six paragraph rows pass; invalid UTF-8 and a UTF-32 BOM throw `InvalidDataException` with the
  §3.2 message (checked through `Projects.Storage` in task 13); the existing escape-free cells are unchanged; overview
  regenerated.

  Done: 730 tests green with `-c Release` (the app was running). `TextArg` is unchanged: the existing `LinesArg`
  already converts the escapes, so the new step `a source TXT holding {}` takes it (new: no step writes a text
  source). `the book authors are {}` is new too; `the paragraphs are {}` now also serves a read book.

- [x] **2. Markdown paragraphs and front matter.** `Markdig` package reference, `Books/FrontMatter.cs`,
  `Books/MarkdownReader.cs` (one chapter for now, no footnotes), `.md` in `BookReader.Read`. Rules
  `Reading.MarkdownParagraphs`, `Reading.SourceTitle` (MD rows), `Reading.SourceAuthors` (MD rows).
  **Verification:** every paragraph row passes; `title:` and the three `author:` forms pass; `# Chapter 1` without
  front matter gives title `book`; overview regenerated.

  Done: new step `a source Markdown holding {}` (no step writes a Markdown source). Added rows: code span and
  entity, HTML block, thematic break, front matter. Note for Phase 4: a file that starts with a thematic break and
  has a second `---` later is read as front matter, as §3.2 says.

- [x] **3. Headings: chapters and TOC model.** `Books/TocEntry.cs`, `Book.Toc`, `Books/HeadingChapters.cs`; Markdown
  uses it (top-level blocks only). Rules `Reading.HeadingChapters` (Markdown rows) and `Reading.Toc` (MD row, TXT
  none), with a TOC table step.
  **Verification:** the Markdown and setext rows pass; empty blocks do not shift TOC indices; every existing
  `new Book(...)` call still compiles; overview regenerated.

  Done: 761 tests green. New steps `the table of contents is:` and `the table of contents is empty` (no step reads a
  TOC). `Books/SourceBlock.cs` is the shared block type of the readers (not in §2).

- [x] **4. DOCX.** `Books/DocxReader.cs` (styles, body, text boxes, Word's TOC left out, `core.xml`), `.docx` in
  `BookReader.Read`; a DOCX zip fixture builder. Rules `Reading.DocxParagraphs`, `Reading.HeadingChapters` (`Cmsor1`,
  `outlineLvl`), `Reading.SourceTitle` and `Reading.SourceAuthors` (DOCX rows).
  **Verification:** every DOCX row passes, the text box text once; a `Title` style starts no chapter; overview
  regenerated.

  Done: new steps in `Steps/DocxSteps.cs` (`a source DOCX with the body {}`, `a DOCX style {} named {}`, `a DOCX
  style {} with outline level {}`, `a source DOCX titled {} by the author {}`): no step writes a DOCX. The body is
  given as WordprocessingML, the only way to state runs, tracked changes and text boxes exactly.

## Footnotes

- [x] **5. Marks and notes for DOCX and Markdown.** `Books/FootnoteMarks.cs` (`Find`, `NoteNumber`),
  `Books/NoteCollector.cs`; `DocxReader` reads `footnotes.xml` / `endnotes.xml`, `MarkdownReader` enables
  `UseFootnotes`. Rule `Reading.Footnotes` (DOCX and MD rows).
  **Verification:** rows pass: numbering through the book, separator notes ignored, multi-paragraph note joined, a
  note referenced twice written twice, an unreferenced DOCX note dropped; TOC targets are computed after the notes
  moved; overview regenerated.

  Done: new steps `the DOCX footnotes {}` and `the DOCX endnotes {}` (no step writes the note parts).
  `FootnoteMarks` also has `Mark` and `Remove`, used by the collector, the label comparison and the output.

- [x] **6. EPUB reading through XHTML blocks.** `Books/EpubReader.cs` (moved out of `BookReader`),
  `Books/XhtmlBlocks.cs` (text, ids, named entities, fallback to `HtmlToParagraphs`). No notes, no TOC yet.
  `ReadingSteps`: the `Reading.EpubParagraphs` examples also run through `XhtmlBlocks.Parse`; one scenario keeps the
  fallback.
  **Verification:** every existing `Reading.EpubParagraphs` example gives the same paragraphs on both paths; a page with
  `&nbsp;` is parsed, not fallen back; all existing tests green; overview regenerated.

  Done: the paragraph step now checks both readings; new step `the non-XML page {} is split into
  paragraphs` for the fallback.

- [x] **7. EPUB footnotes.** Note references and note bodies in `XhtmlBlocks` / `EpubReader`, through
  `NoteCollector`; an EPUB-with-notes fixture. Rule `Reading.Footnotes` (EPUB rows).
  **Verification:** rows pass: noteref + aside, `sup` link to a Notes file with and without a heading, `&nbsp;` page,
  unreferenced note stays in place, back link dropped; overview regenerated.

  Done: new step `an EPUB source with the pages:` (`Steps/EpubSteps.cs`): the existing manifest step wraps every file
  in one `<p>` and cannot hold notes.

## Table of contents from EPUB and PDF

- [x] **8. EPUB TOC.** `nav.xhtml`, else `toc.ncx`; hrefs and ids to paragraph targets (§3.2); nav fixtures. Rule
  `Reading.Toc` (EPUB rows).
  **Verification:** rows pass: hierarchy, id on a paragraph / inner span / wrapping section / empty anchor, NCX
  fallback, dropped entry with its child moved up, entry on a moved note dropped; overview regenerated.

  Done: new steps `the EPUB nav list {}` and `the EPUB NCX map {}`.

- [x] **9. PDF bookmarks.** `TryGetBookmarks` in the PDF branch; fixture with `PdfDocumentBuilder.Bookmarks`. Rule
  `Reading.Toc` (PDF rows).
  **Verification:** page 5 with 1 page per chapter → chapter 5, paragraph 1; a bookmark on a page without text → the
  next paragraph; overview regenerated. If the builder cannot produce the fixture, stop and report.

  Done: `PdfDocumentBuilder` writes bookmarks fine. New steps `a source PDF with the pages:`, `the PDF bookmarks:`
  and `the source book is read with {int} page(s) per chapter`.

## Translation and output

- [x] **10. Footnote mark check.** `Translation/FootnoteMarkCheck.cs`; `TranslateAsync` and `CheckEdit` join both
  warnings with `"; "`. `Translation.feature`: `Translation.FootnoteMarks`.
  **Verification:** the six rows pass with the exact warning texts; no retry happens; overview regenerated.

  Done: new step `the footnote marks of {} are compared with {}` (the existing one takes paragraph counts only). A
  mark found three times or more reads `[^n] 3 times`.

- [x] **11. Label chapter and book layout.** `ChunkedBook.cs`: per-chunk source paragraph indices, label chapter,
  `LayoutHash`, `EnsureSameLayout` in `CheckEdit` and `OutputBuilder.Write`; `OutputBuilder` leaves the label chapter
  out of the body; `TranslationSource.cs`, `RunFingerprint.cs`, `RunRestore.cs` (§3.5); `DriftSteps` writes run files
  with a given layout. Rules `Chunking.TocLabels` and `Run.SettingsDrift`.
  **Verification:** every row of both rules passes: no extra chapter for equal, cut and footnoted labels; an old run
  file reports no drift and no restore message; a missing source file gives no error; existing chunk counts of the
  `EpubWriter` fixtures are unchanged; overview regenerated.

  Done: `Chunker.cs` changed too (not in §2): a chunk now says which source paragraph each of its paragraphs came
  from. `LayoutHashOf` itself skips the book when the run has no layout, so `JobService` needed no change. The
  `reset the run` message changed in two `StringTable` scenarios and in the restore scenario. New steps `the run was
  started with another source layout`, `saving an edit of chunk {int} is refused with {}`, `the book is cut into
  chunks`, `the label chunks are {}`.

- [x] **12. Output TOC and footnotes.** `Translation/OutputToc.cs`, `EpubWriter` (nested nav, paragraph ids, noteref
  links, footnote asides, optional `toc` parameter), `MarkdownWriter` (`[^n]: text`). `Output.feature`: `Output.Toc`,
  `Output.Footnotes`, changed `Output.Epub`.
  **Verification:** every row of the three rules passes, split and untranslated chunks included; the written chapter
  pages parse as XML with unique ids; existing `Output.Epub` scenarios unchanged and green; overview regenerated.

  Done: new steps `chunk {int} part {int} was translated as {}`, `a chapter with the paragraphs {}`, `the Markdown is
  rendered`, `the Markdown contains {}`, `chapter {int} is XML with unique ids`, `the EPUB table of contents is:`.
  For Phase 4: when a chunk's paragraph count differs, a label equal to its target takes the text of the chunk's
  first paragraph (as §3.4 says), which can be a long body paragraph.

## Acceptance, UI and docs

- [x] **13. Accept the new formats.** `ProjectStore.cs` extension list and refusal message. `Projects.feature`:
  changed `Projects.Storage` (description and examples).
  **Verification:** every row passes, the encoding rows included; the refusals carry the exact §3.6 messages; overview
  regenerated.

  Done: new steps `the file {} is uploaded with the bytes {}` and `the book of the project {} reads {}`. The scenario
  "Another kind of file is refused" now uses `book.rtf`.

- [x] **14. UI and user guide.** `Projects.razor` `accept` lists (both places); `docs/user-guide.md`: the new formats,
  footnotes, TOC, and "finish or reset book runs started before this version". Check `ProjectService.cs` and
  `JobService.cs` as listed in §2.
  **Verification:** build green with no new warnings; both `accept` lists name `.docx`, `.md`, `.txt`; the guide has the
  paragraph.

  Done: `ProjectService.cs` and `JobService.cs` read, unchanged: the source Markdown writes notes as `[^n]: text`,
  chunk count and Review include the label chunks, the drift check reads a book only when its run has a layout.

- [x] **15. Manual check in the app (user).** *Skipped by the user, 2026-12-11.* Drop one DOCX with footnotes and headings, one `.md`, one `.txt` and one
  EPUB with notes; translate a small one; open the output EPUB: TOC nested and translated, footnote links work both
  ways.
  **Verification:** the user confirms; findings go to `review.md` (Phase 4).

## Review follow-ups (`review.md`, Phase 4)

Tasks 16–20 come from the accepted findings of `review.md`. Task 15 (manual check) is done last, after them: it
checks the final state. Task 16 changes the §3.4 wording of `spec.md`, which the user approves first (Phase 1 rule).

- [x] **16. TOC label fallback on a count mismatch (R1).** `spec.md` §3.4: apply the `diff` of R1. `OutputToc.cs`: on a
  paragraph count mismatch a label equal to its target takes the translated paragraph only when the target is the
  chunk's first paragraph, otherwise its source label; the link target stays the chunk's first paragraph. Rule
  `Output.Toc` (`Output.feature`), two new rows.
  **Verification:** mismatch with the target first in the chunk → translated label, link to the chunk's first
  paragraph; mismatch with the target later in the chunk → source label, same link; all existing `Output.Toc` rows
  green; overview regenerated.

  Done: `Place` got `IsTranslation`; no new step phrase. Rule wording of `Output.Toc` unchanged.

- [x] **17. DOCX inherited heading styles (R2).** `DocxReader.cs` (`Styles`): resolve the `w:basedOn` chain for the
  outline level and the `heading N` name, with a cycle guard; optionally read a direct `w:outlineLvl` in the
  paragraph's `w:pPr`. Rule `Reading.HeadingChapters`, DOCX rows: style `Chapter` based on `Heading1` (named
  `heading 1`) → new chapter; a `basedOn` cycle → no hang, no chapter.
  **Verification:** the new rows pass, existing rows (`Cmsor1`, `outlineLvl`, `Title`) unchanged; overview
  regenerated. Reuses the steps of task 4 (`a DOCX style {} named {}`, `... with outline level {}`); a step for
  `basedOn` is new and gets its reason in the done note.

  Done: 865 tests green. New step `a DOCX style {} based on {}` (no step writes `w:basedOn`). The direct paragraph
  `w:outlineLvl` is read too (one row; `9` means body text); the rule wording needed no change.

- [x] **18. Stricter Markdown front matter (R3).** `FrontMatter.cs`: a leading `---` block counts as front matter only
  when every non-blank line looks like YAML (`key:` at the line start, an indented line, a `- item` line, a `#`
  comment); otherwise the file is parsed whole. Rule `Reading.MarkdownParagraphs`, one row: `"---\nintro\n\ntext\n---\nmore"`
  → `"intro"`, `"text"`, `"more"`. (Optional: park in `plans-issues.md` instead, if the user prefers.)
  **Verification:** the new row passes; the existing front matter rows (`title:`, the three `author:` forms) stay
  green; overview regenerated.

  Done: 866 tests green. No new step phrase.

- [x] **19. Restore hint in the layout refusal (R4).** `EnsureSameLayout` message: "…; restore the previous settings
  or reset the run." (only point 1 of R4; points 2 and 3 are accepted as they are).
  **Verification:** the scenarios that check the substring "reset the run" stay green; no message change elsewhere;
  overview regenerated if a rule text changes.

  Done: 866 tests green; only `TranslationSource.EnsureSameLayout` carries the message (the restore message of
  `RunRestore` is another text and stays). No rule text changed.

- [x] **20. Refuse NUL characters in text (R6).** `StrictText.cs`: a text holding U+0000 is refused with the same
  "not UTF-8 text" message. Rule `Projects.Storage`, one row: bytes `41 00 42 00` → refused. (Optional: park in
  `plans-issues.md`.)
  **Verification:** the new row passes; the existing encoding rows (invalid UTF-8, UTF-32 BOM) unchanged; overview
  regenerated.

  Done: no new step phrase. The `Projects.Storage` description still says "not UTF-8 text", which covers it (rule
  wording is the user's, unchanged).

## Test review follow-ups (`test-quality.md`, Phase 5)

Tasks 21–22 come from the accepted findings Q1 and Q2 of `test-quality.md`. Q3 is parked and Q4, Q5 are accepted as
they are. Task 15 (manual check) is still done last.

- [x] **21. Rule wording catches up with the behaviour (Q1).** Apply the four `diff` proposals of `test-quality.md`
  §3 Q1 to the `Rule:` descriptions: `Output.Toc` (`Output.feature`), `Reading.HeadingChapters` and
  `Reading.MarkdownParagraphs` (`Reading.feature`), `Projects.Storage` (`Projects.feature`). The wording is the
  user's: the proposals are applied as written, and the user approves this task's text before it starts.
  **Verification:** only the four descriptions change, no scenario; the `Meta` scenarios stay green; overview
  regenerated (it quotes the descriptions).

  Done: the four texts applied as approved; 867 tests green; no step phrase.

- [x] **22. Three more examples (Q2).** `Translation.FootnoteMarks` (`Translation.feature`): a row for a mark found
  three times (`[^n] 3 times`) and a row with a missing and an extra mark at once (the exact `"; "`-joined warning).
  `Reading.PlainTextParagraphs` (`Reading.feature`): a row with a lone `\r` as the line ending. Rows only, existing
  steps. If a row shows a defect, stop and report instead of changing the code.
  **Verification:** the three rows pass with the exact warning texts; each row goes red when the matching production
  line is mutated (`FootnoteMarkCheck` wording, `StrictText` line ending conversion), checked by hand as in
  `test-quality.md` §2; overview regenerated.

  Done: 870 tests green. Rows: `[^1] 3 times`, `missing [^1], extra [^3]` (joined by `, `), `"a\rb\r\rc"` → `"a b", "c"`.
  Mutation checked: wording of `times`, the `, ` join and the `\r` conversion each turned exactly its row red; production
  reverted (`git status` clean for `src`). No step phrase.
