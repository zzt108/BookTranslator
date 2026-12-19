# Rules overview

Generated from the feature files. Do not edit by hand: run the tests with UPDATE_RULES_OVERVIEW=1 to regenerate.

✅ 140 · ◐ 1 · ❌ 0 · ⛔ 0 · 🐞 0

## Chunking

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Chunking.WordCount | In Chinese text every Chinese character is one word, a run of other characters with a letter or a digit is one word, and punctuation is none. In every other language words are separated by white space. | ✅ | 1 | 7 |  | Chunking.feature |
| Chunking.ParagraphBoundaries | A chapter is cut into chunks of at most the chosen number of words, on paragraph boundaries. | ✅ | 1 | 3 |  | Chunking.feature |
| Chunking.LongParagraph | A paragraph longer than the limit is split after sentence ends, in Chinese also after `。！？…` without a space; a single sentence longer than the limit stays whole and its chunk is marked oversized. | ✅ | 4 | 6 |  | Chunking.feature |
| Chunking.TocLabels | The table of contents labels that differ from their target paragraph (footnote marks ignored; a label cut with an ellipsis matches the paragraph it begins) form an extra chapter after the last one, one label per paragraph, chunked like any chapter. When every label matches, there is no extra chapter. The extra chapter is never written into the body. | ✅ | 5 | 5 |  | Chunking.feature |

## Diagnostics

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Diagnostics.RejectedAnswerFile | A rejected answer is saved as one file named after its project, chunk, time and attempt, holding a header, what was asked and the answer as it came; files older than 14 days are deleted at start, and a failed save never stops a run. | ✅ | 7 | 8 |  | Diagnostics.feature |

## Engine

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Engine.ServerArguments | llama-server is started with the profile's GPU layers, CPU MoE layers, context size and template switch, on the loopback address, followed by the extra arguments. | ✅ | 5 | 6 |  | Engine.feature |
| Engine.ReleaseResolution | The installed build is the one the latest stable llama.cpp release names; when it names none, setup says so instead of guessing. | ✅ | 3 | 3 |  | Engine.feature |
| Engine.CudaVariant | The newest CUDA build that is not newer than the driver is installed; without a fitting one, the CPU build. | ✅ | 1 | 5 |  | Engine.feature |
| Engine.FailureDiagnosis | When llama-server stops, its log is read for the usual causes, each with a suggestion. | ✅ | 1 | 4 |  | Engine.feature |
| Engine.ServerLog | The server's output goes to the log view and to one log file a day; a server that has ended writes nothing more. | ✅ | 2 | 2 |  | Engine.feature |
| Engine.HealthStates | The engine is Starting, then Loading while the server says so, then Ready; a server that exits, does not get ready in time, finds its port taken or is given arguments the app refuses has Failed. A ready engine is restarted only when its model or server settings changed, starts do not overlap, and it is not started while a job runs. A stop ends the starts asked before it, not the ones asked after it, also a start whose server is still being launched: the engine is Stopped only after that server has been killed and has exited, and a launch that fails after the stop leaves it Stopped. | ✅ | 17 | 17 |  | Engine.feature |
| Engine.Activity | One engine install or model download runs at a time; the engine is not installed or switched while it runs and not started while a job runs; a test translation needs a ready engine; a cancelled download says that starting it again resumes it. | ✅ | 6 | 6 |  | Engine.feature |

## Files

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Files.AtomicWrite | A file is written whole or not at all: a short lock, such as a program reading the file, is waited out, and a lock that outlasts the wait fails the write with the old content and no half-written file left. | ✅ | 3 | 3 |  | Files.feature |
| Files.SharedRead | Reading a file the app writes never keeps the app from replacing it for longer than the read takes, and reads it the way the app always has, with or without a UTF-8 BOM. | ✅ | 3 | 3 |  | Files.feature |

## Jobs

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Jobs.Settle | When a full run ends, its queue entry follows how it ended: done when it succeeded, failed with its message when it failed, waiting at the head with the queue paused when it was paused or the app exited, and gone when it was removed; the queue then goes on with the next book unless it is paused. | ✅ | 6 | 7 |  | Jobs.feature |
| Jobs.StepAside | A trial, a retranslation or a repair is not queued: a running full run steps aside for it and continues afterwards. Only one of them runs or waits at a time, none starts while the app exits, and stopping one does not stop the queue. | ✅ | 8 | 8 |  | Jobs.feature |
| Jobs.Refusals | A full run, a retranslation or a repair with changed settings is refused at the button; a project's run settings are not restored or reset while its job runs; a missing project or profile is refused with its name. | ✅ | 5 | 7 |  | Jobs.feature |
| Jobs.EngineRestart | An engine that fails in the middle of a job is restarted once and the run continues from its chunk files; a second failure fails the job, and an engine that never got ready is not started again. | ✅ | 3 | 3 |  | Jobs.feature |
| Jobs.ExitQuestion | An exit asks first while a job runs or waits, or while the queue waits for its start time with a waiting book; otherwise it asks nothing. | ✅ | 5 | 5 |  | Jobs.feature |

