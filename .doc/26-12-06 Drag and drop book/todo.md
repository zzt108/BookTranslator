# Todo — Drag and drop a book to create a project, and delete a project

Spec: `spec.md` (this folder). Branch: `feature/drag-and-drop-book` (from `main`). Rules in
`tests/BookTranslator.Specs/Features/Projects.feature`: `Projects.Duplicate` (new), `Projects.Storage` (changed),
`Projects.Delete` (new). Steps in `tests/BookTranslator.Specs/Steps/ProjectSteps.cs`.

Step vocabulary note: book content is named by a letter (`content A`, `content B`); the step turns the letter into
fixed bytes, so equal letters mean equal hashes. The Specs project references Core only, so the duplicate scenarios
drive the store the way `ProjectService.UploadAsync` will (receive → find by source → create from when no match);
the service itself is covered by the build and the manual check (spec §5).

- [x] **1. Receive into `.incoming`, and create from a received book.** Create
  `src/BookTranslator.Core/Projects/ReceivedBook.cs` (`ReceivedBook(Id, FileName, Sha256)`). Add
  `SourceSha256` (`string?`) to `TranslationProject`. In `IProjectStore` / `FileProjectStore` add `ReceiveAsync`
  (name sanitized and refused before writing; `.incoming\<guid "N">\`; copy and `IncrementalHash` SHA-256 in one
  pass, lower-case hex; folder deleted on failure or cancellation), `CreateFrom` (slug as today, `Directory.Move`
  into `<slug>\source\`, `project.json` with `SourceSha256`), `Discard` (missing folder is fine) and
  `ClearReceived` (deletes `.incoming` only). `Id` is validated (32 hex characters) before any path is built.
  `CreateAsync` becomes `ReceiveAsync` + `CreateFrom` (one copy path). Deleting under `.incoming` clears read-only
  attributes first (a small private helper; there is no shared one). Update the `Projects.Storage` description to
  the approved wording; add the examples "a book left over by an earlier run; leftovers are cleared → nothing in the
  temporary place, projects unchanged" and "`book.txt` is uploaded → refused, no project, nothing in the temporary
  place" (the latter extends the existing refusal scenario's Then, or is a second Then step).
  Rule: `Projects.Storage` (examples 3–4 of the changed rows; existing examples unchanged) · Feature:
  `Projects.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"` green, count not 0;
  the existing `Projects.Storage` and `Projects.Slug` scenarios pass unchanged; `dotnet build BookTranslator.slnx`
  green.

- [x] **2. Find projects by content, with backfill; discard a duplicate.** Add `FindBySource(sha256)` to
  `IProjectStore` / `FileProjectStore`: projects whose `SourceSha256` matches (ordinal); a project without one whose
  source file exists gets it computed and saved first (reload right before writing, change only `SourceSha256`); a
  missing source file gives no hash and no error. Add the `Rule: Projects.Duplicate` block with the approved
  description and examples 1–5 (new book created; same content under another name → already in "the-hobbit", no new
  project; same name, other content → "the-hobbit-2"; old project without a recorded hash → recognized and now
  records it; another project asked for → "the-hobbit-2" with content A, the next upload of A → already in both).
  Add the `Projects.Storage` example "upload content A is already in 'the-hobbit'; it is discarded → only
  'the-hobbit' exists, nothing in the temporary place". New steps: upload with content, "already in the projects
  {}", "another project is asked for", "the upload is discarded", a project made before this feature (its
  `project.json` without `sourceSha256`).
  Rule: `Projects.Duplicate` (examples 1–5), `Projects.Storage` (discard example) · Feature: `Projects.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"` green, count not 0;
  the backfill example is red with the backfill removed (checked once, then restored).

