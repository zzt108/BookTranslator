# Plans and issues

Backlog of ideas and issues.

## Issues

### `TranslationRun.NeedsModel` reads and chunks the book a second time (2026-12-06)

Performance only, parked: the book is read once to decide whether the engine is needed and again by the run.

### Junk title and `Unknown Author` copied from the source metadata (2026-12-06)

Title part done by "Placeholder title bug" (`.doc/26-12-07 Placeholder title bug/`): placeholder titles give the file
name and a ` -- ` catalogue string keeps its first part. The author part stays open.

Cause 2 of "Output EPUB cannot be opened in Calibre…" (cause 1, the path length, is done: see "Done" below). Found
with the "Antwort auf Hiob" project.

The source EPUB's `dc:title` is a long catalogue string (title, author, edition, year, publisher and a file hash,
joined by ` -- `), the model translated all of it into `translatedTitle`, and the source's only `dc:creator` is `Unknown Author`, copied
to the output. The writer is correct (checked `content.opf`); the input is junk.

Open: a "clean title" step (the user edits the translated title by hand today), skipping `Unknown Author`-like
placeholders, or nothing. Probably best solved together with the idea "Edited title and author written into the
finished output" (a project author field).

### App logs split between two folders, depending on who started the app (2026-12-07)

Found with "Placeholder title bug". The user saw only one day of logs, but `LogCleanup` keeps 14 days. The Claude
desktop app is an MSIX package: a BookTranslator started from inside it (its terminal or a session) has its
`%LOCALAPPDATA%` writes redirected to `%LOCALAPPDATA%\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Local\BookTranslator\logs`;
one started from Explorer or Visual Studio writes to `%LOCALAPPDATA%\BookTranslator\logs`. Each folder holds only the
days of its own starts (for example the instance started at 09:56 on 2026-12-07 does not appear in the log the
packaged view shows). The packaged copy holds a `settings.json` of its own too; `models\` and `engine\` are not
copied (seen on 2026-12-07).

Open: show the real log folder in the app (Setup page), a log root outside `%LOCALAPPDATA%`, or only a note for
development. A configurable retention was asked for (minimum 2 days); 14 days is the current fixed value.

### A project created from an empty file (2026-12-07)

Found with "Placeholder title bug": a deleted "Holotropic Mind" project in the Recycle Bin has
`"sourceSha256": "e3b0c442…b855"`, the SHA-256 of zero bytes. An upload (drag and drop?) produced an empty source
file and still became a project. Expected: an empty or unreadable book is refused before a project is made.

### A typed but unsaved translated title is lost when a trial runs (2026-12-07)

The Source tab's translated title field is saved only by **Save**. A trial started without saving does not see the
typed text, proposes its own title and saves it; the field keeps the typed text until the page is reloaded.
Open: warn on unsaved changes when a job is started, save the field on blur, or take the field's value into the job.

## In progress

- **Translation queue** (2026-12-07): `.doc/26-12-07 Translation queue/`, spec approved, Phase 2
  `todo.md` written, branch `feature/translation-queue` created, Phase 3 not started.

## Waiting for a manual check

- **Output name and title**, `.doc/26-12-06 Output name and title/` task 10: fake-model run, Qwen trial (title
  proposed), title edit and rebuild, the EPUB in Calibre and FBReader.
- **Output path length**, `.doc/26-12-06 Output path length bug/`: the "Antwort auf Hiob" EPUB opens in Calibre.
  Fits into the task 10 session above.
- **Real end-to-end run**, `.doc/26-12-05 BookTranslator app/` task 27: needs the user's go-ahead first (downloads
  Qwen Q6_K, 29.3 GB).

## Ideas

### An icon for the app, the tray included (2026-12-06)

Request: the app should have its own icon, in the tray too.

Not part of the current spec. Small; needs its own feature folder (Phase 1).

Current state: `TrayIcon` uses `System.Drawing.SystemIcons.Application` (the generic Windows window icon), the exe
has no `ApplicationIcon` in its `.csproj`, and the web UI has no favicon (`wwwroot` holds only `app.css`).

Open questions:
- Where: tray icon, exe (Explorer, taskbar, shortcuts), browser tab favicon; all three from one source image?
- The image itself: who makes it (drawn by hand, generated, a free icon set with a compatible licence)? One `.ico`
  with the sizes Windows needs (16, 20, 24, 32, 48, 256), plus a PNG or SVG favicon.
- A state in the tray icon (idle / translating / engine failed), or one static icon? The tooltip could carry the
  state instead.
- Light and dark taskbar: does the icon read on both?

### Edited title and author written into the finished output (2026-12-06)

Request: when the project's title or author changes, the finished output EPUB (and PDF) should carry the new values.

Not part of the current spec. Needs its own feature folder (Phase 1).

Current state: the translated title is editable on the Source tab and goes into the EPUB's `dc:title`, the Markdown
heading and the file name, but only when the output is written again (end of a full run, or "Rebuild from the
chunks" on the Output tab). The authors come only from the source file's metadata; the project has no author field.
There is no PDF output (EPUB and Markdown only); see "Table of contents and layout in the translated output".

Open questions:
- Rewrite the output automatically when the field is saved, or is the existing rebuild button enough (with a hint
  that the output is out of date)?
- A project field for the authors (several, in order), proposed from the source and editable? Also an editable
  original title?
- Is this the fix for the issue "Junk title and `Unknown Author` copied from the source metadata"?
- Which other metadata: language, publisher, date, series?

### Word, Markdown and plain text source files (2026-12-06)

Request: accept `.docx`, `.md` and `.txt` files as the source book, next to EPUB and PDF.

Not part of the current spec. Needs its own feature folder (Phase 1).

Current state: `FileProjectStore` accepts `.epub` and `.pdf`; `BookReader` reads the EPUB spine and PDF pages (PDF
chapters are groups of pages).

Open questions:
- Chapters: from headings (`.docx` heading styles, `#` in Markdown)? A plain text file has none: one chapter, page
  groups like PDF, or blank-line / "Chapter N" detection?
