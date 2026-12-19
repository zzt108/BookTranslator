# Spec: project tags on the Projects tab

Issue: `001 Project folders.md`. Design options and critic results: `facts.md`, `roast.md`.

## 1. Context & Goal

The user wants to group projects (by author, series or topic) on the Projects tab. The agreed design is **tags**,
not a folder tree: a project has any number of tags, and the Projects tab narrows the list by selected tags (several
selected tags combine with AND, which narrows the list like a sub-folder).

- Tags live in a separate `tags.json` in each project folder, not in `project.json`. A running job rewrites
  `project.json` from its in-memory copy (`TranslationRun.cs:268`) and `ProjectService.Save` refuses a busy project
  (`ProjectService.cs:116`); a separate file keeps tags editable at any time and safe from both.
- The folder layout on disk, slugs, URLs, the queue and the jobs do not change.
- Tags are edited on the Project page (one tag input with suggestions from the tags already in use). The Projects tab
  shows one chip per tag with a count, an "Untagged" chip, and a Tags column. The selected chips are kept in the URL
  query, so going back to the list keeps the view.
- A clone gets the tags of the original. `Authors` stays a separate field and is not shown as chips.
- Out of scope (v1): rename or delete a tag across all projects; tags in the name filter; the name filter in the URL.

## 2. Affected Files

Core (`src/BookTranslator.Core/Projects/`):
- `ProjectTags.cs` — **new**, pure: `Clean`, `Validate`, add/remove on a list, display order, chips (`TagChip`),
  `TagSelection` and `TagFilter.Apply` (one file; split only if it grows).
- `TagsFile.cs` — **new**, static: `Read(ProjectPaths)` / `Write(ProjectPaths, tags)`, the same pattern as the
  glossary file (`ProjectService.cs:166-171`); `IProjectStore` does not change.
- `ProjectListView.cs` — unchanged (`TagFilter.Apply` runs before it).
- `ProjectPaths.cs` — modify: `Tags` path (`tags.json`).
- `ProjectStore.cs` — modify: `CloneWithProfile` copies `tags.json` when it exists (next to the glossary copy).
- `ProjectService.cs` — modify: `Tags`, `AddTag`, `RemoveTag`, `TagsBySlug(IEnumerable<TranslationProject>)`
  (no `EnsureIdle`).

App (`src/BookTranslator.App/`):
- `Components/Pages/Projects.razor` — modify: chip row, Tags column, query parameters `tag` and `untagged`; one
  `LoadProjects()` replaces the three `_projects = ProjectsService.List()` lines (`:123`, `:224`, `:271`).
- `Components/ProjectTabs/TagEditor.razor` — **new**: tag chips with a remove button, an input with a `datalist` of
  the tags in use, an error line.
- `Components/Pages/Project.razor` — modify: show `TagEditor` above the tabs (outside `SourceTab`, whose inputs are
  disabled while a job runs).
- `wwwroot/app.css` — chip styles.

Tests (`tests/BookTranslator.Specs/`):
- `Features/Projects.feature` — new rules `Projects.Tags`, `Projects.TagFilter`, `Projects.TagChips`; changed rules
  `Projects.BusyRefusal` (a new separate Scenario, not an Outline row), `Projects.CloneContents` (description
  sentence replaced).
- `Steps/ProjectTagSteps.cs` — **new** step definitions (phrases in §5), going through `ProjectService` (the busy
  fake lives there).
- `Steps/ProjectSteps.cs`, `Steps/ProjectCloneSteps.cs` — unchanged unless a shared helper is needed.
- `.doc/rules-overview.md` — regenerated.

Docs: `.doc/plans-issues.md` — remove the "Folders and subfolders" entry at merge, add "Rename or delete a tag
across all projects".

## 3. Architecture & Data Flow

**Storage.** `ProjectPaths.Tags => Path.Combine(Root, "tags.json")`: a JSON array of strings. Static `TagsFile`
(same pattern as the glossary file; `IProjectStore` is unchanged):
- `IReadOnlyList<string> Read(ProjectPaths paths)` — a missing or unreadable file means `[]` (`Json.Read` returns
  null); the entries go through `ProjectTags.Clean` and the dedupe of `Add`, so blanks, nulls and case doubles from a
  hand-edited file never show. An entry over 40 characters read from disk is kept (the limit guards input only).
