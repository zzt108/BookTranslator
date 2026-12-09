# Review — Dashboard profile picker removal (Phase 4)

Base: `main` · Branch: `bug/dashboard-profile-picker` · Draft PR #13 · Reviewed 2026-12-09.

## 1. Summary & Verdict

The Dashboard's Engine card no longer offers a `Profile` picker or a **Start** button. The page keeps
`EngineStatusLine`, **Stop**, the Setup link and `ErrorBox`; the hint now says each project picks its own model.
`_profileId` and the `IProfileStore` injection are gone. The change is exactly what the spec asked for, nothing more.

- Build: `dotnet build BookTranslator.slnx` green, 0 warnings, 0 errors.
- Tests: `dotnet test BookTranslator.slnx` 451 passed, 0 failed, 0 skipped (`Meta` scenarios included).
- Manual check: confirmed by the user (todo task 6).

**Verdict: ready to merge** once the pending changes are committed (F1). No blocking findings.

## 2. Spec Compliance Checklist

| Spec item | Status |
|---|---|
| §1 Remove the `Profile` `<select>` | Done |
| §1 Remove the **Start** button | Done |
| §1 Keep `EngineStatusLine`, **Stop**, Setup link | Done, markup unchanged |
| §1 Reword the hint (§3 proposal text) | Done, text matches §3 word for word |
| §2 Only `Dashboard.razor` changes in source | Done; no Core or test project change |
| §3 Remove `_profileId` and its `OnInitialized` assignment | Done |
| §3 Remove `@inject IProfileStore Profiles` | Done |
| §3 Keep `Watch(Engine.Changes)` | Done |
| §3 Keep `<ErrorBox Message="@Error" />` | Done |
| §4 0 new warnings | Done, 0 warnings |
| Out of scope: Setup picker and `EngineService.StartInBackground` untouched | Done; `StartInBackground` has one caller left (`Setup.razor:100`) |
| §5 Full suite green | Done, 451/451 |
| §5 Manual check 1–4 | Done (user) |
| todo task 1: `.version/pr-13` marker | Created, not committed yet (F1) |

## 3. Findings

| ID | Severity | Finding | Recommendation |
|---|---|---|---|
| F1 | Medium (process) | The implementation is uncommitted: `Dashboard.razor`, `todo.md`, `plans-issues.md` are modified and `.version/pr-13` is untracked. Until the marker is committed, a build on another checkout shows feature number 12. | Commit all four with the Phase 3 commit (user approves the message first). |
| F2 | Low (scope) | `plans-issues.md` gains two entries unrelated to this bug ("Setup test button has a fixed target language", "Favorite languages"), reported during the manual check. The spec §2 only mentioned an optional "per-project engine warm-up" idea, which was not parked. | Fine to ship with this branch as documentation. Decide whether the warm-up idea (rejected option B in the issue file) should be parked too; otherwise drop it from spec §2 as not wanted. |
| F3 | Info | With Start gone, a failed engine can no longer be retried from the Dashboard; the user retries via a job or Setup. | None; accepted in spec §4. |
| F4 | Info | `TrialTab.razor` also has a profile picker. It is not the same problem: a trial runs per profile and passes the choice to `Jobs.StartTrial`, so the picker has a real effect. | None. |

No logic errors, no leaks: the page only lost state and markup; the remaining subscription (`Watch(Engine.Changes)`)
is the same as before and disposed by `LiveComponent` as before.

## 4. Missing Tests

None required: no rule is created or changed (no Example Mapping, decided in Phase 1), and the suite has no
Dashboard markup coverage. The manual check covers the visible behaviour.

## 5. Recommended Follow-ups

- Commit (F1).
- Optional backlog item: "per-project engine warm-up" (F2), only if the user wants it.
- Parked in `.doc/plans-issues.md` (reported during this review, not part of this bug): "Retry of a failed queue book
  seems to do nothing, and re-adding it moves it to the end". Retry should keep the book in its old place.

## 6. As-built Diagrams

Engine start paths as built. Same as spec §6, no deviation. The Trial tab path (unchanged by this feature) is
added for completeness.

```plantuml
@startuml
skinparam componentStyle rectangle
component "Dashboard" as Dash
component "Project job\n(JobService)" as Job
component "Trial tab\n(JobService.StartTrial)" as Trial
component "Setup test" as Setup
component "EngineService /\nLlamaServerHost" as Engine

Job --> Engine : StartAsync(project profile)
Trial --> Engine : StartAsync(trial profile)
Setup --> Engine : StartInBackground(Setup picker)
Dash --> Engine : StopAsync only
Engine ..> Dash : Status (state, profile)
@enduml
```

Dashboard Engine card as built:

```plantuml
@startuml
start
:Render EngineStatusLine (state, loaded profile);
if (Stop clicked?) then (yes)
  if (job running or engine not running?) then (yes)
    :Stop disabled;
  else (no)
    :Engine.StopAsync();
    if (failed?) then (yes)
      :ErrorBox shows the error;
    endif
  endif
endif
if (Engine.ServerPath is null?) then (yes)
  :Show link to Setup;
endif
stop
@enduml
```
