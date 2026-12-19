# Spec review (Phase 1b): project tags on the Projects tab

Reviewed: `spec.md` against the code, `roast.md`, `facts.md`. Rule wording is the user's: everything below is a
proposal, nothing was applied.

## Summary & verdict

**Needs changes** (small ones; no redesign). The design is sound and the user's decisions are respected. Four points
would bite in Phase 3 if left as written: the store can create a phantom project folder, the Projects page does not
reload tags where the spec says it does, a hand-crafted URL can crash the page, and the new step vocabulary and a few
rule examples are not defined. Everything else is low.

Checked and fine:
- `ProjectService` is a singleton (`Program.cs:106`), so one lock inside it works. The store is a singleton too (`Program.cs:65`).
- `FileProjectStore` is the only `IProjectStore` implementation (`ProjectStore.cs:33`); there is no fake. Specs use the
  real store (`ProjectSteps.cs:93`, `ProjectCloneSteps.cs:28`). Adding interface members breaks nothing else.
- `StoreGuards.Existing` needs no change. `QueuePanel`, `JobService`, `ProjectMetadata`, `RunSettings` only use
  unchanged members.
- `ProjectListView.Apply` has exactly three callers: `Projects.razor:65`, `ProjectSteps.cs:372`, `ProjectSteps.cs:377`.
- `Json.Read` returns null for a missing or malformed file (`Json.cs:16-21`), including a wrong element type.

## Findings

### F1 (high): `SaveTags` can create a phantom project folder
`AtomicFile.WriteAllText` calls `Directory.CreateDirectory` (`AtomicFile.cs:19-20`). Spec §3 puts the existence check
only in the service (`AddTag`/`RemoveTag`). If the project is deleted between that check and `SaveTags` (the Project
page is open in a second browser tab, or a delete is in progress), `SaveTags` recreates `<slug>/tags.json` with no
`project.json`. `List()` skips it, but `ProjectSlug` uniqueness uses `Directory.Exists` (`ProjectStore.cs:137,188`),
so the slug is blocked, and the folder is invisible in the app. The service lock does not cover `Delete`.
Same risk for `RemoveTag` on the last tag (file delete is harmless there).
Fix: `SaveTags` must not create the project folder: throw `InvalidOperationException($"Project not found: {slug}")`
(the existing wording, `StoreGuards.cs:7`) when the project folder has no `project.json`, and write the file without
`CreateDirectory`. Add a scenario "adding a tag to an unknown project is refused with "Project not found: dune"" and
"no folder was added to the projects" (both phrases already exist, `Projects.feature:590`, clone rules).

### F2 (medium): the Projects page does not reload tags where spec §3 claims
Spec §3: "Chips and the column refresh with the list (`_projects` reload already happens after uploads and job
events)". In the code `_projects` is assigned in three places only: `OnInitialized` (`Projects.razor:123`), after an
upload (`:224`) and after "create anyway" (`:271`); there is no job-event reload. If tags are a separate lookup
(`TagsBySlug`), each of these three places must reload it too, or a new project shows with no tags/chip count until
re-entry. Refresh after tag edits on the Project page works only because navigating to `/projects` creates a new
component instance (`OnInitialized` runs again); tag edits in a second browser tab are not seen until then (same as
every other list field today).
Fix: one private `LoadProjects()` in `Projects.razor` that sets `_projects` and `_tags`, called from the three places.
State this in §3 and §4 (staleness is accepted, same as today).

### F3 (medium): `Normalize` throws on a URL tag
Spec §3 says unknown or special-character URL tags are fine ("empty list with the 0 chip"), but the page presumably
normalizes URL tags (trim, empty, dedupe), and `Normalize` throws `ArgumentException` for more than 40 characters. A
hand-edited `?tag=<41 chars>` would throw during render and kill the circuit's page. §4 also says over-40 entries on
disk are kept; so the read path cannot use `Normalize` either.
Fix: split into `ProjectTags.Clean(string?)` (trim, empty → null, never throws; used for URL and disk) and the 40-char
check only in `AddTag` / `TagEditor` input. Define: URL tags are cleaned, empty ones dropped, duplicates (ignoring
case) merged; `?untagged=garbage` → false (Blazor's bool binding does that; `?untagged` without value is not true,
so the UI must always write `untagged=true`).

### F4 (medium): new step vocabulary and rule examples are not defined
- `Projects.BusyRefusal` is a Scenario Outline whose every row expects the refusal (`Projects.feature:387-402`). The
  "tag added while a job runs" example must be a separate Scenario (like "A suspect line can still be accepted",
  `:411`), not an Outline row. Needs new steps: `a tag {} is added to the project {}` and
  `the project {} has the tags {}` (existing `ListArg`, `TextArg`; `a job runs for the project` already exists). They
  must go through `ProjectService` (the busy fake lives there). Spec §2 says only "new step definitions for tags";
  list the phrases.
