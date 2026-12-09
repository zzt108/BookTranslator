# Spec review — User friendly UI

Reviewed: `spec.md` against `001 User friendly UI.md` and the code (Phase 1b, fresh eyes, 2026-12-09).

## Summary & verdict

**Verdict: needs changes (small), then ready for Phase 2.** The Core part (CreatedAt, filter, sort) is sound and
well scoped: `IProjectStore` has exactly one implementation (`FileProjectStore`), no fake exists, no test compares
whole `TranslationProject` values or whole `project.json` files, and the optional `TimeProvider` parameter keeps both
existing constructor calls compiling (`Program.cs:27`, `MetadataSteps.cs:48`). The risks are in the UI part, where the
spec states Blazor behaviour that does not hold as written, and in the test plan, where one example has no executable
step path and two new steps can be avoided.

Two findings are likely showstoppers for the "whole-page drop" and must be settled by a short spike before Phase 3
(F1, F2). The rest are wording or small design fixes.

Verified and fine (no finding): `Program.cs` line 62 is the right registration line; `JobService.UnfinishedRuns` only
uses `List()` order; `RunFingerprint` does not include any new field, so a new `CreatedAt` cannot invalidate old runs;
`SourceTab.cs:146` uses `ReferenceEquals` (not record equality); `MetadataSteps.Save` ends with `store.Load(slug)`,
which will now carry a folder-time `CreatedAt`, but nothing asserts on the whole project; `_Imports.razor` already has
`Microsoft.JSInterop` and `BookTranslator.Core.Projects`; no `InvariantGlobalization` is set, so `IgnoreNonSpace`
works as the spec assumes.

## Findings

### F1 — Major — `@ondrop:preventDefault` on the wrapper can cancel the drop onto the overlay `InputFile`
Spec §3.3 (Whole-page drop), §4 (Whole-page drop).
Evidence: the spec puts `@ondrop:preventDefault` on the wrapper and the overlay (with its transparent `InputFile`)
inside it ("The drop lands on that input"). A file `<input>` receives the dropped files as the *default action* of the
`drop` event. Blazor's preventDefault is applied by its document-level delegated listener while the event bubbles, so
an ancestor's `:preventDefault` cancels that default action and the input never fires `change`. Today's code avoids
this: `Projects.razor:11` only toggles `_dragOver`, with no preventDefault.
Recommendation: render the overlay as a sibling of the wrapper (outside the element that has `:preventDefault`), and
keep `:preventDefault` only on the wrapper, which then covers a drop that misses the overlay. Prove it in a 10-minute
spike (drag a file from Explorer in Edge and Chrome) before Phase 3; record the result in `todo.md`.

### F2 — Major — the overlay `InputFile` is removed from the DOM while its upload still reads the file
Spec §3.3 ("While an upload runs, the overlay is not shown", "the input's change clear `_dragOver`"), §3.3 header
("Upload and duplicate logic unchanged" in §2).
Evidence: `UploadAsync` (`Projects.razor:86-140`) is `async` and calls `file.OpenReadStream` later, per file, after
`StateHasChanged()` (line 101). The spec conditionally renders the overlay on `_dragOver`; clearing it unmounts that
`InputFile` while the `IBrowserFile` objects it produced are still being streamed. Blazor reads the file through the
input's element reference, so a removed element is a probable "file not found / disposed" failure. Today's single
`InputFile` stays mounted for the whole upload.
Also: clearing `_dragOver` means `UploadAsync` is not "unchanged" (§2 says it is).
Recommendation: never unmount an `InputFile`. Keep both mounted always and toggle the overlay with a CSS class
(`.drop-overlay.active`; `pointer-events: none` when inactive). That also removes the "two `InputFile` with one
handler" question: two components with the same `OnChange` is fine in Blazor, but both must stay mounted. Add the one
line `_dragOver = false;` at the start of `UploadAsync` and say so in §2.

