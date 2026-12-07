# Spec — Title and author

## 1. Context & Goal

Two backlog items, handled together because both concern the Source tab's metadata:

- **Bug:** the translated title typed on the Source tab is saved only by **Save**. Jobs read the project from
  `project.json` (`JobService.Load`), so a trial started without saving does not see the typed title, proposes its
  own and saves it.
- **Idea:** the project gets editable authors, and an edited title or author list reaches the finished output
  without a manual rebuild. This also closes the author part of the issue "Junk title and `Unknown Author` copied
  from the source metadata".

Agreed decisions (2026-12-07):

1. The translated title and the authors are **saved on change** (leaving the field or Enter), each field on its
   own, without re-reading the book. The other Source tab fields keep the **Save** button. Both fields are
   `disabled` while a job of this project runs and `readonly` while a metadata save is in progress (`readonly` keeps
   the focus and the tab order). Exception: while the tab's
   language pair differs from the saved one, the title is not saved on change (a hint says that **Save** saves it),
   because a title belongs to its language pair.
2. The project gets an `Authors` list. `null` means "from the source": the source's authors without placeholders such
   as `Unknown Author`. The field separates authors with `&`, as Calibre does; the separator is shown in the field's
   placeholder text and in its tooltip. `Anonymous` is not a placeholder (a real attribution for old texts).
3. After a metadata save the output is **rewritten automatically**, but only when the output folder already holds an
   EPUB and no job of the project runs. A trial writes no output, so there is nothing to refresh after one.

Phase 1 review (2026-12-07) changed: the save-and-refresh flow moved to Core (testable), the two fields are saved
separately, the title is not saved on change while the languages are unsaved, output writes are serialised per
project, and `Authors` normalises an empty list in its `init` accessor.

Out of scope (next up): an editable original title; other metadata (publisher, date, series, language); an
unsaved-changes warning for the other Source tab fields (languages, chunk size, PDF pages, profile).

## 2. Affected Files

Create:
- `src/BookTranslator.Core/Books/AuthorList.cs` — parse and format the `&`-separated field text.
- `src/BookTranslator.Core/Books/SourceAuthors.cs` — drop placeholder authors from the source metadata.
- `src/BookTranslator.Core/Projects/ProjectMetadata.cs` — save one metadata field into the stored project and
  refresh an existing output.

Modify:
- `src/BookTranslator.Core/Projects/TranslationProject.cs` — `Authors` property with a normalising `init`,
  `WithTitle` and `WithAuthors` methods.
- `src/BookTranslator.Core/Translation/ChunkedBook.cs` — `OutputBuilder.Write` picks the authors; new
  `OutputBuilder.HasOutput`.
- `src/BookTranslator.App/Services/ProjectService.cs` — `SaveTitleAsync`, `SaveAuthorsAsync` (idle check, per-project
  output lock, call into `ProjectMetadata`); `RebuildOutputAsync` takes the same lock; `SourceInfo` carries the usable
  source authors.
- `src/BookTranslator.App/Components/ProjectTabs/SourceTab.razor` — authors field, save on change for both metadata
  fields, read-only during a job and during a save, the language hint, result and error display.
- `tests/BookTranslator.Specs/Features/Projects.feature` — rules `Projects.AuthorList`, `Projects.Metadata`.
- `tests/BookTranslator.Specs/Features/Output.feature` — rules `Output.Authors`, `Output.Refresh`; changed
  description of `Output.Metadata`; its four author scenarios move under `Output.Authors`.
- `tests/BookTranslator.Specs/Steps/*` — steps for the new examples, where the existing vocabulary has none.
- `.doc/rules-overview.md` — regenerated.
- `.doc/plans-issues.md` — "A typed but unsaved translated title is lost", "Edited title and author written into the
  finished output" and "Junk title and `Unknown Author` copied from the source metadata" move to "Done"; a new entry
  for the unsaved-changes warning of the other fields.

## 3. Architecture & Data Flow

**Core (testable, no UI):**