- `void Write(ProjectPaths paths, IReadOnlyList<string> tags)` — throws `InvalidOperationException`
  ("Project not found.") when `paths.ProjectJson` does not exist. Reason: `Json.Write` goes through `AtomicFile`,
  which creates the folder (`AtomicFile.cs:21`); without the guard a tag save racing a delete would leave a phantom
  folder that blocks the slug. Writes with `Json.Write` (atomic temp file + move); an empty list deletes the file, so
  an untagged project has no `tags.json`.
- `FileProjectStore.CloneWithProfile` copies `tags.json` next to the glossary copy when it exists (a broken file is
  copied as is).

**Pure rules** (`ProjectTags.cs`, no I/O, fully covered by scenarios):
- `ProjectTags.Clean(string? tag) : string?` — trims; empty or whitespace → null. Never throws (used for URL values
  and file entries).
- `ProjectTags.Validate(string tag)` — longer than 40 characters → throws `ArgumentException`
  ("A tag can have at most 40 characters."). Used only for input from the tag editor.
- `ProjectTags.Add(IReadOnlyList<string> tags, string? tag) : IReadOnlyList<string>` — `Clean`; null → unchanged; a
  tag equal to one already there (`StringComparer.OrdinalIgnoreCase`) is not added, the first spelling stays. Result
  in display order.
- `ProjectTags.Remove(tags, tag)` — removes the tag that equals it ignoring case; a tag not there → unchanged.
- Display order: `StringComparer.CurrentCultureIgnoreCase`, then ordinal (stable).
- Equality is case-insensitive but accent-sensitive: "Lelek" and "Lélek" are two tags.
- `ProjectTags.Chips(IEnumerable<IReadOnlyList<string>> tagsPerProject) : (IReadOnlyList<TagChip> Chips, int Untagged)`
  — groups by `OrdinalIgnoreCase`; `TagChip(string Text, int Count)`; the text is the spelling most projects use,
  ties broken by `StringComparer.Ordinal` (smallest wins); chips in display order.
- `TagSelection(IReadOnlyList<string> Tags, bool Untagged)` with `None`. Untagged and tags are exclusive: the UI
  never builds both; if a URL carries both, `Untagged` wins and the tags are ignored. Tags in the selection go through
  `Clean` (blank values dropped).
- `TagFilter.Apply(projects, TagSelection selection, Func<string, IReadOnlyList<string>> tagsOf)` — every selected
  tag must be on the project (ignoring case); `Untagged` keeps only projects with no tags; `None` keeps all. The page
  calls `ProjectListView.Apply(TagFilter.Apply(...), sort, filter)`, so `ProjectListView.Apply` and its three callers
  do not change.

**Service** (`ProjectService`, a singleton (`Program.cs:106`), no `EnsureIdle`):
- `Tags(slug)`, `TagsBySlug(IEnumerable<TranslationProject> projects)` (takes the already listed projects, so
  nothing is listed twice; one small file per project), `AddTag(slug, tag)`, `RemoveTag(slug, tag)`.
  `AddTag` runs `Validate`, then load → change → `TagsFile.Write` under one lock, so two quick edits (two browser
  tabs) do not lose each other. A missing project → "Project not found." from `TagsFile.Write` (or the existing
  `store.Existing` check first).
- SRP (Single Responsibility Principle): `TagsFile` owns the file, `ProjectTags` owns the rules, the service glues
  them; `ProjectListView` stays as it is.

**UI.**
- `Projects.razor`: `[SupplyParameterFromQuery(Name = "tag")] string[]? Tag` and
  `[SupplyParameterFromQuery(Name = "untagged")] bool Untagged` (`?untagged=true`), read in `OnParametersSet`
  (query changes on the same page do not re-run `OnInitialized`). A chip click builds the new query
  (`NavigationManager.GetUriWithQueryParameters`, `replace: true`). Selecting Untagged clears the tags and the other
  way round. A selected tag no project has is still shown as a selected chip with count 0, so it can be cleared. The
  Tags column shows the project's tags in display order. One `LoadProjects()` loads `_projects` and
  `TagsBySlug(_projects)` together and replaces the three existing loads (`:123` init, `:224` and `:271` after
  uploads). The page has no job-event reload today and gets none: tags edited on the Project page show when the
  user comes back to the list (a new page instance).
- In-app links to `projects` (nav menu) open the list without a selection; the browser Back button keeps it.
  Accepted for v1.
- `TagEditor.razor` on the Project page: shows the tags with a remove button each, an input (`maxlength="40"`,
  `list` = a `datalist` of all tags in use, loaded once when the editor opens), Enter or an Add button adds; an
  `ArgumentException` or "Project not found." becomes the error line. It works while a job runs.