- [x] **3. `IFolderRecycler` and its Windows implementation.** Add `IFolderRecycler` to
  `src/BookTranslator.Core/Platform/PlatformInterfaces.cs`. Create
  `src/BookTranslator.App/Platform/ShellFolderRecycler.cs`: `SHFileOperation` with `FO_DELETE` and `FOF_ALLOWUNDO |
  FOF_NOCONFIRMATION | FOF_SILENT | FOF_WANTNUKEWARNING`, double-null-terminated path; a non-zero result or
  `fAnyOperationsAborted` throws `IOException`. `FileProjectStore` gets the constructor parameter
  `IFolderRecycler recycler` (not used yet); `Program.cs` registers `ShellFolderRecycler` and passes it; the steps
  pass a fake `RecordingFolderRecycler` that records the folders it was given (in `Fakes.cs`).
  Rule: none (Windows shell, no seam; spec §5).
  **Verification:** `dotnet build BookTranslator.slnx` green with no new warnings; `dotnet test BookTranslator.slnx`
  green.

- [x] **4. Delete a project in the store.** Add `Delete(slug)` to `IProjectStore` / `FileProjectStore`:
  `PathsFor` (invalid slug refused), no loadable project → refused ("not found"), rename probe
  `<slug>` → `<slug>.deleting` → back (failure → refused, "a file of this project is in use"), then
  `recycler.Recycle(paths.Root)` with the original path. Add the `Rule: Projects.Delete` block with the approved
  description and examples 1–5 (recycled and gone from the list; a file held open → refused, nothing recycled,
  project complete; no such project; "../x"; deleted then uploaded again → created, not a duplicate). The open file
  is a `FileStream` held with `FileShare.Read` until the scenario ends. The fake recycler moves the folder away
  (into the temp folder) so the list really changes.
  Rule: `Projects.Delete` (examples 1–5) · Feature: `Projects.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"` green, count not 0;
  the "file in use" example is red with the probe removed (checked once, then restored).

- [x] **5. Upload flow and delete in `ProjectService`; clear leftovers at start.** In
  `src/BookTranslator.App/Services/ProjectService.cs` add `UploadResult` / `Created` / `Duplicate`, `UploadAsync`
  (receive, then `FindBySource` off the circuit with `Task.Run`; no match → `CreateFrom`), `CreateAnyway`, `Discard`
  and `Delete` (`EnsureIdle` first, then `store.Delete` with `Task.Run`). `CreateAsync` stays. In `Program.cs` call
  `ClearReceived()` after `SingleInstance.TryAcquire()` succeeded, before the web app starts.
  Rule: none (App project, not referenced by the Specs; spec §5).
  **Verification:** `dotnet build BookTranslator.slnx` green with no new warnings; `dotnet test BookTranslator.slnx`
  green.

