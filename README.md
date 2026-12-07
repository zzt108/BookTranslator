# BookTranslator

A Windows tray app that translates EPUB and PDF books with a language model running on your own computer.
It installs and runs [llama.cpp](https://github.com/ggml-org/llama.cpp)'s `llama-server`, and you use it in the
browser. The book text is not sent to a translation service.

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

`Start with Windows` and `Open the browser at start` are on the same page.

## Profiles

A profile is a model with its server and request settings. The built-in one is Qwen3.6-35B-A3B
(`Qwen3.6-35B-A3B-UD-Q6_K.gguf`). It cannot be edited: `Clone` it and change the copy, for example another file
of a Hugging Face repository, a local `.gguf` file, or `--n-cpu-moe` (raise it when the GPU runs out of memory).

## A book, from upload to EPUB

On the `Projects` page drop EPUB or PDF books, or click to choose them (up to 20 at a time). Each file is copied
into a new project; the original is not changed. A book that is already in a project is recognized by its content,
and the app asks before it creates another one. Then go through the project's tabs from left to right.

`Delete project…` on a project's page moves its folder to the Recycle Bin.

1. **Source.** Set the languages and `Save`. The translated title is proposed by the first trial or run, and you
   can edit it. Check the extracted text, especially for a PDF: a PDF has no real
   paragraphs, so they are guessed. A chunk is the piece of text sent to the model in one request.
2. **Glossary** (optional). One `Source = Target` pair per line, for names and recurring terms.
3. **Trial.** Translates the first chunks to judge the quality. `Run trial` continues where it stopped;
   `Re-run from scratch` deletes this profile's trial first, use it after changing the glossary.
4. **Run.** Translates the whole book, `Start now` or at a clock time. Finished chunks are saved, so a
   cancelled or interrupted run continues where it was. `Cancel` therefore works as a pause.
5. **Review** (optional). Source and translation side by side, chunk by chunk. Edit and `Save`, or
   `Translate again`. Chunks with a different number of paragraphs are flagged.
6. **Output.** The EPUB and a Markdown file, written at the end of a run and named after the language and the
   title. `Rebuild from the chunks` writes them again after corrections, or for an unfinished run.

If the languages, the chunk size, the glossary or the model settings change after a run started, the Run tab
lists the differences. Either restore the previous settings, or reset the run: the old chunks move to the
project's `archive` folder.

Languages: Czech, Danish, Dutch, English, French, German, Hungarian, Italian, Polish, Portuguese, Romanian,
Slovak, Spanish. Only a few have been tried with the model; judge yours with a trial.

## Overnight runs

Schedule the run on the Run tab and leave the app running. The computer is kept awake while a job waits or
runs. Closing a laptop lid can still suspend it, depending on the Windows power settings. One job runs at a
time.

## Monitoring

The `Dashboard` shows the engine state, VRAM, GPU and RAM use, the running job with its speed and remaining
time, the result of the last job, and unfinished runs that can be resumed. `Logs` shows the `llama-server` and
app logs.

## Where the data is

| Location | Content |
|---|---|
| `%LOCALAPPDATA%\BookTranslator\settings.json` | ports, engine build, projects root; restart after editing |
| `%LOCALAPPDATA%\BookTranslator\engine\` | installed llama.cpp builds |
| `%LOCALAPPDATA%\BookTranslator\models\` | downloaded models |
| `%LOCALAPPDATA%\BookTranslator\profiles\` | your own profiles |
| `%LOCALAPPDATA%\BookTranslator\logs\` | app and `llama-server` logs |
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

- Headings, images, formatting and the source's table of contents are not kept. The table of contents of the
  output lists the beginning of each chapter.
- The authors of the output come from the source book's metadata and cannot be edited.
- Scanned PDFs are not supported (no OCR).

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
