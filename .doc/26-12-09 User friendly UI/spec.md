# Spec — User friendly UI

Issue: `001 User friendly UI.md` (decisions A, B, C and upload option 2, agreed 2026-12-09).

## 1. Context & Goal

The web UI is hard to scan. The Dashboard stacks five sections of equal weight (Engine, Resources, Job, Queue,
unfinished runs), with the machine state above the actual work. The Projects page opens with a large dropzone and lists
the projects as bullets, always sorted by title, with no creation date. The stylesheet (`app.css`, 32 lines) uses
browser-default controls and has no visual hierarchy.

Goal:

1. **Dashboard (A):** two columns. The wide one shows the work (now translating, queue, unfinished runs that are not
   queued); the narrow one shows the system (engine, VRAM, RAM). Fewer buttons on screen, long sentences in tooltips.
2. **Projects (B + upload option 2):** a table (Name · Languages · Created) with a name filter, sortable by name and by
   creation date in both directions, the choice remembered in the browser. The dropzone is replaced by an "Add books"
   button and whole-page drop.
3. **Style (C):** `app.css` rewritten around design tokens (CSS custom properties), light and dark mode, one style for
   buttons, cards, tables and status labels. No component library.

Out of scope: reworking the Project page tabs and the Setup page (they only get the new CSS), any change to
`JobService`, `EngineService`, `MonitorService` or the queue behaviour.

## 2. Affected Files

Core:

- `src/BookTranslator.Core/Projects/TranslationProject.cs` — modify: new `CreatedAt` property.
- `src/BookTranslator.Core/Projects/ProjectStore.cs` — modify: optional `TimeProvider` in the `FileProjectStore`
  constructor; `CreateFrom` sets `CreatedAt`; `Load` fills a missing `CreatedAt` from the folder's creation time.
- `src/BookTranslator.Core/Projects/ProjectListView.cs` — create: `ProjectSortKey`, `ProjectSort`,
  `ProjectListView.Apply` (filter + sort).

App:

- `src/BookTranslator.App/Program.cs` — modify: pass the registered `TimeProvider` to `FileProjectStore` (line 62).
- `src/BookTranslator.App/wwwroot/app.css` — rewrite: tokens, components, two-column dashboard grid, drop overlay.
- `src/BookTranslator.App/Components/Pages/Dashboard.razor` — rewrite: two-column layout, unfinished runs as a list.
- `src/BookTranslator.App/Components/Shared/SystemPanel.razor` — create: engine state + Stop, VRAM and RAM bars
  (moved out of `Dashboard.razor`).
- `src/BookTranslator.App/Components/Shared/EngineStatusLine.razor` — modify: state as a status label (`badge`); also
  used by `Setup.razor`.
- `src/BookTranslator.App/Components/Shared/JobPanel.razor` — modify: compact layout, explanatory sentences into
  `title`; idle state text. Also used by `Project.razor`.
- `src/BookTranslator.App/Components/Shared/QueuePanel.razor` — modify: status labels, per-row action menu, the
  schedule controls on one compact line.
- `src/BookTranslator.App/Components/Pages/Projects.razor` — rewrite of the markup: header with filter and "Add books",
  table, whole-page drop overlay, sort from/to `localStorage`. Upload and duplicate logic in `@code` unchanged.

Tests:

- `tests/BookTranslator.Specs/Features/Projects.feature` — modify: new rules `Projects.CreatedAt`, `Projects.Sort`,
  `Projects.Filter`.
- `tests/BookTranslator.Specs/Steps/ProjectSteps.cs` — modify: store with a `FakeTimeProvider`; steps for creation
  time, folder time, sort and filter.
- `.doc/rules-overview.md` — regenerated, never edited by hand.

Unchanged but checked: `Components/Layout/MainLayout.razor` (the new nav is styled by element selectors in `app.css`, no
markup change), `Steps/MetadataSteps.cs` (constructs `FileProjectStore` with two arguments; the new parameter
is optional), `Program.cs` line 27 (`ClearReceived` only), `JobService.UnfinishedRuns` (uses `List()`, whose order
does not change).

## 3. Architecture & Data Flow

### 3.1 Creation date (Core)

`TranslationProject` gets `public DateTimeOffset? CreatedAt { get; init; }`, always UTC (offset zero). It is stored as
`createdAt` in `project.json` by the existing `Json.Options`.