- "the tag is kept" is untestable against a running job in Specs (the job is a fake, `Fakes.cs:86`). The real
  protection (job rewrites `project.json`) is covered only by manual step 5. Add a cheap automated proxy: "tags are
  kept when the project settings are saved" (`Save`, then tags unchanged).
- `Projects.CloneContents` description (`Projects.feature:532`) says "and nothing else"; the rule edit must replace
  that sentence, not append. Examples need: given steps for tags on the original (`the project {} has the tags {}`),
  `the project "clone" has the tags ...` and `has no file or folder "tags.json"` (the latter exists). Also a clone of a
  project with a broken `tags.json` copies the file as is (fine, document it).
- Missing examples (each rule text or §4 promises it):
  - `Projects.Tags`: exactly 40 characters → accepted; 41 → refused; whitespace-only → ignored; remove of a tag the
    project does not have → no change; `tags.json` with `["a","A"," ",null]` → one tag "a"; `tags.json` that is not
    JSON → no tags; unknown project → refused (F1).
  - `Projects.TagChips`: tie "Grof"/"grof" with one project each → "Grof" (ordinal smaller; this is in the rule text but
    has no example); "Lelek" and "Lélek" → two chips.
  - `Projects.TagFilter`: a selection with both `Untagged` and tags → Untagged wins; Untagged + name filter; a tag no
    project has → empty list. The filter examples need new steps
    (`the projects are filtered by the tags {}`, `... by the tags {} and the name {}`, `... by untagged`); today's list
    steps are `ProjectSteps.cs:365-380`.
- Example "41 characters" and `" Grof "` are written inline; say how the 41-character value is given in the feature
  file (a `"x" repeated 41 times` step or a literal), to avoid a Phase 3 argument.

### F5 (low): simpler design for the list filter
Spec changes the signature of `Apply` and edits all three callers. Alternative: keep `Apply` as is and add a pure
`TagFilter.Apply(projects, TagSelection, tagsOf)` that runs before it
(`ProjectListView.Apply(TagFilter.Apply(...), sort, filter)`). Then `ProjectSteps.cs:372,377` stay untouched, existing
sort/filter scenarios are not at risk, and the SRP split matches the spec's own "ProjectListView stays pure". If the
signature change stays, use an optional last parameter (`TagSelection? tags = null`) so the two steps need no edit.
Also `ProjectTags`, `TagChips`, `TagSelection` could live in one file/class; three pure types for about 14 projects is
more ceremony than the job needs. Optional.

### F6 (low): `tags.json` could use the glossary pattern instead of an interface change
`GlossaryFile.Read(Paths(slug))` / `AcceptedLines` read and write via `ProjectPaths` without touching `IProjectStore`
(`ProjectService.cs:166-171`, `:200`). A static `TagsFile.Read/Write(paths)` would need no interface members. Only the
clone copy stays in the store. The interface route in the spec is also fine (one implementer). Pick one and say why;
if the interface stays, F1's guard goes in `SaveTags`.

### F7 (low): `TagsBySlug` and the `TagEditor` datalist cost
`TagsBySlug()` after `List()` enumerates and parses every project twice; pass the listed projects in
(`TagsBySlug(IEnumerable<TranslationProject>)`) or return the tags with `List()`. `TagEditor` needs the tags in use for
its `datalist`: `Project.razor` runs `Reload()` on every `OnParametersSet` (`Project.razor:184-194`), so load the
datalist once at `OnInitialized` of `TagEditor` and after each add, not on each render.
`TagChips.From` must dedupe per project (a hand-written `["a","A"]` would count one project twice if the caller skips
the read-time cleaning); say it in §3.

### F8 (low): small wording and edge points
- §1/§5 "going back keeps the view" is browser Back only. The in-app links go to a plain `projects`
  (`Project.razor:9,128`, `MainLayout.razor:8`) and drop the query. Say so, or accept it explicitly in §1.
- A selected URL tag "grof" whose chip is spelled "Grof": the chip must show selected (compare `OrdinalIgnoreCase`) and
  the shown text is the chip spelling; only a tag with no chip at all is added as a 0-count chip with the URL spelling.
- Query: `[SupplyParameterFromQuery]` binds `string[]` and `bool`, parameter names are case-insensitive; the selection
  is derived in `OnParametersSet` (or computed in render), not in `OnInitialized`, because a chip click navigates
  to the same page and keeps the instance. `_filter` (name filter) and the sort survive that, tags come from the URL.
- Inner whitespace: "Test  Grof" (two spaces) and "Test Grof" are two tags. Accept or collapse; state which.
- Length counts UTF-16 code units; a tag of emoji is shorter in characters than in units. Accept (low).
- Concurrency: the lock is per service instance; `Delete` and `Clone` do not take it. Fine with F1's store guard.
- CSS: the Projects list styles are in `src/BookTranslator.App/wwwroot/app.css` (`table.list`, line 103); name it in §2.
- §2 does not list `Projects.razor` code-behind changes beyond the chip row: also the "No project matches" message
  (`Projects.razor:89`) should mention tags when only tags are selected.

