# Review — User friendly UI (Phase 4)

Branch `feature/user-friendly-ui` (draft PR 15), working tree against `main`, reviewed 2026-12-09.

## 1. Summary & Verdict

The code follows the spec closely. Core (`CreatedAt`, `ProjectListView`) is small, pure where it should be, and covered
by 18 scenario examples under three new rules. The UI rewrite (Dashboard two columns, `SystemPanel`, Projects table
with sort memory and whole-page drop, token-based `app.css`) matches §3.3–§3.5, with two recorded deviations
(`JobPanel.Explain`, the row menu driven by `@onclick` instead of `@ontoggle`).

- `dotnet build BookTranslator.slnx`: green, 0 warnings.
- `dotnet test BookTranslator.slnx`: 473 passed, 0 failed. `--filter "Description=Projects"`: 57 passed.
- `.doc/rules-overview.md`: the three new rules are listed (CreatedAt 5/5, Sort 6 examples, Filter 7 examples); `Meta`
  scenarios green.

**Verdict: not ready to merge yet.** No finding is a defect in tested code, but:

1. the UI has not been run at all: todo task 2 (drop spike) and task 13 (manual checks 0–5, light and dark mode) are
   open (F2);
2. the whole-page drop does not cover the whole page, and a drop outside the covered area opens the file in the
   browser tab, leaving the app (F1).

Fix F1, run the manual checks, then merge.

## 2. Spec Compliance Checklist

| Spec item | Status | Note |
|---|---|---|
| §3.1 `TranslationProject.CreatedAt` (`DateTimeOffset?`, init) | ✅ | |
| §3.1 `FileProjectStore(…, TimeProvider? time = null)`, `CreateFrom` sets it | ✅ | |
| §3.1 `Load` fills from folder creation time, never writes | ✅ | `FolderTime` builds a UTC `DateTimeOffset` |
| §3.1 `List()` order unchanged | ✅ | |
| §2 `Program.cs` passes the registered `TimeProvider` | ✅ | `TimeProvider.System` is registered at line 48 |
| §3.2 `ProjectListView.Apply`: filter trimmed, invariant, IgnoreCase + IgnoreNonSpace | ✅ | |
| §3.2 sort: name `CurrentCultureIgnoreCase`, missing date oldest, ties title then slug ordinal | ✅ | |
| §3.3 header: title, search filter (oninput), "Add books" label + visually hidden `InputFile` | ✅ | |
| §3.3 `_projects` field, reloaded after upload and "create another anyway" | ✅ | |
| §3.3 table, sort headers as buttons, ▲/▼, `aria-sort`, Created starts descending | ✅ | |
| §3.3 empty states | ✅ | |
| §3.3 `localStorage` `bt.projects.sort`, `_sortLoaded` gate, interop exceptions caught | ✅ | unknown value → default (`Enum.IsDefined` guards numeric strings) |
| §3.3 whole-page drop: wrapper + sibling, always-mounted overlay, `Types` contains `"Files"` | ⚠️ | built as specified, but the wrapper only covers the content height (F1); spike not run (F2) |
| §3.3 `_dragOver = false` at the start of `UploadAsync` | ✅ | |
| §3.4 Dashboard grid `.work` / `.system`, stack below 60rem | ✅ | |
| §3.4 Dashboard watches `Jobs.Changes` only, own `ErrorBox` | ✅ | |
| §3.4 `SystemPanel`: engine line, Stop (small button), setup link, `<meter>` bars, own `ErrorBox`, watches Engine/Jobs/Monitor | ✅ | |
| §3.4 `JobPanel` compact, tooltips, one-line last outcome, "Nothing is translating." | ✅ | deviation: `Explain` parameter (todo task 10 done note) |
| §3.4 `QueuePanel` badges incl. Paused, `<details>` menu, `_menuOpen`, schedule on one line | ✅ | deviation: `@onclick:preventDefault` on `summary` instead of `@ontoggle` (todo task 10) |
| §3.4 "Unfinished, not queued" list, hidden when empty | ✅ | |
| §3.5 tokens, dark override of colours only, components, keep-list, `.dropzone`/`.dragover`/`state-*` removed | ✅ | no remaining use of the removed classes |
| §2 `MainLayout.razor` gets nav classes | ➖ | not changed: the nav is styled by element selectors (`nav a`, `nav a.active` from `NavLink`), so no markup change was needed (F3) |
| §5 rules `Projects.CreatedAt`, `Projects.Sort`, `Projects.Filter` with all examples | ✅ | |
| §5 manual checks 0–5 | ❌ | not done (F2) |
| Not in spec: `MajorVersion` 1 → 2 | ➖ | user request, recorded as todo task 1b |

