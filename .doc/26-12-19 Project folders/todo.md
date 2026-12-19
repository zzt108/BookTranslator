# Todo — Project tags

Spec: `spec.md` (rules `Projects.Tags`, `Projects.TagFilter`, `Projects.TagChips` new; `Projects.BusyRefusal`,
`Projects.CloneContents` changed; wording approved). Tasks run in order; each is green (build + tests) before the next.
Feature file for all test tasks: `tests/BookTranslator.Specs/Features/Projects.feature`.
Feature filter: `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"`.

Note: `.doc/plans-issues.md` carries an unrelated uncommitted change (the "One helper to collapse white space" entry).
Never stage it with this feature: the user keeps it out.

## Planning

- [x] **0. Draft PR and version marker.** Branch `feature/project-tags`; commit the feature folder (issue, facts,
  roast, spec, spec review, todo); push; `gh pr create --draft`; create the empty `.version/pr-<N>`.
  - **Verification:** `gh pr view` shows the draft PR; `.version/pr-<N>` exists and goes in with the next commit
    (task 1).

## Core (`src/BookTranslator.Core/Projects/`)

- [x] **1. `ProjectPaths.Tags` and the pure tag rules** in `ProjectTags.cs`: `Clean` (trim, blank → null, never
  throws), `Validate` (over 40 characters → `ArgumentException` "A tag can have at most 40 characters."), `Add`
  (`OrdinalIgnoreCase` dedupe, first spelling stays), `Remove` (ignoring case, missing → unchanged), display order
  (`CurrentCultureIgnoreCase`, then ordinal).
  - **Verification:** `dotnet build BookTranslator.slnx` green; covered by the scenarios of task 5.
- [x] **2. `TagsFile.Read(paths)` / `Write(paths, tags)`** (`TagsFile.cs`): read → `[]` for a missing or non-JSON file,
  entries cleaned and deduped; write → "Project not found." (`InvalidOperationException`) when `project.json` is
  missing, `Json.Write` otherwise, empty list deletes the file.
  - **Verification:** build green; covered by the scenarios of task 5 (unknown project, broken file, empty list).
- [x] **3. `ProjectService` tag methods:** `Tags(slug)`, `TagsBySlug(IEnumerable<TranslationProject>)`,
  `AddTag(slug, tag)` (`Validate`, then load → `Add` → `Write` under one lock), `RemoveTag(slug, tag)` (same lock).
  No `EnsureIdle`.
  - **Verification:** build green; covered by the scenarios of tasks 5 and 9.

## Rules and scenarios