### F3 — Major — Rule `Projects.CreatedAt` example 4 has no executable step
Spec §5 (CreatedAt table row 4: "its translated title is saved"), Step vocabulary.
Evidence: the only step with that phrase, `the translated title {} is saved` (`MetadataSteps.cs:35`), works on
`RunContext` and its own store rooted at `Path.GetDirectoryName(context.Paths.Root)` (`MetadataSteps.cs:48-52`), not on
`ProjectSteps`' `temp.File("projects")` store. The spec's new-step list has no step that saves a project in
`ProjectSteps`.
Recommendation: add one step in `ProjectSteps`: `When the translated title {} of the project {} is saved`, implemented
with `new ProjectMetadata(Store).SaveTitle(slug, title)` (the real save path, as `ProjectService` uses it). Add it to
the vocabulary list in §5. Reusing `FindBySource` (it also writes, see F5) is not recommended: it hides the intent.

### F4 — Minor — two of the new steps are not needed; the sort scenarios can use the clock step
Spec §5 Step vocabulary: `Given the project {} has the title {} and was created at {}`.
Evidence: `ProjectSteps.WhenUploadedWithContent` / `WhenUploaded` create a project whose `Title` is the file name stem
and whose slug follows `ProjectSlug.Create`; `the file {} was uploaded` does no duplicate check. So with `Given the
clock shows` before each upload, "beta" (`beta.epub`, 12-03), "Alpha" (`Alpha.epub`, 12-01), "Gamma" (`Gamma.epub`,
12-02) and the two "The Hobbit" titles (`the-hobbit`, `the-hobbit-2`) can all be created through the real path, and
example 3 ("the file wins") becomes: upload at 2026-11-01, then `the folder of the project {} was created at`
2026-12-01, then load. No hand-written project file is needed, and the scenario also exercises the writer.
Recommendation: drop the "has the title and was created at" step. Also note why the phrase is `the clock shows` and not
`the time is`: `QueueSteps.cs:89` already owns `the time is {}` (bound to its own `_now`), a second binding of that
phrase would be ambiguous. Add that reason to the "New phrases" paragraph (CLAUDE.md asks for a reason per new phrase).

### F5 — Minor — "`Load` never writes" is true, but the spec's save paths are incomplete
Spec §3.1, §4 (Old projects), rule text "reading it does not change the project file".
Evidence: `FindBySource` -> `WithRecordedHash` loads the project and `Save`s it (`ProjectStore.cs:95-97`) whenever the
hash is missing, so a duplicate check on upload silently stores the folder-time `CreatedAt` of an old project;
`TranslationRun.ProposeTitleAsync` (`TranslationRun.cs:183-184`) and `ProjectService.cs:199` do the same through a
loaded project. This is consistent with the intent ("any later Save fixes the value"), but the rule wording says only
"saving it keeps that time".
Recommendation: one sentence in §3.1 listing these paths (silent backfill included), so nobody later "fixes" it as a
bug. No rule change needed (the rule says "reading" = `Load`, which stays pure). Example 2's "project file still has no
creation time" is correct only because the step loads and does not call `FindBySource`.

### F6 — Minor — the CSS keep-list in §3.5 misses classes and element selectors that pages use
Spec §3.5 (last paragraph).
Evidence (grep of all `class="..."` and element selectors in `Components/**/*.razor`):
- `check` (`.row label.check`, used in `Project`/tabs: `Setup.razor`, `SourceTab.razor`, others) and `version`
  (`nav .version`, `MainLayout.razor:16`) are in use and not in the keep-list.
- `progress` (JobPanel, ActivityPanel), `textarea`, `pre`, `th/td`, plain `table` (`Profiles.razor:11`,
  `TrialTab.razor:25`, `QueuePanel.razor:39`), `details` (`Setup.razor:42`), `input.wide`, `.tabs button[aria-selected]`
  and `.chunk-list button[aria-selected]` rely on element or attribute selectors in today's `app.css`. The spec defines
  only `table.list`; if the global `table`/`th,td` rule is dropped, Profiles and the Trial tab lose their grid, and if
  it is kept, the QueuePanel table and `table.list` conflict.
- Dynamic classes: `class="@(last.Succeeded ? "" : "error")"` (`JobPanel.razor:46`), `@(activity.Failed ? ...)`
  (`ActivityPanel.razor:19`), `state-@Engine.Status.State` (`EngineStatusLine.razor:6`).