## Languages

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Languages.Reads | The user reads a language when it is their native language or one of their other languages at level B2 or higher. | ✅ | 2 | 8 |  | Languages.feature |
| Languages.Profile | A profile names every language at most once, the native one included, and only languages the app offers; any other profile is refused. Settings without a readable profile have an empty one; the other settings stay. | ✅ | 4 | 13 |  | Languages.feature |
| Languages.SelectorOrder | Every language selector lists the native language first, then the user's other languages from the highest level down, equal levels alphabetically, then all other languages alphabetically. | ✅ | 3 | 3 |  | Languages.feature |
| Languages.LevelText | Every level is offered with its short description. | ✅ | 1 | 6 |  | Languages.feature |

## Meta

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Meta.FeatureStructure | Every feature file parses, and every scenario is inside a `Rule:`. | ✅ | 3 | 3 |  | Meta.feature |
| Meta.FeatureRuleIds | Every `Rule:` in the feature files is titled with an ID `<Area>.<RuleName>`, unique across all feature files. | ✅ | 3 | 3 |  | Meta.feature |
| Meta.RuleStatusDerived | A rule with scenarios is ✅, one without is ❌; `@partial` makes it ◐ and requires at least one scenario and a `Gaps:` line; `@deprecated` makes it ⛔ and allows no scenarios; `@defect` adds 🐞. | ✅ | 9 | 9 |  | Meta.feature |
| Meta.SingleCatalog | No rule ID is both in `.doc/rules.md` and in a feature file. | ✅ | 3 | 3 |  | Meta.feature |
| Meta.OverviewCurrent | `.doc/rules-overview.md` equals the overview rendered from the feature files (line endings ignored); `UPDATE_RULES_OVERVIEW=1` rewrites it. | ◐ | 3 | 3 | the UPDATE_RULES_OVERVIEW rewrite, the stale or missing file message and the line-ending normalisation are checked by hand only. | Meta.feature |

## Models

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Models.ResumableDownload | A download resumes where it stopped, starts over when the server cannot resume, and only a file of the right size and checksum is accepted. A download that does not fit on the disk with 10 % to spare is refused before it starts. | ✅ | 6 | 6 |  | Models.feature |
| Models.ModelLocation | A downloaded model lives under `models\<repo>\<file>`; a repository or file name that points outside the models folder is refused. | ✅ | 2 | 3 |  | Models.feature |
| Models.CatalogListing | A repository lists one entry per model variant: projector files and other files are left out, and the parts of a split model are one entry. | ✅ | 2 | 2 |  | Models.feature |

## Monitoring

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Monitoring.NvidiaSmi | GPU memory and utilization are read from nvidia-smi; a value it cannot report is shown as unknown, and no output means no GPU. | ✅ | 2 | 4 |  | Monitoring.feature |

## Output

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Output.Epub | The result is a valid EPUB 3: mimetype first and uncompressed, text escaped, one spine item per chapter, and a table of contents as `Output.Toc` gives it. | ✅ | 3 | 3 |  | Output.feature |
| Output.LanguageCode | The EPUB carries the ISO 639-1 code of the target language, or "und" for a language the app does not know. | ✅ | 2 | 5 |  | Output.feature |
| Output.FileName | The output files are named <language code> - <translated title> (<original title>); the part in brackets is left out when there is no translated title or it equals the original, characters a file name cannot hold are removed, and a name longer than 150 characters loses the bracketed part first. | ✅ | 4 | 10 |  | Output.feature |
| Output.PathLength | The full path of every file the output is written to, its temporary file included, stays within 240 characters: in a long output folder the name is shortened the same way as a name over 150 characters, but not below 30 characters; when even that does not fit, the files are still written and a warning says the folder is too long. | ✅ | 6 | 8 |  | Output.feature |
| Output.Metadata | The EPUB's title, and the Markdown heading, is the translated title, or the original title when there is none. | ✅ | 4 | 5 |  | Output.feature |
| Output.Authors | The EPUB lists the project's authors when it has any; otherwise the source book's authors, without placeholders such as "Unknown Author" or "Unknown". | ✅ | 6 | 12 |  | Output.feature |
| Output.Cleanup | After the output is written, only the EPUB and Markdown just written remain in the output folder; a file that cannot be deleted is left for the next rebuild, and other kinds of files are not touched. | ✅ | 5 | 5 |  | Output.feature |
| Output.Refresh | After the title or the authors are saved, the output is written again when the output folder already holds an EPUB; without one, nothing is written. | ✅ | 5 | 5 |  | Output.feature |
| Output.Toc | The EPUB table of contents follows the source's, nested by level. A label equal to its target paragraph's source text (whitespace ignored) is that paragraph's translation (when the chunk's translation has another paragraph count, only if the target opens the chunk, otherwise the source label); any other label is its translation from the label chunk. Without a source table of contents, every chapter gets one entry, as before. | ✅ | 12 | 12 |  | Output.feature |
| Output.Footnotes | The EPUB output renders a `[^n]` mark as a link to its note and a `[^n] text` paragraph at a chapter's end as that note, with a link back. A mark without a note, or a note without a mark, stays plain text. The Markdown output writes notes as `[^n]: text`. | ✅ | 4 | 5 |  | Output.feature |

