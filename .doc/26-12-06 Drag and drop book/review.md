# Review — Drag and drop a book to create a project, and delete a project

Branch `feature/drag-and-drop-book`, compared with `main` (uncommitted working tree).
Inputs: `spec.md`, `todo.md`, `git diff main`, the two new files (`ReceivedBook.cs`, `ShellFolderRecycler.cs`).

- Round 1 — 2026-12-07 01:14: findings F1–F9; follow-ups became todo tasks 10–14.
- Round 2 — 2026-12-07 (this version): checks tasks 10–14 against F1–F9 and reviews the whole diff again; new
  findings R1–R7.

## 1. Summary & verdict

All round 1 findings are resolved or documented: the delete probe is safe (F1), a failed `CreateFrom` leaves no empty
folder (F2), pending duplicates keep their drop mode and are discarded after the page is gone (F4, F5), and the spec
matches the as-built UI, signatures and risks (F3, F6, F7, F8). F9 stays as accepted.

- `dotnet build BookTranslator.slnx`: Core and Specs green; the App project could not be copied into
  `bin\Debug` because the running app (`BookTranslator`, PID 167340) locks it (MSB3027, not a code error). Built into a
  scratch output folder instead: **0 warnings, 0 errors**.
- `dotnet test BookTranslator.slnx`: **218 passed, 0 failed, 0 skipped** (the `Meta` scenarios included).
- Manual check: task 9 reported as succeeded on 2026-12-07; the task 12 hand check (an old multi-drop row keeps
  "Don't create" after a single duplicate drop) is **still open**.

**Verdict: approve.** No finding blocks the merge. R1–R3 are Low UI robustness issues (fix now or park in the
backlog); R4–R7 are Info or Nit. Before merge: run the task 12 hand check.

## 2. Spec compliance checklist