- [x] **4. Step definitions** `tests/BookTranslator.Specs/Steps/ProjectTagSteps.cs`: the project-level phrases of
  spec §5 (`the project {} has the tags {}` given/then, `the file "tags.json" of the project {} holds {}`,
  `a tag {} is added to the project {}`, `the tag {} is removed from the project {}`,
  `a tag of {int} characters is added to the project {}`), through `ProjectService`; refusals go to the existing
  refusal-message step.
  - **Verification:** build green; the steps bind (no "No matching step definition" in task 5's run).
  - **Done:** two phrases changed from the spec list, both to avoid ambiguous bindings: the raw file step is
    `the tags file of the project {} holds {}` (the existing `the file {} holds {}` matches the spec phrase too); the
    long tag reuses the existing `TitleArg` cell `(40 characters)` in `a tag {} is added to the project {}` (a second
    `a tag of {int} characters ...` binding matched the same text). `the list shows {}` moved its list into a shared
    `ListedProjects` context so the tag filter steps can fill it.
- [x] **5. Rule `Projects.Tags`** with its approved description and the §5 examples (trim, case dedupe, empty and
  whitespace, Lelek/Lélek, no file, 40 accepted, 41 refused, display order, remove to empty → no `tags.json`, remove
  missing, `["a","A"," ",null]`, not JSON, unknown project → refused and no folder).
  - **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"` green; the count of
    run tests is not 0.
- [x] **6. `ProjectTags.Chips`, `TagChip`, `TagSelection` (+ `None`, `Clean` on its tags), `TagFilter.Apply`** in
  `ProjectTags.cs`.
  - **Verification:** build green; covered by task 7.
- [x] **7. Rules `Projects.TagFilter` and `Projects.TagChips`** with the §5 examples; filter and chip steps in
  `ProjectTagSteps.cs` (`the projects are filtered by the tags {}`, `... by the tags {} and the name {}`,
  `... by untagged`, `... by untagged and the tags {}`, `... by untagged and the name {}`, `the tag chips are {}`);
  the page order `ProjectListView.Apply(TagFilter.Apply(...), sort, filter)`; the existing `the list shows {}` step is
  reused.
  - **Verification:** feature filter green; `Projects.Sort` and `Projects.Filter` scenarios unchanged and green.
  - **Done:** the filter phrases are regex bindings (with `{}` the shorter ones also match the longer ones), and the
    existing `the projects are filtered by {}` binding is narrowed to one quoted text or `(null)` for the same reason;
    its scenarios are unchanged. `the tag chips are {}` lists "Untagged (n)" only when n > 0, as the spec examples do.
- [x] **8. Clone copies the tags:** `FileProjectStore.CloneWithProfile` copies `tags.json` when it exists
  (`ProjectStore.cs`, next to the glossary copy). `Projects.CloneContents` description sentence replaced (approved
  wording); scenarios "the tags of the original are copied" and "an original without tags gives a clone without
  `tags.json`".
  - **Verification:** feature filter green; the new tag scenario fails without the copy.
- [x] **9. `Projects.BusyRefusal`:** description gets "and changing the tags still works"; a separate Scenario: while
  a job runs for the project, a tag is added and kept; a second Scenario: tags are kept when the project settings are
  saved.
  - **Verification:** feature filter green; the existing Outline rows unchanged.
- [x] **10. Regenerate the rules overview:**
  `$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`,
  then the full suite.
  - **Verification:** `.doc/rules-overview.md` lists the three new rules; `dotnet test BookTranslator.slnx` fully
    green, `Meta` scenarios included.

## App (`src/BookTranslator.App/`)

- [x] **11. `Components/ProjectTabs/TagEditor.razor`** and its place in `Components/Pages/Project.razor` (above the
  tabs, not inside `SourceTab`): tags with a remove button, input `maxlength="40"` with a `datalist` of the tags in use
  (loaded once), Enter or Add adds, errors on one line; enabled while a job runs.
  - **Verification:** `dotnet build BookTranslator.slnx` green (the App builds only with `dotnet build`).
- [x] **12. `Components/Pages/Projects.razor`:** `[SupplyParameterFromQuery]` `tag` (string[]) and `untagged` (bool),
  read in `OnParametersSet` through `Clean`; one `LoadProjects()` (projects + `TagsBySlug`) replaces the loads at
  `:123`, `:224`, `:271`; chip row (selected state, count, 0-count chip for an unknown selected tag, Untagged clears
  tags and back) with `GetUriWithQueryParameters` + `replace: true`; Tags column; chip styles in `wwwroot/app.css`.
  - **Verification:** build green; full suite green.
  - **Done:** the chip row shows when any tag, untagged project or selection exists; `Untagged (n)` is always in it
    (also with n = 0, so a selection can be cleared). The "no match" line names the name filter and the selected tags.
    `Project.razor`'s clone card text now names the tags too; `TagEditor` has `@key="Slug"` so it reloads per project.

## Docs

- [x] **13. User guide** (`docs/user-guide.md`): a "Tags" section: add and remove tags on the project page, the
  chips on the Projects tab (AND, Untagged, the URL keeps the selection), tags work during a run, a clone keeps them;
  a pointer from the Projects tab description.
  - **Verification:** the guide names the tag editor and the chips as the UI labels them.

## Manual check

- [x] **14. (manual, with the user) Guided manual check** per `spec.md` §5: two copies of a book folder
  (`tags-test-a` with an empty `translatedTitle`, `tags-test-b`); tags on the Project page, chips and AND filter,
  URL and Back, Untagged, a tag added during a short run, clone keeps the tags.
  - **Verification:** `manual-check.md` records each step's outcome; `tags.json` of `tags-test-a` has
    "Test Grof", "Test Lelek", "Test Running" after the run, `project.json` has the translated title; log
    `%LOCALAPPDATA%\BookTranslator\logs\app-YYYYMMDD.log` has no error for these steps.

- [x] **14a. Fix F1 (review.md):** `untagged` query parameter is a `string?` (`"true"`, ignoring case, means true), so
  `?untagged=yes` no longer kills the circuit.
  - **Verification:** build green; manual step 6 re-run (`?untagged=yes` shows the normal list, no error in the log).

- [x] **14b. Existing-tag chips (user bug: the browser datalist stayed empty):** `TagEditor.razor` shows the tags other
  projects use as clickable chips under the input (`Existing`), refreshed after every add and remove; the `datalist` is
  gone (deviation from spec §3). User guide updated.
  - **Verification:** build green; manual steps 2 and 3 re-run with the chips (click `Test` on another project adds it).

## Before merge

- [x] **15. Backlog:** in `.doc/plans-issues.md` remove the "Folders and subfolders on the Projects tab" entry and add
  "Rename or delete a tag across all projects" (plus open Phase 4–6 findings). Stage only these hunks, not the
  unrelated white-space entry change (if it is still uncommitted then).
  - **Verification:** `git diff --cached .doc/plans-issues.md` shows only these entries.