## 3. Findings

| ID | Severity | Area | Finding |
|---|---|---|---|
| F1 | Medium | `Projects.razor` | Whole-page drop covers only the content, not the page |
| F2 | Medium | process | No manual check and no drop spike has run |
| F3 | Low | spec | `MainLayout.razor` listed in §2 but not changed |
| F4 | Low | `QueuePanel.razor` | Row menu closes only by its own button or an action |
| F5 | Low | `Projects.razor` | Project list is a snapshot while the page is open |
| F6 | Low | `ProjectSteps.cs` | Sort step treats any unknown direction word as ascending |
| F7 | Nit | `QueuePanel.razor` | `Act` discards the `Task` of `Try` |
| F8 | Nit | `Projects.razor` | Every `dragenter` is a server round trip |
| F9 | Info | `Projects.razor` | The "go through the tabs from left to right" hint is gone |

### F1 — Whole-page drop covers only the content (Medium)

The drag handlers sit on a plain `<div>` inside `<main>`. That div is only as tall as its content: header, hint and the
table. With a short project list, most of the window (everything below the table, plus the `nav` bar, which is outside
`<main>`) is not inside it. A drag that enters the window there never raises the wrapper's `dragenter`, so the overlay
stays hidden, and a drop there is not cancelled by `@ondrop:preventDefault`. The browser then does its default for a
dropped file: it opens the EPUB/PDF in the tab, which navigates away from the app and ends the Blazor circuit. The new
hint line says "Drop … anywhere on this page", which invites exactly that.

The overlay itself is fine once active (fixed, full viewport); the gap is only the activation area and the
not-yet-active drop.

Recommended fix, smallest first:

- give the wrapper a class with `min-height` that fills the viewport under the nav (for example
  `min-height: calc(100vh - <nav height> - <main padding>)`), so the area below the table counts; the nav stays
  uncovered, which is acceptable;
- or switch to the spec's fallback (§3.3): one small script on `document` `dragenter` / `dragover` / `drop`, which also
  covers the nav and removes the server round trip of F8.

Decide it together with the spike (todo task 2).

### F2 — No manual check and no drop spike has run (Medium)

Todo task 2 (spike: drop from Explorer in Edge and Chrome) and task 13 (manual checks 0–5 of spec §5, light and dark
mode) are unchecked. Tasks 9–12 record "visual check waits for task 13". The UI parts have no automated test seam, so
nothing has verified the Dashboard layout, the row menu, the sort memory across reload and restart, the drop overlay,
or that Setup, Profiles, Logs and the Project tabs still read well with the new stylesheet. Merge only after task 13
is recorded.

### F3 — `MainLayout.razor` listed but not changed (Low)

Spec §2 says `MainLayout.razor` gets "markup classes for the new nav style only". The nav is styled through `nav`,
`nav a`, `nav a.active` and `nav .version`, which the existing markup already matches, so no change was needed. Spec
deviation only: update §2 (or the todo task 9 done note) so the spec matches the build.

### F4 — Row menu closes only by its own button or an action (Low)

