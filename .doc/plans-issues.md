# Plans and issues

Backlog of ideas and issues.

## Issues

### `TranslationRun.NeedsModel` reads and chunks the book a second time (2026-12-06)

Performance only, parked: the book is read once to decide whether the engine is needed and again by the run.
A string table is read three times at a full run start (`EnsureNoDrift`, `NeedsModel`, `ExecuteAsync`), about 3-4.5 s
for the 21.8 MB file (`.doc/26-12-09 XML translation/review.md` F3).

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

### Unsaved changes of the other Source tab fields are not seen by a job (2026-12-07)

Languages, chunk size, PDF pages and profile are saved only by **Save**; a job started without it uses the stored
values. The translated title and the authors are saved on change since "Title and author".
Open: warn on unsaved changes when a job is started.

### Setup test button has a fixed target language (2026-12-09)

**Actual:** Setup, section "3. Test": the button reads "Translate a test sentence into Hungarian" and always
translates into Hungarian (`Setup.razor` calls `Engine.TestTranslationAsync("Hungarian", ...)`).
**Expected:** the button reads "Translate a test sentence to" with a language selector beside it, and the test uses the
selected language. Neighbour: the language selectors in `SourceTab.razor` (see the idea "Favorite languages"); the new
selector should share the same language list.
(Reported 26-12-09 during the Dashboard profile picker manual check. Not analysed further; no draft yet.)

### A failed queue row does not show when it failed (2026-12-09)

Parked from `.doc/26-12-09 Queue retry bug/` (option B). A book whose Retry fails again at once, for a cause the
button cannot check beforehand (e.g. the engine fails to start), looks exactly as before: same state, same message.
Idea: keep the failure time in `QueueEntry` (and `queue.json`) and show it in the row ("Failed 14:32: ..."). Costs a
`queue.json` format change and the old-file load path.

### The last job outcome is lost on an app restart (2026-12-09)

Found in the manual checks of `.doc/26-12-09 User friendly UI/` (todo task 13, review round 2 R3). After a restart the
Dashboard shows "Nothing is translating." with no "Last job: …" line, because `JobService.LastOutcome` is held in
memory only. Not a regression (the same before that feature); out of its scope, since `JobService` was not to change.
Idea: persist the last outcome (a small file next to `queue.json`) and load it at start. Open: is the outcome of a
job from days ago still worth showing, or only one from the current session?

### String table batches fail with `unnumbered line` (2026-12-10)

