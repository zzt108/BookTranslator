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
throttle. The rule `Engine.Activity` (`Engine.feature`) exists for one install or download at a time; no scenario
mentions the throttle (2026-12-18). Evidence: `.doc/26-12-11 DRY SOLID refactor/`
`test-quality.md` §5.

### An unexpected error at engine start leaves it in `Starting` (2026-12-12)

`LlamaServerHost` catches only `IOException`, `Win32Exception` and `InvalidOperationException` around the process
launch. Another exception type, or a `StatusChanged` subscriber that throws, leaves the session in place, so the next
start is refused with "The engine is already starting." until the engine is stopped. Low: not seen in use. Evidence:
`.doc/26-12-06 Engine stop during launch bug/` `review.md` F6.

### Queue start and load: two small robustness gaps (2026-12-12)

Both Low. A hand-edited `queue.json` with two `Running` entries: `QueueFile.Load` interrupts only the first, and the
queue stays idle. `JobService.SleepAsync` naps 15 s at most; it already shortens the nap to the time left when under
15 s (`JobService.cs:331-332`), so check whether a start can still be late (2026-12-18, not verified). Evidence: `.doc/26-12-07 Translation queue/` `review.md` F3 and F4.

### Footnote marks of a DOCX book are dropped by the model (2026-12-12)

A one-chunk DOCX with two footnotes lost both `[^n]` marks in 2 of 2 real-model runs, so the EPUB has no links and the
notes are plain paragraphs. The run warns (`Footnote marks: missing`), it does not ask again. The same kind of EPUB and
`.md` book kept its mark. Cause not analysed.

### Two refusals in a book run have no scenario (2026-12-12)

`[MED]` coverage rows in older code: saving an empty edited translation is refused (`ChunkedBook.cs`), and "from
scratch" is refused on a full run (`TranslationRun.cs`). Evidence: `.doc/26-12-12 Book cut-off chunk bug/`
`test-quality.md` §5.

### `JsonProfileStore` has no scenarios of its own (2026-12-12)

Built-in and user profiles, save, clone and delete of `profiles\*.json` are not covered (a `Profiles.*` rule).
Evidence: `.doc/26-12-11 DRY SOLID refactor/` `test-quality.md` coverage table.

### One helper to collapse white space (2026-12-13)

`Regex.Replace(x, @"\s+", " ").Trim()` is written in five places (checked 2026-12-19): `BookReader.cs:36`,
`MarkdownReader.cs:65`, `SourceTitle.cs:11`, `PdfPageZones.cs:110` and `PdfStrings.Collapsed` (`PdfStrings.cs:19`,
the one existing helper, used by the PDF code only). Small, stable knowledge: let the other three call one shared
`CollapseWhiteSpace` in `Books` (for example by moving `PdfStrings.Collapsed`) when the area is touched next. Evidence: `.doc/26-12-12 PDF reading/dry-solid.md` D5.

### PDF leftovers after the page-end fix (2026-12-12)

Accepted as out of scope in `.doc/26-12-12 PDF reading/` (`roast.md`, `spec.md` §1):
- A Chinese page that ends inside a quote (on `」`) still ends a paragraph.
- A page number glued to the end of a text line (`… Discourse on the 58`, "The Turning Point") stays in the text.
- German closing quotes `“` `‘` `«` `‹` (as in „Ja.“, »Ja.«) are no sentence end, so a German PDF joins two paragraphs
  at a page end or under a short last line (`review.md` F2). Adding them needs care: `“` and `«` open a quote in
  English and French.
- A `)` or `]` at a page end inside a sentence (`… as shown by (Grof 1985)` ¦ `and later by …`) counts as a sentence
  end and blocks the join, so the sentence is cut (`review.md` F3).
- A hyphen inside a line merged by the text extractor stays (`ap- plied`, "The Turning Point"); the old reader did
  the same (`manual-check.md` M3).
- Still open after `.doc/26-12-18 PDF footnotes/`: OCR note marks that stand on the baseline (rise 0) are not linked
  (Hiob links 57 of 143 notes; the superior-figure marks of `.doc/26-12-18 PDF endnotes/` PR B are a different case,
  Hiob was not measured on it); "PDF pages per chapter" now applies only to a PDF without headings.

### PDF: first word of a paragraph comes out in lower case (2026-12-19)