- `.dropzone`, `.dragover` and `.state-*` are removed (correct: only `Projects.razor` and `EngineStatusLine.razor` use
  them).
Recommendation: extend the keep-list with `check`, `version`, `progress`, `textarea`, `pre`, `details`, `input.wide`,
the two `[aria-selected]` rules, and state that plain `table`/`th`/`td` keep a base style (tokens) while `table.list`
adds row-divider and hover. See the diff below.

### F7 — Minor — `EngineStatusLine` badge mapping is undefined for 5 of 7 states
Spec §3.5 / §2 (`EngineStatusLine`: "state as a status label (`badge`)").
Evidence: `EngineState { NotInstalled, Stopped, Starting, Loading, Ready, Stopping, Failed }`
(`LlamaServerHost.cs:9`); today only `Ready` and `Failed` get a colour. `QueueEntryState { Waiting, Running, Failed }`
plus the queue "Paused" state is similar.
Recommendation: a mapping table in §3.4: Ready -> `ok`; Starting/Loading/Stopping -> `warn`; Failed -> `err`;
NotInstalled/Stopped -> `muted`. Queue: Running -> `ok`, Waiting -> `muted`, Failed -> `err`, Paused -> `warn`.
The badge text is the enum name, so colour is never the only signal (already required in §4).

### F8 — Minor — the `<details>` row menu is not free: it stays open
Spec §3.4 (QueuePanel: "opens and closes without JavaScript, so it costs no extra code").
Evidence: `<details open>` is DOM state. `QueuePanel` rows are keyed (`QueuePanel.razor:46`) and re-rendered at every
progress step, Blazor keeps the DOM node, so after a click on Move up/Move down the menu stays open on the moved row;
clicking elsewhere or opening a second menu does not close the first. A `<summary>` popup also needs absolute
positioning to avoid pushing the table rows down.
Recommendation: keep the user's decision A (per-row menu) but cost it honestly: a `string? _menuOpen` field in
`QueuePanel`, `open="@(_menuOpen == entry.Slug)"` plus `@ontoggle`, and clear it in each action. About 8 lines of
`@code`. Alternative that needs no state: keep Up/Down as small icon buttons inline (they are one glyph each, the
clutter was the five words per row) and put only Remove/Retry in the menu. Ask the user which one.

### F9 — Minor — the Dashboard error box has no place after the split
Spec §3.4 (`SystemPanel`, Dashboard `@code`).
Evidence: `Dashboard.razor:21` has one `ErrorBox` in the Engine card; `Try` is used by Stop (moves to `SystemPanel`)
and by "Add to queue" (stays in Dashboard). After the move, `SystemPanel` has its own `Error` (it inherits
`LiveComponent`), and a failing "Add to queue" would set an `Error` that nothing renders.
Recommendation: say in §3.4 that `SystemPanel` has its own `ErrorBox` for Stop, and `Dashboard` renders `ErrorBox` at the
top of the work column. Also: `Dashboard.OnInitialized` still calls `Watch(Engine.Changes)` and `Watch(Monitor.Changes)`;
after the move only `Jobs.Changes` is needed there (the `Monitor` tick otherwise re-renders `JobPanel` and `QueuePanel`
every second for nothing). `SystemPanel` keeps the Engine/Jobs/Monitor watches.

### F10 — Minor — the page re-reads all `project.json` files on every render, and the filter renders per keystroke
Spec §3.3, §4 (Concurrency: "the page re-reads `List()` on each render as today").
Evidence: `Projects.razor:56` calls `ProjectsService.List()` in the markup. Today the page renders rarely. With a
filter bound on `oninput` it renders once per keystroke, each time enumerating every project folder, parsing every
`project.json` and (new) calling `Directory.GetCreationTimeUtc` for old ones.
Recommendation: hold the list in a field (`_projects`), load it in `OnInitialized` and after each upload/create/
duplicate decision, and call only `ProjectListView.Apply` per render (pure, cheap). Same wording change in §4.

