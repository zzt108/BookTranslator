# Spec — Drag and drop a book to create a project, and delete a project

Input: `001 Drag and drop.md`; project deletion added on 2026-12-06 (backlog entry "Delete projects that are no
longer needed"). Agreed in Phase 1 on 2026-12-06.

## 1. Context & Goal

Today the Projects page has an `InputFile` (an `<input type="file">` rendered by Blazor) that always creates a new
project, even when the same book is already in one. Goal:

- The "New project" card becomes a drop zone: a book (or several) dropped on it, or picked with the file picker,
  goes through one upload path.
- A book is identified by its content (SHA-256 of the file bytes), not by its name. A book that is already in a
  project is not turned into a project silently: the user chooses "Open existing" or "Create another anyway"
  (a second project of the same book is legitimate, for example for another target language).
- No JavaScript: the transparent `InputFile` stretched over the drop zone receives the drop natively.
- A project can be deleted from its page: the whole project folder goes to the Windows Recycle Bin, so it can be
  restored there (output included). Refused while a job of that project runs or is scheduled, or while a file of
  the project is in use.

Out of scope (separate backlog entries): clipboard paste, drops on a project's tabs, dragging the output out,
Windows shell entry points.

## 2. Affected Files

Modify:
- `src/BookTranslator.Core/Projects/TranslationProject.cs` — new property `SourceSha256`.
- `src/BookTranslator.Core/Projects/ProjectStore.cs` — `IProjectStore` and `FileProjectStore`: receive into a
  temporary place, find by content, create from / discard a received book, clear leftovers.
- `src/BookTranslator.Core/Platform/PlatformInterfaces.cs` — new interface `IFolderRecycler`.
- `src/BookTranslator.App/Services/ProjectService.cs` — upload flow returning "created" or "duplicate"; `DeleteAsync`.
- `src/BookTranslator.App/Components/Pages/Projects.razor` — drop zone, `multiple`, pending duplicates, dispose.
- `src/BookTranslator.App/Components/Pages/Project.razor` — "Delete project…" button and confirmation card.
- `src/BookTranslator.App/wwwroot/app.css` — drop zone styles (the app has no scoped CSS files).
- `src/BookTranslator.App/Program.cs` — clear leftover received books at start, after the single-instance check;
  register `IFolderRecycler`.
- `tests/BookTranslator.Specs/Features/Projects.feature` — rules `Projects.Duplicate` (new),
  `Projects.Storage` (changed), `Projects.Delete` (new).
- `tests/BookTranslator.Specs/Steps/ProjectSteps.cs` — steps for content, duplicates and deletion (a fake
  `IFolderRecycler` that records the folders it was given).
- `.doc/rules-overview.md` — regenerated.

Create:
- `src/BookTranslator.Core/Projects/ReceivedBook.cs`.
- `src/BookTranslator.App/Platform/ShellFolderRecycler.cs` — `IFolderRecycler` through the Windows shell.

## 3. Architecture & Data Flow

### Core

```csharp
/// A book copied into <projects root>\.incoming\<Id>\<FileName>, not yet a project.
public sealed record ReceivedBook(string Id, string FileName, string Sha256);

public sealed record TranslationProject
{
    // ...
    public string? SourceSha256 { get; init; }   // null for projects created before this feature
}

public interface IProjectStore
{
    Task<ReceivedBook> ReceiveAsync(string fileName, Stream content, CancellationToken ct);
    IReadOnlyList<TranslationProject> FindBySource(string sha256);
    TranslationProject CreateFrom(ReceivedBook book);
    void Discard(ReceivedBook book);
    void ClearReceived();
    Task<TranslationProject> CreateAsync(string fileName, Stream content, CancellationToken ct); // Receive + CreateFrom
    void Delete(string slug);
    // Load, Save, List, PathsFor unchanged
}

// Core/Platform: Windows-specific work behind an interface, like ISleepBlocker.
public interface IFolderRecycler
{
    /// Moves the folder to the Recycle Bin; never deletes it permanently. Throws when that is not possible.
    void Recycle(string folder);
}

public sealed class FileProjectStore(Func<string> projectsRoot, IFolderRecycler recycler) : IProjectStore
```

- `ReceiveAsync`: sanitizes the name as today (refuses anything but `.epub` / `.pdf` before writing a byte),
  creates `.incoming\<guid>\`, copies the stream there and computes SHA-256 in the same pass (`IncrementalHash`),
  returns the hash as lower-case hex. On failure or cancellation it deletes its `.incoming\<guid>\` folder.
- `FindBySource`: every project whose `SourceSha256` equals the hash. A project with no `SourceSha256` whose
  source file exists gets it computed and saved first (backfill, once per project). The save reloads the project
  right before writing and changes only `SourceSha256`, so a settings change made meanwhile is not lost.
- `CreateFrom`: makes the slug from the file name (as today), moves `.incoming\<guid>\` into
  `<slug>\source\` (`Directory.Move`, same volume), saves `project.json` with `SourceSha256`.
- `Discard`: deletes `.incoming\<guid>\`; a missing folder is not an error.
- `ClearReceived`: deletes `.incoming` entirely. Called once at app start.
- `.incoming` is not a valid slug (`ProjectSlug.IsValid`), so `List()` already ignores it.
- The `ReceivedBook.Id` is generated by the store (a GUID in "N" format) and validated before it is used in a
  path; it is never taken from the browser.
- `Delete`: `PathsFor(slug)` (refuses an invalid slug, as today); a folder without a loadable project is refused
  ("not found"). A `<slug>.deleting` folder (or file) left over from an earlier failed delete is refused with its own
  message naming it ("rename or remove `<slug>.deleting`"); nothing is moved. Then a probe for files in use: rename
  the folder to `<slug>.deleting` and back. Windows refuses to rename a folder while a file in it is open without
  delete sharing, so a failed first rename means "a file of this project is in use"; nothing is deleted. A failed
  rename back is retried (5 × 100 ms); if it still fails, the delete throws a message saying the project folder was
  left as `<slug>.deleting` and must be renamed back, and nothing is recycled. Then `recycler.Recycle(paths.Root)` with the original path, so a
  restore from the Recycle Bin puts it back under its own name.

### Windows (App/Platform)

`ShellFolderRecycler` calls `SHFileOperation` (`FO_DELETE`) with `FOF_ALLOWUNDO | FOF_NOCONFIRMATION |
FOF_SILENT | FOF_WANTNUKEWARNING`. `FOF_ALLOWUNDO` sends to the Recycle Bin; `FOF_WANTNUKEWARNING` makes
Windows ask before it would delete permanently (folder too large for the Recycle Bin, or a drive without one)
instead of doing it silently, which is what `FOF_NOCONFIRMATION` alone would do. A non-zero result or an
aborted operation throws. Not `Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory`: it cannot ask for the
"would be deleted permanently" warning.

### App

```csharp
public abstract record UploadResult;
public sealed record Created(TranslationProject Project) : UploadResult;
public sealed record Duplicate(ReceivedBook Book, IReadOnlyList<TranslationProject> Existing) : UploadResult;

// ProjectService
Task<UploadResult> UploadAsync(string fileName, Stream content, CancellationToken ct);
TranslationProject CreateAnyway(ReceivedBook book);
void Discard(ReceivedBook book);
Task DeleteAsync(string slug);   // EnsureIdle(slug) first, like Save; then store.Delete, off the circuit (Task.Run)
```

`UploadAsync` runs `ReceiveAsync`, then `FindBySource` (off the circuit, `Task.Run`, because a backfill can read
large files); no match → `CreateFrom` → `Created`; match → `Duplicate` (the received book stays in `.incoming`).

`Projects.razor`:
- The "New project" card is the drop zone; the `InputFile` (`multiple`, `accept=".epub,.pdf"`) is stretched over it
  and transparent; a CSS class highlights the zone while a file is dragged over it.
- Files are handled one after the other (at most 20 per drop; more is refused with a message, nothing uploaded).
- One file: `Created` → navigate to the project, as today; `Duplicate` → a card "This book is already in
  <title> (<From> → <To>)" with links to every existing project and the buttons "Open existing" (opens the first,
  discards the received book) and "Create another anyway".
- Several files: no navigation; a summary ("2 created, 1 already in a project, 1 refused") and the duplicates
  as a list, each row with "Don't create" (discards the received book, stays on the page; the existing projects are
  links) and "Create another anyway". Not "Open existing": opening one project would leave the other rows behind.
  Refused files are named with the reason.
- Each pending duplicate keeps the mode (one file or several) of the drop it came from, so a later drop does not
  change the buttons of earlier rows.
- The component implements `IDisposable`: pending duplicates are discarded when the page is left or the circuit
  ends; a duplicate that arrives after that (the upload loop was still running) is discarded at once.

`Project.razor`: a "Delete project…" button under the title (not in the project list, to avoid misclicks). It opens
a confirmation card: "Delete <title> (<From> → <To>)? The project folder goes to the Recycle Bin." with
"Delete" and "Cancel". After a successful delete the page navigates to the Projects page; a refusal is shown in the
page's `ErrorBox` and the project stays.

`Program.cs`: `ClearReceived()` after `SingleInstance.TryAcquire()` succeeded (a second instance must never clear
the running instance's pending books), before the web app starts.

SOLID notes: the store owns everything on disk (receiving, hashing, moving); `ProjectService` owns the decision
(created or duplicate); the page owns only the pending list and its lifetime. `CreateAsync` stays for callers
that always want a new project (existing tests) and is built from the two new steps, so there is one copy path.
Deletion follows the same split: the store checks the folder and hands it to `IFolderRecycler` (testable with a
fake in Core), `ProjectService` adds the "no job" guard, the Windows shell call stays in the App project.
`Program.cs` registers `IFolderRecycler` as `ShellFolderRecycler` and passes it to `FileProjectStore`.

## 4. Edge Cases & Risks

- **Unsupported type:** refused by name before anything is written; no `.incoming` folder is left.
- **Upload interrupted / too large / cancelled:** `ReceiveAsync` deletes its folder; no project, no leftover.
- **Pending duplicate never answered:** discarded on dispose; if the app crashes, `ClearReceived` at the next start.
- **Leftovers and the user's own files:** `ClearReceived` deletes only `<projects root>\.incoming`, nothing else.
- **OneDrive:** the projects root may be synced; read-only attributes on files in `.incoming` must not stop the
  delete (clear the attribute before deleting, as for re-runs).
- **Backfill cost:** the first duplicate check reads every old project's source once (up to 500 MB each); done off
  the circuit, the page shows "Checking…". Later checks only compare strings.
- **Backfill vs. a running job:** the backfill only adds `SourceSha256` and reloads before saving; it does not touch
  files a job writes.
- **Two tabs dropping the same new book at the same moment:** both may create a project. Accepted (single user,
  loopback app); not guarded.
- **Same content, several projects:** all are listed; "Open existing" opens the first by title, then by name (slug).
- **Source file missing in an old project:** no hash, never a duplicate; not an error.
- **Memory:** the stream is copied in chunks; the hash is incremental; the file is never held in memory.
- **Hash format:** lower-case hex, compared ordinally.
- **Delete while a job runs or is scheduled:** refused by `EnsureIdle` (a scheduled job is the current job in
  `JobService`). A job started in the instant between the check and the recycle is not guarded (single user).
- **Delete while a file is open** (the output EPUB in a reader, `source.md` in an editor): the rename probe refuses
  it before anything moves, so the folder is never half recycled. A file opened between probe and recycle can still
  make the shell fail part-way; the error is shown and the remaining folder stays a (possibly broken) project.
- **Shell error dialogs:** `FOF_NOERRORUI` is not set and `hwnd` is zero, so if a file is opened between the probe
  and the recycle, the shell can show its own "file in use" dialog, possibly behind the browser; `DeleteAsync` waits
  until it is answered. Accepted for a single-user tray app.
- **Leftover `<slug>.deleting`:** a probe whose rename back failed leaves the project hidden under that name (not a
  valid slug, so not listed). The failing delete says so; a later delete of the project is refused with a message
  naming the folder until it is renamed or removed.
- **`CreateFrom` fails after creating `<slug>\`** (the received book was already discarded, the projects root
  changed, a sync lock): the empty `<slug>\` is removed before the error is rethrown, so it does not take the slug.
- **Folder too large for the Recycle Bin / drive without one:** the shell asks before deleting permanently
  (`FOF_WANTNUKEWARNING`). The dialog comes from the tray process and may open behind the browser; to be checked by
  hand. "No" cancels and the project stays.
- **OneDrive:** read-only files in a synced folder; to be checked by hand that the shell recycles them without a
  prompt. OneDrive also keeps the deleted folder in its online recycle bin.
- **Restore after the slug was reused:** if a new project took the freed slug, Windows asks on restore whether to
  merge or rename; the app does not handle this.
- **Other tabs:** a project page open in another tab shows "not found" on its next action; the output download
  returns 404. A pending duplicate whose existing project was deleted: "Open existing" shows "not found".
- **Projects root itself, `.incoming`, an invalid slug:** never reach the recycler (`PathsFor` refuses invalid
  slugs; the "not found" check needs a loadable `project.json`).

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (agreed 2026-12-06). Rule descriptions below approved by the user on 2026-12-06.

**`Projects.Duplicate` (new):** A book is identified by its content, not its name: an upload whose content matches
the book of one or more projects is reported as already in those projects and creates no project, unless the user
asks for another one. Projects made before the content was recorded are recognized too.

**`Projects.Storage` (changed):** A project lives in a folder named after its slug and keeps the uploaded book under
a safe file name: no folder part, no invalid characters, only `.epub` or `.pdf`. A project loaded from a folder
takes that folder's name. An upload is received into a temporary place first and becomes a project only when it is
moved into its folder; an upload that is refused, discarded or left over from an earlier run leaves nothing behind.

**`Projects.Delete` (new):** Deleting a project moves its whole folder to the Recycle Bin under its own name,
and the project is gone from the list; a project with a file in use, one that does not exist, or one whose folder
from an earlier failed delete is in the way, is refused and nothing is moved. (Extended on 2026-12-07 after the
review, finding F1; approved by the user.)

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Projects.Duplicate` | New | no projects; upload "The Hobbit.epub" with content A → project "the-hobbit" created | — | `Projects.feature` |
| | | project "the-hobbit" has content A; upload "hobbit copy.epub" with content A → already in "the-hobbit", no new project | — | |
| | | project "the-hobbit" has content A; upload "The Hobbit.epub" with content B → project "the-hobbit-2" created | — | |
| | | project "the-hobbit" made before this feature (no recorded content) has content A; upload content A → already in "the-hobbit"; "the-hobbit" now records its content | — | |
| | | upload content A is already in "the-hobbit"; another project is asked for → project "the-hobbit-2" with content A; the next upload of A → already in "the-hobbit" and "the-hobbit-2" | — | |
| `Projects.Storage` | Changed | existing examples (safe name, refused type, copied folder) unchanged | — | `Projects.feature` |
| | | upload content A is already in "the-hobbit"; it is discarded → only "the-hobbit" exists, nothing left in the temporary place | — | |
| | | a book left in the temporary place by an earlier run; leftovers are cleared → nothing left in the temporary place, projects unchanged | — | |
| | | "book.txt" is uploaded → refused, no project, nothing left in the temporary place | — | |
| `Projects.Delete` | New | projects "the-hobbit" and "dune"; "the-hobbit" is deleted → the folder "the-hobbit" goes to the Recycle Bin; only "dune" is listed | — | `Projects.feature` |
| | | a file of "the-hobbit" is open; "the-hobbit" is deleted → refused, nothing goes to the Recycle Bin, "the-hobbit" is listed and complete | — | |
| | | no project "dune"; "dune" is deleted → refused, nothing goes to the Recycle Bin | — | |
| | | project name "../x" is deleted → refused, nothing goes to the Recycle Bin | — | |
| | | "the-hobbit" with content A is deleted; upload "The Hobbit.epub" with content A → project "the-hobbit" created (not a duplicate) | — | |
| `Projects.Storage` | Changed (2026-12-07) | upload content A is already in "the-hobbit"; it is discarded; another project is asked for → refused, only "the-hobbit" exists, no empty "the-hobbit-2" folder | — | `Projects.feature` |
| `Projects.Delete` | Changed (2026-12-07) | a folder "the-hobbit.deleting" is in the way; "the-hobbit" is deleted → refused, nothing goes to the Recycle Bin, "the-hobbit" is listed and complete | — | `Projects.feature` |

Not covered by scenarios (UI, no seam): drop zone highlight, the duplicate card and its buttons, the multi-file
summary, discard on dispose, the "no job" guard of `ProjectService` (the Specs project references Core only; the
other `EnsureIdle` guards are not covered by scenarios either), the delete button and its confirmation card, and
`ShellFolderRecycler`. Checked by hand in Phase 3:
- drop one new book, one duplicate, a mix of three, a `.txt`; leave the page with a pending duplicate and confirm
  `.incoming` is empty;
- delete a project, then restore it from the Recycle Bin and open it in the app;
- try to delete a project while its job runs, and while its output EPUB is open in a reader;
- delete a project in a OneDrive-synced projects root;
- if a drive without a Recycle Bin or a small Recycle Bin is at hand: confirm the "delete permanently?" warning
  appears and "No" keeps the project.

## 6. Diagrams

```plantuml
@startuml
class ReceivedBook {
  +Id : string
  +FileName : string
  +Sha256 : string
}
interface IProjectStore {
  +ReceiveAsync(fileName, content, ct) : Task<ReceivedBook>
  +FindBySource(sha256) : IReadOnlyList<TranslationProject>
  +CreateFrom(book) : TranslationProject
  +Discard(book)
  +ClearReceived()
  +Delete(slug)
}
class FileProjectStore
interface IFolderRecycler {
  +Recycle(folder)
}
class ShellFolderRecycler
class TranslationProject {
  +SourceSha256 : string?
}
class ProjectService {
  +UploadAsync(fileName, content, ct) : Task<UploadResult>
  +CreateAnyway(book) : TranslationProject
  +Discard(book)
  +DeleteAsync(slug) : Task
}
class Projects <<razor page>>
class Project <<razor page>>
FileProjectStore ..|> IProjectStore
FileProjectStore --> IFolderRecycler
ShellFolderRecycler ..|> IFolderRecycler
IProjectStore ..> ReceivedBook
IProjectStore ..> TranslationProject
ProjectService --> IProjectStore
Projects --> ProjectService
Project --> ProjectService
note right of Projects : holds pending duplicates with their drop mode,\ndiscards them on dispose
note right of ShellFolderRecycler : App/Platform, SHFileOperation\nwith FOF_ALLOWUNDO
@enduml
```

```plantuml
@startuml
start
:file dropped or picked;
if (name is .epub or .pdf?) then (yes)
  :copy to .incoming and compute SHA-256;
  :backfill missing hashes of old projects;
  if (a project has this hash?) then (yes)
    :show "already in" with Open existing / Create another anyway;
    if (Create another anyway?) then (yes)
      :move into new project folder;
    else (no)
      :discard received book;
    endif
  else (no)
    :move into new project folder;
  endif
else (no)
  :refuse, write nothing;
endif
stop
@enduml
```

```plantuml
@startuml
start
:Delete project confirmed;
if (job runs or is scheduled for it?) then (yes)
  :refuse: a job is running;
  stop
endif
if (valid slug with a loadable project?) then (no)
  :refuse: not found;
  stop
endif
if (slug.deleting already exists?) then (yes)
  :refuse: a leftover folder is in the way;
  stop
endif
if (rename to slug.deleting succeeds?) then (no)
  :refuse: a file is in use;
  stop
endif
if (rename back succeeds within 5 tries?) then (no)
  :fail: folder left as slug.deleting, rename it back;
  stop
endif
:Recycle(project folder);
if (shell would delete permanently?) then (yes)
  :Windows asks;
endif
:navigate to Projects page;
stop
@enduml
```