- `FileProjectStore(Func<string> projectsRoot, IFolderRecycler recycler, TimeProvider? time = null)`; `null` means
  `TimeProvider.System`. Optional, so the two existing call sites without a clock keep compiling.
- `CreateFrom` sets `CreatedAt = time.GetUtcNow()`. `CreateAsync` and "create another anyway" go through it.
- `Load` returns `project with { Slug = slug, CreatedAt = project.CreatedAt ?? FolderTime(slug) }`, where
  `FolderTime` is `Directory.GetCreationTimeUtc(paths.Root)` as a UTC `DateTimeOffset`. `Load` never writes.
  A later `Save` of that project (any settings change) stores the value it holds, so the fallback becomes fixed then.
  This is intended: the date stops depending on the folder. The saves include the silent hash backfill of
  `FindBySource` (`WithRecordedHash`), a title proposed by a run and the metadata saves.
- `List()` keeps its present order (title, then slug), so `JobService.UnfinishedRuns` and other callers see no change.

### 3.2 Filter and sort (Core)

```csharp
public enum ProjectSortKey { Name, Created }
public sealed record ProjectSort(ProjectSortKey Key, bool Descending)
{
    public static ProjectSort Default { get; } = new(ProjectSortKey.Name, false);
}
public static class ProjectListView
{
    public static IReadOnlyList<TranslationProject> Apply(
        IEnumerable<TranslationProject> projects, ProjectSort sort, string? filter);
}
```

- Filter: the trimmed filter text must occur in `Title`, ignoring case and accents
  (`CultureInfo.InvariantCulture.CompareInfo.IndexOf` with `IgnoreCase | IgnoreNonSpace`). Blank or null = no filter.
- Name sort: `Title` with `StringComparer.CurrentCultureIgnoreCase` (as `List()` does today). Unlike the filter, the
  name order follows the Windows culture, as it does today.
- Created sort: `CreatedAt`; a project without one (cannot happen after `Load`, but the type allows it) sorts as the
  oldest.
- `Descending` reverses only the chosen key. Ties are always broken by `Title` ascending, then `Slug` ordinal, so the
  order is stable and the same in both directions for equal keys.
- Pure function, no I/O: the page holds the result of `ProjectsService.List()` in a field and passes it through
  `Apply` on each render. SRP: the store reads files, the view orders them, the page renders.

### 3.3 Projects page

- **Header line:** page title, name filter (`<input type="search">`, bound on input), "Add books" button. The button
  is a styled `<label>` wrapping a visually hidden `InputFile` (same `accept`, `multiple`, `OnChange="UploadAsync"` as
  today). The input is hidden with a clip/1px style, not `display:none`, so the label stays reachable with the
  keyboard; the label shows a focus ring on `:focus-within`. Below it one muted hint line: "Drop EPUB, PDF or XML
  files anywhere on this page".
- **Project list in a field:** the page holds the list in `_projects`, loaded when the page opens and after each
  upload, create or duplicate decision. A keystroke in the filter only re-runs `ProjectListView.Apply`; it does not
  re-read the project files.
- **Table:** columns Name (link to the project), Languages (`From → To`), Created (local date `yyyy-MM-dd`). The Name
  and Created headers are buttons; clicking the active one flips the direction, clicking the other selects it
  ascending (Created: descending first, newest on top, since that is why one sorts by date). The active header shows
  ▲ or ▼ and `aria-sort`. Empty states: "No project yet. Add a book to start." / "No project matches "<filter>"."
- **Sort memory:** `localStorage` key `bt.projects.sort`, value `"<Key>-<asc|desc>"` (e.g. `"Created-desc"`). Read
  in `OnAfterRenderAsync(firstRender)` through `IJSRuntime.InvokeAsync<string?>("localStorage.getItem", key)` (then
  `StateHasChanged`) and written with `localStorage.setItem` on every change. The table is rendered only after the
  read (`_sortLoaded`), so the order does not jump. The key is per origin: a changed port starts with the default.
  `localStorage` is a small key-value store of the browser that
  survives page reloads and app restarts; calling it by name needs no JavaScript file. An unknown or missing value
  means `ProjectSort.Default`. The app renders interactively without prerendering, so JS interop is available after
  the first render.