## Proposed spec changes

§2, CSS line:

```diff
-- The page CSS that styles the Projects list (chips), wherever the existing `.list` styles live.
+- `wwwroot/app.css` — modify: chip styles next to `table.list`.
```

§3, store and pure rules (F1, F3, F7):

```diff
-- `void SaveTags(string slug, IReadOnlyList<string> tags)` — writes with `Json.Write` (atomic temp file + move);
-  an empty list deletes the file, so an untagged project has no `tags.json`.
+- `void SaveTags(string slug, IReadOnlyList<string> tags)` — throws "Project not found: <slug>" when the project
+  folder has no `project.json` (never creates the folder: `AtomicFile` would); otherwise writes with `Json.Write`
+  (atomic temp file + move); an empty list deletes the file, so an untagged project has no `tags.json`.
```

```diff
-- `ProjectTags.Normalize(string? tag) : string?` — trims; empty → null; longer than 40 characters → throws
-  `ArgumentException` ("A tag can have at most 40 characters.").
+- `ProjectTags.Clean(string? tag) : string?` — trims; empty → null; never throws (used for disk and URL tags).
+- `ProjectTags.Validate(string? tag) : string?` — `Clean`, then longer than 40 characters → throws
+  `ArgumentException` ("A tag can have at most 40 characters."); used only for input (`AddTag`, `TagEditor`).
```

```diff
-- `TagChips.From(IEnumerable<IReadOnlyList<string>> tagsPerProject)
+- `TagChips.From(IEnumerable<IReadOnlyList<string>> tagsPerProject)` — each project counts once per tag even if its
+  list holds case-variants
```

§3, service (F7):

```diff
-- `Tags(slug)`, `TagsBySlug()` (one `LoadTags` per listed project; `List()` already reads every `project.json`, so
-  the cost is one small file per project),
+- `Tags(slug)`, `TagsBySlug(IEnumerable<TranslationProject> listed)` (one `LoadTags` per project of the list already
+  read; one small file per project),
```

§3, UI (F2, F3, F8):

```diff
-  Chips and the column refresh with the list (`_projects` reload already happens after uploads and job events).
+  `Projects.razor` gets one `LoadProjects()` that sets `_projects` and the tag lookup; it runs in `OnInitialized`, after
+  an upload and after "create anyway" (the only three places that load the list today). Tag edits on the Project page
+  show up because opening `/projects` creates a new page instance; edits in another browser tab show up at the next
+  visit. URL tags are cleaned (`Clean`), empty ones dropped, case-duplicates merged; the selection is derived in
+  `OnParametersSet`. `untagged` is written as `untagged=true`.
```

§1, last bullet (F8):

```diff
-  query, so going back to the list keeps the view.
+  query, so the browser's Back button returns to the same view (the in-app "Projects" links open the unfiltered list).
```

§5 rule table (examples; wording of the rule descriptions stays with the user):

```diff
-| `Projects.Tags` | New | none + `" Grof "` → "Grof"; ...
+| `Projects.Tags` | New | ...existing examples...; exactly 40 characters → accepted; whitespace-only → ignored; remove a tag the project lacks → no change; `tags.json` `["a","A"," "]` → "a"; `tags.json` not JSON → no tags; unknown project "dune" → refused "Project not found: dune", no folder added |
```

```diff
-| `Projects.TagChips` | New | "Grof", "grof", "Grof" → Grof (3); ...
+| `Projects.TagChips` | New | ...existing examples...; one project "Grof", one "grof" → Grof (2) (ordinal tie); "Lelek", "Lélek" → two chips |
```

```diff
-| `Projects.TagFilter` | New | ...
+| `Projects.TagFilter` | New | ...existing examples...; Untagged and "Grof" together → plain only; Untagged + name filter "plain" → plain; a tag no project has → none |
```

```diff
-| `Projects.BusyRefusal` | Changed | while a job runs for the project, adding a tag works and the tag is kept | none | `Projects.feature` |
+| `Projects.BusyRefusal` | Changed | (separate Scenario, not an Outline row) while a job runs, adding a tag works; saving the project settings keeps the tags | none | `Projects.feature` |
```

§5, new step phrases (list in the spec so Phase 2 can plan them):

```diff
+New steps (ProjectTagSteps.cs): `the project {} has the tags {}`; `the tag {} is added to the project {}`;
+`the tag {} is removed from the project {}`; `the project {} has the tags {}` (Then); `the projects are filtered by the
+tags {}`; `... by the tags {} and the name {}`; `the projects are filtered by untagged`; `the tag chips are {}`.
```

Optional, F5 (decision for the user): keep `ProjectListView.Apply` unchanged and add a pure `TagFilter.Apply` in front,
which removes the `ProjectSteps.cs` edit from §2.

## Outcome (2026-12-19)

All findings F1-F8 accepted by the user and applied to `spec.md`; the `Projects.CloneContents` wording change approved.