**Actual:** Schlütter, "How Zen Became Zen": a paragraph that starts after a note mark reads `...climate.[^3] the elite
Chan clergy` and `[^60] this is suggested in Foulk and Sharf...` (also note texts start in lower case). The text of
`main` has the same (`climate.3 the elite`). **Cause (guess, not analysed):** the book sets the first word of a
paragraph in small caps, so the extractor gives lower-case letters. **Idea:** a small-caps run at a paragraph start
gets its first letter in upper case; needs a sample of a second book with small caps. Evidence: `.doc/26-12-18 PDF
endnotes/manual-check.md` (PR B section).

### PDF superior figures: rule wording, scenario and unmeasured false positives (2026-12-19)

From the QA review of PR B (`.doc/26-12-18 PDF endnotes/review.md` F3, F4, F7; the report is in git history):
- The rule `Reading.PdfFootnoteMarks` does not name superior figures (digits the font draws raised and small, at any
  font size) and has no scenario for them: the in-memory PDF builder cannot raise a glyph (Standard 14 fonts move the box
  with the baseline), so only unit tests in `PdfFootnoteMarksTests` cover them. The wording is the user's. Options: a
  sentence in the rule, and `@partial` with a `Gaps:` line.
- Unmeasured false positives: a font that uses superior glyphs for exponents or fraction numerators would give a stray
  digit mark, and that can start a new endnote group. No library book does. Look at it only if a book shows it.
- Elsewhere: rotated text has no meaningful glyph rise and height, so a mark can be missed there, never invented.

### The clone panel reads every `project.json` on each render (2026-12-18)

Low. `IsTitleTaken` in the clone panel of `Project.razor` calls `store.List()` on every render, and the page re-renders
on every job notification, so an open panel during a run reads the projects folder at progress-tick rate. Harmless with
tens of projects. Fix: compute the flag when the title or profile changes. Evidence: `.doc/26-12-18 Clone project/`
`review.md` F3.

### PDF: bold and italic into the translation (2026-12-18)

The PDF line model of `.doc/26-12-18 PDF footnotes/` knows each letter's font, so bold and italic are visible in PDFs
with real fonts ("Antwort auf Hiob": Times-Italic, Times-Bold; OCR-layer PDFs such as "The Turning Point" have none).
Carrying them needs a mark-up in the chunk text (e.g. `*italic*`), which touches the translation prompt, the mark
check and the writers: part of the planned format conversion.

### PDF: tables and multi-column pages (2026-12-18)

The PDF reader reads a table row by row as text lines and has no model of columns. No sample book yet. Needs its own
research (PdfPig blocks merge a 9 pt table with a 9 pt footnote, "The Turning Point" p40). Part of the planned format
conversion.

### PDF: cover, title and back-cover lines become TOC entries (2026-12-18)

**Actual:** "The Turning Point" lists 7 entries from its cover, title page and back cover (`FRIUOF CAPRA`, `AUTHOR OF THE
TAO OF PHYSICS`, ...). Spec 3.5 rule H6 keeps a size found on one page only, and the cover's 17-18 pt lines fall into
the chapter size cluster anyway. **Idea:** a page with no body-size text and headings of more than one size is a
display page and gives no TOC entry. **Risk:** it would also hit part-opener pages ("PART ONE" plus a title in another
size), so it needs a product decision and a second real book with such pages. Evidence: `.doc/26-12-18 PDF footnotes/`
`manual-check.md` Run 3.

### PDF: a one-page heading size between two multi-page levels gets the wrong level (2026-12-18)

**Actual:** chapter 12 of "The Turning Point" is set at 20 pt, while the chapter size cluster is 16-18 pt, so its
heading is level 3 instead of 2; the OCR junk `P-` (22 pt) and `i` (27 pt) also land in odd levels. **Idea:** a
one-page size between two multi-page levels joins the nearest lower one (spec 3.5). Remaining OCR glyph junk at
heading size (`cl^ tL> i`, `P-`, `— Lewis Thomas, President,`) is not filtered by any rule. Evidence: same run.

### PDF reader: small DRY and SOLID leftovers (2026-12-18)

Low. From `.doc/26-12-18 PDF footnotes/dry-solid.md`, to do only when the files are touched anyway:

- **D5:** the symbol set `* ** † ‡` of footnote labels and marks is written three times (`PdfFootnotes.cs:28,71`,
  `PdfFootnoteMarks.cs:22`). One definition. No scenario covers `‡` or a `**` glued to a word: add one with the change.
