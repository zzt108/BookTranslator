# BookTranslator

A Windows tray app that translates EPUB, PDF, Word (`.docx`), Markdown and plain text books, and game string tables (XML), with a language model
running on your own computer. It installs and runs [llama.cpp](https://github.com/ggml-org/llama.cpp)'s
`llama-server`, and you use it in the browser. The book text is not sent to a translation service.

**[User's guide](docs/user-guide.md)**: start here. It walks through a translation, the languages, supporting
sources and the review.

![The browser, the tray app and llama-server all run on your computer; the internet is used only to download the engine and the model](docs/images/architecture.svg)

- Long jobs are safe to interrupt: every finished chunk is saved, and a run continues where it stopped.
- Several books can be queued and left to run overnight.
- A short trial on the first chunks lets you judge a model, a language pair or a glossary before the full run.
- An answer cut off at the length limit is never saved as if it were complete, so a sentence cannot silently lose
  its end that way. The app does not detect words the model itself leaves out.

## Requirements

- Windows 11 x64.
- .NET 10 SDK to build it (there is no installer).
- Disk space for the engine and the model: the built-in model alone is 29.3 GB.
- An NVIDIA GPU is used when there is one; otherwise the CPU build of llama.cpp is installed (much slower).

The reference machine has an RTX 4070 Laptop GPU (8 GB VRAM) and 64 GB RAM. There the built-in profile
translated at about 27 tokens per second.

## Build and start

```powershell
dotnet build BookTranslator.slnx
```

Then start `src\BookTranslator.App\bin\Debug\net10.0-windows\BookTranslator.exe`.

The app shows an icon in the notification area and opens `http://127.0.0.1:5170` in the browser. It listens on
the loopback address only.

- Hovering the tray icon shows the app name and the running job's state; without a job, the engine's state
  and the last job's outcome.
- Closing the browser tab stops nothing. `Open` in the tray menu (or a double-click) brings the page back.
- `Exit` in the tray menu stops the job, the engine and the app; it asks first when a job is running. The
  icon disappears at once, the processes may need a few more seconds.
- Starting the app a second time opens the page of the running one.

## First start: Setup

1. **Engine.** `Check the latest build`, then `Install`. The app picks the CUDA variant that fits your graphics
   driver and says why. `Go back to build ...` returns to the previously installed one. You can use your own
   `llama-server.exe` instead, and the page shows the same installation as PowerShell commands.
2. **Model.** Choose a profile and `Download model`; an interrupted download continues. An existing `.gguf`
   file can be used instead.
3. **Test.** `Start the engine`, wait for `Ready`, then translate the test sentence.

Under `Your languages` you can record your native language and the other languages you know, each with a level
(A1–C2). You read a language when it is your native one or you know it at B2 or higher. Your languages are listed
first in every language selector, and they decide which supporting text a string table may keep (see
[String tables](#string-tables-xml)).

`Start with Windows` and `Open the browser at start` are on the same page.

## Profiles

A profile is a model with its server and request settings. The built-in one is Qwen3.6-35B-A3B
(`Qwen3.6-35B-A3B-UD-Q6_K.gguf`). It cannot be edited: `Clone` it and change the copy, for example another file
of a Hugging Face repository, a local `.gguf` file, or `--n-cpu-moe` (raise it when the GPU runs out of memory).

Each project chooses its profile on the Source tab. When a job needs another profile than the one loaded, the
app restarts `llama-server` with it; there is no global engine choice.

## A book, from upload to EPUB

On the `Projects` page use `Add books`, or drop EPUB, PDF, `.docx`, `.md`, `.txt` or XML files anywhere on the page (up to 20 at a
time). Each file is copied into a new project; the original is not changed. A book that is already in a project
is recognized by its content, and the app asks before it creates another one. The project list can be filtered
by name and sorted by name or creation date. Then go through the project's tabs from left to right.

![Project tabs: Source, Glossary (optional), Trial, Run, Review (optional), Output](docs/images/project-tabs.svg)

`Delete project…` on a project's page moves its folder to the Recycle Bin.

1. **Source.** Set the languages, the profile and the chunk size, and `Save`. The translated title is proposed
   by the first trial or run; the title and the authors (several separated by `&`, as in Calibre) are saved as
   soon as you leave the field, and an existing output is rewritten with them. Check the extracted text,
   especially for a PDF: a PDF has no real paragraphs, so they are guessed (see
   [PDF books](docs/user-guide.md#pdf-books)). A chunk is the piece of text sent to the model in one request.
2. **Glossary** (optional). One `Source = Target` pair per line, for names and recurring terms.
3. **Trial.** Translates the first chunks to judge the quality. `Run trial` continues where it stopped;
   `Re-run from scratch` deletes this profile's trial first, use it after changing the glossary.
4. **Run.** Translates the whole book: `Add to queue`, or `Schedule` it for a clock time. Finished chunks are
   saved, so a paused or interrupted run continues where it was.
5. **Review** (optional). Source and translation side by side, chunk by chunk. Edit and `Save`, or
   `Translate again`. Chunks with a different number of paragraphs are flagged. A string table also has
   `Check translation` and `Translate open lines again`, see [String tables](#string-tables-xml).
6. **Output.** The EPUB and a Markdown file, written at the end of a run and named after the language and the
   title. Footnotes become linked notes in the EPUB and `[^n]: text` in the Markdown, and the EPUB's table of
   contents follows the source's, translated. `Rebuild from the chunks` writes them again after corrections, or for an unfinished run.

If the languages, the chunk size, the glossary or the model settings change after a run started, the Run tab
lists the differences. Either restore the previous settings, or reset the run: the old chunks move to the
project's `archive` folder.

Languages: Chinese, Czech, Danish, Dutch, English, French, German, Hungarian, Italian, Polish, Portuguese, Romanian,
Russian, Slovak, Spanish. Only a few have been tried with the model; judge yours with a trial. In a Chinese source,
each Chinese character counts as one word for the chunk size.

## The queue and overnight runs

![The queue runs full runs one after another; a trial or Translate again steps in between two chunks](docs/images/queue.svg)

Full runs go into one queue and run one after another; one job runs at a time. The queue is shown on the
Dashboard: move books up or down, `Remove`, `Retry` a failed one, `Pause queue`, or `Start now` to drop the
start time.

- The start time belongs to the queue, not to a book. `Schedule` on the Run tab adds the book and sets it.
- A book that fails stays in the list as failed and is skipped; the queue goes on.
- `Pause` stops the running book and pauses the queue. The finished chunks are kept; only the chunk in
  progress is lost.
- A trial or `Translate again` is never queued. During a full run it waits for the current chunk, runs, and then
  the same book continues.
- The queue is saved and restored at the next start: paused if it was running, still waiting if its start time
  is ahead.

For an overnight run, schedule it and leave the app running. The computer is kept awake while a job waits or
runs. Closing a laptop lid can still suspend it, depending on the Windows power settings.

## String tables (XML)

A string table is an XML file of `id` → text pairs that a program looks up its texts in. The supported format is
the Red Dead Redemption 2 language file used by the *Universal RDR2 String Translator* mod:

```xml
<StringTable>
  <String id="0x00056E38">~1~ stow</String>
</StringTable>
```

Upload the `.xml` like a book; an unexpected structure is refused at upload with the reason. The project works
the same way, with these differences:

![String table flow: distinct texts, numbered batches, strict check, output XML with the same structure](docs/images/string-table.svg)

- Each distinct text is translated once; texts without a letter are copied unchanged.
- The texts go to the model in batches of numbered lines. The answer is checked strictly: complete numbering,
  not cut off, and the game's control codes (`~1~`, `~z~`, `~sl:0.0:3.5~`, …) kept. A bad answer is asked again
  only where needed (when only some lines lost their number, those are asked alone and the rest of the batch is
  kept), and a string that keeps failing goes to the supporting sources, else keeps its source text
  with a warning; the run never fails on one string. Every retry is logged with its reason.
- A line that passes these checks can still be untranslated, so a run also asks a suspect line again alone: one left
  as its source (four words or more, ending like a sentence), one with the source in front of the translation, or
  one of three or more lines of a batch with the same translation.
- The Source tab has no title, author or PDF fields. Put the game's names and setting into the glossary.
- The Review tab shows numbered lines and checks them on `Save`.
- On the Review tab, `Check translation` lists the suspect lines of what is already translated, and
  `Translate open lines again` asks only those again, each alone; the other lines stay as they are. A full run waits until
  the repair ends, and `Stop` keeps what is fixed. A line that stays the same as its source keeps it with a warning,
  is listed as `translation failed` and is not asked again. `Edit` in a row changes that one line without opening its chunk. Rebuild the output
  afterwards.
- A listed line that is right as it is, for example a company name, can be kept with `Accept`: it stays on the list,
  marked `accepted`, and is not asked again while its translation stays the same. `Undo` takes the mark back. The
  acceptances are in `accepted.json` of the project folder. The check treats every run of whitespace, a no-break
  space included, as one plain space.
- The output is one `.xml` with exactly the source's ids, order and formatting; strings not translated yet keep
  their source text.

### Supporting sources

The same table often exists in other languages. On the Source tab, under `Supporting sources`, add such files (the same
format, any language) and order them with `Up` and `Down`. When a string cannot be translated from the project's
source, the app tries, in this order:

1. translate the text of the same id from each supporting source;
2. keep the text of a supporting source in a language you read (the one you read best), untranslated;
3. keep the source text.

Each of these lines gets a warning that says what happened. A supporting text is used only when it has the same
structural control codes as the source text. A text that several ids share takes the supporting text of the first id.
Adding or removing a supporting source does not stop a started run. On the Review tab the lines that kept a source or
supporting text are listed as `given up`; `Translate open lines again` asks them from the supporting sources only, and
`Accept` stops that.

A full RDR2 file (about 257,000 strings) takes days, so the queue's pause and resume matter here.

## Monitoring

The `Dashboard` has two columns. The wide one shows the work: the book being translated with its speed and
remaining time, the queue, and unfinished runs that are not queued. The narrow one shows the system: the engine
state and loaded profile (with `Stop`), VRAM, GPU and RAM use. `Logs` shows the `llama-server` and app logs.

The version, for example `v1.16 · 2026-12-10 09:30 UTC`, is shown at the right end of the menu bar and in the
tray tooltip.

## Where the data is

| Location | Content |
|---|---|
| `%LOCALAPPDATA%\BookTranslator\settings.json` | ports, engine build, projects root; restart after editing |
| `%LOCALAPPDATA%\BookTranslator\engine\` | installed llama.cpp builds |
| `%LOCALAPPDATA%\BookTranslator\models\` | downloaded models |
| `%LOCALAPPDATA%\BookTranslator\profiles\` | your own profiles |
| `%LOCALAPPDATA%\BookTranslator\logs\` | app and `llama-server` logs; `rejected\` holds string table answers refused for their numbering, with book text, kept 14 days |
| `Documents\BookTranslator\<project>\` | one folder per book: source, glossary, chunks, trials, output |

Setting the environment variable `BOOKTRANSLATOR_DATA` moves everything under `%LOCALAPPDATA%\BookTranslator`
to another folder.

## Troubleshooting

- **The app port is in use.** Change `appPort` in `settings.json`.
- **The engine port is in use.** Another `llama-server` is probably running. Stop it, or change `enginePort`.
- **Out of memory.** Follow the suggestion shown with the error: usually a higher `--n-cpu-moe` or a smaller
  context size, in a cloned profile.
- **The engine does not start.** Look at `Logs`.
- **The setup does not see files that were downloaded earlier.** If the app was started from inside a packaged
  (Microsoft Store style) application, Windows may have redirected what it wrote under `%LOCALAPPDATA%` into
  that application's own folder under `%LOCALAPPDATA%\Packages\`. Start the app from Explorer.

## Limitations

- Images and formatting are not kept. Footnotes and the source's table of contents are, for EPUB, Word and
  Markdown books (PDF: footnotes as far as they can be recognised, bookmarks or else headings); a plain text book has neither, and the table of contents of
  its output lists the beginning of each chapter.
- A newer app version may read a book differently. A PDF run started with the earlier PDF reader has to be reset
  before you can continue, review or rebuild it; its output files stay as they are.
- Scanned PDFs are not supported (no OCR).
- PDF paragraphs, headings and footnotes are guessed. On scans a footnote mark can be missed (the note is then written
  at the chapter end without a link), and a cover or title line can end up in the table of contents. Chinese PDFs have
  not been tried on a real book.
- Only the RDR2 string table format is supported. A book has one source file; a string table can have supporting
  sources.

Ideas and open issues are collected in [.doc/plans-issues.md](.doc/plans-issues.md).

## Development

```powershell
dotnet test BookTranslator.slnx
```

| Folder | Content |
|---|---|
| `src/BookTranslator.Core` | all logic, no Windows or UI dependency |
| `src/BookTranslator.App` | host, tray icon, Windows implementations, Blazor pages |
| `tests/BookTranslator.Specs` | Reqnroll feature files and step definitions |
| `.doc` | specifications, task lists and reviews, one folder per feature or bug |
| `docs` | the [user's guide](docs/user-guide.md); the diagrams of this README are in `docs/images` |
| `.version` | one empty `pr-<N>` marker per feature; the highest `N` is the version's feature number |

## Behaviour-driven development

The behaviour of the app is specified in Gherkin, and the specification is what the tests run. The stack is
[Reqnroll](https://reqnroll.net) on the NUnit runner, with AwesomeAssertions.

Each feature file in [tests/BookTranslator.Specs/Features](tests/BookTranslator.Specs/Features) groups its
scenarios under `Rule:` blocks. The title of a rule is a stable ID, and its description states the rule in plain
English:

```gherkin
Rule: Projects.Duplicate
  A book is identified by its content, not its name: ...

  Scenario: The same content under another name is a duplicate
    Given the book "The Hobbit.epub" with content A was uploaded
    When the book "hobbit copy.epub" with content A is uploaded
    Then the book is already in the projects "the-hobbit"
    And the projects are "the-hobbit"
```

[.doc/rules-overview.md](.doc/rules-overview.md) is the list of all rules with their status and scenario count.
It is generated from the feature files, and a test fails when it is out of date. After changing a feature file,
regenerate it:

```powershell
$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }
```

For a new feature, the rules and their examples are agreed first (Example Mapping), then written as scenarios.

## License

[Apache License 2.0](LICENSE). The app downloads llama.cpp and the language model at run time; they are not part
of this repository and come under their own licenses.
