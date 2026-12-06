# Spec — Output file name with the language and the translated title

Input: `001 Output name.md`. Agreed in Phase 1 on 2026-12-06. Absorbs the backlog entry "Translated title next to
the original one". Done before the drag-and-drop feature (`.doc/26-12-06 Drag and drop book/`).

## 1. Context & Goal

Translations must be told apart from their originals in Calibre and FBReader. Today the output is
`output\<source file stem>.<code>.epub` (e.g. `The Hobbit.hu.epub`), its `dc:title` is the source's untranslated
title and it has no author.

Calibre and FBReader's library take the title, author and language from the EPUB's metadata, not from the file
name (Calibre also renames the file inside its library). So the goal has two parts:

- **Metadata:** `dc:title` is the translated title; `dc:creator` carries the source book's authors, so the
  translation sits next to the original under the same author in Calibre.
- **File name:** `<code> - <translated title> (<original title>).epub` / `.md`, e.g.
  `hu - A hobbit (The Hobbit).epub`, for Explorer and FBReader's file browser.

The translated title is proposed by the model in the first run that uses the model on the project (a trial or the
full run), so the user sees it early and can edit it on the Source tab. Not at project creation: the engine is not
running then, and the languages, profile and glossary are usually set only after the upload. Changing the
project's languages clears the translated title. Old output files with another name are removed after a rebuild.

Out of scope: `dc:subject` tags for Calibre, table of contents and layout, adding books to the Calibre / FBReader
libraries (backlog).

## 2. Affected Files

Modify:
- `src/BookTranslator.Core/Projects/TranslationProject.cs` — new property `TranslatedTitle` (`string?`) and
  `WithLanguages(from, to)`.
- `src/BookTranslator.Core/Books/Book.cs` — `Book` gets `Authors` (`IReadOnlyList<string>`, empty when unknown).
- `src/BookTranslator.Core/Books/BookReader.cs` — read `dc:creator` (EPUB) and `Information.Author` (PDF).
- `src/BookTranslator.Core/Books/EpubWriter.cs` — one `dc:creator` per author.
- `src/BookTranslator.Core/Translation/ChunkedBook.cs` — `OutputBuilder`: name, title, authors, cleanup.
- `src/BookTranslator.Core/Projects/ProjectPaths.cs` — `OutputFile(...)` replaced by a name from `OutputName`.
- `src/BookTranslator.Core/Translation/TranslationRun.cs` — translate the title before the first translated chunk
  (trial or full run).
- `src/BookTranslator.Core/Translation/RunRestore.cs` — restores `From` / `To` through `WithLanguages`.
- `src/BookTranslator.App/Components/ProjectTabs/SourceTab.razor` — "Translated title" field, cleared when the
  languages change.
- `tests/BookTranslator.Specs/Features/Output.feature` — rules `Output.FileName`, `Output.Metadata`,
  `Output.Cleanup` (new).
- `tests/BookTranslator.Specs/Features/Translation.feature` — rules `Translation.Title`, `Translation.TitleLanguage`
  (new).
- `tests/BookTranslator.Specs/Steps/*` — steps for the above (the existing `FakeLlmClient` answers the title).
- `.doc/rules-overview.md` — regenerated.
- `.doc/plans-issues.md` — "Translated title next to the original one" marked as done by this feature.

Create: `src/BookTranslator.Core/Books/OutputName.cs`.

## 3. Architecture & Data Flow

### Names

```csharp
public static class OutputName
{
    /// "<code> - <translated> (<original>)", file-name safe, at most 150 characters.
    public static string Stem(string languageCode, string? translatedTitle, string originalTitle);
}
```

- Both titles are trimmed; an empty or whitespace translated title counts as none.
- No translated title → `<code> - <original>`. A translated title equal to the original (ordinal, ignoring case) →
  `<code> - <translated>`, without brackets (`"  dune "` / `"Dune"` → `hu - dune`).