- [x] **6. Drop zone on the Projects page.** In `Projects.razor` the "New project" card becomes the drop zone: the
  `InputFile` (`multiple`, `accept=".epub,.pdf"`) stretched transparent over it, a highlight class while a file is
  dragged over it (`dragenter` / `dragleave` / `drop` on the card, no JavaScript); styles in `wwwroot/app.css`. Files
  one after the other, at most 20 per drop (more → message, nothing uploaded); "Checking…" while the duplicate check
  runs. One file: `Created` → navigate; `Duplicate` → card with links to every existing project, "Open existing"
  (opens the first by title, discards) and "Create another anyway". Several files: summary ("2 created, 1 already
  in a project, 1 refused"), duplicates as rows with the same two actions, refused files with the reason. The page
  implements `IDisposable` and discards pending duplicates.
  Rule: none (UI; spec §5).
  **Verification:** `dotnet build BookTranslator.slnx` green; in the running app (fake model is enough) one new
  book is created and opened, the same book again shows the duplicate card.

- [x] **7. Delete button on the project page.** In `Project.razor` a "Delete project…" button under the title opens
  the confirmation card ("Delete <title> (<From> → <To>)? The project folder goes to the Recycle Bin." with
  "Delete" / "Cancel"). Success → navigate to the Projects page; a refusal → the page's `ErrorBox`, project stays.
  Rule: none (UI; spec §5).
  **Verification:** `dotnet build BookTranslator.slnx` green; in the running app a test project is deleted and
  shows up in the Recycle Bin.

- [x] **8. Overview, full suite, backlog.** Regenerate the rules overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`),
  keep the `Meta` scenarios green. In `.doc/plans-issues.md` move the "In progress" entry to "Done" (manual check
  pending).
  **Verification:** `dotnet test BookTranslator.slnx` green; `.doc/rules-overview.md` lists `Projects.Duplicate`,
  `Projects.Storage` and `Projects.Delete`; `git status` shows no stray files under `tests/`.

- [x] **9. Manual check (with the user).** The spec §5 list: drop one new book, one duplicate, a mix of three, a
  `.txt`; leave the page with a pending duplicate and confirm `.incoming` is empty; delete a project, restore it
  from the Recycle Bin and open it in the app; try to delete while its job runs and while its output EPUB is open
  in a reader; delete in a OneDrive-synced projects root; if at hand, a drive without a Recycle Bin (the
  "delete permanently?" warning appears, "No" keeps the project; note whether the dialog opens behind the browser).
  **Verification:** each item's result recorded under this task.
  **Done (2026-12-07):** the user reported the manual tests as succeeded; per-item results not recorded separately.

## Review follow-ups (from `review.md`, 2026-12-07)

- [x] **10. Safe probe in `Delete` (F1).** In `FileProjectStore.Delete` split the probe: (a) if
  `<slug>.deleting` already exists, refuse with its own message naming that folder ("a folder left over from an
  earlier delete is in the way: rename or remove `<slug>.deleting`"), nothing moved; (b) a failed first move keeps
  today's "a file of this project is in use" refusal; (c) a failed move back is retried (5 × 100 ms, like
  `DeleteFolder`); if it still fails, throw an `IOException` saying the project folder was left as
  `<slug>.deleting` and must be renamed back to `<slug>`, and do not recycle. Add the example "a folder
  `the-hobbit.deleting` is in the way; 'the-hobbit' is deleted → refused, nothing goes to the Recycle Bin,
  'the-hobbit' is listed and complete" under `Rule: Projects.Delete` with existing steps plus one new Given (the
  leftover folder; reason: no existing step creates a folder next to a project). The move-back failure (c) has no
  seam; it is checked by reading the code and covered by the build.
  Rule description extended (approved by the user on 2026-12-07): "Deleting a project moves its whole folder to the
  Recycle Bin under its own name, and the project is gone from the list; a project with a file in use, one that does
  not exist, or one whose folder from an earlier failed delete is in the way, is refused and nothing is moved."
  Rule: `Projects.Delete` (new example 6) · Feature: `Projects.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"` green, count not 0; the
  new example is red without check (a) (checked once, then restored).
  **Done (2026-12-07):** green (23 in `Description=Projects`). Without check (a) the example stayed green at first:
  the first move then fails on the existing destination and gives the "in use" refusal, so refusal and "nothing
  moved" alone cannot tell the two apart. New Then step `the refusal names {}` (reason: the leftover case differs
  from "in use" only by its message); with it the example is red without check (a), green with it. New Given
  `a folder {} is in the way` as planned. Move back: `MoveBack`, 5 tries 100 ms apart, then an `IOException` naming
  `<slug>.deleting`; checked by reading the code.

- [x] **11. No empty project folder after a failed `CreateFrom` (F2).** In `FileProjectStore.CreateFrom`, when
  `Directory.Move` fails, delete `<slug>\` if it is empty, then rethrow. Add the example "upload content A is already
  in 'the-hobbit'; it is discarded; another project is asked for → refused, only 'the-hobbit' exists, no empty
  'the-hobbit-2' folder" under `Rule: Projects.Storage` (fits the current description: "discarded … leaves nothing
  behind"). Step change: "another project is asked for" uses the last received book even after a discard (keep it in
  a separate field) and records a refusal instead of throwing; one new Then for "no folder {}" (reason: `List()`
  ignores an empty folder, so "the projects are" cannot see it).
  Rule: `Projects.Storage` (new example) · Feature: `Projects.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"` green, count not 0; the
  new example is red without the cleanup (checked once, then restored).
  **Done (2026-12-07):** green (24 in `Description=Projects`); red without the cleanup ("found True"), restored.
  The cleanup itself is best effort (an error while removing the empty folder is swallowed so the move's own
  error is rethrown). Step `another project is asked for` uses `_lastReceived` and records an `IOException` as
  the refusal; new Then `there is no folder {}` as planned.

