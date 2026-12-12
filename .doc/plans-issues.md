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

### A batch answer refused for its structural tokens is not saved (2026-12-10)

Seen in the RDR2 run of `.doc/26-12-10 Unclosed line prefix bug/` task 5: batch 0001_1383 passed the numbering check,
but the structural tokens of all 40 lines differed, so all 40 strings were asked alone (about a minute). 8 of the 40
source strings have no structural token, so the answer added tokens to them. (The suspect check knows an echoed source,
`SuspectLines.SourceEchoed`, but skips lines whose tokens already differ.)
Cause, from replaying the batch 8 times against the engine: the model echoes the source. In 4 runs each line holds the
source followed by the translation (`[2] <German> <Hungarian>`): numbering passes, all 40 lines differ in tokens. In
the other 4 the source and the translation are two lines with the same number: refused as `duplicate 1`. Idea: detect
the echo (a line that starts with its own source) and keep the translated part, or tell the model not to repeat the
source. Not saved today: rejected answers are saved only for numbering failures (rule `StringTable.RejectedAnswer`).
Needs its own feature folder (Phase 1).

### Paragraphs of a Chinese PDF merge into page-sized blocks (2026-12-11)

**Actual:** `BookReader.PdfTextToParagraphs` starts a paragraph only before an upper-case letter, a quote or a dash, and
ends a sentence only at `. ! ? … : ” " ’`, so in Chinese text only empty lines separate paragraphs. **Expected:** the
paragraphs of the book. The blocks are still cut at Chinese sentence ends. (Left out of Chinese as a source language.)

### Hungarian output of Chinese text starts with a dialogue dash (2026-12-11)

**Actual:** two of three probe passages of Classical Chinese came back starting with `–` although nothing was speech.
**Expected:** no dash. An added prompt rule did not change it (4 passages, one run each). (Left out of Chinese as a
source language.)

### DS1: who may write a project's files is decided in three places (2026-12-12)

The busy checks and output locks of `ProjectService` and `JobService.IsBusyWith`; a rebuild can race a starting job.
It changes behaviour, so it is a feature of its own, Phase 1 first (`ProjectWriteGate`, `Projects.OneWriter`).
Evidence: `.doc/26-12-11 DRY SOLID refactor/` `dry-solid.md` DS1.

### DS6 + S4: narrow `IProfileStore` and `IProjectStore` (2026-12-12)

Core services use 2 of the 5 `IProfileStore` members, `JobService` 4 of the 15 `IProjectStore` members. Parked as
YAGNI: the only gain is smaller fakes. Do both or neither. Evidence: `.doc/26-12-11 DRY SOLID refactor/` `dry-solid.md` DS6 and the issue file S4;
decision in `.doc/26-12-12 DRY SOLID refactor part 2/`.

### D2: one `OutputFolder` helper (2026-12-12)

Deleting the other output files and "has output" exist twice (`StringTableSource`, `OutputBuilder`).
Evidence: `.doc/26-12-11 DRY SOLID refactor/` issue file D2.

### D3: one `SourceFormats` catalog (2026-12-12)

The supported file extensions are written in several places (`FileProjectStore`, `BookReader`, `Projects.razor`,
`ProjectService.OutputFiles`, `TranslationSources.IsStringTable`). Evidence: `.doc/26-12-11 DRY SOLID refactor/` issue file D3.

### S3: branching on the source kind (2026-12-12)

Book or string table is decided by type checks, e.g. `as ILineRepairer`. Waits for a third source format.
Evidence: `.doc/26-12-11 DRY SOLID refactor/` issue file S3, `dry-solid.md` DS9.

### S6: `EngineService` has several responsibilities (2026-12-12)

Process, install, download and test translation in one class. Evidence: `.doc/26-12-11 DRY SOLID refactor/` issue file S6, `dry-solid.md` DS9.

### S7: `FileProjectStore` validates file formats (2026-12-12)

`EnsureBook`, `EnsureStringTable`, `EnsureSameFormat`. Evidence: `.doc/26-12-11 DRY SOLID refactor/` issue file S7.

### Queue and engine paths without a scenario (2026-12-12)

`[MED]` coverage rows: `UnfinishedRuns` (`Jobs.Resume`, needs Phase 1), a queue that starts at its start time
(`JobService.ScheduleQueue`, `ResumeQueue`), queue file save errors, `JobService.Forget`, the successful
`EngineService` actions (background start, install, rollback, download, test translation) and its activity progress
throttle (`Engine.Activity`). Covered meanwhile (checked 2026-12-12): an unreadable `queue.json` in `QueueFile.Load`,
and the refusals and the cancelled download under `Engine.Activity`. Evidence: `.doc/26-12-11 DRY SOLID refactor/`
`test-quality.md` §5.