### F11 — Minor — flash of the wrong order before `localStorage` is read
Spec §3.3 (Sort memory).
Evidence: with prerendering off the first render has no JS; the stored sort is read in `OnAfterRenderAsync(firstRender)`,
so the table first renders in `Default` order and then jumps. Also the method needs `StateHasChanged()` after the read.
Interop itself is fine: `localStorage.getItem` / `setItem` resolve through the Blazor identifier lookup.
Recommendation: keep a `_sortLoaded` flag and render the table body only after it is true (the read takes one round
trip on loopback); catch `JSException`/`JSDisconnectedException`/`InvalidOperationException` as the spec says. The key
is per origin, so a changed `settings.Url` port resets it; accept it, one line in §4.

### F12 — Minor — overlay events: round-trip latency and `dragleave` from children
Spec §3.3, §4 (Whole-page drop).
Evidence: `dragenter` -> server round trip -> overlay is rendered; during the first few ms the user can already drop.
The spec handles that (the drop is cancelled), but the user then sees nothing happen. `DragEventArgs.DataTransfer.Types`
is available in Blazor Server (the `DataTransfer` object is serialized with `Types`, `Items`, `Files`), and `Types`
contains `"Files"` for a file drag, so that part holds. The spec says `dragleave` is "handled only on the overlay,
which has no interactive children above the input"; the overlay still has the text panel as a child, and moving between
two children fires `dragleave` on the first (bubbles to the overlay) and flickers it.
Recommendation: give every child of the overlay `pointer-events: none` so the transparent input is the only target; say
so in §3.3/§3.5. Optional simplification to consider (not required): one `InputFile` that is always mounted, fixed over
the viewport with `pointer-events: none`, switched to `auto` by a CSS class that a 10-line script sets on `dragenter`
over `document`. That removes the round trip, the `Types` check on the server and the second input, at the price of
one small JS file, which the spec currently avoids. Decide in the spike (F1).

### F13 — Minor — the "Add books" label hides the input from the keyboard
Spec §3.3 (Header line).
Evidence: a `<label>` around a `display:none` input works for the mouse, but the input cannot be focused, so the button
is not reachable with Tab/Enter. §4 lists accessibility but not this.
Recommendation: hide the input with a visually-hidden style (clip, 1px, not `display:none`), and style
`label:focus-within` with the focus ring.

### F14 — Minor — the idle "last outcome on one line" decision (issue, A) is not carried into the spec
Spec §3.4 (JobPanel), issue file decision A ("when idle, the last outcome on one line").
Evidence: `JobPanel.razor:41-62` renders the last outcome as a card with four lines (title, message, finished/duration,
stats, optional title note). The spec only says "compact layout" and a new idle sentence.
Recommendation: specify it: one line `Last job: <title> (<kind>) — <message> · finished <g> after <h:mm:ss>`, with the
result figures and the title note in the line's `title`, or shown as a second muted line only for failures. Without
this the implementer has to guess.

### F15 — Nit — tooltips on disabled buttons
Spec §3.4 (JobPanel: explanations moved into `title` of Pause/Stop).
Evidence: browsers do not show `title` tooltips on disabled buttons reliably, and the text "Resume it on the Dashboard"
(`JobPanel.razor:30`) is information, not decoration.
Recommendation: keep the "the queue pauses; resume it on the Dashboard" sentence visible on the Project page (it is the
one place a user needs it) or put the tooltip on a wrapper element. No change to the issue decision otherwise.

### F16 — Nit — wording mismatches between issue, spec and rules
- Issue A says "a Stop link"; spec §3.4 says "Stop button (secondary, small)". The spec is better; note it as a
  deliberate change.
- §3.4 diagram text says "`<meter>`-like bars" and §3.5 names `.bar`; choose one element (`<meter>` with `value`/`max`
  is native and accessible, the existing `progress` rule stays for jobs). Say which.
- §3.2: "Name sort ... `CurrentCultureIgnoreCase` (as `List()` does today)" while §4 says the filter result "does not
  depend on the Windows language". Fine, but say that name order, unlike the filter, follows the culture, as today.