- [x] **12. Pending duplicates across drops and after leaving the page (F4, F5).** In `Projects.razor` store the
  single/multi mode with each pending entry (a small private record `PendingDuplicate(Duplicate Duplicate, bool
  Single)` or equivalent), so a later drop does not change the buttons of earlier rows. Add a `_disposed` flag set in
  `Dispose`; a duplicate that arrives after it is discarded at once instead of added to `_pending`.
  Rule: none (UI; spec §5).
  **Verification:** `dotnet build BookTranslator.slnx` green with no new warnings; `dotnet test BookTranslator.slnx`
  green; by hand: a multi-file drop with a duplicate, then a single duplicate drop → the old row still shows
  "Don't create".
  **Done (2026-12-07):** `PendingDuplicate(Duplicate, Single)`, `_singleDrop` field replaced by a local; `_disposed`
  set in `Dispose`, a late duplicate is discarded at once. App build: 0 warnings, 0 errors (built into a scratch
  output folder, because the running app locked `bin\Debug`); `dotnet test BookTranslator.slnx` green. **The hand
  check is still open** (needs the running app with this build).

- [x] **13. Spec and comment to the as-built design (F3, F6, F7, F8).** `spec.md` §3: multi-file duplicate rows offer
  "Don't create" and "Create another anyway" (F3); `ProjectService.DeleteAsync(string slug) : Task` in the signature
  block and the class diagram (F7). §4: the shell may show its own "file in use" dialog (no `FOF_NOERRORUI`,
  `hwnd` zero), possibly behind the browser, and the delete waits for it (F6); add the task 10 refusal for a
  leftover `<slug>.deleting`. `ShellFolderRecycler.cs`: the layout comment says "64-bit process (x64 or ARM64)"
  instead of "this app only runs as x64" (F8). F9 needs no change.
  Rule: none (documentation).
  **Verification:** `spec.md` diagrams pass `java -jar <plantuml.jar> -checkonly`; `dotnet build BookTranslator.slnx`
  green.
  **Done (2026-12-07):** spec §3 (delete probe, `DeleteAsync`, multi-file rows, drop mode per row, late
  duplicates), §4 (shell dialogs, leftover `<slug>.deleting`, failed `CreateFrom`), §5 (row for the task 11
  example), §6 (class diagram, delete flow). `-checkonly` exit 0. Comment in `ShellFolderRecycler.cs` updated.

- [x] **14. Overview, full suite, backlog.** Regenerate the rules overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`),
  keep the `Meta` scenarios green. In `.doc/plans-issues.md` remove the entry from "Waiting for a manual check" and
  drop "Manual check pending" from the "Done" entry.
  **Verification:** `dotnet test BookTranslator.slnx` green; `.doc/rules-overview.md` shows the new examples;
  `git status` shows no stray files under `tests/`.
  **Done (2026-12-07):** overview regenerated; 218 passed, 0 failed. Backlog: entry removed from "Waiting for a
  manual check"; the "Done" entry notes the open task 12 hand check.

## Review round 2 and test review follow-ups (from `review.md` round 2 and `test-quality.md`, 2026-12-07)

Accepted by the user on 2026-12-07: R2, R3, T1, T3, T4, T5. Not taken: R1 (hand check only), R4–R7, T2, T6–T8.

- [x] **15. "A deleted book can be uploaded again" must be able to fail (T1).** In `ProjectSteps.cs` split the
  delete step: the `Given` form `the project {} was deleted` calls `Store.Delete` without catching (a refused delete
  fails the scenario); the `When` form `the project {} is deleted` keeps recording the refusal. In `Projects.feature`,
  scenario "A deleted book can be uploaded again": add `Then the book is already in the projects (none)` before
  `And the projects are "the-hobbit"` (existing phrase; `ListArg` accepts `(none)` for an empty list, so no new step).
  Rule: `Projects.Delete` (example 5) · Feature: `Projects.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"` green, count not 0; the
  scenario is red when `FindBySource` is made to return the deleted project (e.g. `Delete` temporarily skips
  `recycler.Recycle`) — checked once, then restored.
  **Done (2026-12-07):** green (24 in `Description=Projects`); red with `Recycle` skipped ("found the-hobbit"),
  restored. New method `GivenDeleted`, no new phrase.