## Projects

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Projects.Slug | A project is named after its file, or after its title when it is cloned: lower case, accents removed, other characters become hyphens, and a number is added when the name is taken. | ✅ | 2 | 8 |  | Projects.feature |
| Projects.Duplicate | A book is identified by its content, not its name: an upload whose content matches the book of one or more projects is reported as already in those projects and creates no project, unless the user asks for another one. Projects made before the content was recorded are recognized too. | ✅ | 5 | 5 |  | Projects.feature |
| Projects.Storage | A project lives in a folder named after its slug and keeps the uploaded book under a safe file name: no folder part, no invalid characters, only `.epub`, `.pdf`, `.docx`, `.md`, `.txt` or an `.xml` string table, which is checked when it is received. An empty file is refused, and so is a book that cannot be read or holds no text. A `.md` or `.txt` file that is not UTF-8 text (or UTF-16 with its byte order mark), or that holds a NUL character, is refused. A project loaded from a folder takes that folder's name. An upload is received into a temporary place first and becomes a project only when it is moved into its folder; an upload that is refused, discarded or left over from an earlier run leaves nothing behind. | ✅ | 13 | 34 |  | Projects.feature |
| Projects.Delete | Deleting a project moves its whole folder to the Recycle Bin under its own name, and the project is gone from the list; a project with a file in use, one that does not exist, or one whose folder from an earlier failed delete is in the way, is refused and nothing is moved. | ✅ | 5 | 6 |  | Projects.feature |
| Projects.AuthorList | The authors field separates authors with "&", as Calibre does: the parts are trimmed and blank ones dropped; a field with no author left means the authors of the source. | ✅ | 3 | 7 |  | Projects.feature |
| Projects.Metadata | Saving the translated title or the authors changes only that field of the saved project; a blank title and an empty author list are stored as none. | ✅ | 5 | 6 |  | Projects.feature |
| Projects.CreatedAt | A new project records when it was created. A project made before this was recorded takes the creation time of its folder; reading it does not change the project file, saving it keeps that time. | ✅ | 5 | 5 |  | Projects.feature |
| Projects.Sort | The project list is sorted by name or by creation date, either way round. Names are compared ignoring case; projects with the same name or date are listed by name, then by folder name, always A to Z. | ✅ | 3 | 6 |  | Projects.feature |
| Projects.Filter | The project list can be narrowed to the projects whose name contains the filter text, ignoring case, accents and spaces around the text. An empty filter shows every project. | ✅ | 1 | 7 |  | Projects.feature |
| Projects.Tags | A project has a list of tags. Spaces around a tag are removed and an empty tag is ignored; a tag that differs from one already on the project only in case is not added again, and the first spelling stays. A tag has at most 40 characters. A project's tags are shown in alphabetical order, ignoring case. A project without a `tags.json` file has no tags. | ✅ | 8 | 16 |  | Projects.feature |
| Projects.TagFilter | The project list can be narrowed to the projects that have every selected tag, ignoring case. "Untagged" shows only the projects without tags and cannot be combined with tags. The tag filter and the name filter apply together. | ✅ | 5 | 9 |  | Projects.feature |
| Projects.TagChips | The Projects tab shows one chip per tag in use, with the number of projects that have it. Tags that differ only in case are one chip, shown in the spelling most projects use (ties: the ordinally smaller). Chips are in alphabetical order, ignoring case. The "Untagged" chip shows the number of projects without tags; it is not shown when there are none. | ✅ | 4 | 4 |  | Projects.feature |
| Projects.BusyRefusal | While a job runs for a project, the project, its settings, glossary, supporting sources, translations, metadata and output cannot be changed; accepting or undoing a suspect line and changing the tags still works, and other projects are not affected. | ✅ | 8 | 18 |  | Projects.feature |
| Projects.SettingsLimits | A chunk has at least 50 words and a PDF chapter at least 1 page. | ✅ | 2 | 4 |  | Projects.feature |
| Projects.Clone | A project can be cloned with another profile: the clone has the source, the supporting sources, the glossary, the languages, the chunk settings, the translated title and the authors of the original, but its own name, profile, title and creation time. A blank title becomes "<title> (<profile name>)", with a number added while a project already has that title; a title the user types is kept as typed. The name is made from the title, with a number added when it is taken. The original is not changed. | ✅ | 9 | 14 |  | Projects.feature |
| Projects.CloneContents | A clone has the source, the glossary, the trials and the tags of the original, byte for byte, and nothing else: the run, its accepted lines, the output and the archive stay with the original, so the clone starts with a fresh run. | ✅ | 5 | 5 |  | Projects.feature |
| Projects.CloneRefused | A clone is refused, with nothing made, while a job runs for the original, for a profile that does not exist and for a project that does not exist; a copy that fails half-way leaves no new project behind and the original unchanged. | ✅ | 5 | 8 |  | Projects.feature |