```csharp
public static class AuthorList
{
    /// Splits at '&', trims, drops blank parts; null when nothing is left ("from the source").
    public static IReadOnlyList<string>? Parse(string? text);
    /// Joins with " & ".
    public static string Format(IReadOnlyList<string> authors);
}

public static class SourceAuthors
{
    /// The declared authors without placeholders ("Unknown Author", "Unknown", "Ismeretlen"; case and edge
    /// whitespace ignored). BookReader already trims and drops blank authors.
    public static IReadOnlyList<string> Usable(IReadOnlyList<string> declared);
}

public sealed record TranslationProject
{
    /// The authors in the output, in order; null = the usable authors of the source.
    /// The init accessor stores an empty list as null, so a JSON "authors": [] reads as null too.
    public IReadOnlyList<string>? Authors { get; init; }

    /// Only the translated title changes; trimmed, blank → null.
    public TranslationProject WithTitle(string? translatedTitle);
    /// Only the authors change.
    public TranslationProject WithAuthors(IReadOnlyList<string>? authors);
}

public sealed record MetadataSaved(TranslationProject Project, OutputFiles? Output);

/// Loads the stored project, changes one field, saves it, and rewrites the output when one exists.
/// The caller makes sure no job of the project runs and no other output write is under way.
public sealed class ProjectMetadata(IProjectStore store)
{
    public MetadataSaved SaveTitle(string slug, string? translatedTitle);
    public MetadataSaved SaveAuthors(string slug, IReadOnlyList<string>? authors);
}

public static class OutputBuilder
{
    public static OutputFiles? Write(ChunkedBook book, TranslationProject project, ProjectPaths paths);
    // authors = project.Authors ?? SourceAuthors.Usable(book.Book.Authors)
    /// True when the output folder holds an EPUB (any name, extension case ignored).
    public static bool HasOutput(ProjectPaths paths);
}
```

**App:**

```csharp
// ProjectService
public Task<MetadataSaved> SaveTitleAsync(string slug, string? translatedTitle);
public Task<MetadataSaved> SaveAuthorsAsync(string slug, IReadOnlyList<string>? authors);
// EnsureIdle(slug); await the project's output lock; Task.Run(() => metadata.SaveTitle(...)); release
public Task<OutputFiles?> RebuildOutputAsync(TranslationProject project);   // takes the same lock
// writes from the stored project (store.Load(slug) ?? project): a metadata save may have finished after the
// page took its snapshot
```

- `ProjectMetadata` loads the **stored** project and changes only one field. The tab's other, unsaved edits (a
  changed language, for example) and the other metadata field must not slip into `project.json` with it.
- **Output lock:** `ProjectService` keeps one `SemaphoreSlim(1, 1)` per project slug. Every output write outside a
  job takes it: the metadata saves and the Output tab's rebuild. Two quick saves therefore rebuild one after the
  other, and the second `DeleteOthers` never meets the first one's half-written files.
- `SourceInfo` gets `IReadOnlyList<string> Authors` (the usable source authors), so the tab can show them.
- **Source tab:**
  - Each metadata field uses `@bind` with its own `@bind:after` (`SaveTitleAsync`, `SaveAuthorsAsync`). Blazor's
    default `onchange` fires on blur or Enter, and only when the text changed.
  - The title field's save is skipped while `(_from, _to)` differs from the saved pair (same comparison as
    `WithLanguages`). A hint next to the field says that **Save** saves the title then.
  - The authors field is empty when `Authors` is null. Its placeholder text shows the usable source authors, or
    `Author One & Author Two` when there are none. The tooltip says: several authors are separated by `&`, as in
    Calibre; an empty field means the source's authors, without placeholders such as `Unknown Author`.
  - Both fields are `disabled` while `Jobs.IsBusyWith(slug)`, and `readonly` while one of their saves runs, so the
    focus and the tab order stay.
  - After a save the tab shows the rebuild's notes: not-deleted old files and the path note, the same way as on
    the Output tab.
  - **Save** keeps writing all fields, the two metadata fields included. It first awaits a pending metadata save:
    leaving a field by clicking **Save** fires `change` before `click`.
- **Language change:** `WithLanguages` still clears the translated title. The authors stay, because they do not
  depend on the language pair.
- **Run drift:** `RunFingerprint` does not contain the title or the authors, so a metadata save never causes a
  "settings changed" refusal.

