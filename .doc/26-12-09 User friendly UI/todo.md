# Todo — User friendly UI

Spec: `spec.md` (spec review accepted, `spec-review.md`). Branch: `feature/user-friendly-ui`.
Every task ends with a green `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx`.
Scenarios go under the `Rule:` block in `tests/BookTranslator.Specs/Features/Projects.feature`; time cells are quoted
`"2026-12-09 10:00"` (UTC implied). Tasks 1–2 touch only the process (marker, spike); Core tasks come before UI tasks.

## Setup

- [x] **1. Version marker.** Create the empty file `.version/pr-<N>` with the number of the draft PR (opened right after
  the Phase 2 commit; the marker goes in with the next commit, i.e. this task).
  **Verification:** `dotnet build` shows the version `v1.<N> · …`; the app header shows it.

- [x] **1b. Major version 2 (user request, 2026-12-09).** `MajorVersion` in `Directory.Build.props` goes from 1 to 2: the new UI
  justifies a new major number. Done note: not in the spec; build and tests green (460).
  **Verification:** the built app shows `v2.15 · …`.

- [ ] **2. Spike: whole-page drop (decides `Projects.razor` markup).** In a scratch copy of `Projects.razor`: wrapper with
  `@ondragenter` / `@ondragover:preventDefault` / `@ondrop:preventDefault`, always-mounted overlay `InputFile` as a
  sibling of the wrapper, toggled by a CSS class. Drop a file from Explorer in Edge and Chrome; also check that dragging
  selected text does not activate the overlay. Record the result (works / fallback: one `InputFile` plus a ~10-line
  script on `document` `dragenter`) in this task's done note.
  **Verification:** the dropped file reaches `UploadAsync` in both browsers; result written below this task.

## Core: creation date — rule `Projects.CreatedAt` (`Projects.feature`)

- [x] **3. `CreatedAt` on the model and the store.** `TranslationProject.CreatedAt` (`DateTimeOffset?`, `init`);
  `FileProjectStore(…, TimeProvider? time = null)`; `CreateFrom` sets it from the clock; `Load` fills a missing value
  with the folder's UTC creation time and never writes. `Program.cs` passes the registered `TimeProvider`.
  **Verification:** build green; existing tests green (`MetadataSteps` still compiles with two arguments).

- [x] **4. Scenarios for `Projects.CreatedAt` (5 examples).** `ProjectSteps`: `FakeTimeProvider` as a field passed to the
  store; new steps `the clock shows {}`, `the folder of the project {} was created at {}`,
  `the translated title {} of the project {} is saved`, `the project {} was created at {}`,
  `the project file of {} has no creation time`, `the project file of {} holds the creation time {}`; extend
  `the project {} was made before this feature` to remove `createdAt` too. Examples: new project gets the clock time;
  old project takes the folder time and the file stays unchanged; the file wins over the folder; saving fixes the
  folder time; a copied folder keeps the original time. Done note records the reason for each new phrase (spec §5).
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"` green, all 5 scenarios run
  (count not 0).

## Core: filter and sort — rules `Projects.Sort`, `Projects.Filter`

- [x] **5. `ProjectListView`.** Create `Projects/ProjectListView.cs` with `ProjectSortKey`, `ProjectSort` (`Default` =
  Name ascending) and `ProjectListView.Apply` (filter: trimmed, case- and accent-insensitive, invariant culture; sort:
  name with `CurrentCultureIgnoreCase`, created with missing = oldest, `Descending` reverses only the key, ties by title
  ascending then slug ordinal).
  **Verification:** build green.

- [x] **6. Scenarios for `Projects.Sort`.** Steps `the projects are sorted by {} {}` and `the list shows {}`. Outline:
  beta (2026-12-03), Alpha (2026-12-01), Gamma (2026-12-02) × name asc/desc, created asc/desc. Two own scenarios: equal
  dates (created descending, "Beta" and "Alpha" → alpha, beta) and equal titles (`the-hobbit`, `the-hobbit-2`).
  **Verification:** all 6 scenarios of the rule run and pass.

- [x] **7. Scenarios for `Projects.Filter`.** Step `the projects are filtered by {}` (`(null)` = null). Projects "The
  Hobbit" and "Ünnepi könyv"; examples `"hob"`, `"HOB"`, `"  hob  "`, `"unnepi"`, `""`, `(null)`, `"xyz"`.
  **Verification:** all 7 examples run and pass.

- [x] **8. Rules overview.** Regenerate `.doc/rules-overview.md`
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  **Verification:** the three new rules appear; `Meta` scenarios green on a normal `dotnet test BookTranslator.slnx`.

## UI

- [x] **9. Stylesheet.** Rewrite `wwwroot/app.css` (spec §3.5): tokens with a dark-mode override, `nav`, buttons
  (`.primary`, `.small`), `.card`, `table.list`, `.badge`, `.bar`, `.hint`, `.dashboard` grid, `.drop-overlay` /
  `.active` (children `pointer-events: none` except the input), `details.menu`, visually hidden file input; keep every
  class and selector of the spec's keep-list; remove `.dropzone`, `.dragover`, `state-*`. `MainLayout.razor` gets the
  nav classes only.
  **Verification:** build green; Setup, Profiles, Logs and the Project tabs still look right in light and dark mode
  Done note: written; visual check in light/dark waits for task 13 (nobody has run the app yet).
  (screenshot or visual check).