## 4. Edge Cases & Risks

- **Job running or queued:** tags stay editable; no job reads or writes `tags.json`. Covered by a changed
  `Projects.BusyRefusal` scenario.
- **Project deleted while its Project page is open:** `AddTag` fails with "Project not found." and no folder is
  created (`TagsFile.Write` guard, see §3); a save during the delete's rename probe (`ProjectStore.cs:221-223`) can
  make that delete fail once with the existing "in use" message: harmless, the user retries.
- **Hand-edited or broken `tags.json`:** not JSON → no tags; entries are cleaned on read (trim, drop empty and null,
  dedupe) so the list never shows blanks or doubles. An entry over 40 characters read from disk is kept as is
  (the limit guards input only).
- **Null / whitespace input:** `Clean` returns null → nothing is added, no error.
- **Long or odd values in the URL:** go through `Clean` only, never `Validate`, so a crafted URL cannot crash the
  page.
- **Case and culture:** equality `OrdinalIgnoreCase` (culture-free, stable); display order `CurrentCultureIgnoreCase`
  as the existing name sort. Hungarian accents are significant.
- **URL:** tags are encoded by `GetUriWithQueryParameters`; a tag with `&`, `/` or spaces round-trips. An unknown
  tag in the URL gives an empty list with the "0" chip, not an error.
- **Concurrency:** one lock in the service around load → change → save; atomic write prevents half-written files.
- **Archive plan (backlog):** a whole-folder move carries `tags.json` along; nothing to do now.
- **Memory / leaks:** no new subscriptions; `TagEditor` holds no event handlers beyond the page's lifetime.

## 5. Verification Strategy — Rules & Examples