`_menuOpen` is cleared by a second click on the same `⋯` or by a menu action. A click elsewhere on the page or
Escape leaves it open, and opening another row's menu closes the first one only because `_menuOpen` holds one slug.
It works, but differs from the usual menu feel. Optional: close on `@onfocusout` of the `details` (with care: the
popup's buttons are inside it) or on Escape. Check how it feels during task 13 before changing anything.

### F5 — Project list is a snapshot (Low)

`_projects` is read in `OnInitialized` and after an upload or "create another anyway". A title proposed by a running
job, or a project deleted on another tab, shows only after navigating back to the page. Before this change the list
was read on every render, but renders happened only on user events, so the practical difference is small. This is the
spec's intended design (§3.3); recorded so it is a known trade-off, not a surprise. No change recommended.

### F6 — Sort step accepts any direction word (Low)

`WhenSorted(ProjectSortKey key, string direction)` maps `"descending"` to `true` and every other word to ascending. A
typo such as `Descending` or `desc` in a future scenario would run ascending and could pass silently when the expected
order happens to match. Recommended: accept exactly `ascending` / `descending` and throw otherwise. A candidate for
Phase 5 if it runs.

### F7 — `Act` discards the `Task` of `Try` (Nit)

`QueuePanel.Act(Action action)` does `_ = Try(action)`. It works because the `Action` overload of `Try` completes
synchronously, so `Error` is set before the handler returns and the render shows it. If an action ever becomes async,
its error would be set after the render and not shown until the next one. Make `Act` `async Task` and
`await Try(action)`; one line, no behaviour change today.

### F8 — Every `dragenter` is a server round trip (Nit)

`dragenter` bubbles from every child element the cursor crosses, and each one is a Blazor event: a SignalR message
and a re-render of the page. Harmless on loopback, but it is noise, and it is one more reason to prefer the script
fallback if F1 is fixed that way. With the `min-height` fix, leave it.

### F9 — Removed guidance hint (Info)

The old page started with "One project per book or string table. Upload it, then go through the tabs from left to
right." The new header has only the drop hint, as §3.3 specifies. The nav tooltip still explains Projects. Mentioned
only in case the user misses the sentence during task 13.

## 4. Recommended Follow-ups

1. F1: make the drop area fill the page (or take the script fallback), decided with the spike — todo task 2.
2. F2: run task 13 (manual checks 0–5, light and dark), record the results in `todo.md`.
3. F3: align spec §2 with the build (`MainLayout.razor` unchanged).
4. F6, F7: small, optional, can go into the same loop.
5. F4: only if task 13 shows the open menu is annoying.

Phase 5 (test review) is optional; the new tests are few and readable, F6 is the only item found here.

## 5. As-built Diagrams

### Dashboard composition (as built)

Same as spec §6. Additions marked: `JobPanel` gets `Explain="false"` on the Dashboard; the row menu state is owned by
`QueuePanel` through `@onclick`.

```plantuml
@startuml
skinparam componentStyle rectangle
package "Dashboard.razor" {
  package "work column" {
    [ErrorBox\n(Add to queue)] as DashErr
    [JobPanel\nShowLast=true, Explain=false] as Job
    [QueuePanel\nbadges, details menu\n_menuOpen via @onclick] as Queue
    [Unfinished, not queued\n(list, hidden when empty)] as Unfinished
  }
  package "system column" {
    [SystemPanel\nown ErrorBox, meters] as System
    [EngineStatusLine\nbadge] as Status
  }
}
System --> Status
Job ..> [JobService]
Queue ..> [JobService]
Unfinished ..> [JobService] : UnfinishedRuns()
System ..> [EngineService]
System ..> [JobService] : IsRunning (Stop)
System ..> [MonitorService]
note right of Job
  Deviation: Explain parameter
  (default true for the Project page)
end note
@enduml
```

### Whole-page drop (as built, with the F1 gap)

```plantuml
@startuml
start
:User drags files into the browser window;
if (cursor enters the content wrapper?) then (yes)
  if (DataTransfer.Types contains "Files"?) then (yes)
    :_dragOver = true (server round trip);
    :overlay.active: fixed, full viewport,\ntransparent InputFile on top;
    if (dropped on the overlay?) then (yes)
      :InputFile OnChange -> UploadAsync;
      :_dragOver = false;
    else (left the window)
      :dragleave -> _dragOver = false;
    endif
  else (no: text or link)
    :nothing;
  endif
else (no: below the table or over the nav)
  #pink:drop is not cancelled;
  #pink:browser opens the file,\nthe app page is gone (F1);
endif
stop
@enduml
```

### Creation date (as built)

Matches spec §6 "Creation date" without deviation.

```plantuml
@startuml
start
if (project created by CreateFrom?) then (new project)
  :CreatedAt = TimeProvider.GetUtcNow();
  :Save project.json;
else (Load of an existing project)
  if (project.json has createdAt?) then (yes)
    :use it;
  else (no)
    :Directory.GetCreationTimeUtc(folder)\nas UTC DateTimeOffset;
    note right: not written back;\na later Save stores it
  endif
endif
stop
@enduml
```