SOLID: parsing (`AuthorList`), placeholder filtering (`SourceAuthors`), the one-field change (`WithTitle`,
`WithAuthors`) and the save-and-refresh flow (`ProjectMetadata`) are Core and testable. `ProjectService` only adds
what needs the App (the job check and the lock), and the tab only binds.

## 4. Edge Cases & Risks

- **A stale tab model.** `SourceTab.Project` is a parameter snapshot. `ProjectMetadata` merges into the stored
  project (`store.Load`), never into `Project with {...}`. Otherwise unsaved languages, the other metadata field or
  a title the run proposed meanwhile would be overwritten.
- **Languages changed but not saved.** The title is not saved on change; **Save** writes it together with the new
  languages. Without this, a title typed for the new pair would be stored under the old pair.
- **A job starts between the field change and the save.** `EnsureIdle` throws. The tab shows the error and keeps
  the typed text. The field is disabled from then on, and the text is not lost from view.
- **A race with a run's title proposal.** The run saves its proposed title only when the saved title is empty, and
  the UI cannot save during a job. The existing `OnChangedAsync` logic, where a field the user did not touch
  follows the saved value, stays. `_loadedTitle` is updated after every title save.
- **Leaving a field by clicking Save.** `change` fires before `click`, so the field's save is already under way;
  **Save** awaits it, so the full save cannot be overtaken.
- **Two saves in quick succession.** The fields are read-only while a save runs, and the per-project output lock
  serialises the rebuilds, the Output tab's included. A job is not covered by the lock: it cannot start while the
  metadata save holds the idle check, but a job started during a running rebuild is refused by nothing. The window
  is the rebuild's length (seconds) and a full run writes its output only at its end; accepted.
- **`&` inside a name.** "Smith & Jones" typed in the field becomes two authors. Calibre behaves the same; accepted.
  Source authors are not split. They come as a list from the metadata.
- **An author list that only holds placeholders.** `Usable` returns an empty list, and the EPUB has no
  `dc:creator`, as today for a source without authors.
- **An output file is open in another program.** The rebuild reports it through the existing `NotDeleted` path. The
  metadata save itself succeeds.
- **A rebuild error** (the source file is missing, for example): the metadata is already saved. The error is shown,
  and the next rebuild or run retries.
- **Old `project.json` files** have no `Authors`, so it reads as `null` = from the source. No migration is needed.
- **Null safety:** `Authors` is never an empty list. The `init` accessor normalises it, so it holds for
  `WithAuthors`, object initialisers and JSON reads alike.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (user, 2026-12-07).

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Projects.AuthorList` | New | `"Terry Pratchett & Neil Gaiman"` → `"Terry Pratchett"`, `"Neil Gaiman"` · `"  Le Guin, Ursula K.  "` → `"Le Guin, Ursula K."` · `"A && B"` → `"A"`, `"B"` · `""` → (null) · `" & "` → (null) · `"A"`, `"B"` formatted → `"A & B"` | — | `Projects.feature` |
| `Projects.Metadata` | New | stored From `"English"`, title `"A hobbit"` saved → From `"English"`, title `"A hobbit"` · title `"  A babó "` → `"A babó"` · title `"   "` → (null) · stored title `"A hobbit"`, authors `"C. G. Jung"` saved → title `"A hobbit"`, authors `"C. G. Jung"` · stored authors `"C. G. Jung"`, title `"A babó"` saved → authors `"C. G. Jung"` · a `project.json` with `"authors": []` → (null) | — | `Projects.feature` |
| `Output.Authors` | New | project `"Carl Gustav Jung"`, source `"Unknown Author"` → `"Carl Gustav Jung"` · project (null), source `"Unknown Author"` → (none) · source `"unknown"` → (none) · source `"Ismeretlen"` → (none) · source `"Unknown Author"`, `"C. G. Jung"` → `"C. G. Jung"` · source `"Anonymous"` → `"Anonymous"` · plus the four author scenarios moved from `Output.Metadata` (order, none, PDF, trimmed; `"Smith & Jones"` stays one author) | — | `Output.feature` |
| `Output.Metadata` | Changed | the title scenarios stay; the author scenarios move to `Output.Authors` | — | `Output.feature` |
| `Output.Refresh` | New | output holds `"hu - A hobbit (The Hobbit).epub"`, title saved as `"A babó"` → the folder holds exactly `"hu - A babó (The Hobbit).epub"`, `"hu - A babó (The Hobbit).md"` · authors saved with an output → the EPUB authors are the saved ones · no output folder → no file written · the output folder holds only `"notes.txt"` → no file written | — | `Output.feature` |

`Rule:` blocks (descriptions approved by the user, 2026-12-07, including the `Projects.Metadata` rewording from the
Phase 1 review, see below):

```gherkin
Rule: Projects.AuthorList
  The authors field separates authors with "&", as Calibre does: the parts are trimmed and blank ones dropped; a field with no author left means the authors of the source.