## Queue

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Queue.Order | Waiting books start one at a time in list order; ↑ and ↓ swap a book with its neighbour; a book is in the queue at most once. | ✅ | 6 | 6 |  | Queue.feature |
| Queue.Failure | A book that fails stays in the list as failed with its message and is skipped; Retry, or adding it again, makes it waiting again where it stands. | ✅ | 8 | 8 |  | Queue.feature |
| Queue.Pause | Pausing the running book puts it back at the head and pauses the queue until it is resumed; removing the running book goes on with the next one; a queue without waiting books is never paused. | ✅ | 4 | 4 |  | Queue.feature |
| Queue.Schedule | A queue with a start time starts its first waiting book at that time; a new time replaces the old one, and setting a time ends a pause. | ✅ | 4 | 4 |  | Queue.feature |
| Queue.Restore | A saved queue is loaded paused if it was running, even when its book had stepped aside for a trial or a retranslation, or if the user paused it; it keeps a start time that is still ahead, pauses when its start time passed while the app was off, and keeps failed books failed. | ✅ | 8 | 8 |  | Queue.feature |
| Queue.Yield | A full run asked to step aside stops before its next untranslated chunk, keeping every finished chunk and writing no output, and its book is the next to continue, without pausing the queue. | ✅ | 3 | 3 |  | Queue.feature |