- **D6:** `PdfBookReader.Paragraphs` mixes the preparation pipeline with the page-join state machine, and `SplitPage`
  holds the heading-run assembly. Split into private methods (no new class); name the numbers 0.5, 0.75 and 0.8 in that
  area.
- **D7:** the basis letters of a line (`sized`, else all letters) are computed twice in `PdfLayoutReader` (`:112-116`,
  `:121-124`). One helper.
- **D8:** the chapter position `(int Chapter, int Paragraph)` is spelled out in six signatures; `DocxReader` and
  `MarkdownReader` discard the new third element of `HeadingChapters.Build`. A named record.
- **D9:** some pipeline steps mutate the page lists in place, others return new lists. Only worth stating once, in
  `Prepare`, if D6 is done.

## Waiting for a manual check

What is left needs the tray, Explorer or Visual Studio:

- **Tray** (`.doc/26-12-07 Translation queue/` task 15, `.doc/26-12-09 Version display/` task 9,
  `.doc/26-12-11 Small fixes 2/` task 9): exit confirmation while a start time waits; the tooltip's version line and
  `done ~HH:mm`.
- **Version display**, same task 9: a Visual Studio rebuild after a new marker (`dotnet build` picks it up).
- **Real end-to-end run**, `.doc/26-12-05 BookTranslator app/` task 27: `Start with Windows`; "Re-run from scratch" on
  a real OneDrive folder (passed with read-only folders).
- **Drag and drop a book**, `.doc/26-12-06 Drag and drop book/` task 12: a multi-file drop with a duplicate, then a
  single duplicate drop (the old row still shows "Don't create"); task 18: "Deleting…" without buttons, no navigation
  after leaving the page during an upload.
- **Atomic write**, `.doc/26-12-09 Atomic write access denied bug/` task 6: a full translation with the Run tab open
  until at least 50 chunks are saved, in a OneDrive-synced projects root; no "Access to the path is denied" in the log.
- **Output name and title**, `.doc/26-12-06 Output name and title/` task 10: edit the title and rebuild in the user's
  own app (old files gone). Also `.doc/26-12-06 Output path length bug/` `review.md`: open the output in Calibre with the
  OneDrive projects root.
- **XML translation**, `.doc/26-12-09 XML translation/` task 21, what the verdict did not cover: the review warnings,
  the output name, and the byte compare of an untranslated rebuild, in the app.
- **Clone project**, `.doc/26-12-18 Clone project/manual-check.md` step 11 (skipped, engine not started): press
  **Clone…** while a trial runs; the panel shows "A job is running for this project." and no project is created.

## Ideas

### Tag selection logic lives in `Projects.razor`, untested (2026-12-19)

Found in the tags test review (`.doc/26-12-19 Project folders/test-quality.md` C1, Q2, C3). The App has no test project,
so the toggling of tag chips (Untagged clears the tags and back), the query building, the 0-count chip for an unknown
selected tag, the "no match" wording and the parsing of the `untagged` value are covered only by the manual check; F1
(`?untagged=yes` killed the circuit) lived there. Seam: move the pure parts to Core (`TagSelection.Toggle`,
`ToggleUntagged`, `ProjectTags.ShownChips`, parse of the `untagged` text) and add scenarios under `Projects.TagFilter`
and `Projects.TagChips` (rule wording is the user's). The page keeps only `NavigateTo`. The same move would let the
`ProjectTagSteps.Filter` step call one shared composition instead of rebuilding the page's. Phase 1 when the tag UI
is touched next.

### Rename or delete a tag across all projects (2026-12-19)

Project tags (`.doc/26-12-19 Project folders/`) are edited per project only: the `×` on a chip removes a tag, a rename
is remove plus add on each project. Out of scope for v1 on purpose; wait to see how often a global change is needed.
If it is: an action on each Projects-tab chip. Rename merges with a tag that becomes equal ignoring case. Needs one
lock over all projects and a decision about running or queued projects (tags are not read by jobs, so probably none).
Starts with Phase 1 after the tags PR is merged (same files).

### Same source and target language: only convert the book to EPUB (2026-12-12)

User's idea: a "Convert only" choice that does not translate, only converts the book to EPUB (first thought of for a
project whose source and target language are the same).

Likely base: the existing readers and the EPUB writer, with each chunk's source text taken as its output, so no model
or engine is needed.

