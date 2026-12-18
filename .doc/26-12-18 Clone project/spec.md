# Spec — Clone a project

## 1. Context & Goal

A project has exactly one model profile (`TranslationProject.ProfileId`). Changing it on a project that already ran makes
the run drift (`RunFingerprint` reports `ModelFile`/`Prompt`/... as changed) and mixes two translations in one book.
Today the only workaround is uploading the same file again and pressing "create anyway" on the Duplicate card, which
loses the glossary, language pair, titles, authors, chunk settings and supporting sources.

**Goal:** a **Clone** action on the project page makes a new project from an existing one with another profile:

- copied: `source/` (including `source/supporting/`), the settings of `project.json`, `glossary.txt`, and `trials/`;
- changed: slug, `ProfileId`, `Title` (default `<Title> (<profile name>)`, with ` 2`, ` 3`... while another project has that title), `CreatedAt`;
- not copied: `chunks/`, `run.json`, `accepted.json`, `output/`, `archive/`, and every other file. The clone starts with a fresh run.

The copied `trials/` let the clone's Trial tab show the original's trial translations next to the new profile's
trial. The clone has the same chunk settings and the same source, so the chunk ids line up.

## 2. Affected Files

Modify:

- `src/BookTranslator.Core/Projects/ProjectStore.cs`: `IProjectStore.CloneWithProfile(...)` and its `FileProjectStore` implementation (named so it is not mixed up with `IProfileStore.Clone`).
- `src/BookTranslator.Core/Projects/ProjectSlug.cs`: `FromText(text, exists)`; `Create(fileName, exists)` calls it after removing the folder part and extension. The clone uses `FromText`, because a title is not a file name.
- `src/BookTranslator.Core/Projects/ProjectService.cs`: `CloneAsync(...)`, `DefaultCloneTitle(slug, profileId)` and `IsTitleTaken(title)` (added after the manual check, see §3).
- `src/BookTranslator.Core/Projects/ProjectPaths.cs`: `Trials` (the folder that holds all `trials/<profileId>`); `Trial(profileId)` uses it.
- `src/BookTranslator.App/Components/Pages/Project.razor`: Clone button and panel next to "Delete project…"; `@inject IProfileStore` for the profile list.
- `tests/BookTranslator.Specs/Features/Projects.feature` (+ generated `.feature.cs`): new rules.
- `tests/BookTranslator.Specs/Steps/ProjectCloneSteps.cs` (new; refusals via `CloneAsync`, contents, titles) and `ProjectSteps.cs` (the `FromText` slug step): steps for the new scenarios. A new file instead of `ProjectServiceSteps.cs`, because no existing step sets these settings on a stored project or writes a trial or a run for a named slug. The specs use the real `FileProjectStore` over a temp folder, so copying is checked on disk. New: profiles for the clone's service (`ScenarioProfiles`); a step that writes a trial chunk through `ChunkStore`; a step that locks a file in `trials/` with `FileShare.None` (the existing "a file is open" step only shares-read and does not stop a copy); `Then` steps that compare the bytes of every file under `source/` and `trials/` of both projects.
- `.doc/rules-overview.md`: regenerated, never edited by hand.
- No other `IProjectStore` implementation or test double exists (`FileProjectStore` only); the interface grows by one member.

Create: nothing else; no new project.

## 3. Architecture & Data Flow

**Store** (`IProjectStore`):

```
TranslationProject CloneWithProfile(string slug, string profileId, string title);
```

`FileProjectStore.CloneWithProfile`:

1. Load the original (`this.Existing(slug)`), compute the new slug with `ProjectSlug.FromText(title, exists)` (`"The Hobbit (Qwen)"` becomes `the-hobbit-qwen`, `-2`, `-3` when taken; dots and slashes in the title are separators, never a file extension or folder part: `"Dune (Qwen3.6 35B)"` becomes `dune-qwen3-6-35b`).
2. Create the new root, copy `source/`, `glossary.txt` (if present) and `trials/` (if present) recursively, byte for byte. Nothing else.
3. Save the new `project.json`: the original `with { Slug, Title, ProfileId, CreatedAt = now }`. `SourceSha256`, `SourceFile`, languages, chunk settings, `TranslatedTitle`, `Authors`, `SupportingSources` carry over.
4. On any failure, delete the half-made new root with `DeleteFolder` (best effort) and rethrow; the original is never touched. `project.json` is written last, so a crash before it leaves a folder that `List()` does not show.