## Reading

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Reading.EpubParagraphs | Block elements of an EPUB page become paragraphs; head, style and script are dropped, line breaks become spaces and entities are decoded. | ✅ | 2 | 12 |  | Reading.feature |
| Reading.SpineOrder | Chapters follow the reading order of the EPUB spine; a spine entry without a manifest item is skipped; a href may be URL-encoded and carry a fragment. | ✅ | 3 | 3 |  | Reading.feature |
| Reading.PdfParagraphs | PDF text is rebuilt into paragraphs: bare page numbers and the OceanofPDF.com watermark are dropped, hyphenated words are joined, and a clearly short line that ends a sentence ends the paragraph. In Chinese text the Chinese sentence ends count, any line may start a paragraph, and lines are joined without a space. Where the lines of a page share a steady left edge, a clearly indented line starts a paragraph when the line before it ends a sentence and the line after it is back at the edge. On a page with a ragged left edge only the other rules apply. | ✅ | 15 | 22 |  | Reading.feature |
| Reading.PdfRunningHeaders | The zones above and below a page's body are set apart by a clear gap. A zone line whose text, digits ignored, stands in the same zone and in about the same size (within the book's own size wobble) on a page up to two pages before or after it is a running header or footer and is dropped from both pages; a chapter title above a smaller running header of the same words stays. A zone line of digits only is a page number and is dropped; a number outside the zones is the job of Reading.PdfPageNumbers. Position decides, not the line's place in the extracted text. Where the page has no such gap, its first and last line count as the zones. | ✅ | 14 | 14 |  | Reading.feature |
| Reading.PdfPageNumbers | A bare number of one to four digits in one of the first or last two lines of a page is a page number, and is dropped, when another page up to two pages before or after it has a number in an edge line (alone, or at the start or end of a longer line) that continues the same sequence: the number minus the page's place in the book is the same. A page loses at most one such number, and none when the zone rule already dropped a page number on it; with two candidates the one nearer the top goes. An isolated number, a number whose neighbours do not continue it and a number outside the two edge lines on each side stay. | ✅ | 19 | 19 |  | Reading.feature |
| Reading.PdfHeadings | A line clearly larger than the book's body text is a heading: a paragraph of its own, never joined; consecutive heading lines of one size are one heading. Its level follows its size: the largest size found on at least two pages is level 1, the next level 2; sizes that differ by no more than the book's own size wobble (at least a tenth of the body size) are one level. A size found on one page only is a heading of the lowest level; where no size is found on two pages, the sizes are levels from the largest down. A drop cap (one or two large letters at the start of a paragraph) is no heading: it is joined to the first word beside it without a space. The lines of a heading printed over several rows are read from the top row down, each row from left to right. A single short line without a sentence end that starts a paragraph, does not itself start in lower case and is not followed by a line starting in lower case is a heading: it is a paragraph of its own and is never joined with the text after it or across a page. Where the book has larger lines, such a short line is also a level below theirs, but only when it stands like a heading: it is not smaller than the body text by more than the book's own size wobble, no other line stands beside it in its row, and the lines right above and below it are no such short lines. The short lines of a table or a list, small print and an attribution beside a quote are no level. | ✅ | 23 | 23 |  | Reading.feature |
| Reading.PdfChapters | A PDF whose headings have levels starts a new chapter at the top level it uses, as in `Reading.HeadingChapters`; text before the first such heading is a chapter of its own. A PDF without such headings has a chapter every N pages (the "PDF pages per chapter" setting). | ✅ | 3 | 3 |  | Reading.feature |
| Reading.PdfPageJoin | A paragraph that runs over a page end stays one paragraph: the last paragraph of a page is joined with the first of the next page with text when it does not end a sentence and neither is a heading. A joined paragraph belongs to the page and chapter where it starts. Footnotes do not count: the join steps over them. | ✅ | 12 | 24 |  | Reading.feature |
| Reading.PdfFootnotes | A footnote of a PDF page leaves the running text: the lines at the bottom of the page that are clearly smaller than the book's body text, stand below a clear gap and start with a note label (`*`, `†`, a number with or without a point). Each label line starts a note; a note of several lines is joined. The note becomes one paragraph `[^n] text` at the end of the chapter, as in `Reading.Footnotes`. A small block below the gap without a label continues the last note of the page before, when that page ended with a note that is not yet a complete sentence. A block also needs a line of body-size text above it on its page, unless it continues an open note from the page before. A block that fails any of these tests stays in the running text. A note that no mark refers to is still written, at the end of the chapter, without a link. | ✅ | 11 | 11 |  | Reading.feature |
| Reading.PdfFootnoteMarks | A footnote reference in the body of a PDF page — a clearly smaller digit (raised, or on the baseline in a scan), or a `*` or `†` right after a word — becomes the mark `[^n]` when a note with that label belongs to it: a page footnote of the same page, or an endnote of the book's endnote list paired by number (`Reading.PdfEndnotes`); the k-th mark of a label goes with the k-th page note of that label. The numbers run through the book. A mark without a note stays as printed. | ✅ | 9 | 9 |  | Reading.feature |
| Reading.PdfEndnotes | Endnotes of a PDF — a notes list at the end of the book, labelled `1`, `2`, `3` … — are linked to their marks by the numbers alone. The digit marks of the body, in reading order, form groups (a group starts where the numbering restarts); each group is paired, in order, with the nearest following list of notes whose labels count up from 1. A pair is accepted only when at least 80% of the group's numbers find a note and at least 80% of the list's notes find a mark; a pair of fewer than 5 marks or notes is accepted only next to a larger accepted pair. An accepted note leaves its page and becomes the paragraph `[^n] text` at the end of the chapter, as in `Reading.PdfFootnotes`; its mark becomes `[^n]`. A list that fails any test stays in the running text, marks and all. | ✅ | 6 | 6 |  | Reading.feature |
| Reading.PdfEndnoteEnd | The heading lines right above the first note of an accepted list (no other text between) belong to the notes section: they are dropped when every note of the list is linked to a mark, and stay in the text otherwise. | ✅ | 2 | 2 |  | Reading.feature |
| Reading.SourceTitle | The book's title is the title in the source metadata (EPUB `dc:title`, PDF document title, DOCX `dc:title`, Markdown front matter `title`). A plain text source, and a Markdown source without a front matter title, has the file name as its title. An empty or placeholder title (Untitled with or without a number, Unknown, No title, Title, Document) gives the source file name instead, and a catalogue string joined by ` -- ` keeps only its first part; a placeholder left after the cut also gives the file name. Two more stand-ins give the file name too: a title that starts with the tool name "Microsoft Word - " (any case), and a title of 80 or more characters (text elements) that has no separator (a colon, a dash with a space on both sides, an opening bracket), which is a sentence in the title field, not a title. | ✅ | 6 | 40 |  | Reading.feature |
| Reading.PlainTextParagraphs | Plain text is split into paragraphs at blank lines; the lines of one paragraph are joined by a space and trimmed. A line holding only whitespace is blank. A text with no blank line at all has one paragraph per line. The whole file is one chapter. | ✅ | 2 | 9 |  | Reading.feature |
| Reading.SourceAuthors | The source's authors: EPUB `dc:creator` entries, the PDF author, DOCX `dc:creator`, the Markdown front matter `author` (one name or a list). A plain text source names none. | ✅ | 3 | 7 |  | Reading.feature |
| Reading.MarkdownParagraphs | Markdown becomes plain paragraphs: emphasis, link, list and quote marks are dropped and their text kept; images, code blocks, thematic breaks, HTML tags and the front matter (a leading `---` block of YAML-like lines) are left out; a line break inside a paragraph becomes a space. | ✅ | 1 | 15 |  | Reading.feature |
| Reading.DocxParagraphs | Every DOCX body paragraph with text is a paragraph; its text runs are joined, tabs and line breaks become spaces. Table cells are read in document order. Deleted tracked changes are left out, inserted ones kept. Word's own table of contents is left out. Headers, footers and comments are not read; footnotes follow `Reading.Footnotes`. | ✅ | 2 | 11 |  | Reading.feature |
| Reading.Footnotes | A footnote or endnote reference in an EPUB, DOCX or Markdown source becomes the mark `[^n]` in its paragraph, numbered from 1 through the book in reading order. The note's text becomes one paragraph `[^n] text` at the end of the chapter that refers to it; a note of several paragraphs is joined by spaces, and its back link is dropped. A chapter left empty by moving its notes away is dropped. | ✅ | 15 | 15 |  | Reading.feature |
| Reading.HeadingChapters | In a DOCX or Markdown source the top-most heading level the document uses starts a new chapter; the heading's text stays the chapter's first paragraph. Text before the first such heading is a chapter of its own. A document without headings is one chapter. A DOCX heading is known by its style's built-in name or outline level (own, or inherited from the style it is based on) or by an outline level on the paragraph itself, not by its style ID. | ✅ | 8 | 14 |  | Reading.feature |
| Reading.Toc | The source's table of contents: EPUB `nav`, else `toc.ncx`; every DOCX and Markdown heading; PDF bookmarks, or the PDF's headings when it has no bookmarks. Each entry has a label, a level and a target paragraph. A link into a file targets the paragraph holding that id (an id around several paragraphs: the first; an id between paragraphs: the next), a link to a file its first paragraph. An entry whose target is not in the book is dropped, its children kept one level up. A plain text source has none. | ✅ | 16 | 16 |  | Reading.feature |

