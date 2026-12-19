# Review — Project tags (Phase 4)

Scope: `git diff main...HEAD` on `feature/project-tags` (commits `3d70a8e` Core, `d860cdf` UI) against `spec.md`.

## 1. Summary & verdict

**Verdict: ready for the manual check, no blocking finding.** The Core matches the spec closely (pure rules in
`ProjectTags.cs`, file in `TagsFile.cs`, service glue under one lock, clone copy). The UI follows §3 (query
parameters, one `LoadProjects()`, chip row, Tags column, `TagEditor` above the tabs). Findings are Low or Nit.

- Build: `dotnet build BookTranslator.slnx` green, 0 warnings.
- Tests: `dotnet test BookTranslator.slnx` 1315 passed, 0 failed.
- **Guided manual check: run on 2026-12-19** (`manual-check.md`). Editor, chips, AND filter, URL and Back, Untagged,
  a tag added during a real run (kept after the job wrote `project.json`) and the clone all passed. F1 is confirmed:
  `?untagged=yes` crashes the circuit (blank page).

## 2. Spec compliance checklist

| Item (spec) | Status | Note |
|---|---|---|
| §2 `ProjectTags.cs` (Clean, Validate, Add, Remove, order, Chips, TagSelection, TagFilter) | ✅ | Plus `Normalize`, `Ordered`, `Equality`, `MaxLength` (public helpers, used by UI and file) |
| §2 `TagsFile.Read/Write`, `IProjectStore` unchanged | ✅ | |
| §2 `ProjectPaths.Tags` | ✅ | |
| §2 `CloneWithProfile` copies `tags.json` | ✅ | |
| §2/§3 `ProjectService.Tags/TagsBySlug/AddTag/RemoveTag`, no `EnsureIdle`, one lock | ✅ | One global `Lock`, not per project (fine for this load) |
| §3 Write guard "Project not found." without folder | ✅ | Scenario covers it |
| §3 empty list deletes the file | ✅ | |
| §3 entry over 40 from disk kept | ✅ | `Normalize` does not validate |
| §3 `TagSelection`: Untagged wins, tags cleaned | ✅ | Also dedupes case doubles (beyond spec, harmless) |
| §3 Projects page: query params in `OnParametersSet`, `GetUriWithQueryParameters` + `replace: true` | ✅ | |
| §3 one `LoadProjects()` replaces the three loads | ✅ | |
| §3 0-count chip for an unknown selected tag | ✅ | `ShownChips()` |
| §3 Tags column in display order | ✅ | |
| §3 `TagEditor` above the tabs, outside `SourceTab`, datalist loaded once, errors on one line | ✅ | `@key="Slug"` added (reload per project) |
| §4 crafted URL cannot crash the page | ⚠️ | Tags yes; `untagged` with a non-bool value: see F1 |
| §5 rules `Projects.Tags`, `TagFilter`, `TagChips` new; `BusyRefusal`, `CloneContents` changed | ✅ | All §5 examples present; two step phrases renamed (todo tasks 4 and 7, reasons recorded) |
| §5 rules overview regenerated | ✅ | `.doc/rules-overview.md` in diff |
| §5 guided manual check | ✅ | Run 2026-12-19; all spec steps passed, extra step for F1 failed (task 14 open until F1 is fixed) |
| Docs: user guide "Tags" section | ✅ | |
| Docs: backlog entries in `.doc/plans-issues.md` | ⏳ | Todo task 15, before merge |

Deviations from spec (all recorded in `todo.md` done notes, none harmful):
- `Untagged (n)` chip is shown also with n = 0 whenever the row is shown (so a selection can be cleared).
- The no-match line names both filters ("No project matches "x" and the tags A, B.").
- Clone card text on the Project page names the tags.

## 3. Findings

| # | Severity | Location | Finding | Proposal |
|---|---|---|---|---|
| F1 | Low (**confirmed** in the manual check, **fixed** in task 14a and re-checked) | `Projects.razor` `[SupplyParameterFromQuery(Name = "untagged")] bool Untagged` | Blazor parses query values for typed parameters and, as far as I know, throws `InvalidOperationException` ("Cannot parse the value ... as type System.Boolean") for `?untagged=yes`. §4 says a crafted URL must not crash the page. Only a hand-typed URL triggers it; in-app links always write `true`. | Check it in the manual check (open `projects?untagged=yes`). If it crashes: make the parameter `string?` and treat `"true"` (ignoring case) as true. |
| F2 | Nit | `TagEditor.razor` `_inUse` | The datalist is loaded once (as the spec says), so a tag just added to this project is not suggested until the page reopens. Only matters for adding the same tag to another project in the same page instance, which does not happen (`@key="Slug"` reloads per project). | Accept. |
| F3 | Nit | `TagsFile.Write` | Check-then-write race: a delete that finishes between the `project.json` check and `Json.Write` still recreates the folder (`AtomicFile` creates it). Window is microseconds and the spec accepts the delete side of this race. | Accept; note only. |
| F4 | Nit | `ProjectService._tagsLock` | One lock for all projects serialises tag edits across projects. Edits are tiny file writes. | Accept (YAGNI, You Aren't Gonna Need It). |

No memory leaks: `TagEditor` subscribes to nothing; `Projects.razor` adds no subscriptions.

Missing tests: none for Core. The App (`Projects.razor` chip toggling, query building, `ShownChips`, `NoMatch`) has no
automated tests by project design (`BookTranslator.App` is not referenced by a test project); the manual check is the
only cover.

## 4. Recommended follow-ups

1. Run the guided manual check (todo task 14), adding one step for F1: open `projects?untagged=yes`.
2. Todo task 15 (backlog entries) before merge, plus any finding still open then.

## 5. As-built diagrams

Data flow — matches spec §6 (no deviation).

```plantuml
@startuml
left to right direction
actor User
component "Project page\nTagEditor" as Editor
component "Projects tab" as List
component "ProjectService\n(_tagsLock)" as Service
component "Running job" as Job
folder "project folder" {
  file "tags.json" as Tags
  file "project.json" as Pj
}
User --> Editor : add / remove tag
Editor --> Service : AddTag / RemoveTag
Editor ..> Service : Tags(slug), List() + TagsBySlug (datalist, once)
Service --> Tags : TagsFile.Write (atomic, needs project.json;\nempty list deletes the file)
Job --> Pj : saves title
List --> Service : LoadProjects: List() + TagsBySlug(projects)
Service ..> Tags : TagsFile.Read (Normalize)
@enduml
```

Filtering on the Projects tab — as built. Deviation from spec §6: the chip row adds a 0-count chip for a selected tag
no project has, and the `Untagged` chip is always in the row.

```plantuml
@startuml
start
:OnParametersSet: new TagSelection(tag[], untagged)\n(Clean + dedupe; Untagged drops tags);
note right: untagged is a typed bool:\nnon-bool value = F1
:OnInitialized / after upload: LoadProjects\n(List + TagsBySlug + ProjectTags.Chips);
:ShownChips = chips + 0-count chips for unknown selected tags;
partition "TagFilter.Apply" {
if (Untagged?) then (yes)
  :Keep projects with no tags;
elseif (tags selected?) then (yes)
  :Keep projects that have every selected tag\n(ignoring case);
else (no)
endif
}
:ProjectListView.Apply: name filter and sort;
if (any left?) then (yes)
  :Render table with Tags column;
else (no)
  :NoMatch(): names the name filter and the tag selection;
endif
stop
@enduml
```