- Characters invalid in a Windows file name are removed; runs of whitespace become one space; trailing dots and
  spaces are trimmed (Windows drops them).
- Longer than 150 characters → the bracketed original is dropped first; still too long → the translated title is
  cut at 150 characters (on a whitespace boundary when there is one).
- An original title that is empty after cleaning → the source file stem (as `BookReader` already falls back to).
- The original title is `Book.Title`, the title stored in the source book (not the project's name in the app).

### Metadata

- `BookReader.ReadEpub`: every `dc:creator` in the OPF metadata, trimmed, empty ones skipped, in document order.
- `BookReader.ReadPdf`: `Information.Author` when not blank, as one author (not split on `;` or `,`).
- `EpubWriter.Write(path, title, langCode, authors, chapters)`: one `<dc:creator>` per author, escaped.
- `OutputBuilder.Write`: title = `project.TranslatedTitle` when set, else `Book.Title`; the same title goes into
  the Markdown heading and the EPUB's `nav`.

### Cleanup

After both files are written, `OutputBuilder` deletes every other `*.epub` and `*.md` in the output folder. A file
that cannot be deleted (in use, read-only) is skipped and logged as a warning; the next rebuild tries again. Other
file types are never touched.

Core has no logging, so "logged" means: reported in the result, logged by the App. `OutputFiles` gets
`IReadOnlyList<string> NotDeleted` (file names); `RunResult` gets `string? TitleNote` (why a title answer was dropped
or the request failed). `JobService` and `ProjectService.RebuildOutputAsync` write them to the log as warnings.
(Clarified in Phase 2, 2026-12-06.)

### Title translation

```csharp
// TranslationProject
public string? TranslatedTitle { get; init; }

/// The same project with new languages; the translated title is cleared when From or To changes
/// (compared ignoring case and edge whitespace), kept otherwise.
public TranslationProject WithLanguages(string from, string to);
```

In `TranslationRun.ExecuteAsync` (full run and trial, not `RetranslateAsync`):
- Right before the first chunk that the run actually translates, if `plan.Project.TranslatedTitle` is blank: build
  a request with the same prompt strategy, glossary, `From` and `To` as the chunks, `Source = Book.Title`, no
  previous context; send it through `RetryPolicy` like a chunk; its retries are counted in `RunResult.Retries`
  and the manifest, like the chunks' retries.
- Accept the answer when `ResponseCleaner.Clean` gives exactly one paragraph, without line breaks, and its length
  is at most 3 × the original title's length (minimum 30 characters, so very short titles can still grow).
  Otherwise drop it and log; the run goes on.
- An accepted title is saved at once: `project.json` gets `plan.Project with { TranslatedTitle = title }` (the
  UI cannot save a project while any of its jobs runs, trials included, so nothing is overwritten), and a full run
  uses it for its output. A trial writes no output; the title waits in `project.json` for the next output.
- The trial uses the profile under trial. A second trial with another profile finds the title already set and does
  not ask again; the user can clear the field to have the next run propose it again.
- A trial "from scratch" (Re-run) follows the same rule: it asks only when the title is blank.
- A failed title request (after retries) does not fail the run: logged, title stays blank.
- `TranslatedTitle` is not part of `RunFingerprint`: editing it never counts as a settings drift.
- `NeedsModel` is unchanged: a run that translates no chunk does not start the engine for the title.

### UI

`SourceTab.razor`: a "Translated title" input next to "Title", saved with the other settings (`ProjectService.Save`,
so not while a job runs). Hint: "Used for the output file name and the EPUB title. Filled in by the next trial or
full run when empty." Clearing it lets the next run propose it again. When the user changes "From" or "To", the
tab applies `WithLanguages` at once, so the field visibly empties before the settings are saved.

Not at project creation, and no "Suggest" button: either would need the engine (model load can take minutes) or
a new job kind for one short request, and at creation the languages, profile and glossary are still the defaults.

SOLID notes: `OutputName` is a pure function (easy to test with tables); `OutputBuilder` decides which title and
writes; `TranslationRun` only adds one request in front of its loop and reuses `TranslateAsync`'s path;
`WithLanguages` keeps the "a title belongs to a language pair" rule in Core, where it can be tested.

## 4. Edge Cases & Risks

- **Existing projects:** no `TranslatedTitle` → output named `hu - <original>.epub` until a trial or full run
  translates chunks again, or the user types a title; the old `<stem>.hu.epub` is removed by the next rebuild.
- **Title from a weaker trial model:** possible; the field is editable, and clearing it lets the next run ask again.
- **Languages changed after the title was set:** `WithLanguages` clears it; the next run proposes one in the new
  language. A title typed by hand is cleared too (it was for the old language); the user sees the field empty.
- **Languages changed by "restore settings" of a run (`RunRestore`):** goes through the same `WithLanguages`, so the
  rule holds there too.
- **Model answers with an explanation or quotes:** multi-line answers are dropped; surrounding quotes
  (`"…"`, `„…"`, `«…»`) are stripped before the checks.
- **Translated title equals the original** (a name like "Dune"): no brackets.
- **Titles with `:` `?` `/` etc.:** removed from the file name only; `dc:title` keeps them (escaped).
- **Reserved names** (`con`, `nul`…): cannot occur, the stem always starts with `<code> - `.
- **Output file open in a reader during rebuild:** writing the new file fails as today (same name) or succeeds
  (new name) while the old one is skipped by the cleanup; never an error from the cleanup.
- **Two projects with the same title and language:** same file names, but in different project folders; no clash.
- **Calibre:** an earlier import of the old EPUB stays in Calibre with the untranslated title; re-adding is the
  user's call (backlog: Calibre integration).
- **PDF author field with several names in one string:** kept as one author.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (agreed 2026-12-06). Rule descriptions below approved by the user on 2026-12-06.

**`Output.FileName` (new):** The output files are named `<language code> - <translated title> (<original title>)`;
the part in brackets is left out when there is no translated title or it equals the original, characters a file
name cannot hold are removed, and a name longer than 150 characters loses the bracketed part first.

**`Output.Metadata` (new):** The EPUB's title, and the Markdown heading, is the translated title, or the original
title when there is none; the EPUB lists the source book's authors.

**`Output.Cleanup` (new):** After the output is written, only the EPUB and Markdown just written remain in the
output folder; a file that cannot be deleted is left for the next rebuild, and other kinds of files are not touched.

**`Translation.Title` (new):** A run that translates at least one chunk, a trial or the full run, first translates
the book's title when the project has none yet; an answer that is not a single line, or is much longer than the
original, is dropped. Re-translations and runs that translate nothing leave the title alone. Retries of the title request are counted with the chunks' retries.

**`Translation.TitleLanguage` (new):** A translated title belongs to the project's language pair: changing the
source or target language, by hand or by restoring a run's settings, clears it.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Output.FileName` | New | "hu", "A hobbit", "The Hobbit" → "hu - A hobbit (The Hobbit)" | — | `Output.feature` |
| | | "hu", (null), "The Hobbit" → "hu - The Hobbit" | — | |
| | | "hu", "  dune ", "Dune" → "hu - dune" | — | |
| | | "und", "A hobbit", "The Hobbit" → "und - A hobbit (The Hobbit)" | — | |
| | | "hu", "Miért? A kérdés: igen.", "Why" → "hu - Miért A kérdés igen (Why)" | — | |
| | | "hu", 140 characters, "The Hobbit" → "hu - " + the 140 characters, no brackets | — | |
| `Output.Metadata` | New | translated "A hobbit", source "The Hobbit" by "J. R. R. Tolkien" → `dc:title` "A hobbit", `dc:creator` "J. R. R. Tolkien", Markdown heading "A hobbit" | — | `Output.feature` |
| | | no translated title, source "The Hobbit" → `dc:title` "The Hobbit" | — | |
| | | EPUB source with authors "Terry Pratchett", "Neil Gaiman" → two `dc:creator`, in that order | — | |
| | | EPUB source without `dc:creator` → no `dc:creator` | — | |
| | | PDF source with author "Ursula K. Le Guin" → `dc:creator` "Ursula K. Le Guin" | — | |
| `Output.Cleanup` | New | output folder has "The Hobbit.hu.epub", "The Hobbit.hu.md"; rebuild → only "hu - A hobbit (The Hobbit).epub" and ".md" | — | `Output.feature` |
| | | "The Hobbit.hu.epub" is open in another program; rebuild → it stays, the new files are written, no error | — | |
| | | output folder has "notes.txt"; rebuild → "notes.txt" stays | — | |
| `Translation.Title` | New | no translated title; full run translates chunks; model answers "A hobbit" → project's translated title "A hobbit" | — | `Translation.feature` |
| | | translated title "A babó"; full run → the model is not asked for the title; "A babó" stays | — | |
| | | no translated title; every chunk already translated; full run → no title request; stays blank | — | |
| | | no translated title; trial of 3 chunks; model answers "A hobbit" → project's translated title "A hobbit"; no output written | — | |
| | | model answers "A hobbit\n\nThis is the Hungarian title." → dropped; stays blank; the run translates the chunks | — | |
| | | source "Dune"; model answers 40 characters → dropped (limit max(3 × 4, 30) = 30) | — | |
| `Translation.TitleLanguage` | New | translated title "A hobbit", English → Hungarian; languages set to English → German → translated title blank | — | `Translation.feature` |
| | | translated title "A hobbit", English → Hungarian; languages set to " english " → "Hungarian" → "A hobbit" stays | — | |
| | | translated title "A hobbit", English → Hungarian; the settings of a run made English → German are restored → translated title blank | — | |

Not covered by scenarios: the Source tab field and its hint (UI); the warning log entries. Checked by hand in
Phase 3: run a short book end to end with the fake model and with Qwen, rebuild after editing the translated title,
add the EPUB to Calibre (title, author, language shown) and open it in FBReader.

## 6. Diagrams

```plantuml
@startuml
class OutputName <<static>> {
  +Stem(languageCode, translatedTitle, originalTitle) : string
}
class OutputBuilder <<static>> {
  +Write(book, project, paths) : OutputFiles?
}
class EpubWriter <<static>> {
  +Write(path, title, langCode, authors, chapters)
}
class Book {
  +Title : string
  +Authors : IReadOnlyList<string>
}
class TranslationProject {
  +TranslatedTitle : string?
}
class TranslationRun {
  +ExecuteAsync(plan, progress, ct) : Task<RunResult>
}
OutputBuilder ..> OutputName
OutputBuilder ..> EpubWriter
OutputBuilder ..> Book
OutputBuilder ..> TranslationProject
TranslationRun ..> OutputBuilder
TranslationRun ..> TranslationProject
note right of TranslationRun : trial or full run: translates Book.Title\nbefore the first translated chunk
note right of TranslationProject : WithLanguages(from, to)\nclears TranslatedTitle
note bottom of OutputBuilder : deletes other *.epub / *.md\nafter writing
@enduml
```

```plantuml
@startuml
start
:trial or full run starts;
while (next chunk?) is (yes)
  if (chunk needs translating?) then (yes)
    if (first translated chunk and no translated title?) then (yes)
      :translate Book.Title;
      if (single line and not too long?) then (yes)
        :save TranslatedTitle in project.json;
      else (no)
        :drop answer, log;
      endif
    endif
    :translate chunk;
  endif
endwhile (no)
if (full run?) then (yes)
  :write output named by OutputName;
  :delete other *.epub and *.md;
else (trial)
endif
stop
@enduml
```