### An unexpected error at engine start leaves it in `Starting` (2026-12-12)

`LlamaServerHost` catches only `IOException`, `Win32Exception` and `InvalidOperationException` around the process
launch. Another exception type, or a `StatusChanged` subscriber that throws, leaves the session in place, so the next
start is refused with "The engine is already starting." until the engine is stopped. Low: not seen in use. Evidence:
`.doc/26-12-06 Engine stop during launch bug/` `review.md` F6.

### Queue start and load: two small robustness gaps (2026-12-12)

Both Low. A hand-edited `queue.json` with two `Running` entries: `QueueFile.Load` interrupts only the first, and the
queue stays idle. `JobService.SleepAsync` naps 15 s when the start time has just been reached, so a start can be up to
15 s late. Evidence: `.doc/26-12-07 Translation queue/` `review.md` F3 and F4.

### Footnote marks of a DOCX book are dropped by the model (2026-12-12)

A one-chunk DOCX with two footnotes lost both `[^n]` marks in 2 of 2 real-model runs, so the EPUB has no links and the
notes are plain paragraphs. The run warns (`Footnote marks: missing`), it does not ask again. The same kind of EPUB and
`.md` book kept its mark. Cause not analysed.

### Two refusals in a book run have no scenario (2026-12-12)

`[MED]` coverage rows in older code: saving an empty edited translation is refused (`ChunkedBook.cs`), and "from
scratch" is refused on a full run (`TranslationRun.cs`). Evidence: `.doc/26-12-12 Book cut-off chunk bug/`
`test-quality.md` §5.

### `Paragraph count` warns on most chunks of a PDF book (2026-12-12)

Same run: 80 of 120 chunks carry `Paragraph count <source>/<translation>`, so the warning no longer points at anything.
Cause not analysed.

### `JsonProfileStore` has no scenarios of its own (2026-12-12)

Built-in and user profiles, save, clone and delete of `profiles\*.json` are not covered (a `Profiles.*` rule).
Evidence: `.doc/26-12-11 DRY SOLID refactor/` `test-quality.md` coverage table.

### A page end of a PDF breaks paragraphs and sentences (2026-12-12)

**Actual:** `BookReader.ReadPdf` calls `PdfTextToParagraphs` per page, so a page end always ends a paragraph, and a
chunk can be cut inside a sentence. In the "Holotropic Mind" run 34 of 121 chunk boundaries cut a sentence, at least 8
visibly wrong in the output (words said twice, broken grammar). **Expected:** a paragraph that runs over a page end
stays one paragraph. Idea: join the last paragraph of a page with the first of the next when the first does not end a
sentence. It changes the chunk layout, so existing PDF projects would drift. Probably also the cause of most
`Paragraph count` warnings above. Needs its own feature folder (Phase 1). Evidence:
`.doc/26-12-12 Holotropic run analysis/analysis.md` F1.

## Waiting for a manual check

Checked by Claude on 2026-12-12 in a sandbox instance (own data folder, browser pane, fake and real model) and removed
from this list: atomic write (also 760 chunks of the night run in OneDrive), XML translation (untranslated rebuild
byte-identical, output `Hungarian Translation.xml`, warnings on Review), output name and title, output path length
(Calibre command line), repair follow-ups, input formats (DOCX, `.md`, `.txt`, EPUB; DOCX footnotes are an issue above),
queue start while the engine loads. What is left needs the tray, Explorer or Visual Studio:

- **Tray** (`.doc/26-12-07 Translation queue/` task 15, `.doc/26-12-09 Version display/` task 9,
  `.doc/26-12-11 Small fixes 2/` task 9): exit confirmation while a start time waits; the tooltip's version line and
  `done ~HH:mm`.
- **Version display**, same task 9: a Visual Studio rebuild after a new marker (`dotnet build` picks it up).
- **Real end-to-end run**, `.doc/26-12-05 BookTranslator app/` task 27: `Start with Windows`; "Re-run from scratch" on
  a real OneDrive folder (passed with read-only folders).
- **Drag and drop a book**, `.doc/26-12-06 Drag and drop book/` task 12: a multi-file drop with a duplicate, then a
  single duplicate drop (the old row still shows "Don't create"); task 18: "Deleting…" without buttons, no navigation
  after leaving the page during an upload.

## Ideas

