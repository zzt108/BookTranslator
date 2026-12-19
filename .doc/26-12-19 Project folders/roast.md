# Roast: project folders on the Projects tab

## Sketches

| Sketch | Axis | Outcome |
|---|---|---|
| A Path in project.json (`"folder": "Author/Series"`) | state lives in the project | not picked by the user |
| B Central `folders.json` tree | state lives in one central file | not picked by the user |
| C Real folders on disk | disk is the source of truth | not picked by the user |
| D Tags (many per project, filter chips) | one place vs many | **picked (only one), critiqued, fixed** |
| E One level of groups | simplest version | not picked by the user |

## D — Tags, as critiqued

- `TranslationProject` gets `Tags`; tag chips above the Projects table (count per tag, "Untagged"), AND combination,
  combined with the title filter; Tags column; edit on the Project page with suggestions; clone copies tags; selected
  chips in the URL query; no global rename/delete in v1.

### Critic findings (round 1, checked against the code)

1. Serious, holds: `ProjectService.Save` calls `jobs.EnsureIdle` (`ProjectService.cs:116`): no tag edit while a job
   of the project is queued or running.
2. Serious, holds: a running job writes the whole `project.json` from its in-memory copy (`TranslationRun.cs:268`,
   title proposal), and `SaveSettings` writes the page's copy, re-reading only `SupportingSources`
   (`ProjectStore.cs:318`). Tags in `project.json` can be lost.
3. Holds (no flaw): drift uses an explicit field list (`RunFingerprint.cs:18-37`), tags would not cause drift.
4. Minor: "Untagged" together with tag chips is contradictory: make it mutually exclusive.
5. Minor: the project already has `Authors` (`TranslationProject.cs:24`); author tags duplicate it.
6. Minor: Projects.razor has no query parameters today (`_filter` is plain state, `Projects.razor:110`): URL sync
   is new work, and the title filter would not be in the URL.
7. Minor: chip display spelling across projects needs a rule.
8. Minor: no rename/delete in v1: a typo tag stays until each project is edited.
9. Cost low: `List()` already loads every project, `ProjectListView.Apply` takes an extra `Where` cleanly.

### Fix for 1 and 2

Tags live in a separate `tags.json` (JSON string array, missing = no tags) in each project folder, read and written
only by `LoadTags(slug)` / `SaveTags(slug, tags)` in the store, without `EnsureIdle`. No job and no settings save
touches it, so tags are editable at any time. Display spelling: case-insensitive grouping, the spelling most
projects use, ties broken ordinally. "Untagged" is mutually exclusive with tag chips.

### Fix check (round 2)

Holds. `Json.Write` is atomic (temp file + move, `Json.cs:23`, `AtomicFile.cs:18-29`); `Json.Read` returns null for
a missing file. Nothing enumerates the project root's files (`List()` enumerates folders only; output cleanup works
inside `output/`). Clone copies only `source/`, `glossary.txt`, `trials/` (`ProjectStore.cs:193-197`): copying
`tags.json` needs an explicit step. Delete and a future archive move the whole folder, tags go along. Watch: a
`SaveTags` during a delete's rename probe (`ProjectStore.cs:221-223`) may make the delete fail once: harmless.

## Left open (minor)

- Authors vs author tags (finding 5), URL query scope (6), no rename/delete in v1 (8).
