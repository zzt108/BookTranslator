# Small fixes 3 — QA Review

Reviewed on 2026-12-12: `git diff main...HEAD` on `feature/small-fixes-3` (draft PR #29) against `spec.md`.

## 1. Summary & Verdict

**Verdict: ready to merge.** Both fixes are implemented as specified, with no spec deviation.

- `Project.razor`: `NavigationLock` asks before every internal navigation while the Source tab is dirty, the browser
  prompt covers close / F5 / typed URL, and one pending `_leave` drives the Stay / Discard card for both the tab
  switch and a link. Delete clears the guard before it navigates.
- `SourceTab.razor`: the Title input reports on every keystroke (`@bind:event="oninput"`); the warning has the
  new wording.
- `Projects.razor`: the hint names every extension of the `accept` list.
- Build: 0 warnings, 0 errors. Tests: 991 passed, 0 failed (no new tests, as planned: no test project references
  `BookTranslator.App`).
- **Guided manual check: ran on 2026-12-12**, all 9 steps OK, no exception in `logs\app-20261212.log`, test copy
  removed by step 8 (`manual-check.md`). The warning text was changed after the check (text only, not re-checked).

## 2. Spec Compliance Checklist

| Spec item | Status |
|---|---|
| §3 `NavigationLock` in the `else` branch, `ConfirmExternalNavigation="_sourceDirty"` | ✔ |
| §3 `_leave` replaces `_pendingTab`; no `_pendingTab` left in `src/` | ✔ |
| §3 `OnLeaving`: passes when clean or same page; otherwise prevents and sets `_leave` | ✔ |
| §3 `Go` clears the flag, then `NavigateTo(target)` | ✔ |
| §3 `IsThisPage`: absolute path, case-insensitive, relative target resolved | ✔ |
| §3 Tooltip of **Discard changes** from `Title` (tab / leave wording) | ✔ |
| §3 `SetSourceDirty(false)`, `Switch`, `Slug` change clear `_leave` | ✔ |
| §3 Delete clears `_sourceDirty` and `_leave` before `NavigateTo`; a failed delete keeps them | ✔ (inside `Try`, after `DeleteAsync`) |
| §3 Title `@bind:event="oninput"`; number inputs unchanged | ✔ |
| §3 Warning and hint texts | ✔ |
| §2 Backlog: two entries closed, the "not covered" note corrected | ✔ |
| §2 Not changed: Core, feature files, rules overview | ✔ |
| §5 Build / tests / manual check | ✔ |
| `.version/pr-29` marker | ✔ |

## 3. Findings

| ID | Severity | Finding |
|---|---|---|
| N1 | Nit | **Back button + Discard adds a history entry.** `Go` calls `NavigateTo(target)`, which pushes the target as a new entry instead of going back. After back → Discard the history is `… → Project → Dashboard`, so the next back returns to the project page. Harmless (nothing is dirty there any more); not worth a special case. Accept. |
| N2 | Info | **The branch carries an unrelated docs commit.** `f0c82e0` adds `.doc/26-12-12 Holotropic run analysis/analysis.md` and three backlog entries (PDF page end, Google Drive archive idea). No code; mention it in the PR description so the merge does not surprise anyone. |
| N3 | Info | **No automated test can see the guard.** Expected and agreed in spec §5; the manual check is the only proof. A later change to `Project.razor` should re-run steps 1–8 of `manual-check.md`. |

No logic error, memory leak or missing required test found. `NavigationLock` disposes itself with the page; the
`_leave` closures capture only the tab name or the target URL.

## 4. Recommended Follow-ups

- None required. Optional: add N2 to the PR description.

**Decisions (2026-12-12):** N1 accepted as is. N2 added to the PR description. Phase 5 not run.

## 5. As-built Diagrams

Same as the spec diagrams; no deviation.

```plantuml
@startuml
start
:User leaves the Source tab;
if (Unsaved changes?) then (no)
  :Leave;
elseif (How?) then (close, reload, typed URL)
  :Browser's own prompt\n(ConfirmExternalNavigation);
elseif (How?) then (tab button)
  :Select(tab) sets _leave;
  :Stay / Discard card;
elseif (IsThisPage(target)?) then (yes)
  :Allow, the draft stays;
else (no)
  :OnLeaving: PreventNavigation();
  :_leave = leave this page;
  :Stay / Discard card;
endif
stop
@enduml
```

```plantuml
@startuml
actor User
participant "Project page" as Page
participant NavigationLock as Lock
participant NavigationManager as Nav
User -> Nav : click Dashboard
Nav -> Lock : location changing
Lock -> Page : OnLeaving(context)
Page -> Lock : PreventNavigation()
Page --> User : Stay / Discard changes
User -> Page : Discard changes (_leave.Go)
Page -> Page : _sourceDirty = false, _leave = null
Page -> Nav : NavigateTo(target)
Nav -> Lock : location changing
Lock -> Page : OnLeaving(context)
Page --> Nav : allowed (not dirty)
@enduml
```