- **Whole-page drop:** the page content sits in a wrapper with `@ondragenter`, `@ondragover:preventDefault` and
  `@ondrop:preventDefault`. On `dragenter` whose `DataTransfer.Types` contains `"Files"` (so dragging selected text
  does nothing), `_dragOver = true` activates a fixed overlay over the whole viewport: a translucent panel with the
  text "Drop to add books" (`pointer-events: none`) and a second, transparent `InputFile` filling the overlay with the
  same `OnChange`. The overlay is a sibling of the wrapper, not inside it (otherwise the wrapper's
  `@ondrop:preventDefault` would cancel the drop onto the input as the event bubbles), and is always mounted: it is
  shown and hidden with a CSS class (`.drop-overlay.active`), never removed from the DOM, because an `InputFile` that
  leaves the DOM while `UploadAsync` still reads its files breaks the read. `dragleave` from the overlay, the input's
  change and the start of `UploadAsync` clear `_dragOver` (the one line added to `UploadAsync`). While an upload runs,
  the overlay does not activate and the header shows "Checking <file>…". Spike result (2026-12-09, Chrome and Brave): the sibling placement works, so the one-input design is kept. The wrapper has the class `drop-area` (`min-height: calc(100vh - 7rem)`), so a drag entering below the table also opens the overlay; on this page `main` drops its `max-width` (`main:has(.drop-area)`), so the strip right of the content counts too. The nav stays outside the wrapper and does not (accepted), nor do `main`'s few-pixel padding strips. Unused fallback: one
  always-mounted `InputFile` switched by a ~10-line script on `document` `dragenter` (removes the round trip and the
  second input, at the cost of one small JS file).
- Upload results (summary, refused files, pending duplicates) render between the header and the table, unchanged in
  logic.

### 3.4 Dashboard

```
┌ main ─────────────────────────────────────────────┬ system ───────────┐
│ Now translating  (JobPanel ShowLast)              │ Engine  [Ready]   │
│   title · progress bar · chunks · token/s · ETA   │   profile · Stop  │
│ Queue  [Paused] Resume · start at [23:00] Set     │ VRAM ▓▓░░ 1.7/8.0 │
│   1. Book A   [waiting]   ⋯                       │ RAM  ▓▓▓░ 23.6/64 │
│ Unfinished, not queued                            │                   │
│   Book B   3 / 50 chunks   Add to queue           │                   │
└───────────────────────────────────────────────────┴───────────────────┘
```

- `Dashboard.razor` keeps its `@code` (unfinished-run refresh on job/queue change) and lays out a CSS grid
  `.dashboard` with `.work` and `.system`. Below about 60rem the system column moves under the work column.
  `Dashboard` renders an `ErrorBox` at the top of the work column (for "Add to queue") and watches only
  `Jobs.Changes`; `SystemPanel` has its own `ErrorBox` (for Stop) and watches `Engine`, `Jobs` and `Monitor`.
- The top hint stays, shortened: "Translate a book from Projects; jobs start the engine by themselves."
- `SystemPanel.razor` (new) holds the engine and resource markup moved from `Dashboard.razor`: `EngineStatusLine`, the
  Stop button (secondary, small; the issue said "link", a button is the deliberate choice since it acts), the
  "llama-server is not set up yet" link, VRAM and RAM as `<meter>` elements (styled by `.bar`) with the numbers beside
  them, and "No NVIDIA GPU found." when there is none.
- `JobPanel`: title line, progress bar, one stats line; the "Finished chunks are kept…" and trial explanations move
  into the Pause/Stop `title` (the "queue pauses, resume it on the Dashboard" sentence stays visible on the Project
  page, since a `title` does not show on a disabled button). The last outcome (`ShowLast`) is one line:
  `Last job: <title> (<kind>) — <message> · finished <time> after <h:mm:ss>`; the result figures and the title note
  are in the line's `title`, a failure message keeps the `error` class. When nothing runs and there is no last outcome, the Dashboard shows "Nothing is
  translating." instead of "No job is running.".
- `QueuePanel`: state as a status label (waiting / running / failed / paused); the error message stays visible under a
  failed row. Row actions go into a per-row menu built from the HTML `<details>`/`<summary>` element: a native
  disclosure that opens and closes without JavaScript. Because the rows are keyed and re-rendered, an open menu would
  stay open after an action, so `QueuePanel` holds `string? _menuOpen` (set by `@ontoggle`, cleared by every action)
  and renders `open="@(_menuOpen == entry.Slug)"`. The popup is positioned absolutely so it does not push rows down.
  The menu holds Move up, Move down,
  Retry (failed rows only) and Remove. The schedule controls ("Start at [time] Set") share one line with
  Pause/Resume.
- Unfinished runs: one compact list row per project (title link, "n / m chunks", "Add to queue") under the heading
  "Unfinished, not queued"; the heading is not shown when the list is empty.