Rule: Projects.Metadata
  Saving the translated title or the authors changes only that field of the saved project; a blank title and an empty author list are stored as none.

Rule: Output.Authors
  The EPUB lists the project's authors when it has any; otherwise the source book's authors, without placeholders such as "Unknown Author" or "Unknown".

Rule: Output.Metadata   # changed: the authors part moves to Output.Authors
  The EPUB's title, and the Markdown heading, is the translated title, or the original title when there is none.

Rule: Output.Refresh
  After the title or the authors are saved, the output is written again when the output folder already holds an EPUB; without one, nothing is written.
```

`Projects.Metadata` wording change: "changes only these two fields" became "changes only that field" (each field is
saved on its own).

The scenarios drive `ProjectMetadata` and `OutputBuilder` with a `FileProjectStore` in a temporary folder, as the
existing project and output steps do.

Not covered by scenarios (UI and App, no seam in the specs project, which references Core only):

- the save on change, the read-only fields during a job or a save, and the skipped title save while the languages
  are unsaved;
- the refusal of a metadata save while a job runs (`ProjectService.EnsureIdle`) and the per-project output lock;
- the placeholder text, the tooltip and the language hint.

These go to a manual check in Phase 3:

1. Type a title without pressing Save and start a trial: the trial keeps the typed title and asks for none.
2. Change the target language without saving, type a title and leave the field: nothing is saved until **Save**.
3. Edit the authors with an existing output: the EPUB is renamed or rewritten, and Calibre shows the authors.
4. While a job runs, the fields are disabled.

## 6. Diagrams

Metadata save, from the field to the output (the title field; the authors field is the same with `SaveAuthors`):

```plantuml
@startuml
title Title save on change
actor User
participant "SourceTab" as Tab
participant "ProjectService" as Svc
participant "ProjectMetadata" as Meta
participant "OutputBuilder" as Out

User -> Tab : edit title, leave field
alt tab languages differ from the saved ones
  Tab --> User : hint, Save saves the title
else languages saved
  Tab -> Tab : fields readonly
  Tab -> Svc : SaveTitleAsync(slug, title)
  Svc -> Svc : EnsureIdle(slug)
  Svc -> Svc : take the project's output lock
  Svc -> Meta : SaveTitle(slug, title)
  Meta -> Meta : store.Load(slug).WithTitle(title)
  Meta -> Meta : store.Save(saved)
  alt output folder holds an EPUB
    Meta -> Out : Write(book, saved, paths)
    Out --> Meta : OutputFiles (notes)
  else no output yet
    Meta --> Meta : nothing written
  end
  Meta --> Svc : MetadataSaved
  Svc -> Svc : release the lock
  Svc --> Tab : MetadataSaved
  Tab --> User : saved, notes shown
end
@enduml
```

Which authors go into the EPUB:

```plantuml
@startuml
title Output.Authors
start
if (project.Authors set?) then (yes)
  :use project.Authors;
else (no)
  :take the source authors\n(already trimmed by BookReader);
  :drop placeholders\n(Unknown Author, Unknown, Ismeretlen);
endif
:EpubWriter writes one dc:creator per author;
stop
@enduml
```

Where the job reads the title (the bug and its fix):

```plantuml
@startuml
title Title seen by a job
start
:user types a title;
:field change saves it to project.json;
note right: before: only the Save button did this
:user starts a trial;
:JobService.Load reads project.json;
if (saved title empty?) then (yes)
  :run proposes a title and saves it;
else (no)
  :run keeps the saved title;
endif
stop
@enduml
```