### Archive and restore projects to Google Drive (2026-12-12)

User's idea: OneDrive is small, Google Drive is big; move selected projects to Google Drive and back. Needs its own
feature folder (Phase 1).

Current state (2026-12-12, this machine): `projectsRoot` is the default `Documents\BookTranslator`, and `Documents`
is inside OneDrive. 14 projects, about 148 MB in total (the largest 45 MB). Google Drive for desktop is running and
mounts its accounts as drive letters (`G:`, `J:`, `K:`).

Likely base: an archive folder set in `settings.json`, pointing at a Google Drive folder. Archive and Restore are then
folder moves on the file system; no Google API, no sign-in.

Open questions:
- Move safely: copy, verify, then remove the original. The mounted drive uploads in the background, so a finished copy
  is not yet a file in the cloud.
- Which Google account, and what happens when its drive is not mounted?
- Does the original go to the Recycle Bin, and does it then still take OneDrive space (to be checked)?
- A queued or running project: refuse to archive it.
- List of archived projects in the app, and the duplicate book check: should it see archived projects?
- Restore when a project with the same folder name exists.

### A log that can be analysed (2026-12-12)

User's idea, after the analysis of the cut-off book chunk. What was missing was the data, not the format: the cut-off
answer of a book is not kept (only string tables save rejected answers), and a successful chunk has no log line of its
own, so the cause had to be found by replaying the request against the model.

- One log line per chunk: chunk id, attempt, `finish_reason`, input and output tokens, duration, whether the previous
  passage was sent.
- Save the rejected answers of books too.
- Keep the fields as fields in a JSON Lines file (one JSON object per line). The app already logs through `ILogger` with
  its own `FileLogger`, daily files and 14-day pruning, so NLog or Serilog would add little.

### Table of contents for a PDF without useful bookmarks (2026-12-12)

"The Holotropic Mind" has one bookmark ("Start"), so the output's clickable table of contents has one entry, while the
printed "Contents" page is translated as plain text. Idea: build the entries from the printed contents page or from
chapter headings. Needs its own feature folder (Phase 1).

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

### Modest formatting in the output: headings, bold, italic (2026-12-06)

Request: a modest Markdown-like formatting in the output: headings, bold, italic and similar.

Not part of the current spec. Needs its own feature folder (Phase 1). Overlaps with "Table of contents and layout in
the translated output" (formatting not kept today).

Current state (2026-12-12): footnote marks `[^n]` are carried through the chunks, and headings are read and feed the
table of contents (`.doc/26-12-11 Input formats/`). Headings stay plain paragraphs in the output; bold and italic are
dropped.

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