- §5 `Projects.Sort` table: row 5 ("Created descending, "Beta" and "Alpha" both 2026-12-01") and row 6 use different
  project sets than the outline header ("Projects for the outline: beta, Alpha, Gamma"). Write rows 5 and 6 as two
  separate scenarios, otherwise it reads as three projects plus two.
- §5 `Projects.Filter` row `"" and (null)` is two inputs in one cell; in an Examples table that is two rows (`""`,
  `(null)`), each with the expected list `the-hobbit, unnepi-konyv`.
- `Given the clock shows {}`, `... created at {}`: state the cell format once, for example `"2026-12-09 10:00"` (UTC
  implied, as `QueueSteps.At` uses `"2026-12-07 21:30"`), instead of "10:00 UTC" in the table, so the `TextArg` parser
  stays trivial and the format matches the existing `the time is` cells.

### F17 — Nit — folder creation time on non-NTFS and in the test
Spec §3.1, §5 (CreatedAt example 2).
Evidence: `Directory.SetCreationTimeUtc` works on Windows/NTFS (the app is `net10.0-windows`, so the suite runs there);
on Linux it is not settable. Windows file-system tunneling can also give a re-created folder with the same name the
old creation time for about 15 seconds. Neither matters for the app; the test creates a folder and sets the time
explicitly after creation.
Recommendation: one clause in the step's done note ("Windows only, as the app"). No spec change required.

## Proposed spec changes

Wording changes as diffs against `spec.md`. Changes to rule descriptions need the user's approval and are marked.

### P1 (F1, F2, F12, F13) — overlay: sibling, always mounted, CSS toggled

```diff
-- **Whole-page drop:** the page content sits in a wrapper with `@ondragenter`, `@ondragover:preventDefault` and
-  `@ondrop:preventDefault`. On `dragenter` whose `DataTransfer.Types` contains `"Files"` (so dragging selected text
-  does nothing), `_dragOver = true` renders a fixed overlay over the whole viewport: a translucent panel with the text
-  "Drop to add books" and a second, transparent `InputFile` filling the overlay with the same `OnChange`. The drop
-  lands on that input. `dragleave` from the overlay and the input's change clear `_dragOver`. While an upload runs, the
-  overlay is not shown and the header shows "Checking <file>…".
+- **Whole-page drop:** the page content sits in a wrapper with `@ondragenter`, `@ondragover:preventDefault` and
+  `@ondrop:preventDefault`. On `dragenter` whose `DataTransfer.Types` contains `"Files"` (so dragging selected text
+  does nothing), `_dragOver = true` activates a fixed overlay over the whole viewport: a translucent panel with the
+  text "Drop to add books" (`pointer-events: none`) and a second, transparent `InputFile` filling the overlay with the
+  same `OnChange`. The overlay is a sibling of the wrapper, not inside it, and is always mounted: it is shown and
+  hidden with a CSS class (`.drop-overlay.active`), never removed from the DOM, because an `InputFile` that leaves the
+  DOM while `UploadAsync` still reads its files breaks the read. `dragleave` from the overlay, the input's change and
+  the start of `UploadAsync` clear `_dragOver` (the one line added to `UploadAsync`). While an upload runs, the
+  overlay does not activate and the header shows "Checking <file>…". The "Add books" `InputFile` is visually hidden
+  (not `display:none`) so the label stays reachable with the keyboard; the label shows a focus ring on `:focus-within`.
+  A spike (drop a file from Explorer in Edge and Chrome) confirms the sibling placement before Phase 3.
```

```diff
-`state-Ready` / `state-Failed` are replaced by `.badge` in
-`EngineStatusLine`, their only user.
+`state-Ready` / `state-Failed` are replaced by `.badge` in
+`EngineStatusLine`, their only user. Engine states map to badges: Ready `ok`; Starting, Loading, Stopping `warn`;
+Failed `err`; NotInstalled, Stopped `muted`. Queue rows: Running `ok`, Waiting `muted`, Failed `err`; a paused queue
+shows `warn`.
```

### P2 (F6) — complete keep-list