Open questions:
- Trigger (decided 2026-12-12): an explicit "Convert only" choice. It is offered whatever the language
  settings are and does not change them by itself (the user may, when asked, see "EPUB language"); equal languages
  alone do not switch translation off.
- Title and glossary: keep the source title (no proposed translation), and ignore the glossary?
- EPUB language (decided 2026-12-13): when the language setting differs from the source's own language, ask; the user
  sets what they want and the conversion goes on. When the source declares no language (expected for PDF, `.md`),
  always ask whether the "From" language is correct.
- Output name: what replaces the `<name>.hu` style when nothing was translated?
- String tables (`.xml`): refuse, or nothing to do?
- Quality: conversion shows the reader's flaws unchanged (PDF paragraphs, footnotes); is that acceptable?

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
chapter headings. Test book: "The Turning Point" (no bookmarks; `C:\=Download\eBook\`); headings come from `Reading.PdfHeadings`
(`.doc/26-12-12 PDF reading/`). Needs its own feature folder (Phase 1).

### Subtitle translation: SRT and other subtitle formats (2026-12-11)

User idea: translate subtitle files, `.srt` first, other subtitle types too.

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

Footnote marks `[^n]` are carried through the chunks, and headings are read and feed the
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

### A translated PDF that corresponds to the source PDF (2026-12-06)

The table of contents part is done (`.doc/26-12-11 Input formats/`). Left: the translated PDF.

Open questions:
- PDF: is a reflowed PDF enough (calibre's `ebook-convert` is installed on this machine), or must it keep the
  source layout? The latter is much more work: a PDF holds positioned text, not paragraphs or headings.

### Drop files on a project's tabs (2026-12-06)

Open questions:
- Which drops: a glossary file on the Glossary tab, a new edition of the source book on the project page?
- Glossary: which file formats, and merge with or replace the current glossary?
- New source edition: what happens to the existing translation and the run state?

### Drag the output out of the app (2026-12-06)

Current state: the Output tab can rebuild and download the EPUB.

Open questions:
- Targets: Explorer, Calibre, FBReader?
- Chromium browsers support dragging a download link (`DownloadURL`); to be checked for the browser the app
  opens in. Other browsers would need a fallback (download button only).
- Overlaps with "Add translations to the Calibre and FBReader libraries": is drag enough, or is that still
  needed?

### Open a book from the Windows shell (2026-12-06)

Priority: low (user, 2026-12-06).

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

Small.

Open questions:
- Does the browser expose a file copied in Explorer to a paste event on the page (to be checked)?
- Same duplicate rule as drag and drop.

### Build a topic glossary from an existing translation (2026-12-05)

Request: given an English book and its Hungarian translation (a different book than the one to translate),
build a glossary for that topic, to be used when translating other books.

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

### Compare a full translation of the original with its clone (2026-12-18)

A project clone (`.doc/26-12-18 Clone project/`) copies only `trials/`, so the original's full translation (`chunks/`)
cannot be compared with the clone's new translation. Idea: "make this run a trial": copy or move the finished `chunks/`
of a project into `trials/<profileId>`, so the Trial tab shows it as a column. Needs a design (Phase 1): which chunks a
partial run gives, and whether a trial may hold every chunk of the book.

### Folders and subfolders on the Projects tab (2026-12-18)

User's idea: group projects in folders and subfolders on the Projects tab (for example by author, series or topic).

Open questions:
- Real folders under `projectsRoot` on disk, or a virtual grouping stored in `settings.json` (a project's folder name
  is its `slug`, and the slug is unique across the root)?
- Real folders: a project is then found by walking the tree, and a slug must stay unique over all of it; moving a
  project between folders is a folder move (refuse for a queued or running project).
- Virtual grouping: no file moves, but a project can be in one place only, or in several (tags)?
- UI: a tree with collapse, or breadcrumbs; drag a project onto a folder; the duplicate book check and the queue see
  all projects whatever the folder.
- Interplay with "Archive and restore projects to Google Drive" and with a project clone (the clone lands in the
  same folder as the original?).

### Buddhist Pilgrimage page footnotes missed: mark at 0.78 of the body size, limit 0.75 (2026-12-18)

"Buddhist Pilgrimage" has 2 page-bottom footnotes (pages 26 and 28) that the PDF footnote step does not link: their
marks are set at 0.78 of the body size, and the mark test accepts only up to 0.75. Found in `.doc/26-12-18 PDF endnotes/`
(`facts.md`, spec 1 out-of-scope list). Raising the limit risks taking small body text for marks, so it needs the
false-positive list of that feature and a second book.

### Notes chapter at the end with cross-chapter links (2026-12-18)

A "Notes" chapter at the end of a PDF book whose entries point to marks in several chapters is not linked to them as one
chapter's notes. Today an endnote list is paired by number with the marks of the book (`.doc/26-12-18 PDF endnotes/`,
spec 1 out-of-scope list); where the notes should go in the translation (one notes chapter, or the end of each source
chapter) is an open product decision.

### Endnote pairing can take a far run when the group's own run is damaged (2026-12-19)

Found in the manual check of the PDF endnotes. The pairing looks at the numbers only: a group takes the nearest following
run that fits (80% both ways), and a run that does not fit is skipped, not used up. When the group's own run is damaged
(cut short by another reader bug), the group skips it and takes a later run whose numbers happen to cover its marks. In
Dream Yoga, while the first run was cut to 6 notes, the group of 16 marks took the run of 14 notes two chapters later
(88%/100%): wrong links, and the groups in between lost their runs. Idea: a group may skip a run only when it is clearly
not its own, e.g. the skipped run lies in the same section as the group (no group between them), or the page distance
between the group's last mark and the run is bounded by the distance to the next group. Needs a measured example
besides the repaired Dream Yoga: Wallace "Dreaming Yourself Awake" (OCR scan with endnotes) has one, once the OCR
middle dot in a label (`4· text`) is accepted: the 6 marks of a middle chapter take the 6 notes of chapter 1 (83%/83%).
Fix this before accepting the OCR dot in `PdfFootnotes.Label`. The unit test can build one from hand-made groups and runs.
Tried and dropped (2026-12-19): matching all groups and runs as a whole (in order, one to one, most linked notes wins) fixes
the hand-made case but on 15 library books moved +9 notes and -6: Suzuki "Lankavatara" 29->24 (a chain of five 1-2 note
pairs on pages 140-149 lost because a later 7-mark group links one more note than the 86% first group), Bodhi 32->31.
The objective needs a page-distance term; counting pairs first, or matching only the large (5+) pairs, did not help.

### Endnote pairing: small refactorings (2026-12-19)

From the DRY/SOLID review of the PDF endnotes (the report was removed after the merge; it is in git history, `.doc/26-12-18 PDF endnotes/dry-solid.md`). Optional, none blocks anything; do them with the pairing fix above, so `PdfEndnoteLinking` is edited once.
- One small record `EndnoteSlot(PdfEndnoteMark Mark, PdfEndnote Note, string Key, int K)` and one `Dictionary<(int,int,int), EndnoteSlot>` plus a `HashSet` of used slots in place of the parallel structures that `Finish` reads (about 30 lines, tests unchanged).
- A private `bool AtEdge(double left, double edge)` in `Finder`, so the tolerance rule has a name (3 lines).

### PDF: letter-spaced type, ornaments and split chapter labels (2026-12-18)

Found while fixing the page numbers (`.doc/26-12-18 PDF running heads/001 issue.md`). Letter-spaced type comes out as
single letters ("I N T E R L U D E", "S TA G E 1 : ...", "C O N T E N T S" in Wallace). An ornament line ("•••",
15 times in Wallace) becomes a paragraph of its own. A chapter label and its title become two paragraphs
("ChaPteR 2" / "The Chan School and the Song State" in Schlutter, small-caps glyphs). Three separate causes: decide
each on its own.

### PDF: flattened TOC pages (2026-12-18)

A table-of-contents page reads as one paragraph of titles and numbers (Schlutter, Magid; also the scenario "A number
in a table of contents page..." in `Reading.feature`). Decide whether to keep one paragraph per entry.

### PDF: broken glyph mapping (2026-12-18)

Some PDFs map glyphs to wrong characters: `�` in Magid, shifted codes `4(% $)3054%` in Schlutter, `????` and every word
doubled in the Milarepa file (garbled page numbers "uU"). Decide whether to detect and warn about unreadable text.

### The source title cannot be edited anywhere (2026-12-18)

Only the translated title is editable on the Source tab. A wrong source title (a sentence from the metadata that is
under 80 characters or has a colon, a hash-like file name used as the fallback) stays in `source.md` and on the
project card. Decide where an edit would live and whether it must also fix existing projects. See
`.doc/26-12-18 PDF title/facts.md`.

## Done

Finished items are not kept here: see the feature folders in `.doc/` and the git log.