## Run

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Run.SettingsDrift | A run is not resumed with settings that would change the translation without telling the user; resetting a run moves its chunks to the archive. A book's chunk layout is part of the run's settings; a run file written before books had one counts as unchanged. A PDF book's run records the version of the PDF reader; a run from before that was read by the first version. A run read by another version is reported, and its chunks are left alone until the run is reset. | ✅ | 23 | 23 |  | Run.feature |
| Run.Resume | A run translates the chunks that are not there yet and those that kept their source text; half-written files are removed; the output is written even when nothing was left to translate. | ✅ | 7 | 7 |  | Run.feature |
| Run.TrialLimit | A trial translates the first chunks of the book into a folder of its own, per profile. | ✅ | 4 | 4 |  | Run.feature |
| Run.RemainingTime | The remaining time and the finish time of a run are estimated from the time the model calls took per word so far; the time before the first request, such as the model load or the title proposal, is not counted. A repair estimates from the time per asked line. Nothing is estimated before the first chunk is done. | ✅ | 6 | 6 |  | Run.feature |
| Run.ScheduledStart | A run set for a time of day starts at the next occurrence of that time; the current minute starts now. | ✅ | 1 | 4 |  | Run.feature |
| Run.RetryLog | Every retry and every switch to asking strings one by one is reported with the chunk and the reason; the run's retry count counts only the retries. | ✅ | 6 | 6 |  | Run.feature |
| Run.BadAnswer | A book chunk without a usable answer after three tries keeps its source text with a warning, and the run goes on; its summary counts such chunks. Three such chunks in a row fail the job. A failure of the model server still fails the job. Translating one chunk again never replaces its translation with the source. | ✅ | 11 | 11 |  | Run.feature |