| Spec item | Status |
|---|---|
| `ReceivedBook(Id, FileName, Sha256)`, `TranslationProject.SourceSha256` | Done |
| `ReceiveAsync`: name refused before writing, `.incoming\<guid N>\`, copy + incremental SHA-256 in one pass, lower-case hex, folder deleted on failure | Done |
| `FindBySource`: ordinal match, backfill with reload before save, missing source → no hash, no error | Done |
| `CreateFrom`: slug as before, `Directory.Move` into `source\`, `SourceSha256` saved; empty `<slug>\` removed on a failed move | Done (F2 fixed; see R4) |
| `Discard` (missing folder is fine), `ClearReceived` (only `.incoming`), read-only attributes cleared | Done (5 × 100 ms retry, harmless addition) |
| `ReceivedBook.Id` validated before it becomes a path | Done (32 hex characters) |
| `CreateAsync` = `ReceiveAsync` + `CreateFrom` (one copy path) | Done |
| `Delete`: `PathsFor`, "not found", leftover `<slug>.deleting` refused with its own message, probe, move back retried 5 × 100 ms then a message naming the folder, `Recycle` with the original path | Done (F1 fixed) |
| `IFolderRecycler` in Core, `ShellFolderRecycler` with the four flags, throws on error or abort; layout comment "64-bit process" | Done (F8 fixed) |
| `ProjectService`: `UploadResult` / `Created` / `Duplicate`, `UploadAsync` (find off the circuit, discard on error), `CreateAnyway`, `Discard`, `DeleteAsync` with `EnsureIdle` | Done (F7 now in the spec) |
| `Program.cs`: `ClearReceived()` after the single-instance check; `IFolderRecycler` registered | Done |
| Drop zone: transparent `InputFile` (`multiple`, `accept`), highlight class, no JavaScript, styles in `app.css` | Done (see R1) |
| At most 20 files per drop, more → message, nothing uploaded; "Checking…" while the check runs | Done |
| One file: `Created` → navigate; `Duplicate` → card with links, "Open existing" (first by title), "Create another anyway" | Done (see R2) |
| Several files: summary, rows with "Don't create" / "Create another anyway", refused files with reason | Done (F3 now in the spec) |
| Each pending duplicate keeps the mode of its drop; a duplicate arriving after dispose is discarded at once | Done (F4, F5 fixed; hand check open) |
| `Project.razor`: "Delete project…" under the title, confirmation card text, `ErrorBox` on refusal, navigate on success | Done (see R3) |
| Rules `Projects.Duplicate` (5 examples), `Projects.Storage` (4 new examples), `Projects.Delete` (6 examples); descriptions match the approved wording (Delete extended 2026-12-07) | Done |
| `.doc/rules-overview.md` regenerated | Done (40 ✅, matches the feature file) |

## 3. Round 1 findings — status

| ID | Severity | Finding | Status |
|---|---|---|---|
| F1 | Medium | Failed probe could leave the project hidden as `<slug>.deleting` | Fixed (task 10): leftover check (a), `MoveBack` with retries and its own message (c); scenario "A folder left over from an earlier delete is refused", red without (a) |
| F2 | Low | Empty project folder after a failed `CreateFrom` | Fixed (task 11): best-effort removal of an empty `<slug>\`; scenario "A project asked for after a discard leaves no folder behind", red without the cleanup |
| F3 | Low | Multi-file rows offer "Don't create" | Accepted; spec §3 updated (task 13) |
| F4 | Low | Single/multi mode per drop, pending list not | Fixed (task 12): `PendingDuplicate(Duplicate, Single)`; hand check open |
| F5 | Low | Duplicates added after leaving the page | Fixed (task 12): `_disposed`, late duplicates discarded |
| F6 | Info | Shell error dialogs during the recycle | Documented in spec §4 |
| F7 | Info | `Delete` is `DeleteAsync` | Spec §3 and §6 updated |
| F8 | Info | Struct layout comment said "x64" | Comment now says "64-bit process (x64 or ARM64)" |
| F9 | Info | A backfill write failure fails the upload | Accepted, no change |

## 4. Round 2 findings

### R1 — Low — A drop outside the zone, or during an upload, opens the book in the browser

The drop works because the transparent `InputFile` is the drop target. A file dropped anywhere else on the page (the
project list, the header, a duplicate card) gets the browser's default action: a PDF is opened in the tab, an EPUB is
downloaded. The same is expected while an upload runs, because the `InputFile` is then `disabled` and a disabled input
does not take the drop. Opening the PDF leaves the app's page, which ends the circuit, so pending duplicates are
discarded (by `Dispose`). No data is lost, but the user lands on a PDF viewer instead of a project. Not in spec §4;
not verified by hand (expected browser behavior, Edge/Chrome).

Recommended: check by hand (drop a PDF on the project list, and on the zone during "Checking…"). If confirmed, park in
the backlog. A fix without JavaScript needs care: `@ondragover:preventDefault` / `@ondrop:preventDefault` on a page
wrapper would also cancel the drop that bubbles up from the `InputFile`, so it must not wrap the drop zone.

### R2 — Low — A single-file upload still navigates after the user left the page

`Projects.razor:133`: after the loop, a `Created` result of a single-file drop always calls
`Navigation.NavigateTo($"projects/{only.Slug}")`. If the user went to another page during "Checking…" (a large book,
or the first backfill), the circuit is still alive and the app pulls the user from the page they chose to the new
project. The `_disposed` flag exists already.

Recommended fix: skip the navigation when `_disposed` (the project is created anyway and is in the list).

### R3 — Low — A delete can be started twice

`Project.razor:25`, `DeleteAsync`: `_confirmDelete` is set to `false` before the delete is awaited, so the
"Delete project…" button is back while `store.Delete` runs (the probe can retry for up to ~0.5 s; the shell can wait
for its own dialog, F6). A second confirmation starts a second `Delete` of the same project. It does not lose data —
the second call finds the folder gone ("not found"), being probed ("leftover … in the way") or in use — but the user
sees a confusing refusal after a delete that actually succeeded, possibly while the page is navigating away.

Recommended fix: a `_deleting` flag that hides or disables both buttons until the delete returns.

### R4 — Info — `CreateFrom` can still leave an unlisted folder when `Save` fails

`ProjectStore.cs:120`: when `Save(project)` fails after the move, `<slug>\source\<book>` exists without
`project.json`. The book has left `.incoming`, the folder is not listed and takes the slug. Same class as F2, but
`Json.Write` is atomic (`AtomicFile`), so it needs a disk or permission failure. No change recommended; worth knowing
when a user reports a "missing" project.

### R5 — Info — Changing the projects root while duplicates are pending

`Incoming` reads `projectsRoot()` at every call. If the projects root is changed in the settings while a duplicate is
pending, `Discard` and "Create another anyway" look in the new root: the discard does nothing and the create fails
(the F2 cleanup removes the empty folder). The received book stays in the old root's `.incoming`, and `ClearReceived`
at the next start only clears the current root, so it stays there for good. Single user, rare; accepted. A line in
spec §4 would document it.

### R6 — Nit — The "refused" part of the task 11 example is not asserted

Scenario "A project asked for after a discard leaves no folder behind": spec §5 says "→ refused, only 'the-hobbit'
exists, no empty 'the-hobbit-2' folder". The step records the `IOException` in `_refusal`, but no `Then` checks it; the
outcome (no project, no folder) is checked. A wrong behavior (a project created) would still turn the scenario red, so
the risk is low. Optional: a `Then` that the request was refused (an existing step does not fit: "the upload is
refused and there is no project" also asserts an empty list).

### R7 — Nit — Small tidiness items

- `ProjectStore.cs:25-26`: a double blank line after `IncomingFolder`.
- `Projects.razor:72-84`: the `PendingDuplicate` record sits between the fields; `_created` is a field while
  `duplicates` is a local of `UploadAsync` (both are only used there).
- `ProjectSteps.cs`: `_pending`, `_alreadyIn` and `_lastReceived` are declared between step methods, not with the
  other fields at the top.

## 5. Tests

- 15 new or changed scenarios under `Projects.Duplicate` (5), `Projects.Storage` (4 new, 1 extended) and
  `Projects.Delete` (6) cover every example of spec §5, including the two round 1 examples. One assertion style
  (AwesomeAssertions) in `ProjectSteps.cs`.
- Both round 1 scenarios were checked red without their fix (todo tasks 10, 11). The task 10 note explains why a new
  `Then` (`the refusal names {}`) was needed: without it, the leftover case was indistinguishable from "in use".
- New step phrases since round 1 (`a folder {} is in the way`, `the refusal names {}`, `there is no folder {}`) each
  have their reason in the task's done note.
- Not covered by scenarios, as agreed in spec §5: the UI, discard on dispose, the `EnsureIdle` guard,
  `ShellFolderRecycler`, the `MoveBack` failure path (no seam; read in code: 5 tries 100 ms apart, then an
  `IOException` naming `<slug>.deleting`, nothing recycled), and `ProjectService.UploadAsync`'s `catch → Discard`.

## 6. Recommended follow-ups

1. Before merge: the task 12 hand check (multi-file drop with a duplicate, then a single duplicate drop → the old row
   still shows "Don't create").
2. R2, R3 — two small guards in `Projects.razor` and `Project.razor` (a few lines each); can be one task.
3. R1 — check by hand; if confirmed, a backlog entry ("A file dropped outside the drop zone opens in the browser").
4. R5 — optional line in spec §4. R6, R7 — optional, can ride along with task 2 of this list.
5. Not part of the feature: the untracked `BookTranslator.code-workspace` in the repository root (layout rule: no
   source files there) — commit it deliberately, ignore it, or delete it.

## 7. Diagrams (as built)

No deviation from the spec diagrams (spec §6 was updated in task 13). The delete flow as built, with the round 2
note:

```plantuml
@startuml
start
:Delete project confirmed;
note right: R3 - the Delete button is back\nwhile this runs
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
:navigate to Projects page;
stop
@enduml
```

The upload loop of `Projects.razor` as built:

```plantuml
@startuml
start
:files dropped or picked;
if (more than 20?) then (yes)
  :message, nothing uploaded;
  stop
endif
repeat
  :UploadAsync(file);
  if (Created?) then (yes)
    :count it;
  elseif (Duplicate and page disposed?) then (yes)
    :discard at once;
  elseif (Duplicate?) then (yes)
    :add PendingDuplicate with the drop mode;
  else (error)
    :add to refused;
  endif
repeat while (more files?)
if (single file?) then (yes)
  :navigate to the created project, or show the duplicate card / error;
  note right: R2 - navigates even after\nthe page was left
else (no)
  :summary, rows, refused list;
endif
stop
@enduml
```