Current state (2026-12-12): the table of contents part is done (`.doc/26-12-11 Input formats/`, PR #23): the source's
`nav` / `toc.ncx`, DOCX and Markdown headings and PDF bookmarks give a nested, translated table of contents (rules
`Reading.Toc`, `Output.Toc`). Images and formatting are not kept. Left: the translated PDF.

Open questions:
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

### Supporting sources for books (2026-12-11)

String tables have supporting sources (`.doc/26-12-11 Supporting sources/`); books do not. A book has no id per
paragraph, and two editions do not line up paragraph by paragraph, so it needs its own design (Phase 1).

### A supporting source in the target language (2026-12-11)

Take over an existing translation: when a supporting source is already in the target language, use its text instead of
asking the model. Out of scope of the supporting sources feature (D7).

## Done

Kept as one-liners; the details live in the feature folders.

- **A book run dies on one chunk whose answer is cut off** (2026-12-12): `.doc/26-12-12 Book cut-off chunk bug/`, rule
  `Run.BadAnswer` (PR #28). A bad answer is asked again without the previous passage; a chunk that still has none keeps
  its source text and is asked again by the next run; three in a row fail the job. Checked with the real model
  (2026-12-12): the failed book finished, 122/122 chunks.

- **The job ETA stands still between chunks and shows no finish time** (2026-12-11): `.doc/26-12-11 Small fixes 2/`,
  rule `Run.RemainingTime` (PR #25). The estimate counts only the model calls, the job line counts down every second
  and shows `ETA 1 h 1 min (~14:35)`, the tray tooltip shows `done ~14:35`. Manual check pending (task 9).
- **Unsaved changes of the other Source tab fields are not seen by a job** (2026-12-07): same folder. The Source tab
  was dropped on every tab switch, so the changes were lost silently; it now marks "Unsaved changes" and asks
  Stay / Discard changes when it is left. Leaving the project page asks too (`.doc/26-12-12 Small fixes 3/`).
  Manual check pending (task 9).

- **String table batches fail with `unnumbered line`** (2026-12-10): the model wrote `[n~` or `[n>` in place of `[n]`,
  and every string of the batch was asked alone. Diagnostics in `.doc/26-12-10 Unnumbered line diagnostics/`; fixed in
  `.doc/26-12-10 Unclosed line prefix bug/` (keep the good lines, ask only the broken ones), PR 18. Checked on the RDR2
  run on 2026-12-11.

- **The model drops the trailing colon of a subtitle timing code** (2026-12-11): `.doc/26-12-11 Repair follow-ups/`,
  rule `StringTable.LostColon`; `~sl:1.0~` is restored to `~sl:1.0:~` when the source proves it (PR #24). Manual check
  done (2026-12-12).
- **Lines that Repair translates leave the Review list without a trace** (2026-12-11): same folder, rule
  `StringTable.TranslatedViaList`; the Review tab lists them in their own table.
- **Word, Markdown and plain text source files** (2026-12-06): `.doc/26-12-11 Input formats/`, merged (PR #23);
  moved here as housekeeping. Manual check done (2026-12-12; skipped at merge, task 15).
- **Chinese as a language** (2026-12-11): `.doc/26-12-11 Chinese source language/`, rules `Chunking.WordCount` and
  `Chunking.LongParagraph`. Manual check passed (task 8).
- **Favorite languages** (2026-12-11): `.doc/26-12-11 Supporting sources/`, rule `Languages.SelectorOrder`; the languages of the user's profile head every language selector, branch `feature/supporting-sources` (PR #21).
- **A project created from an empty file** (2026-12-11): `.doc/26-12-11 Small fixes/`, rule `Projects.Storage`;
  empty, unreadable and textless books are refused, branch `bug/small-fixes` (PR #20). Upload refusal not checked by hand.
- **A non-ASCII digit in a line prefix fails the run** (2026-12-11): same folder, rule `StringTable.NumberedLines`.
- **A line with a broken `]` is asked again** (2026-12-11): same folder, rule `StringTable.BentPrefix`; `[n>`, `[n~`
  and `[n|` are closed in model answers.
- **Setup test button has a fixed target language** (2026-12-11): same folder, a language selector. Manual check
  passed.
- **String table batches saved with untranslated or repeated lines** (2026-12-11): `.doc/26-12-10 Translation
  check/`, rules `StringTable.SuspectLines`, `SuspectRetry`, `StoredCheck`, `Repair`, `Accepted`, merged (PR #19).
  Manual check done (task 11; the counts before a first fix could not be seen any more).
- **String table runs spend about half their time on retries** (2026-12-10): `.doc/26-12-10 String table retries
  bug/`, rules `Translation.Retry`, `Translation.OutputLimit`, `StringTable.BatchRetry`, `StringTable.Fallback`,
  `Run.RetryLog`, branch `bug/string-table-retries` (PR #16). Manual check passed.
- **User friendly UI** (2026-12-09): `.doc/26-12-09 User friendly UI/`, rules `Projects.Sort`, `Projects.Filter`,
  `Projects.CreatedAt`, merged (PR #15). Manual checks passed (task 13; tasks 19 and 20 on 2026-12-12); the lost last
  job outcome is parked as an issue above.
- **Retry of a failed queue book seems to do nothing, and re-adding it moves it to the end** (2026-12-09):
  `.doc/26-12-09 Queue retry bug/`, rule `Queue.Failure`; Retry keeps the slot and runs the same checks as Add,
  merged (PR #14). Manual check passed.
- **Dashboard profile picker** (2026-12-09): `.doc/26-12-09 Dashboard profile picker/`, the picker removed from the
  Dashboard, merged (PR #13). Manual check passed.
- **A translation job dies with "Access to the path is denied" while saving run.json** (2026-12-09):
  `.doc/26-12-09 Atomic write access denied bug/`, rules `Files.AtomicWrite`, `Files.SharedRead`, merged (PR #12).
  Manual check done (2026-12-12).
- **XML string table translation** (2026-12-09): `.doc/26-12-09 XML translation/`, rules `StringTable.*`, merged
  (PR #11). Manual check done (task 21, 2026-12-12).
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
  `.doc/26-12-06 Output path length bug/`, rule `Output.PathLength`, merged (PR #3). Manual check done (2026-12-12).
- **Translated title next to the original one** (2026-12-06): `.doc/26-12-06 Output name and title/`, merged
  (PR #2). Manual check done (task 10, 2026-12-12).