### 3.5 Stylesheet

`app.css` defines tokens on `:root` with a `@media (prefers-color-scheme: dark)` block that overrides the colour
tokens only: `--bg`, `--surface`, `--border`, `--text`, `--text-muted`, `--accent`, `--ok`, `--warn`, `--err` (each
with a tinted `-bg` variant for labels), `--radius`, `--space-1` … `--space-4`. Components: `nav`, `button` (default
secondary, `.primary` for the one main action per page, `.small`), `.card`, `table.list` (row dividers only, hover),
`.badge` (`.ok`, `.warn`, `.err`, `.muted`), `.bar` (resource bars), `.hint` (muted colour, no `opacity`),
`.dashboard` grid, `.drop-overlay` (and `.active`), `details.menu`. Existing class names and element selectors still
used by other pages (`row`, `row label.check`, `tabs` and `tabs button[aria-selected]`, `split`, `chunk-list` and its
`[aria-selected]` rule, `input.wide`, `log`, `error`, `warning`, `text`, `nav .version`, `progress`, `textarea`,
`pre`, `details`, plain `table`/`th`/`td`) are kept with new values, so Setup, Profiles, Logs, the Project tabs,
`TrialTab` and `ActivityPanel` restyle without markup changes. Plain `table` keeps a token-based grid; `table.list`
adds row dividers only and hover. `.dropzone` and `.dragover` are removed with the old dropzone.
`state-Ready` / `state-Failed` are replaced by `.badge` in `EngineStatusLine`, their only user. Engine states map to
badges: Ready `ok`; Starting, Loading, Stopping `warn`; Failed `err`; NotInstalled, Stopped `muted`. Queue rows:
Running `ok`, Waiting `muted`, Failed `err`; a paused queue shows `warn`. The badge text is the state name.

## 4. Edge Cases & Risks

- **Old projects:** no `createdAt` in the file → folder creation time. A folder restored from a backup or moved to
  another drive gets a new creation time; the date then shows that. Accepted; a later `Save` fixes the value.
- **Copied project folder** (`Projects.Storage`, "A copied project folder is a project of its own"): the copy keeps the
  original's `createdAt` from the file. Accepted: it is the same book's project, and a copy is a manual act.
- **Invalid `createdAt` in a hand-edited file:** `Json.Read` fails for the whole file and the project is not listed,
  as with any other malformed field today. Not handled specially.
- **Clock:** `CreatedAt` comes from the injected `TimeProvider` (UTC), shown in local time. No culture-dependent
  parsing: JSON stores ISO 8601.
- **Filter edge whitespace and culture:** trimmed; case- and accent-insensitive with the invariant culture, so the
  result does not depend on the Windows language.
- **Sort ties:** title then slug, so two projects of the same book (same title) always appear in the same order.
- **`localStorage`** unavailable or holding garbage → default sort, no error shown. Interop exceptions
  (`JSException`, `JSDisconnectedException`, `InvalidOperationException`) when the circuit is gone are caught and
  ignored.