Automated: Reqnroll scenarios in `tests/BookTranslator.Specs/Features/Projects.feature`, under the rules below,
against the real `FileProjectStore` on a temp root (as the existing project scenarios do).

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Projects.Tags` | New | none + `" Grof "` → "Grof"; "Grof" + `"grof"` → "Grof"; "Grof" + `""` → "Grof"; "Grof" + `"   "` → "Grof"; "Grof" + "Lélek" → "Grof", "Lélek"; "Lelek" + "Lélek" → both; no `tags.json` → no tags; 40 characters → accepted; 41 characters → refused "A tag can have at most 40 characters."; "b", "A" → shown "A", "b"; remove "GROF" from "Grof" → no tags and no `tags.json`; remove "x" from "Grof" → "Grof"; `tags.json` = `["a","A"," ",null]` → "a"; `tags.json` not JSON → no tags; tag added to an unknown project → refused "Project not found." and no folder created | none | `Projects.feature` |
| `Projects.TagFilter` | New | projects hobbit ("Tolkien"), grof-a ("Grof", "Lélek"), grof-b ("Grof"), plain (none): "Grof" → grof-a, grof-b; "grof", "lélek" → grof-a; "Grof", "Tolkien" → (none); "Nobody" → (none); Untagged → plain; Untagged + "Grof" → plain (Untagged wins); nothing → all four; "Grof" + name filter "-b" → grof-b; Untagged + name filter "hob" → (none) | none | `Projects.feature` |
| `Projects.TagChips` | New | "Grof", "grof", "Grof" → Grof (3); "grof", "Grof" → Grof (2) (ordinal tie); "b", "A" + one untagged → A (1), b (1), Untagged (1); "Lelek", "Lélek" → Lelek (1), Lélek (1) | none | `Projects.feature` |
| `Projects.BusyRefusal` | Changed | a separate Scenario (the existing Outline rows all expect a refusal): while a job runs for the project, adding the tag "Grof" works and the project has the tag "Grof"; automated proxy for "a settings save does not touch tags": tag "Grof", save the project settings → still "Grof" | none | `Projects.feature` |
| `Projects.CloneContents` | Changed | original "Grof" → clone "Grof"; original untagged → clone has no file or folder "tags.json" | none | `Projects.feature` |

The real protection against a running job's `project.json` write cannot be shown in Specs (the job is a fake,
`Fakes.cs:86`); manual step 5 covers it.

New step phrases (`Steps/ProjectTagSteps.cs`, existing `ListArg` / `TextArg` conventions, quoted text cells,
`(null)` for null, `(none)` for an empty list):
- `Given the project {} has the tags {}` (writes through `ProjectService.AddTag`)
- `Given the file "tags.json" of the project {} holds {}` (raw content, for the broken-file examples)
- `When a tag {} is added to the project {}` / `When the tag {} is removed from the project {}`
- `When a tag of {int} characters is added to the project {}` (the 40/41-character values are generated, not literals)
- `Then the project {} has the tags {}`
- `When the projects are filtered by the tags {}` / `... by the tags {} and the name {}` / `... by untagged` /
  `... by untagged and the tags {}` / `... by untagged and the name {}`
- `Then the tag chips are {}` (e.g. `"A (1)", "b (1)", "Untagged (1)"`)
- Existing, reused: `a job runs for the project {}`, `the project {} has no file or folder {}`, the clone steps,
  `the list shows {}`, the refusal message step.

Approved rule descriptions (wording owned by the user):
- `Projects.Tags`: A project has a list of tags. Spaces around a tag are removed and an empty tag is ignored; a tag
  that differs from one already on the project only in case is not added again, and the first spelling stays. A tag
  has at most 40 characters. A project's tags are shown in alphabetical order, ignoring case. A project without a
  `tags.json` file has no tags.
- `Projects.TagFilter`: The project list can be narrowed to the projects that have every selected tag, ignoring
  case. "Untagged" shows only the projects without tags and cannot be combined with tags. The tag filter and the name
  filter apply together.
- `Projects.TagChips`: The Projects tab shows one chip per tag in use, with the number of projects that have it.
  Tags that differ only in case are one chip, shown in the spelling most projects use (ties: the ordinally smaller).
  Chips are in alphabetical order, ignoring case. The "Untagged" chip shows the number of projects without tags.
- `Projects.BusyRefusal`: appended "...; accepting or undoing a suspect line and changing the tags still works, ...".
- `Projects.CloneContents` (sentence replaced, approved): "A clone has the source, the glossary, the trials and the
  tags of the original, byte for byte, and nothing else: ..." (the rest of the description unchanged).

**Guided manual check** (the UI and the URL are not covered by the Specs project; `BookTranslator.App` has no tests):
- Test data: two copies of an existing book folder in `Documents\BookTranslator\` with new slugs and titles
  (`tags-test-a`, `tags-test-b`); `tags-test-a` with an empty `translatedTitle`.
- Steps and expected results:
  1. Project page of `tags-test-a`: add "Test Grof", " test grof ", "Test Lelek" → two tags shown; `tags.json` holds
     "Test Grof", "Test Lelek".
  2. `tags-test-b`: add "Test Grof".
  3. Projects tab: chips "Test Grof (2)", "Test Lelek (1)", "Untagged (n)"; click "Test Grof" then "Test Lelek" →
     only `tags-test-a`; the URL has `?tag=...&tag=...`; open the project and press Back → the same selection.
  4. Click Untagged → only untagged projects; the tag chips are cleared.
  5. Start a short run on `tags-test-a`; while it runs, add "Test Running" → accepted. After the run:
     `project.json` has the translated title, `tags.json` still has "Test Running".
  6. Clone `tags-test-a` → the clone shows the same tags.
- Expected log/file evidence: `tags.json` contents, `project.json` title, `logs\app-YYYYMMDD.log` without errors.
- Clean up: delete the test copies and the clone (with the user's approval).

## 6. Diagrams

Data flow: who writes which file.

```plantuml
@startuml
left to right direction
actor User
component "Project page\nTagEditor" as Editor
component "Projects tab" as List
component "ProjectService" as Service
component "Running job" as Job
folder "project folder" {
  file "tags.json" as Tags
  file "project.json" as Pj
}
User --> Editor : add / remove tag
Editor --> Service : AddTag / RemoveTag
Service --> Tags : TagsFile.Write (atomic, needs project.json)
Job --> Pj : saves title
List --> Service : List() + TagsBySlug(projects)
Service ..> Tags : TagsFile.Read
Service ..> Pj : Load
@enduml
```

Filtering on the Projects tab.

```plantuml
@startuml
start
:OnParametersSet reads query tag[] and untagged\n(values through Clean);
:LoadProjects: List() and TagsBySlug(projects);
:ProjectTags.Chips(all tags);
partition "TagFilter.Apply" {
if (untagged?) then (yes)
  :Keep projects with no tags;
elseif (tags selected?) then (yes)
  :Keep projects that have every selected tag\n(ignoring case);
else (no)
endif
}
:ProjectListView.Apply: name filter and sort\n(unchanged);
:Render chips, Tags column, table;
stop
@enduml
```