**Service** (`ProjectService.CloneAsync(slug, profileId, title)`):

- `jobs.EnsureIdle(slug)` first (a running job uses `source/` and `trials/`), like `Save` and `DeleteAsync`.
- Unknown profile id (also null or blank): refused with `profiles.Existing(profileId)`, the existing "There is no profile X." message. `ProfileId` is also a folder name (`Trial(profileId)`), so a profile that does not exist is never accepted.
- Title: `string.IsNullOrWhiteSpace` → replaced by `DefaultCloneTitle(slug, profileId)`; otherwise trimmed and kept as typed, even when another project has it.
- `DefaultCloneTitle(slug, profileId)`: `$"{original.Title} ({profile.Name})"`, with ` 2`, ` 3`... added while `IsTitleTaken` says another project has it, so a default clone is never a twin of another project in the list (found at the manual check: two clones had the same title, only their slugs differed).
- `IsTitleTaken(title)`: whether a listed project has this title; edge whitespace and case do not count (`CurrentCultureIgnoreCase`).
- The copy runs on a worker thread (`Task.Run`), because a book with a big source and many trials can be large.
- Returns the new project; the clone is not queued and starts nothing.

**UI** (`Project.razor`): a **Clone…** button (disabled while the Source tab has unsaved changes, because the clone copies the saved settings) opens an inline panel (the same pattern as the delete confirmation, with a `_cloning` flag against a second click and a "Cloning…" text): a profile
`<select>` (all profiles from `IProfileStore.All()`, default the first one that is not the current profile), a title
text box prefilled with `DefaultCloneTitle` (it follows the profile as long as the user has not typed a title of their own), a warning under it while `IsTitleTaken` (the clone is still made), buttons **Clone** and **Cancel**. After success it navigates to
`projects/<new slug>`. A refusal (job running, unknown profile) shows its message in the page's `ErrorBox`, like a failed delete; the panel stays open. The panel and its fields reset when `Slug` changes (the page instance is reused), and the default title follows the current project's title.

SOLID: one new method per layer, no new class. Copying logic stays in `FileProjectStore` next to `CreateFrom`/`Delete`; the
service only guards and names. The UI does not know the folder layout.

## 4. Edge Cases & Risks

- **Job running** on the original: refused. A queued (not running) book: allowed, the clone is not queued.
- **Same profile as the original:** allowed (a user may want a second run with different glossary or chunk settings); the
  default selection still prefers another profile.
- **Slug taken, long title, title that sanitizes to nothing:** handled by `ProjectSlug.Create` (`-2`, 60 chars, `book`).
- **Missing parts:** no `glossary.txt` or no `trials/` in the original: nothing to copy, no error. A project made before
  `SourceSha256` was recorded: the clone gets the same null; `FindBySource` fills it later, for the original and the clone alike. Clone does not write the original.
- **Failure half-way** (disk full, file in use, for example a locked file in `trials/`): the partial new folder is deleted with `DeleteFolder`; the message is shown. A file of the
  original in use by another program (sync, indexer) can make the copy fail; the user retries.
- **Trials of the new profile:** if the original already has a trial for the chosen profile, it is copied and shows as
  that profile's column. It is valid, because the source and chunking are identical.
- **Known limit:** only trials are copied. A full translation of the original (`chunks/`) is not available for
  comparison in the clone, by decision. A later "make this run a trial" feature could add it.
- **Size:** `source/` can hold large PDFs and supporting sources; the copy is not atomic. A crash leaves a folder with
  no `project.json`, which `List()` does not show (like an empty folder today); it only takes the slug.
- **Drift:** the clone has no `run.json`, so no `RunFingerprint` check applies until it runs.
- **Concurrency:** two clones at the same moment could pick the same slug; same limit as `CreateFrom` (one user, one click at a time, the panel disables its button while a clone runs). Not handled further.
- **A job starting during the copy** is not blocked (`EnsureIdle` is a check, not a lock). Trial chunk files are written atomically (verify at Phase 2; if not, ignore `*.tmp` while copying).
- **Duplicate card:** the clone has the same `SourceSha256`, so uploading that book again lists both projects. That is wanted, not a bug.
- **Deleted profile:** a trial of a profile that was deleted later is copied but never shown. Harmless.

## 5. Verification Strategy — Rules & Examples