- **Whole-page drop:** a drop that lands before the overlay has rendered is cancelled by `@ondrop:preventDefault`, so
  the browser never navigates to the file; the user drops again. A drag entering over the nav (or `main`'s padding, a few pixels at the edges) does not open the overlay (it is outside `.drop-area`); a drop there is not cancelled and the browser may open the file. Accepted. Text or link drags inside the page do not open the
  overlay (`Types` without `"Files"`). `dragleave` also fires when moving between child elements: every child of the
  overlay except the input has `pointer-events: none`, so the transparent input is the only target and the overlay
  does not flicker. The overlay `InputFile` stays mounted during an upload (see §3.3).
- **Concurrency:** `ProjectListView.Apply` is pure. The page holds the list in a field (`_projects`), so a keystroke in
  the filter re-sorts but does not re-read the files. No shared state is added. The dashboard watches only `Jobs.Changes` now; `SystemPanel` disposes its watches through
  `LiveComponent` like the other panels.
- **Shared panels:** `JobPanel` and `EngineStatusLine` are also used on the Project and Setup pages; their changes are
  layout only and must read well there too (manual check).
- **Accessibility:** sort headers are buttons with `aria-sort`; the row menu `summary` has an `aria-label`
  ("Actions for <title>"); colours meet contrast in both modes; status labels carry text, not colour alone.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (decided 2026-12-09). Three new rules in `Features/Projects.feature`. Rule descriptions and the
recommendations of Q1–Q3 approved by the user on 2026-12-09.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Projects.CreatedAt` | New | see below (5) | Q1 (resolved: keep the date) | `Projects.feature` |
| `Projects.Sort` | New | see below (6) | Q2 (resolved: ties by name A→Z) | `Projects.feature` |
| `Projects.Filter` | New | see below (6) | Q3 (resolved: ignore accents) | `Projects.feature` |

### Projects.CreatedAt

> A new project records when it was created. A project made before this was recorded takes the creation time of its
> folder; reading it does not change the project file, saving it keeps that time.

| Given | When | Then |
|---|---|---|
Times in the examples and in the scenario cells are written `"2026-12-09 10:00"`, UTC implied (the format of the
existing `the time is` cells in `QueueSteps`).

| Given | When | Then |
|---|---|---|
| clock at 2026-12-09 10:00 | "The Hobbit.epub" is uploaded | `the-hobbit` was created at 2026-12-09 10:00 |
| `the-hobbit` made before this feature, folder created 2026-12-01 08:00 | `the-hobbit` is loaded | created at 2026-12-01 08:00, the project file still has no creation time |
| clock at 2026-11-01 10:00, "The Hobbit.epub" uploaded, then its folder created 2026-12-01 08:00 | `the-hobbit` is loaded | created at 2026-11-01 10:00 (the file wins) |
| `the-hobbit` made before this feature, folder created 2026-12-01 08:00 | its translated title is saved | the project file holds 2026-12-01 08:00 |
| clock at 2026-11-01 10:00, "The Hobbit.epub" uploaded, folder copied to `hobbit-copy` | `hobbit-copy` is loaded | created at 2026-11-01 10:00 |

### Projects.Sort

> The project list is sorted by name or by creation date, either way round. Names are compared ignoring case; projects
> with the same name or date are listed by name, then by folder name, always A to Z.

Projects for the outline (uploaded with the clock at the given time): "beta" (`beta`, 2026-12-03), "Alpha" (`alpha`,
2026-12-01), "Gamma" (`gamma`, 2026-12-02).

| Sort | Expected order |
|---|---|
| Name ascending | alpha, beta, gamma |
| Name descending | gamma, beta, alpha |
| Created ascending | alpha, gamma, beta |
| Created descending | beta, gamma, alpha |

Own scenarios, each with its own projects:

| Sort | Expected order |
|---|---|
| Created descending; "Beta" and "Alpha" both created 2026-12-01 | alpha, beta (tie by name, ascending) |
| Name ascending; "The Hobbit.epub" uploaded twice (`the-hobbit`, `the-hobbit-2`, same title) | the-hobbit, the-hobbit-2 |

### Projects.Filter

> The project list can be narrowed to the projects whose name contains the filter text, ignoring case, accents and
> spaces around the text. An empty filter shows every project.

Projects: "The Hobbit" (`the-hobbit`), "Ünnepi könyv" (`unnepi-konyv`).

| Filter | Shown |
|---|---|
| "hob" | the-hobbit |
| "HOB" | the-hobbit |
| "  hob  " | the-hobbit |
| "unnepi" | unnepi-konyv |
| "" | the-hobbit, unnepi-konyv |
| (null) | the-hobbit, unnepi-konyv |
| "xyz" | (none) |

### Open questions (resolved 2026-12-09: all recommendations accepted)

- **Q1 — copied folder keeps the original date?** Matters because a copy then sorts next to the original, not as new.
  Recommendation: yes, keep it (no special code; the file is copied as is).
- **Q2 — tie order in descending sort.** Matters for a stable list when two books are added in the same second or have
  the same title. Recommendation: ties always by name A→Z, then folder name, in both directions.
- **Q3 — ignore accents in the filter?** Matters for Hungarian titles typed on an English keyboard ("unnepi" for
  "Ünnepi"). Recommendation: yes, ignore accents and case.

### Step vocabulary

Reused: `the book {} with content {word} was uploaded`, `the project {} was made before this feature` (it removes
`sourceSha256`; extended to remove `createdAt` too, which is what "before this feature" means for any recorded field),
`the project folder {} is copied to {}`, `the project {} is loaded`, `the projects are {}`.

New phrases (reason: no existing step sets the store's clock, a folder's creation time, or runs a sort/filter;
`the time is {}` in `QueueSteps` is bound to the queue's own clock, so the store's clock needs another phrase):

- `Given the clock shows {}` — the store's `FakeTimeProvider`, a field of `ProjectSteps` (today `Store` is a property
  that builds a new store per access; it passes the same clock each time).
- `Given the folder of the project {} was created at {}` — `Directory.SetCreationTimeUtc` (Windows only, as the app).
- `When the translated title {} of the project {} is saved` — `new ProjectMetadata(Store).SaveTitle(...)`; the
  existing `the translated title {} is saved` belongs to `MetadataSteps` and a different store.
- `Then the project {} was created at {}`, `Then the project file of {} has no creation time`,
  `Then the project file of {} holds the creation time {}`.
- `When the projects are sorted by {} {}` (Name/Created, ascending/descending), `When the projects are filtered by {}`,
  `Then the list shows {}`.

Implementation note: `GivenMadeBefore` also removes `createdAt`; the existing scenario that uses it ("A project made
before the content was recorded is recognized") is unaffected, since it does not check dates.

### Not covered by scenarios (manual check, recorded in `todo.md`)

UI layout has no test seam in this project. Manual checks in the running app, light and dark mode:

0. Spike first: drop a file from Explorer onto the overlay in Edge and Chrome (sibling placement, always-mounted
   input); it decides the `Projects.razor` markup.
1. Dashboard idle (last outcome on one line), with a running full job, with a paused queue, with a failed queue row (message visible, Retry in the
   menu), with unfinished runs; window narrower than 60rem stacks the columns.
2. Project page still shows `JobPanel` correctly; Setup still shows the engine state.
3. Projects: sort by both headers both ways, reload the page and restart the app → the sort is kept; filter narrows the
   list; empty-state texts.
4. "Add books" with one file (opens the project) and several files (summary); dropping files anywhere on the page; a
   duplicate drop still offers its choices; dragging selected text does not open the overlay.
5. Profiles, Setup, Logs and the Project tabs still look right with the new CSS.

`dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` green, `Meta` scenarios green after
regenerating the overview.

## 6. Diagrams

### Dashboard composition

```plantuml
@startuml
skinparam componentStyle rectangle
package "Dashboard.razor" {
  package "work column" {
    [JobPanel\n(now translating / last outcome)] as Job
    [QueuePanel\n(state labels, row menu)] as Queue
    [Unfinished, not queued\n(list rows)] as Unfinished
  }
  package "system column" {
    [SystemPanel] as System
    [EngineStatusLine] as Status
  }
}
System --> Status
Job ..> [JobService]
Queue ..> [JobService]
Unfinished ..> [JobService] : UnfinishedRuns()
System ..> [EngineService]
System ..> [MonitorService]
@enduml
```

### Projects list: load, filter, sort

```plantuml
@startuml
actor User
participant "Projects.razor" as Page
participant "localStorage" as LS
participant ProjectService
participant FileProjectStore as Store
participant ProjectListView as View

Page -> LS : getItem("bt.projects.sort")\n(first render)
LS --> Page : "Created-desc" or null
Page -> ProjectService : List()
ProjectService -> Store : List()
Store -> Store : Load(slug) for each folder\nCreatedAt ?? folder creation time
Store --> Page : projects (title order)
Page -> View : Apply(projects, sort, filter)
View --> Page : filtered, sorted rows
User -> Page : click "Created" header
Page -> LS : setItem("bt.projects.sort", "Created-asc")
Page -> View : Apply(...)
@enduml
```

### Whole-page drop

```plantuml
@startuml
start
:User drags files over the Projects page;
if (DataTransfer.Types contains "Files"?) then (yes)
  :Activate the drop overlay (CSS class)\n(always-mounted transparent InputFile);
  if (dropped on the overlay?) then (yes)
    :InputFile OnChange -> UploadAsync\n(unchanged logic);
    :Deactivate the overlay (CSS class);
  else (left the page)
    :dragleave -> hide the overlay;
  endif
else (no: text or link drag)
  :Nothing happens;
endif
note right
  A drop before the overlay rendered
  is cancelled (ondrop:preventDefault),
  so the browser never opens the file.
end note
stop
@enduml
```

### Creation date

```plantuml
@startuml
start
if (project created by CreateFrom?) then (new project)
  :CreatedAt = TimeProvider.GetUtcNow();
  :Save project.json;
else (Load of an existing project)
  if (project.json has createdAt?) then (yes)
    :use it;
  else (no, made before this feature)
    :use the folder's creation time (UTC);
    note right: not written back
  endif
endif
stop
@enduml
```
