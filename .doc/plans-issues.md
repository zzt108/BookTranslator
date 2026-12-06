# Plans and issues

Backlog of ideas and issues.

## Issues

### `TranslationRun.NeedsModel` reads and chunks the book a second time (2026-12-06)

Performance only, parked: the book is read once to decide whether the engine is needed and again by the run.

### A stop during the process launch leaves `llama-server` running (2026-12-06)

Done by bug `.doc/26-12-06 Engine stop during launch bug/` (branch `bug/engine-stop-during-launch`).

Found while doing task 53, older than it. In `LlamaServerHost.Launch` the session is published before
`launcher.Start` returns. A stop in that gap ends a session with no process yet, and the process started right
after is not killed until the app exits (Job Object). Proposed fix: after `launcher.Start`, kill the process if
the session is no longer current.

### Output EPUB cannot be opened in Calibre, and its title and author are garbage (2026-12-06)

Two separate causes, both found with the "Antwort auf Hiob" project (Anna's Archive source).
**1. File name too long for the full path (the real failure). DONE by `26-12-06 Output path length bug`, branch `bug/output-name-path-length` (rule `Output.PathLength`); manual check in the Calibre pending.** `OutputName` limits the stem to 150 characters
regardless of the folder. Here the output folder is 114 characters (OneDrive), the EPUB name 149, so the full path
is 264 > 260 (`MAX_PATH`). Windows then hands out the 8.3 alias `HU-JBV~1.EPU`; Calibre sees the extension `.EPU` and
refuses ("Unsupported format"). A shorter copy of the same file opens fine, so the file itself is valid.
**Expected:** the stem limit takes the folder path into account, so the full path of the `.epub` and the `.md`
stays comfortably below 260 (for example at most 240, minus the extension).
**2. Source metadata passed through as it is.** The source EPUB's `dc:title` is the whole Anna's Archive string
(`... -- Carl Gustav Jung -- 4., átdolgozott kiadás (1952), 1967 -- Rascher Verlag -- <md5> -- Anna’s Archive`), the
model translated all of it into `translatedTitle`, and the source's only `dc:creator` is `Unknown Author`, copied
to the output. The writer is correct (checked `content.opf`); the input is junk. Open: a "clean title" step (the
user edits the translated title by hand today), skipping `Unknown Author`-like placeholders, or nothing.
Neighbours: the 150-character limit of `OutputName.Stem` (spec §3 "Names"), the output file clean-up, the project
folder slug; the feature's task 10 manual check.
Branch `bug/output-name-path-length` to be created when picked up; the feature's `spec.md` is not changed.
(Reported 26-12-06 during `26-12-06 Output name and title`, task 10.)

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
- Is this the fix for cause 2 of "Output EPUB cannot be opened in Calibre…" (junk title, `Unknown Author`)?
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

### Delete projects that are no longer needed (2026-12-06)

In progress: part of `.doc/26-12-06 Drag and drop book/` (Recycle Bin, refused while a job runs).

Current state: the UI cannot delete a project. Workaround: delete the project's folder under the projects root
(default `Documents\BookTranslator`) while no job of that project runs or is scheduled.

Open questions:
- Delete for good, move to the Recycle Bin, or move to an archive folder?
- Delete everything, or keep the output files?
- OneDrive marks synced folders read-only (see "Re-run from scratch"): deleting has to cope with that.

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

### Translated title next to the original one (2026-12-06)

Done by `.doc/26-12-06 Output name and title/` (translated title proposed by the first trial or full run, editable
on the Source tab, used for the output file name and the EPUB title); waits for the manual check there (task 10).

Request: the original document's name appears everywhere (project name and so on); the translated name is
needed next to it.

Current state: the output takes the title from the source file's metadata; the project's Title field is not
used for it.

Open questions:
- Proposed by the model and editable, or typed by the user?
- Where is it used: project list and pages, output file name, EPUB `dc:title`?

### Drag and drop a book to create a project (2026-12-06)

Request: drag and drop creates a new project if the file is not in a project already.

Not part of the current spec. Needs its own feature folder (Phase 1).

Current state: the Projects page has a file picker (`InputFile`) that always creates a new project; nothing
detects that a book already has one.

Open questions:
- Where can the file be dropped: the app page in the browser, or also the tray icon or the exe?
- When is a file "already in a project": same content (hash) or same file name? The browser does not give the
  original path.
- If it is already in a project: open that project? Offer to create a second one (another target language)?
- Should the existing file picker follow the same duplicate rule?
- Several files dropped at once?

Suggested first slice: drop on the Projects page in the browser only, next to the existing `InputFile`, with
the duplicate check by content hash. No shell integration, no second app instance.

Related entries (split from this one, request: "drag'n'drop and things compatible with it"): "Drop files on a
project's tabs", "Drag the output out of the app", "Open a book from the Windows shell", "Paste a book from the
clipboard".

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

Not part of the current spec. Small; could go into the same feature as "Drag and drop a book to create a
project".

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