### Example Mapping

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Projects.Clone` | New | project `"the-hobbit"` with a source file, a supporting source, glossary `"Bilbo = Bilbó"`, From `"English"`, To `"Hungarian"`, `ChunkWords` 500, `PdfPagesPerChapter` 20, `TranslatedTitle` `"A hobbit"`, authors `"Tolkien"`; clone with profile `"p2"` (name `"P2 name"`) and title `"The Hobbit (P2)"` → project `"the-hobbit-p2"` with the same source file, `SourceSha256`, supporting sources, glossary, languages, chunk settings, `PdfPagesPerChapter`, translated title and authors; `ProfileId` `"p2"`; `Title` `"The Hobbit (P2)"`; new `CreatedAt`; the original is unchanged. Title: `""`, `"   "` or null → `"The Hobbit (P2 name)"`; `"  Hobbit Qwen  "` → `"Hobbit Qwen"`; a second blank-title clone → `"The Hobbit (P2 name) 2"`, and the next default offered is `"The Hobbit (P2 name) 3"`; a typed `"Twin"` that another project has → kept as `"Twin"` (slug `"twin-2"`). Taken titles: `"Twin"`, `"  twin  "`, `"The Hobbit"` are taken, `"Something else"` is not. Slug: taken → `"the-hobbit-p2-2"`; title `"Dune (Qwen3.6 35B)"` → `"dune-qwen3-6-35b"`. A project with no supporting sources, no glossary and no authors → the clone has none, no error | — | `Projects.feature` |
| `Projects.CloneContents` | New | original with a run: `chunks/`, `run.json`, `accepted.json`, `output/`, `archive/` → none of them in the clone; original with `trials/p1` (2 chunks) → the clone has `trials/p1` with the same 2 chunks, every file byte for byte the same (also every file under `source/`); original without trials → the clone has none, no error; the original's files are unchanged | — | `Projects.feature` |
| `Projects.CloneRefused` | New | a job running on the original → refused, the refusal names `"A job is running"` (the existing `EnsureIdle` message), no new folder; unknown profile `"nope"` (also null or blank) → refused, names `"There is no profile nope"`, no new folder; unknown project `"dune"` → refused, names `"Project not found"`; a copy that fails half-way (a file in `trials/` is locked) → refused, no new folder left, the original unchanged | — | `Projects.feature` |

The three rule descriptions are the user's to approve at the end of Phase 1; Phase 2 puts them into the feature file. `Projects.CloneContents` replaces the earlier name `Projects.CloneRunState`, because it also covers what is kept.

**Guided manual check:** yes (the Clone panel and the Trial tab are UI). Setup: a test copy of a book folder with
one trial of profile A; clone it to profile B in the real app; expected: the new project opens, has profile B, no run
state (Run tab empty, no output), the glossary is there, and the Trial tab shows A's trial column; a second clone gets
the next slug; cloning while a run is active is refused with a message. Test data: copies only, never the original.

## 6. Diagrams

```plantuml
@startuml
title Clone project: data flow
start
:User presses "Clone…" on the project page;
:Pick profile, edit title (warning if the title is taken), press "Clone";
:ProjectService.CloneAsync(slug, profileId, title);
if (job running on slug?) then (yes)
  :refuse, show message;
  stop
elseif (profile exists?) then (no)
  :refuse, show message;
  stop
endif
:title blank -> "<Title> (<profile name>)", numbered while taken;
:FileProjectStore.CloneWithProfile;
:new slug from the title (ProjectSlug.FromText);
:copy source/, glossary.txt, trials/;
:write project.json (new Slug, Title, ProfileId, CreatedAt);
if (copy failed?) then (yes)
  :delete the partial folder;
  :rethrow, show message;
  stop
endif
:navigate to projects/<new slug>;
stop
@enduml
```

```plantuml
@startuml
title Clone: what is copied
rectangle "Original project (profile A)" {
  [source/ + supporting] as S
  [project.json settings] as P
  [glossary.txt] as G
  [trials/] as T
  [chunks/ run.json accepted.json output/ archive/] as R
}
rectangle "Clone (profile B)" {
  [source/ + supporting] as S2
  [project.json (new slug, title, profile)] as P2
  [glossary.txt] as G2
  [trials/] as T2
}
S --> S2 : copy
P --> P2 : copy, then change 4 fields
G --> G2 : copy
T --> T2 : copy
R -[#red]-> P2 : not copied
@enduml
```