```diff
-Existing class names still used by other pages (`row`, `tabs`,
-`split`, `chunk-list`, `wide`, `log`, `error`, `warning`, `text`) are kept with new values, so Setup, Profiles, Logs
-and the Project tabs restyle without markup changes.
+Existing class names and element selectors still used by other pages (`row`, `row label.check`, `tabs`
+and `tabs button[aria-selected]`, `split`, `chunk-list` and its `[aria-selected]` rule, `input.wide`, `log`, `error`,
+`warning`, `text`, `nav .version`, `progress`, `textarea`, `pre`, `details`, plain `table`/`th`/`td`) are kept with
+new values, so Setup, Profiles, Logs, the Project tabs, `TrialTab` and `ActivityPanel` restyle without markup changes.
+Plain `table` keeps a token-based grid; `table.list` adds row dividers only and hover.
```

### P3 (F8) — row menu cost

```diff
-Row actions go into a per-row menu built from the HTML `<details>`/`<summary>` element: a native
-disclosure that opens and closes without JavaScript, so it costs no extra code.
+Row actions go into a per-row menu built from the HTML `<details>`/`<summary>` element: a native
+disclosure that opens and closes without JavaScript. Because the rows are keyed and re-rendered, an open menu would
+stay open after an action, so `QueuePanel` holds `string? _menuOpen` (set by `@ontoggle`, cleared by every action) and
+renders `open="@(_menuOpen == entry.Slug)"`. The panel is positioned absolutely so it does not push rows down.
```

(Alternative to P3, decision for the user: keep Up/Down as small inline icon buttons, menu for Remove/Retry only.)

### P4 (F9) — error box and watches after the split

```diff
-- `Dashboard.razor` keeps its `@code` (unfinished-run refresh on job/queue change) and lays out a CSS grid
+- `Dashboard.razor` keeps its `@code` (unfinished-run refresh on job/queue change) and lays out a CSS grid
   `.dashboard` with `.work` and `.system`. Below about 60rem the system column moves under the work column.
+  `Dashboard` renders an `ErrorBox` at the top of the work column (for "Add to queue") and watches only
+  `Jobs.Changes`; `SystemPanel` has its own `ErrorBox` (for Stop) and watches `Engine`, `Jobs` and `Monitor`.
```

### P5 (F10, F11) — list held in a field, sort gate

```diff
-  Read
-  in `OnAfterRenderAsync(firstRender)` through `IJSRuntime.InvokeAsync<string?>("localStorage.getItem", key)` and
-  written with `localStorage.setItem` on every change.
+  Read
+  in `OnAfterRenderAsync(firstRender)` through `IJSRuntime.InvokeAsync<string?>("localStorage.getItem", key)` (then
+  `StateHasChanged`) and written with `localStorage.setItem` on every change. The table is rendered only after the
+  read (`_sortLoaded`), so the order does not jump. The key is per origin: a changed port starts with the default.
```

```diff
-- **Concurrency:** `ProjectListView.Apply` is pure; the page re-reads `List()` on each render as today. No shared
-  state is added.
+- **Concurrency:** `ProjectListView.Apply` is pure. The page holds the list in a field (`_projects`), loaded when the
+  page opens and after each upload, create or duplicate decision, so a keystroke in the filter re-sorts but does not
+  re-read the files. No shared state is added.
```

### P6 (F5) — save paths

```diff
 A later `Save` of that project (any settings change) stores the value it holds, so the fallback becomes fixed then.
-  This is intended: the date stops depending on the folder.
+  This is intended: the date stops depending on the folder. The saves include the silent hash backfill of
+  `FindBySource` (`WithRecordedHash`), a title proposed by a run and the metadata saves.
```

### P7 (F3, F4, F16) — step vocabulary