Seen in the RDR2 check of `.doc/26-12-10 String table retries bug/` (batches 1214–1342, new build): 17 of 129 batches
got an answer with an unnumbered line three times and then asked 570 strings one by one; those batches took 34 % of
the time (135 s against 40 s per batch). Single strings do not show it. The cause is unknown: the log names the
reason, not the line. Diagnostics are built in `.doc/26-12-10 Unnumbered line diagnostics/` (line number and excerpt in
the message, rejected answers saved to `logs\rejected\`). Cause (batches 1343–1369): the model writes `[n~` or `[n>`
in place of `[n]`, so the line loses its `]`; the retries repeat the same break, then every string of the batch is
asked alone. Fixed in `.doc/26-12-10 Unclosed line prefix bug/` (keep the good lines, ask only the broken ones),
PR 18; checked on the RDR2 run on 2026-12-11.

### `NumberedLines.Parse` throws on a non-ASCII digit in a line prefix (2026-12-10)

Found in the spec review of `.doc/26-12-10 Unclosed line prefix bug/` (S6). The `Line` regex uses `\d`, which in .NET
matches every Unicode decimal digit (`１`, `١`, …), but `int.Parse(…, CultureInfo.InvariantCulture)` accepts only
`0`–`9` and throws `FormatException`. That is not a `BadAnswerException`, so a model answer like `[１] x` would fail the
run instead of being asked again. Unlikely with the current models. Fix: `[0-9]` in `Line` (or `RegexOptions.ECMAScript`)
and `int.TryParse`; the new `Salvage` of that bug folder already reads numbers this way.

### A line with a broken `]` is asked again although its text is fine (2026-12-11)

Seen in the RDR2 run of 2026-12-11 (03:36–06:33, batches 0001_1421–0001_1720), from the app log and
`logs\rejected\`. Since PR 18, `NumberedLines.Salvage` keeps the good lines of a batch and asks only the lines with an
unclosed prefix again, one by one. In this run that happened 62 times (53 alone, 9 together with a token failure);
the rejected answers hold 106 such prefixes: `[n>` 60, `[n~` 45, `[n|` 1. The text after the prefix is a normal
translation, and the broken prefix does not depend on the source line (92 of 104 sources do not start with `~`).
Idea: accept `[n>`, `[n~` and `[n|` as the prefix of line `n` when the number is exactly the expected one and the
line count matches, so the line is kept instead of asked again. Keep the other checks (tokens, suspect lines) on it.
Open: which characters to accept (only these three, or any one non-digit, non-space character in place of `]`), and
whether such a line still counts in the log or the rejected answers (diagnostics).
Not to loosen: `missing n`. In batches 1421, 1465, 1488 and 1504 the model dropped a line from the middle and
renumbered the rest (source `[38]` answered as `[36]`); only the line count shows that, and the batch must be refused.
Needs its own feature folder (Phase 1).

### A batch answer refused for its structural tokens is not saved (2026-12-10)

Seen in the RDR2 run of `.doc/26-12-10 Unclosed line prefix bug/` task 5: batch 0001_1383 passed the numbering check,
but the structural tokens of all 40 lines differed, so all 40 strings were asked alone (about a minute). 8 of the 40
source strings have no structural token, so the answer added tokens to them.
Cause, from replaying the batch 8 times against the engine: the model echoes the source. In 4 runs each line holds the
source followed by the translation (`[2] <German> <Hungarian>`): numbering passes, all 40 lines differ in tokens. In
the other 4 the source and the translation are two lines with the same number: refused as `duplicate 1`. Idea: detect
the echo (a line that starts with its own source) and keep the translated part, or tell the model not to repeat the
source. Not saved today: rejected answers are saved only for numbering failures (rule `StringTable.RejectedAnswer`).
Needs its own feature folder (Phase 1).

### String table batches are saved with untranslated or repeated lines, without a warning (2026-12-10)

Measured on the 1407 stored chunks of the RDR2 `german-translation` run. 569 of 36009 dialogue lines (4 words or more)
are identical to the German source; 511 of them sit in 27 batches with at least 10 such lines. In batch 0001_1093, 22
lines hold the same German sentence (`Ich hab' dich nicht gefragt.`) in place of different sources. Numbering and
structural tokens match, so nothing is asked again and no warning is written. 58 more lines repeat the source in front
of the translation (`<German> -> <Hungarian>`). Implemented in `.doc/26-12-10 Translation check/` (rules
`StringTable.SuspectLines`, `SuspectRetry`, `StoredCheck`, `Repair`, `Accepted`); the manual check is open (below).

## Waiting for a manual check

- **Translation check**, `.doc/26-12-10 Translation check/` task 11 (PR #19): on `german-translation`,
  `Check translation` and `Translate open lines again` on the Review tab.
- **Atomic write access denied bug**, `.doc/26-12-09 Atomic write access denied bug/` task 6 (rules
  `Files.AtomicWrite`, `Files.SharedRead`; merged, PR #12): a full translation with the Run tab open until at least
  50 chunks are saved; the job does not fail on the manifest save and the log has no "Access to the path is denied".
  Once more in a OneDrive-synced projects root if one is available.
- **XML translation**, `.doc/26-12-09 XML translation/` task 21 (rules `StringTable.*`; merged,
  PR #11): done 2026-12-09: upload of both RDR2 files, trial with the real model, the
  Hungarian text (German source much better). Left: the warnings on the Review tab, the output name
  (`hu - <source name>.xml`) and a byte compare of an untranslated rebuild with the source in the app.
- **Version display**, `.doc/26-12-09 Version display/` task 9 (rules `Version.Number`, `Tray.*`; merged,
  PR #10): `nav` and tray tooltip, the exe's file properties, a build without `.git`, the Visual
  Studio rebuild after a new marker.
- **Translation queue**, `.doc/26-12-07 Translation queue/` task 15 (rules `Queue.*`, `Tray.StatusTooltip`;
  merged, PR #9): exit confirmation from the tray while a start time waits; a trial while the real
  engine is still starting (needs the model).
- **Output name and title**, `.doc/26-12-06 Output name and title/` task 10: fake-model run, Qwen trial (title
  proposed), title edit and rebuild, the EPUB in Calibre and FBReader.
- **Output path length**, `.doc/26-12-06 Output path length bug/`: the "Antwort auf Hiob" EPUB opens in Calibre.
  Fits into the task 10 session above.
- **Real end-to-end run**, `.doc/26-12-05 BookTranslator app/` task 27: needs the user's go-ahead first (downloads
  Qwen Q6_K, 29.3 GB).

## Ideas

### Subtitle translation: SRT and other subtitle formats (2026-12-11)

User idea: translate subtitle files, `.srt` first, other subtitle types too.

Not part of any current spec. Needs its own feature folder (Phase 1).

Current state: a string table (`.xml`) is already translated as numbered lines in batches, behind
`IStringTableFormat`, with token checks, the suspect line check and line editing. A subtitle cue is a short text with an
id, so this path is the likely base.

Open questions:
- Formats: SRT only at first, or also WebVTT (`.vtt`), ASS/SSA, MicroDVD (`.sub`), TTML? Image subtitles (VobSub, PGS)
  would need OCR.
- Context: a sentence often runs over several cues. Translate whole sentences and split them back, or cue by cue with
  neighbouring cues as context?
- A cue can hold line breaks and tags (`<i>`, ASS `{\an8}`); the numbered lines allow neither a line break nor a
  changed tag.
- Layout limits: characters per line, lines per cue, reading speed (the Hungarian text can get longer). Warn, wrap or
  shorten? Timings stay as they are.
- Same text in different cues: a string table translates each distinct text once; for subtitles the context may differ.
- Text encoding of old `.srt` files (UTF-8 only, or detect?), and the output name (`<name>.hu.srt`).

### Analyze a book translation run for defects (2026-12-10)

User request. After the RDR2 German run is finished, the user translates a book, and the run is analyzed for defects
the same way as the string table run: the app log (retries, warnings, time per chunk), the stored chunks against the
source (untranslated, repeated or missing sentences and paragraphs, lost sentence ends), and single chunks replayed
against the engine instead of repeating long runs.

### Sampling settings in model profiles (2026-12-10)

Split off from `.doc/26-12-10 String table retries bug/` (Phase 1, decision 3). `RequestSettings` holds only
temperature, the thinking switch and the prompt kind; the Qwen3.6 model card recommends for non-thinking mode
temperature 0.7, top_p 0.8, top_k 20, min_p 0, presence_penalty 1.5 (presence_penalty 0–2 against endless repetition;
high values may cause language mixing). Needs its own feature folder (Phase 1).
Open questions:
- Fingerprint: these settings change the translation, so they belong in `RunFingerprint`; a run file written before
  them has no values. Changing the built-in Qwen profile makes a running project drift (Restore needs a profile with
  the old values, for example a clone).
- presence_penalty and numbered lines: a batch answer repeats `[`, `]`, digits and `~z~` 40 times; a strong penalty may
  raise the structural token failures instead of lowering them. Measure with a trial (retries and warnings per 50
  batches) before choosing the built-in values.
- Profile editor: which fields are shown, and "not sent" (null) as the default for other models.

### More editable metadata: original title, publisher, date, series (2026-12-07)

Parked as "next up" in spec §1 of `.doc/26-12-07 Title and author/` (the language field too). Needs its own feature
folder (Phase 1).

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

### Favorite languages (2026-12-09)

The user can mark favorite languages; they are listed at the top of every language selector (the project's From and To
selectors in `SourceTab.razor`, the Setup test selector once it exists, see the issue "Setup test button has a fixed
target language"). Needs its own feature folder (Phase 1). Open: where the favorites are stored (app settings, not per
project), how they are edited (a Settings section or a star in the selector).
(Reported 26-12-09 during the Dashboard profile picker manual check.)

## Done

Kept as one-liners; the details live in the feature folders.

- **String table runs spend about half their time on retries** (2026-12-10): `.doc/26-12-10 String table retries
  bug/`, rules `Translation.Retry`, `Translation.OutputLimit`, `StringTable.BatchRetry`, `StringTable.Fallback`,
  `Run.RetryLog`, branch `bug/string-table-retries` (PR #16). Manual check passed.
- **User friendly UI** (2026-12-09): `.doc/26-12-09 User friendly UI/`, rules `Projects.Sort`, `Projects.Filter`,
  `Projects.CreatedAt`, merged (PR #15). Manual checks passed (task 13); the lost last job outcome is parked as an
  issue above.
- **Retry of a failed queue book seems to do nothing, and re-adding it moves it to the end** (2026-12-09):
  `.doc/26-12-09 Queue retry bug/`, rule `Queue.Failure`; Retry keeps the slot and runs the same checks as Add,
  merged (PR #14). Manual check passed.
- **Dashboard profile picker** (2026-12-09): `.doc/26-12-09 Dashboard profile picker/`, the picker removed from the
  Dashboard, merged (PR #13). Manual check passed.
- **A translation job dies with "Access to the path is denied" while saving run.json** (2026-12-09):
  `.doc/26-12-09 Atomic write access denied bug/`, rules `Files.AtomicWrite`, `Files.SharedRead`, merged (PR #12).
  Manual check pending (see "Waiting for a manual check").
- **XML string table translation** (2026-12-09): `.doc/26-12-09 XML translation/`, rules `StringTable.*`, merged
  (PR #11). Manual check partly open (task 21, see "Waiting for a manual check").
- **The app shows no version** (2026-12-09): `.doc/26-12-09 Version display/`, rules `Version.Number`,
  `Tray.StatusTooltip`, `Tray.TooltipLength`, merged (PR #10). Manual check open (task 9).
- **Translation queue** (2026-12-07): `.doc/26-12-07 Translation queue/`, rules `Queue.*`, `Run.ScheduledStart`,
  merged (PR #9). Manual check partly open (task 15, see "Waiting for a manual check").
- **An icon for the app, the tray included** (2026-12-07): `.doc/26-12-07 App icon/`, rules `Tray.StatusTooltip`,
  `Tray.TooltipLength`, merged (PR #8). Manual checks passed.
- **Title and author** (2026-12-07): `.doc/26-12-07 Title and author/`, rules `Projects.AuthorList`,
  `Projects.Metadata`, `Output.Authors`, `Output.Refresh`; closes the unsaved translated title, the edited title and
  author in the output, and the `Unknown Author` placeholder. Manual check passed.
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