- Paragraphs: blank line in `.md` / `.txt`, or every line break?
- Title and author: `.docx` core properties, Markdown front matter or first heading, the file name otherwise.
- Library for `.docx` (for example `DocumentFormat.OpenXml`); text encoding of `.txt` (UTF-8 only, or detect?).
- Overlaps with "Modest formatting in the output": keep bold / italic from `.docx` and `.md`?

### Modest formatting in the output: headings, bold, italic (2026-12-06)

Request: a modest Markdown-like formatting in the output: headings, bold, italic and similar.

Not part of the current spec. Needs its own feature folder (Phase 1). Overlaps with "Table of contents and layout in
the translated output" (headings, formatting not kept today).

Current state: the reader keeps plain paragraphs only; the chunks sent to the model, the chunk files and the output
(EPUB and Markdown) carry no markup.

Open questions:
- Which marks: headings (levels?), bold, italic; lists, block quotes, footnotes?
- Source side: read them from EPUB HTML (and `.docx` / `.md`); a PDF has no reliable markup.
- Carrier: Markdown marks in the chunk text, so the model keeps them; does Qwen keep `**` and `_` reliably, and how
  is a lost or broken mark detected (the review / drift checks)?
- Output side: EPUB writer renders them as HTML, Markdown keeps them; headings could also feed the table of
  contents.
- Existing projects: chunks translated without marks stay plain, or a re-run is needed?

### Table of contents and layout in the translated output (2026-12-06)

Request: take over the table of contents from the source EPUB; possibly produce a translated PDF that
corresponds to the source PDF.

Current state: the reader follows the EPUB spine and ignores its `nav` / `toc.ncx`. The written EPUB has a
table of contents whose entries are the first 60 characters of each chapter's first paragraph. Headings,
images and formatting are not kept.