```diff
-New phrases (reason: no existing step sets the store's clock, a folder's creation time, or runs a sort/filter):
+New phrases (reason: no existing step sets the store's clock, a folder's creation time, or runs a sort/filter;
+`the time is {}` in `QueueSteps` is bound to the queue's own `_now`, so the store's clock needs another phrase). Time
+cells are quoted `"2026-12-09 10:00"`, UTC implied (Windows-only, like the app):

 - `Given the clock shows {}` — the store's `FakeTimeProvider` (a field of `ProjectSteps`; today `Store` is a property
   that builds a new store per access).
-- `Given the project {} has the title {} and was created at {}` — writes a project file directly.
 - `Given the folder of the project {} was created at {}` — `Directory.SetCreationTimeUtc`.
+- `When the translated title {} of the project {} is saved` — `new ProjectMetadata(Store).SaveTitle(...)`; the
+  existing `the translated title {} is saved` belongs to `MetadataSteps` and a different store.
 - `Then the project {} was created at {}`, `Then the project file of {} has no creation time`,
   `Then the project file of {} holds the creation time {}`.
```

Rule `Projects.CreatedAt` examples after P7 (rule description unchanged):

```diff
-| `the-hobbit` created 2026-11-01 (in the file), folder created 2026-12-01 | loaded | created at 2026-11-01 (the file wins) |
+| clock at 2026-11-01 10:00, "The Hobbit.epub" uploaded, then its folder created 2026-12-01 08:00 | `the-hobbit` is loaded | created at 2026-11-01 10:00 (the file wins) |
-| `the-hobbit` created 2026-11-01, copied to `hobbit-copy` | `hobbit-copy` is loaded | created at 2026-11-01 |
+| clock at 2026-11-01 10:00, "The Hobbit.epub" uploaded, folder copied to `hobbit-copy` | `hobbit-copy` is loaded | created at 2026-11-01 10:00 |
```

Rule `Projects.Sort` and `Projects.Filter` tables (the description of the rules is unchanged; **only the table layout
changes, no user approval needed for that, but the user may want to see it**):

```diff
-| Created descending, "Beta" and "Alpha" both 2026-12-01 | alpha, beta (tie by name, ascending) |
-| Name ascending, two projects titled "The Hobbit": `the-hobbit-2`, `the-hobbit` | the-hobbit, the-hobbit-2 |
+Own scenarios, each with its own projects:
+| Created descending; "Beta" and "Alpha" both created 2026-12-01 | alpha, beta (tie by name, ascending) |
+| Name ascending; "The Hobbit.epub" uploaded twice (`the-hobbit`, `the-hobbit-2`, same title) | the-hobbit, the-hobbit-2 |
```

```diff
-| "" and (null) | the-hobbit, unnepi-konyv |
+| "" | the-hobbit, unnepi-konyv |
+| (null) | the-hobbit, unnepi-konyv |
```

### P8 (F14) — idle last outcome (needs the user's confirmation, it fills a gap in decision A)

```diff
-- `JobPanel`: title line, progress bar, one stats line; the "Finished chunks are kept…" and trial explanations move
-  into the Pause/Stop `title`.
+- `JobPanel`: title line, progress bar, one stats line; the "Finished chunks are kept…" and trial explanations move
+  into the Pause/Stop `title` (the "queue pauses, resume it on the Dashboard" sentence stays visible on the Project
+  page, since a `title` does not show on a disabled button). The last outcome (`ShowLast`) is one line:
+  `Last job: <title> (<kind>) — <message> · finished <time> after <h:mm:ss>`; the result figures and the title note
+  are in the line's `title`, a failure message keeps the `error` class.
```

### P9 (F16) — element choice

```diff
-VRAM and RAM as `<meter>`-like bars with
-  the numbers beside them
+VRAM and RAM as `<meter>` elements (styled by `.bar`) with
+  the numbers beside them
```

## Recommended order for Phase 2

1. Spike for F1/F2/F12 (whole-page drop in Edge and Chrome) first, as the first task, because it decides the markup of
   `Projects.razor`; everything else is independent.
2. Core tasks (CreatedAt, `ProjectListView`, scenarios) are ready as soon as P5-P7 are applied; they can be done and
   committed before any UI work.
3. CSS and layout tasks last, with the manual checks of §5 as the final task.

## Outcome (2026-12-09)

The user accepted all proposed changes P1–P9, including P8 and the main variant of P3 (`_menuOpen` state, all row
actions in the menu). They are applied to `spec.md`. No rule description changed. Phase 2 starts with the drop spike.