- [x] **16. Refusals name their reason; one Scenario Outline (T3, T4).** Replace "A project that does not exist is
  refused" and "A name with a folder part is refused" with one `Scenario Outline: A project that cannot be found is
  refused` with columns `project` and `reason`: `"dune"` → `"not found"`, `"../x"` → `"Invalid project name"`; steps
  `When the project <project> is deleted`, `Then the delete is refused and nothing went to the Recycle Bin`,
  `And the refusal names <reason>`. Add `And the refusal names "in use"` to "A project with a file in use is
  refused". Existing phrases only.
  Rule: `Projects.Delete` (examples 2–4) · Feature: `Projects.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"` green, count not 0; the
  `"../x"` row is red when `PathsFor` is made to accept any name (checked once, then restored).
  **Done (2026-12-07):** green (24 in `Description=Projects`); red on the `"../x"` row ("Project not found: ../x"),
  restored.

- [x] **17. Equal titles are listed in slug order (T5).** In `FileProjectStore.List()` add
  `.ThenBy(p => p.Slug, StringComparer.Ordinal)` after the title order, so projects with the same title no longer
  depend on the file system's enumeration order (this also makes "Open existing" — the first by title —
  deterministic). Spec §4 "Same content, several projects": "opens the first by title, then by name (slug)".
  Rule: none (no rule pins the list order; the two `Projects.Duplicate` scenarios with equal titles cover it).
  **Verification:** `dotnet build BookTranslator.slnx` green; `dotnet test BookTranslator.slnx` green.
  **Done (2026-12-07):** App (with Core) built into a scratch folder with 0 warnings, because the running app locked
  `bin\Debug`; 218 tests passed after the task 19 overview regeneration.

- [x] **18. UI guards: no navigation after leaving the page, no second delete (R2, R3).** `Projects.razor`: after
  the upload loop, a single-file `Created` navigates only when `!_disposed`. `Project.razor`: a `_deleting` flag set
  while `DeleteAsync` runs (cleared in `finally`); while it is set, neither "Delete project…" nor the confirmation
  buttons are shown, and a "Deleting…" line is.
  Rule: none (UI; spec §5).
  **Verification:** `dotnet build BookTranslator.slnx` green with no new warnings (App into a scratch output folder
  if the running app locks `bin\Debug`); by hand: start a delete and see "Deleting…" without buttons; leave the
  Projects page during "Checking…" of a large book and stay on the page you went to.
  **Done (2026-12-07):** App build 0 warnings, 0 errors (scratch folder). `DeleteAsync` also returns at once when a
  delete is already running. **The hand checks are still open** (need the running app with this build).

- [x] **19. Overview, full suite, backlog.** Regenerate the rules overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`),
  keep the `Meta` scenarios green. In `.doc/plans-issues.md` update the "Done" entry (tasks 15–18 done; open hand
  checks: task 12 and task 18).
  **Verification:** `dotnet test BookTranslator.slnx` green; `.doc/rules-overview.md` shows `Projects.Delete` with
  the changed scenario/case counts; `git status` shows no stray files under `tests/`.
