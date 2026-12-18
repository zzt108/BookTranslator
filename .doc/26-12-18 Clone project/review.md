# QA Review — Clone a project

Base: `944e189` (merge of PR #30; local `main` is behind `origin/main`). Head: `d611afa` on `feature/clone-project`.

## 1. Summary & verdict

**Ready to merge after two small follow-ups** (user guide entry, spec text update). No logic error found.
Build green (0 errors), full suite green: **1075 passed, 0 failed**. The three new rules (`Projects.Clone`,
`Projects.CloneContents`, `Projects.CloneRefused`) are in `Projects.feature` and in `.doc/rules-overview.md`.

Guided manual check: ran with the user on 2026-12-18 (`manual-check.md`). Steps 1–10 ok after a fix found at step 10
(two clones got the same title; the default title is now numbered and the panel warns about a duplicate title).
Step 11 (refusal while a job runs, in the real app) was **skipped**; only the automated scenario covers it.

## 2. Spec compliance

| Spec item | Status |
|---|---|
| `IProjectStore.CloneWithProfile` copies `source/`, `glossary.txt`, `trials/` byte for byte, nothing else | ✔ |
| `project.json` written last; partial folder deleted on failure, rethrow; original untouched | ✔ |
| `ProjectSlug.FromText`; `Create` = folder/extension removed + `FromText` | ✔ |
| `ProjectPaths.Trials`; `Trial(profileId)` uses it | ✔ |
| `ProjectService.CloneAsync`: `EnsureIdle`, `profiles.Existing`, blank → default title, trim, `Task.Run`, no queueing | ✔ |
| Default title `"<Title> (<profile name>)"` | ✔ changed: a number is added while the title is taken (`DefaultCloneTitle`), decided at the manual check |
| UI: Clone… button disabled while Source is dirty, panel, `_cloning` guard, "Cloning…", navigate, reset on `Slug` change | ✔ |
| UI: refusal message "in the panel" | ~ shown in the page's `ErrorBox`, the same place as a failed delete (spec also says "like a failed delete") |
| Test steps in `ProjectServiceSteps.cs` / `ProjectSteps.cs` | ~ new file `ProjectCloneSteps.cs` instead (reason in `todo.md` task 8) |
| Trial chunk writes atomic (no `*.tmp` filter) | ✔ verified in `todo.md` task 4 |
| Rules overview regenerated, `Meta` green | ✔ |

## 3. Findings

| # | Severity | Location | Finding | Proposal |
|---|---|---|---|---|
| F1 | Low | `docs/user-guide.md` | The guide has no word about **Clone…** on the project page. "Where your work is" mentions `Delete project…` only; "Get another model" describes cloning a *profile*, which a reader can mix up with cloning a *project*. | Add a short section (when to use it, what is copied, what is not, the trials appear on the Trial tab). |
| F2 | Low | `spec.md` §2, §3, §5 | The spec does not name `ProjectService.DefaultCloneTitle` and `IsTitleTaken`, the numbered default title, the duplicate-title warning or `ProjectCloneSteps.cs`. The rule description in the feature file already has the new wording, so spec and rule differ. | Update the spec text to the as-built (the user approves the wording). |
| F3 | Low | `Project.razor` (clone panel) | `IsTitleTaken` runs on every render of the open panel and reads every `project.json` (`store.List()`). The page is a `LiveComponent` and re-renders on every job notification, so an open panel during a run reads the projects folder at progress-tick rate. Harmless with tens of projects; wasteful with hundreds. | Compute the flag when the title or profile changes and keep it in a field. Optional. |
| F4 | Info | manual check step 11 | The real panel's display of the "A job is running" refusal was not seen. The service refusal is covered by `Projects.CloneRefused`; the display uses the same `Try`/`ErrorBox` path as other refusals on the page. | Accept, or rerun step 11 when the engine is available. |
| F5 | Info | `CloneAsync`, empty profile list | With no profile at all, the panel opens with an empty drop-down and the project title; **Clone** is refused with "There is no profile ." (empty id). Not reachable in practice (the app ships a built-in profile). | Accept. |
| F6 | Info | test data | `Documents\BookTranslator` still holds `clone-check` and four clones from the manual check (two are clones of a real book). | Delete with the user's approval. |

No memory leak (no new subscription or disposable), no concurrency issue beyond the accepted slug race (spec §4).
The `catch` in `CloneWithProfile` deletes only the new root, whose slug was checked free, so it can never hit an existing project.

F1 and F2 fixed (`todo.md` tasks 15, 16): user guide section "Clone a project"; spec §1–3, §5, §6 updated to the as-built.

## 4. Recommended follow-ups

1. F1 — user guide section "Clone a project".
2. F2 — spec text update to the as-built.
3. F3 — optional, cache the duplicate-title flag.
4. F6 — clean up the test projects.

## 5. As-built diagrams

Deviation from the spec flow: the default title is numbered while taken, and the panel warns about a typed duplicate.

```plantuml
@startuml
title Clone project: as built
start
:User presses "Clone…" (disabled while Source is dirty);
:Panel: profile = first other profile;
:title = DefaultCloneTitle (numbered while taken);
if (IsTitleTaken(title)?) then (yes)
  :show duplicate-title warning;
endif
:User presses "Clone";
:ProjectService.CloneAsync(slug, profileId, title);
if (job running on slug?) then (yes)
  :refuse -> ErrorBox;
  stop
elseif (profile exists?) then (no)
  :refuse -> ErrorBox;
  stop
endif
:blank title -> DefaultCloneTitle, else trim;
:Task.Run: FileProjectStore.CloneWithProfile;
:new slug = ProjectSlug.FromText(title) (-2, -3 while folder exists);
:copy source/, glossary.txt, trials/;
:write project.json last;
if (copy failed?) then (yes)
  :DeleteFolder(new root), rethrow -> ErrorBox;
  stop
endif
:navigate to projects/<new slug>;
stop
@enduml
```

```plantuml
@startuml
title Clone project: components as built
component "Project.razor" as UI
component "ProjectService" as SVC
component "FileProjectStore" as STORE
component "IProfileStore" as PROF
component "ProjectSlug" as SLUG
UI --> SVC : CloneAsync / DefaultCloneTitle / IsTitleTaken
UI --> PROF : All()
SVC --> PROF : Existing(profileId)
SVC --> STORE : CloneWithProfile / Existing / List
STORE --> SLUG : FromText(title, exists)
@enduml
```