## StringTable

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| StringTable.UnknownFormat | An `.xml` is accepted only when a known string table format recognizes its root element; otherwise it is refused at upload with the root it has. | ✅ | 3 | 3 |  | StringTable.feature |
| StringTable.Rdr2Structure | An RDR2 string table is a `<StringTable>` root holding only `<String>` elements, each with a unique `id` as its only attribute and text without a line break as its only content. Anything else is refused at upload with the reason. | ✅ | 2 | 8 |  | StringTable.feature |
| StringTable.Rdr2RoundTrip | An RDR2 string table in the layout of the game files, read and written back without a translation, is byte-for-byte the source: declaration, indentation, line ends, final newline or none, escaping and order. | ✅ | 2 | 4 |  | StringTable.feature |
| StringTable.Rdr2Tokens | In an RDR2 string table, the dialogue mark `~z~`, the subtitle timings `~sl…~` and the numbered placeholders are structural tokens; every other `~…~` is a formatting token. | ✅ | 1 | 9 |  | StringTable.feature |
| StringTable.StructuralTokens | A translation keeps the source's structural tokens, as its format defines them, in any order; one that loses or adds such a token fails. | ✅ | 1 | 4 |  | StringTable.feature |
| StringTable.FormatTokens | A translation whose formatting tokens, as its format defines them, differ from the source's is kept with a warning. | ✅ | 1 | 2 |  | StringTable.feature |
| StringTable.TranslateOnce | A text that occurs under several ids is sent once, and every one of those ids gets its translation. | ✅ | 2 | 2 |  | StringTable.feature |
| StringTable.CopyWithoutLetters | A text with no letter outside its tokens is not sent to the model and appears in the output unchanged. | ✅ | 2 | 2 |  | StringTable.feature |
| StringTable.BatchLimit | Texts go to the model in source order, in batches of at most the chunk size in words and at most 40 texts; a longer text is a batch of its own. | ✅ | 4 | 6 |  | StringTable.feature |
| StringTable.NumberedLines | A batch is sent as numbered lines and its response must hold exactly the same numbers, once each and in order, with text the file can hold. A number is written with the digits `0` to `9`. | ✅ | 3 | 19 |  | StringTable.feature |
| StringTable.Salvage | A batch answer of two or more strings that fails the numbering but has as many lines as were asked, each starting with its own number, keeps its good lines; a line whose prefix lost its `]`, or whose text is empty or cannot be written, is asked alone, and the batch is not asked again. A string asked alone is never salvaged. | ✅ | 5 | 15 |  | StringTable.feature |
| StringTable.BentPrefix | In a model answer with as many lines as were asked, a line that starts with `[`, its own number and `>`, `~` or `\|` is read as if that character were `]`, unless a token of the string table starts there. The answer as it came is what gets saved when it is refused. An edit on the Review tab and a stored batch are never repaired. | ✅ | 8 | 17 |  | StringTable.feature |
| StringTable.RejectedAnswer | Every string table answer refused or salvaged for its numbering is handed over with its attempt, its reason, what was asked and the answer as it came; an empty, cut-off or token-differing answer is not. | ✅ | 7 | 9 |  | StringTable.feature |
| StringTable.Request | A batch request carries the string table rules, the format's notes and the glossary in the system message and only the batch's numbered lines in the user message, never a previous batch. | ✅ | 2 | 2 |  | StringTable.feature |
| StringTable.NoTitle | A string table run never asks the model for a title. | ✅ | 1 | 1 |  | StringTable.feature |
| StringTable.BatchRetry | A batch whose answer has broken numbering and cannot be salvaged is asked again at once, at most three times in all; a cut-off batch answer is not asked again; strings whose structural tokens differ do not make the batch be asked again. | ✅ | 7 | 7 |  | StringTable.feature |
| StringTable.Fallback | The strings a batch could not give are asked one by one, each at most three times in all; a string that still fails goes to the supporting sources, and without one keeps its source text, gets a warning, and the run goes on. Only a failure to reach the model stops the run. | ✅ | 6 | 6 |  | StringTable.feature |
| StringTable.SameIdsAndOrder | The output holds every id of the source exactly once, in the source's order. | ✅ | 1 | 1 |  | StringTable.feature |
| StringTable.EdgeWhitespace | A translation gets the leading and trailing whitespace of its source text, whatever the model put around it. | ✅ | 1 | 2 |  | StringTable.feature |
| StringTable.Untranslated | Strings whose batch is not translated yet, or whose stored batch is unreadable, keep their source text, so the output is always complete. | ✅ | 2 | 2 |  | StringTable.feature |
| StringTable.OutputName | The output is named after the source file with the From language's name replaced by the To language's name; without it, `<language code> - <name>.xml`. The name is never shortened. | ✅ | 2 | 7 |  | StringTable.feature |
| StringTable.OutputCleanup | After the output is written, other `.xml` files of the output folder are deleted; other files are left alone, and one that cannot be deleted is reported. | ✅ | 2 | 2 |  | StringTable.feature |
| StringTable.ReviewSave | An edited batch is saved only if its numbered lines are intact; a token difference is saved with a warning. | ✅ | 4 | 4 |  | StringTable.feature |
| StringTable.SuspectRetry | In a run, a suspect line of a batch answer is asked again alone and the other lines are kept; a suspect answer to a line asked alone counts as a failed attempt. | ✅ | 5 | 5 |  | StringTable.feature |
| StringTable.StoredCheck | The check of a stored translation lists every suspect line with its batch, line and reason, and marks an unchanged line that already kept its source text with a warning as translation failed. A line that kept a supporting text is listed as given up; so is a line that kept its source text when the project has a supporting source. A batch that is missing or unreadable is left out, and the check is refused when the batches changed since the run started. | ✅ | 10 | 10 |  | StringTable.feature |
| StringTable.Repair | Fixing a stored translation asks only its open lines: a suspect line is asked again alone and goes to the supporting sources if it still fails; a given-up line goes to the supporting sources only. A given-up line stays open until it is accepted. The other lines and their warnings stay as they are. A batch that became missing or unreadable since the check is left out. | ✅ | 17 | 17 |  | StringTable.feature |
| StringTable.SuspectLines | A translated line is suspect when it is its source unchanged although the source has four or more words and ends like a sentence (`.!?…。！？`); when it starts with a source of three or more words and goes on; or when it has three or more words and three or more lines of its batch have it. Any run of whitespace counts as one plain space. | ✅ | 7 | 26 |  | StringTable.feature |
| StringTable.Accepted | A suspect line the user accepted is listed as accepted and is not asked again while its stored translation is the one that was accepted; taking the acceptance back makes it open again. | ✅ | 6 | 6 |  | StringTable.feature |
| StringTable.LineEdit | A line edited by hand changes only that line and its warning, and a line that cannot be stored is refused. | ✅ | 7 | 10 |  | StringTable.feature |
| StringTable.SupportingUpload | A string table project accepts a supporting source of its own format in any language, unless the content is the same as the primary's or another supporting source's; the file name does not count. A book project accepts none. | ✅ | 11 | 13 |  | StringTable.feature |
| StringTable.SupportingList | Supporting sources keep the order the user gives them; a new one goes to the end, and a removed one's file is deleted. | ✅ | 2 | 2 |  | StringTable.feature |
| StringTable.SupportingPairing | A primary text gets, from each supporting source, the text of its first id in the primary file's order; nothing when that id is missing, when the text has no letter, or when its structural tokens differ from the primary text's. | ✅ | 1 | 7 |  | StringTable.feature |
| StringTable.SupportingTranslation | A string the primary source cannot give is translated from the supporting sources in their order; the first good translation is stored with a warning naming the source. | ✅ | 8 | 8 |  | StringTable.feature |
| StringTable.SupportingKept | When no supporting source gives a translation, the supporting text in the language the user reads best is kept, on equal levels the first in the list; when the user reads none of them, the primary text is kept. Both get a warning. | ✅ | 7 | 7 |  | StringTable.feature |
| StringTable.SupportingNoDrift | Adding, removing or reordering a supporting source, or changing the user's languages, does not stop a started run. | ✅ | 3 | 3 |  | StringTable.feature |
| StringTable.LostColon | In a model answer, a token written without the colon before its closing `~` is read as the source's structural token with that colon, when the source has more of the token with the colon than the answer and never has it without the colon. As many are restored as are missing, left to right. A token dropped altogether, a colon lost inside a token and a non-structural token are not restored. The answer as it came is what gets saved when it is refused. An edit on the Review tab is never repaired. | ✅ | 7 | 19 |  | StringTable.feature |
| StringTable.TranslatedViaList | The lines translated via a supporting source are listed with their batch, line, language and file, from the stored warnings, in batch and line order. A line that kept a supporting or its source text is not listed; an edited line, and every line of a chunk saved as a whole, leaves the list. A batch that is missing or unreadable, and an entry for a line outside its batch, are left out; the list is refused when the batches changed since the run started. | ✅ | 11 | 11 |  | StringTable.feature |