- [x] **10. Shared panels.** `EngineStatusLine` (badge mapping of §3.5), `JobPanel` (compact layout, tooltips, one-line
  last outcome, "Nothing is translating." idle text; the "queue pauses, resume it on the Dashboard" sentence stays
  visible on the Project page), `QueuePanel` (status badges incl. Paused, per-row `<details>` menu with `_menuOpen`,
  schedule controls on one line).
  **Verification:** build + tests green; Project and Setup pages still show `JobPanel` / engine state correctly.
  Done note: `JobPanel` got a parameter `Explain` (default true; the Dashboard passes false) for the visible "queue pauses" sentence. Deviation from spec §3.4: Blazor's `@ontoggle` carries no open state, so the row menu uses `@onclick` + `:preventDefault` on the `summary` and the server owns `_menuOpen` (same behaviour). Visual check waits for task 13.

- [x] **11. Dashboard.** Create `Shared/SystemPanel.razor` (engine, Stop, `<meter>` VRAM and RAM, own `ErrorBox`,
  watches Engine/Jobs/Monitor); rewrite `Dashboard.razor` (two-column grid, `ErrorBox` at the top of the work column,
  watches `Jobs.Changes` only, "Unfinished, not queued" list hidden when empty, shortened hint).
  **Verification:** build + tests green; Dashboard idle, running, paused, with a failed row and with unfinished runs
  Done note: as spec. Visual check waits for task 13.
  renders as in spec §3.4; window narrower than 60rem stacks the columns.

- [x] **12. Projects page.** Rewrite the markup of `Projects.razor` per the spike result (task 2): header with filter and
  "Add books" label, hint line, table with sort headers (`aria-sort`, ▲/▼), empty states, `_projects` field loaded on
  open and after upload/create/duplicate decisions, sort memory in `localStorage` (`bt.projects.sort`, `_sortLoaded`
  gate, interop exceptions caught), whole-page drop overlay, `_dragOver = false;` at the start of `UploadAsync`.
  **Verification:** build + tests green; manual checks 3 and 4 of spec §5.
  Done note: built with the spec's primary markup (sibling always-mounted overlay) before the spike; task 2 is the first manual check of it. If the drop fails in a browser, switch to the fallback of spec §3.3.

## Review follow-ups (`review.md`, Phase 4 of 2026-12-09)

Run after task 2 (the spike decides task 14) and before task 13 (the manual checks cover the result).

- [ ] **14. F1: the drop area covers the page.** Per the spike result of task 2:
  - sibling overlay works → give the wrapper in `Projects.razor` a class (e.g. `drop-area`) and in `app.css` a
    `min-height` that fills the viewport under the nav, so a drag entering below the table opens the overlay; the nav
    stays uncovered (accepted);
  - sibling overlay fails, or the nav must be covered too → the spec §3.3 fallback: one always-mounted `InputFile`
    switched by a small script on `document` `dragenter` / `dragover` / `drop` (also removes the round trip of F8).
  Record the chosen variant in spec §3.3 and §4 (whole-page drop) so the spec matches the build.
  **Verification:** build + tests green; in the running app with one project: drag a file in from below the table →
  overlay shows, drop creates the project; a drop that misses the covered area does not navigate the tab away (or, with
  `min-height`, only the nav is uncovered, as recorded in the spec).

- [ ] **15. F3: spec §2 matches the build.** Spec §2: `MainLayout.razor` is unchanged (the nav is styled by element
  selectors); move it to "Unchanged but checked". Docs only.
  **Verification:** spec §2 and `git diff main --stat` list the same App files.

- [ ] **16. F6: the sort step accepts only `ascending` / `descending`.** `ProjectSteps.WhenSorted` throws on any other
  direction word instead of treating it as ascending. No new step phrase; rule `Projects.Sort` (`Projects.feature`)
  unchanged.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"` green, count not 0; a
  temporary `Descending` (capital D) in one example fails the scenario, then is reverted.

- [ ] **17. F7: `QueuePanel.Act` awaits `Try`.** `Act` becomes `async Task` with `await Try(action)`; the menu still
  closes first. No behaviour change.
  **Verification:** build + tests green; in task 13 a menu action still closes the menu and shows its error.

## Close

- [ ] **13. Manual checks and final run.** Run the manual checks 1–5 of spec §5 in the running app, light and dark mode,
  and record the result here. Final `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx`.
  Also record for F4 (`review.md`): does the open row menu that only closes by its own `⋯` or an action feel wrong?
  **Verification:** all manual checks recorded as passed (or findings listed); build and tests green.

- [ ] **18. F4 (conditional): the row menu closes on Escape and on a click outside.** Only if task 13 records the open
  menu as annoying; otherwise mark done with "not needed (task 13)". `QueuePanel.razor`: clear `_menuOpen` on Escape
  and when focus leaves the `details` (the popup's buttons are inside it, so a click on them must not close it first).
  **Verification:** build + tests green; open a menu, press Escape → closed; open it, click the page → closed; a menu
  action still runs.
