# User's guide

How to get a translation out of BookTranslator, and what to do when something looks odd. Installation, the first
start and all settings are in the [README](../README.md).

## The short version

```text
Add the file ─► Source ─► Glossary ─► Trial ─► Run ─► Review ─► Output
                           optional                     optional
```

1. **Projects**: `Add books`, or drop an EPUB, PDF, Word (`.docx`), Markdown, plain text or XML file on the page.
   Open the new project. A long list? Give the projects tags and filter by them (see [Tags](#tags)).
2. **Source**: choose `From`, `To` and the `Profile` (the model), press `Save`, and check that the text was read
   correctly.
3. **Glossary** (optional): names and recurring terms, one `Source = Target` per line.
4. **Trial**: `Run trial` translates the first chunks only. Not happy? Change the glossary or the profile and
   `Re-run from scratch`.
5. **Run**: `Add to queue`, or pick a time and `Schedule`.
6. **Review** (optional): fix what is wrong.
7. **Output**: download the files. After any correction press `Rebuild from the chunks` first.

## Five words you will meet

| Word | Meaning |
|---|---|
| chunk | The piece of text sent to the model in one request. For a string table: a batch of numbered lines. |
| run | The translation of the whole file. Every finished chunk is saved. |
| trial | A translation of the first chunks, kept apart from the run. |
| queue | The runs that wait their turn. One job works at a time. |
| profile | A model with its settings. |

## Languages

Under **Setup**, `Your languages`, record your native language and the other languages you know, each with a level,
and press `Save`. They head every language selector. You read a language when it is your native one or you know it at
B2 or higher.

Only a few language pairs have been tried with the model, so judge yours with a trial.

### Translating from Chinese

- Choose `Chinese` as `From` on the Source tab before the first run.
- Each Chinese character counts as one word, a Latin word or a number as one, punctuation as none. The chunk size and
  the word count are therefore roughly in characters.
- Prefer an EPUB. In a PDF the paragraphs and headings are guessed, and this has not been tried on a real Chinese book.
- A very long passage without `。！？…` cannot be cut and goes to the model whole.
- A glossary helps with names and recurring terms.

## PDF books

A PDF holds text at positions on a page, not paragraphs, so the app guesses them. Check the text on the **Source** tab
before a run, and prefer an EPUB of the same book if you have one.

- **Page ends:** a paragraph that runs over a page end stays one paragraph.
- **Removed:** bare page numbers, running headers and footers (a line repeated at the top or bottom of nearby pages)
  and the `OceanofPDF.com` watermark.
- **Footnotes:** a note at the bottom of a page (smaller print, below a gap, starting with `*`, `†` or a number) leaves
  the running text. Its mark in the text becomes `[^n]` and the note becomes a paragraph at the end of the chapter, as
  in other formats. A note whose mark the reader could not find (a scan that lost it) is still written there, without
  a link.
- **Endnotes:** a list of numbered notes at the end of the book (or after each chapter) is paired with the marks
  in the text by their numbers, when the numbers fit well enough. Each paired note leaves the list, its mark becomes
  `[^n]` and the note becomes a paragraph at the end of the chapter, like a footnote. A note list that cannot be paired
  (no marks found, numbers that do not fit) stays as text.
- **Headings:** a line clearly larger than the body text is a heading; its size sets the level. A short line without
  a sentence end is also kept as a paragraph of its own.
- **Chapters:** the highest heading level the PDF uses starts a chapter. A PDF without such headings has a chapter
  every N pages (`PDF pages per chapter` on the **Source** tab, used only then).
- **Table of contents:** from the PDF's bookmarks; a PDF without bookmarks gets one from its headings.
- **What can go wrong:** on scans the reader may miss a footnote or endnote mark (the note is then unlinked or stays text) or take a cover,
  title or back-cover line for a heading. Tables and multi-column pages are read line by line. An index, a list or a
  poem without full stops can merge into one very long paragraph.
- **Scanned PDFs** (pictures of pages) are not supported.

## Word, Markdown and plain text books

- **Chapters:** in a Word or Markdown file the highest heading level it uses starts a chapter. Word headings are the
  built-in `Heading 1`…`9` styles (or a style with an outline level, also inherited from the style it is based on). A plain text file is one chapter.
- **Paragraphs:** in a plain text file a blank line separates paragraphs; a file without any has one per line.
- **Title and author:** from the Word document properties or the Markdown front matter (`title`, `author`); otherwise
  the file name. A Markdown file counts as having front matter only when its leading `---` block holds YAML lines. Word often writes your account name as the author: correct it on the Source tab.
- **Encoding:** `.md` and `.txt` files must be UTF-8 (or UTF-16 with its byte order mark). A file holding NUL characters (UTF-16 without a byte order mark) is refused too. Otherwise save the file as
  UTF-8 and drop it again.

## Footnotes and table of contents

- Footnotes and endnotes of EPUB, Word and Markdown books are kept. In the text a note is the mark `[^1]`, and the note
  itself is a paragraph at the end of its chapter. In the output EPUB the mark links to the note and back. Keep the
  marks as they are when you edit; a chunk that lost one gets a warning.
- The output EPUB has the table of contents of the source. Entries that differ from the heading they point to are
  translated in an extra last chunk, which is not part of the text.

## After updating the app

A newer version may read a book differently, and then the chunks of an old run no longer match it.

- **PDF:** a run started with the earlier PDF reader shows `PdfReader` among the changed settings. Continuing it,
  Review and `Rebuild from the chunks` are refused until you press `Reset run`. The old chunks move to the `archive`
  folder, and the output files already written stay as they are.
- **Other books:** finish or `Reset run` a run started with an earlier version before you continue it; a very old run
  cannot tell that its chunks have moved. If the app says the chunks changed and a setting caused it,
  `Restore previous settings` also works.

## Get another model

The built-in profile cannot be changed, so a new model needs a profile of its own. The model must be a `.gguf`
file, the format `llama-server` reads.

1. **Profiles**: press `Clone` in a profile's row. The copy opens for editing.
2. Type a `Name`, and the `Hugging Face repository` as `owner/name`, for example `unsloth/Qwen4-35B-A3B-GGUF`.
3. Press `List files` and pick a `Variant`. The number in the name (Q4, Q6, Q8) is the size of the compression:
   a higher one is usually more accurate and needs more disk space and memory.
4. Press `Save`.
5. Press `Download model` in the new profile's row. It can take hours. `Cancel` keeps the downloaded part, and the
   next download continues from there.
6. **Setup**: choose the profile, `Start the engine`, wait for `Ready`, and translate the test sentence.
7. Choose the profile on a project's **Source** tab, and judge it with a trial before a full run. A project that
   already ran keeps its profile: [clone the project](#clone-a-project) instead.

Good to know:

- A model split into several files is one entry in the list. The size shown is the total, and all parts are
  downloaded.
- Already have the file? Give its path in `Or a local .gguf` instead of the repository; there is nothing to
  download.
- A very new model may need a newer engine: **Setup**, `Check the latest build`, `Install` (the engine must be
  stopped).
- Some models need extra `llama-server` options, which go to `Extra server arguments`. The model's page on Hugging
  Face usually lists them. For Qwen4-35B-A3B, Unsloth's guide gives these, so that one large table of the model
  (the "engram") is read from the disk when needed:
  `--load-mode mmap --lazy-mode on -ot per_layer_token_embd=CPU`

## While it runs

- Closing the browser tab stops nothing. `Exit` in the tray menu stops everything.
- The `Dashboard` shows what is running. `Pause` stops the running book and pauses the queue; `Resume` continues.
- A stopped or interrupted run continues where it was. Only the chunk in progress is lost.
- The computer is kept awake while a job waits or runs, but closing a laptop lid can still suspend it.

## Review a book

The Review tab shows source and translation side by side, one chunk at a time. `Only with warnings` narrows the
list to the chunks marked ⚠. Correct the text and press `Save`, or press `Translate again` to ask the model once
more. `Translate again` replaces the whole chunk, your edits included.

## Add other languages of a string table

A game often ships the same table in several languages. They help with the lines the model cannot translate from your
source.

1. **Source** tab, `Supporting sources`: choose a file (same XML format, any language), set its language and press
   `Add`.
2. Order the files with `Up` and `Down`; the first one is tried first.

When a line cannot be translated, the app tries in this order: translate it from a supporting source, keep the text of
a supporting source in a language you read, keep the source text. Each such line gets a warning that says what
happened. Adding or removing a file does not stop a started run.

## Review a string table

A game's string table has too many lines to read them all, so let the app find the likely failures:

1. Press `Check translation`. The list shows the **suspect lines**: lines that are probably not translated. It
   changes nothing.
2. Press `Translate open lines again`. The model is asked again for the open lines, one by one.
3. Deal with what is left, line by line (see below).
4. On the Output tab press `Rebuild from the chunks`.

```text
suspect line ─┬─ open ───────────────► Translate open lines again ─┬─► gone from the list
              │                                                    └─► translation failed
              ├─ translation failed ─► Edit it yourself, or Accept it
              └─ accepted ───────────► nothing to do
```

### Why a line is listed

| Reason | The translation |
|---|---|
| `unchanged` | is the source text itself (a sentence of four words or more) |
| `source echoed` | starts with the source text and goes on |
| `repeated` | is the same sentence as at least two other lines of its chunk |
| `given up` | is the source text or a supporting source's text, kept because no translation succeeded |

`Translate open lines again` asks for a `given up` line from the supporting sources only; `Accept` stops that. A line
it then translates leaves the suspect list, and its chunk gets the warning `translated via <Language>`.

### Lines translated from a supporting source

Under the suspect lines, `Translated via a supporting source (n)` lists every line that a supporting source
translated, whether in the full run or in `Translate open lines again`. It shows the chunk, the line, the language,
the source text and the translation. The list is built from the chunk warnings, so it is still there after a restart.
It is not asked again: `Edit` a line you do not like and `Save`, and it leaves the list. Saving a whole chunk also
removes its lines from the list. A line can be in both lists, for example when it is also `repeated`.

A suspect line is not always wrong. A company name stays as it is, and three different sources can rightly have one
translation.

### What the last column says

| State | Meaning | What you can do |
|---|---|---|
| (empty) | **Open**: the next `Translate open lines again` asks for it. | Wait for that button, or `Edit` or `Accept`. |
| `translation failed` | The model was asked and gave the source back. It is not asked again. | `Edit` and type the translation, or `Accept` if the source is right as it is. |
| `accepted` | You said it is fine. | `Undo` takes that back. |

`Edit` changes that one line: type the translation (without the `[n]` number) and `Save`.

### You are done when

The summary above the list says `0 open`, and every `translation failed` line is one you can live with. Such a
line holds the source text in the output.

### Good to know

- `Translate open lines again` replaces an open line even if you typed it yourself. If your text is listed and you
  want to keep it, `Accept` it first.
- Prefer `Edit` in the list to `Save` of a whole chunk: saving a chunk removes its `translation failed` marks, so
  those lines are asked again.
- The check does not catch everything. Short lines and fragments left in the source language are not listed. Chunks
  marked ⚠ are worth a look too.
- A model sometimes drops the colon before the closing `~` of a subtitle timing code (`~sl:1.0~` for `~sl:1.0:~`).
  When the source proves which code was meant, the app puts the colon back and writes `restored n broken tokens` to
  the run notes. A code dropped altogether is not restored; the line is asked again as before.
- You can check and accept while the run is still going. `Edit` waits until no job runs for that project.

## Clone a project

To translate the same book with another model, clone the project instead of uploading the book again. Changing the
profile of a project that already ran would mix two translations in one book.

1. On the project page press `Clone…` (next to `Delete project…`). It is grey while the **Source** tab has unsaved
   changes: save or discard them first, because the clone copies the saved settings.
2. Pick the `Profile`. The `Title` follows it, for example `The Hobbit (Qwen)`; while another project has that title,
   a number is added (`The Hobbit (Qwen) 2`). You can type your own title; a warning shows if another project
   already has it.
3. Press `Clone`. The new project opens.

The clone gets the source (with the supporting sources), the settings, the glossary, the tags and the trials. It does not get
the run, the output or the archive: it starts with a fresh run and is not added to the queue. Because the source and
the chunk settings are the same, the **Trial** tab of the clone shows the original's trials next to the new
profile's trial. Cloning is refused while a job runs for the original.

## Tags

Tags group the projects, for example by author, series or customer. A project can have any number of tags.

- **Add a tag:** on the project page, above the tabs, type it in the `Add a tag` box and press Enter or `Add`. Under it, `Existing`
  lists the tags other projects use; click one to add it. A tag can have at most 40 characters; spaces at the ends are
  dropped. Tags that differ only in upper or lower case are the same tag (`Grof` and `grof`), but accents count
  (`Lelek` and `Lélek` are two tags).
- **Remove a tag:** press the `×` on it.
- Tags can be changed while a job runs for the project.
- A clone gets the tags of the original.

On the **Projects** tab:

- Above the list there is one chip per tag, with the number of projects that have it, for example `Grof (2)`.
  Click a chip to show only the projects with that tag; click another one to narrow further: only the projects
  that have **all** the selected tags stay. Click a selected chip again to drop it.
- `Untagged (n)` shows only the projects without tags. It clears the selected tags, and selecting a tag clears it. The chip is
  not shown when every project has a tag.
- The `Tags` column lists each project's tags. The `Filter by name` box works together with the chips.
- The selection is kept in the address of the page (`?tag=...`), so after opening a project the browser's Back
  button brings back the same list. The `Projects` link of the menu opens the list without a selection.

## What now?

| You see | Do this |
|---|---|
| `Translate open lines again` is grey | Press `Check translation` first. If the summary says `0 open`, there is nothing to ask. Otherwise another request is still running: wait. |
| `Edit` or `Save` is grey | A job runs for this project. Wait, or pause it on the Dashboard. |
| The output still shows old text | Output tab: `Rebuild from the chunks`. |
| "These settings changed since the run started" | `Restore previous settings` to continue, or `Reset run` to start over (the old chunks move to the `archive` folder). |
| "The PDF reader changed since the run started" | `Reset run` on the Run tab, then start the run again. `Restore previous settings` does not help here. |
| A book is marked failed in the queue | Read the message, fix the cause, then `Retry` in the row's menu on the Dashboard. |
| "Done: 122/122 chunks, 1 not translated." or a chunk warns "Not translated, the source text is kept" | The model gave no usable answer for that chunk. Add the book to the queue again (Run tab): only such chunks are asked again. To keep the source text, press `Edit` and `Save` on the Review tab. |
| "3 chunks in a row got no usable answer" | Add the book to the queue again (Run tab). If it stops again, check the profile with a trial; a changed model, prompt, temperature or thinking setting needs `Reset run`, which translates the whole book again. For a trial, try another profile. |
| The engine does not start | Look at `Logs`; see also Troubleshooting in the [README](../README.md#troubleshooting). |

## Where your work is

`Documents\BookTranslator\<project>\` holds the source, the glossary, the translated chunks and the output.
`Delete project…` moves the folder to the Recycle Bin. `Clone…` makes a new folder from it (see
[Clone a project](#clone-a-project)).