Open questions:
- EPUB: translate the source's entries and keep their hierarchy? What about entries that point inside a file?
- PDF: is a reflowed PDF enough (calibre's `ebook-convert` is installed on this machine), or must it keep the
  source layout? The latter is much more work: a PDF holds positioned text, not paragraphs or headings.

### Drop files on a project's tabs (2026-12-06)

Request: part of "drag'n'drop and things compatible with it".

Not part of the current spec. Needs its own feature folder (Phase 1). Builds on "Drag and drop a book to create
a project".

Open questions:
- Which drops: a glossary file on the Glossary tab, a new edition of the source book on the project page?
- Glossary: which file formats, and merge with or replace the current glossary?
- New source edition: what happens to the existing translation and the run state?

### Drag the output out of the app (2026-12-06)

Request: part of "drag'n'drop and things compatible with it".

Not part of the current spec. Needs its own feature folder (Phase 1).

Current state: the Output tab can rebuild and download the EPUB.

Open questions:
- Targets: Explorer, Calibre, FBReader?
- Chromium browsers support dragging a download link (`DownloadURL`); to be checked for the browser the app
  opens in. Other browsers would need a fallback (download button only).
- Overlaps with "Add translations to the Calibre and FBReader libraries": is drag enough, or is that still
  needed?

### Open a book from the Windows shell (2026-12-06)

Priority: low (user, 2026-12-06).

Request: part of "drag'n'drop and things compatible with it".

Not part of the current spec. Needs its own feature folder (Phase 1).

Entry points: a file dropped on the exe or its shortcut, "Open with" / "Send to" BookTranslator, a command-line
argument. Unlike the browser, these give the original path.

Open questions:
- Single instance: a second app instance has to hand the path to the running tray app (named pipe or similar)
  and exit.
- Registering "Open with" / "Send to" without an installer project: done by the app at first start, or a manual
  step?
- With the path known, is a book "already in a project" decided by path instead of (or as well as) content
  hash?

### Paste a book from the clipboard (2026-12-06)

Request: part of "drag'n'drop and things compatible with it".

Not part of the current spec. Small; not in the drag and drop spec, so it comes after that feature as its own
small one (or a follow-up of it).

Open questions:
- Does the browser expose a file copied in Explorer to a paste event on the page (to be checked)?
- Same duplicate rule as drag and drop.

### Build a topic glossary from an existing translation (2026-12-05)

Request: given an English book and its Hungarian translation (a different book than the one to translate),
build a glossary for that topic, to be used when translating other books.

Not part of the current spec. Needs its own feature folder (Phase 1).

Open questions:
- Input: two EPUB files of the same book? What if their chapters do not line up one to one?
- How are term pairs found and paired: with the local model, chapter by chapter?
- How does the user review the proposed pairs before they are used?
- Is a topic glossary its own object that several projects can share, or is it copied into a project?
- The whole glossary goes into every request today: how large may it grow, and should only the terms that
  occur in the chunk be sent?

Related: the user expects Qwen with a glossary to be able to beat Google Translate; not yet compared.

### EPUB output for translations (2026-12-05)

Request: there should be EPUB output for the translations.

Probably done: delete this entry if the user confirms nothing is missing.

Current state: a full job already writes `output\<Name>.<lang>.epub` next to the Markdown file, and the Output
tab can rebuild and download it. Trial runs write no output. To clarify with the user: is something missing
beyond this (for example EPUB for trial runs, cover and metadata, keeping the source EPUB's layout and images)?

### Add translations to the Calibre and FBReader libraries (2026-12-05)

Request: add translated books to the FBReader library and the Calibre library.

Not part of the current spec. Needs its own feature folder (Phase 1).

Seen on this machine: calibre 9.20.0 (`C:\Program Files\Calibre2\calibredb.exe`) and the Microsoft Store
FBReader 2.5.2.0.

Open questions:
- Automatic after a finished job, or a button on the Output tab?
- Calibre: which library, and what happens to an earlier version of the same book after a rebuild?
- Calibre: behaviour while the Calibre GUI is open (to be checked).
- FBReader: how a book gets into its library from outside (not yet investigated).

## Done

Kept as one-liners; the details live in the feature folders.

- **Placeholder title bug** (2026-12-07): `.doc/26-12-07 Placeholder title bug/`, rules `Reading.SourceTitle`,
  `Translation.Title`, branch `bug/placeholder-title`.
- **Drag and drop a book to create a project, and delete a project** (2026-12-06): `.doc/26-12-06 Drag and drop
  book/`, rules `Projects.Duplicate`, `Projects.Storage`, `Projects.Delete`, branch
  `feature/drag-and-drop-book`. Review follow-ups done (tasks 10–19); open hand checks:
  task 12 (pending duplicate rows across drops) and task 18 ("Deleting…" without buttons; no navigation after
  leaving the page during an upload).
- **A stop during the process launch leaves `llama-server` running** (2026-12-06): `.doc/26-12-06 Engine stop
  during launch bug/`, merged (PR #4).
- **Output EPUB cannot be opened in Calibre: file name too long for the full path** (2026-12-06):
  `.doc/26-12-06 Output path length bug/`, rule `Output.PathLength`, merged (PR #3). Manual check pending (see
  "Waiting for a manual check").
- **Translated title next to the original one** (2026-12-06): `.doc/26-12-06 Output name and title/`, merged
  (PR #2). Manual check pending (task 10).