## Translation

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Translation.ResponseCleanup | Thinking blocks and surrounding space are removed from a response and it is split into paragraphs on blank lines; an empty response is an error. A response cut off at the length limit is an error too. | ✅ | 3 | 6 |  | Translation.feature |
| Translation.ParagraphCountCheck | A chunk whose translation has a different number of paragraphs than its source gets a warning; it is not translated again. | ✅ | 1 | 3 |  | Translation.feature |
| Translation.FootnoteMarks | A translated chunk should hold the same footnote marks as its source, each as many times; the order may change. A missing, extra or doubled mark gives a warning. | ✅ | 2 | 9 |  | Translation.feature |
| Translation.PromptStrategy | For any target language a chat model gets a system and a user message; the system message carries the glossary and, for a Hungarian target only, also the Hungarian dialogue rules. | ✅ | 2 | 3 |  | Translation.feature |
| Translation.Retry | A failed request is tried up to three times in all; only a failure of the model server waits 10 seconds before the next try, a bad answer is asked again at once. The last error fails the request. A cancelled job is not retried. | ✅ | 5 | 5 |  | Translation.feature |
| Translation.OutputLimit | A request allows the model at most one and a half times as many tokens as the text to translate has characters, a Chinese character counting as four, but at least 256; with thinking on it sends no limit. | ✅ | 8 | 14 |  | Translation.feature |
| Translation.PreviousContext | Each request carries the last two paragraphs of the previous chunk's translation as context, also when that chunk was translated earlier. After a bad answer, and after a chunk that kept its source text, the request carries none. | ✅ | 10 | 10 |  | Translation.feature |
| Translation.TitleLanguage | A translated title belongs to the project's language pair: changing the source or target language, by hand or by restoring a run's settings, clears it. | ✅ | 2 | 4 |  | Translation.feature |
| Translation.Title | A run that translates at least one chunk, a trial or the full run, first translates the book's title when the project has none yet; an answer that is not a single line, or is much longer than the original, is dropped. A book whose title is still a placeholder (see `Reading.SourceTitle`) gets no title request; the run's title note says to type the title by hand. Re-translations and runs that translate nothing leave the title alone. Retries of the title request are counted with the chunks' retries. | ✅ | 17 | 25 |  | Translation.feature |

## Tray

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Tray.StatusTooltip | The tray tooltip names the app, with its short version when there is one, then the running job's state; without a job, the engine's state, the queue's state and the last job's outcome. | ✅ | 14 | 35 |  | Tray.feature |
| Tray.TooltipLength | The tray tooltip never exceeds 127 characters; only the book title is shortened. | ✅ | 5 | 9 |  | Tray.feature |

## Version

| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
|---|---|---|---|---|---|---|
| Version.Number | The version reads "v<major>.<feature> · <date> UTC" in every culture, the short version "v<major>.<feature>". The feature number is the highest N among the .version/pr-<N> files (0 when there is none; other names are ignored); the date is the last commit's in UTC as yyyy-MM-dd HH:mm, seconds cut (the build time when git gives no usable commit date). A blank commit sha counts as none. The file version is <major>.<feature>.<yy*1000+day of year>.<HH*100+mm>. | ✅ | 7 | 23 |  | Version.feature |
