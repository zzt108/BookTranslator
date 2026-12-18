# Todo — Clone a project

Spec: `spec.md` (rules `Projects.Clone`, `Projects.CloneContents`, `Projects.CloneRefused`, approved). Tasks run in order; each is green (build + tests) before the next.
Feature file for all test tasks: `tests/BookTranslator.Specs/Features/Projects.feature`.

## Planning

- [x] **0. Draft PR and version marker.** Branch `feature/clone-project`; commit the feature folder and the backlog entry; push; `gh pr create --draft`; create the empty `.version/pr-<N>`.
  - **Verification:** `gh pr view` shows the draft PR; `.version/pr-<N>` exists and goes in with the next commit (task 1).

## Core

- [x] **1. `ProjectSlug.FromText(text, exists)`**; `Create(fileName, exists)` removes the folder part and extension, then calls it. (`src/BookTranslator.Core/Projects/ProjectSlug.cs`)
  - **Verification:** `dotnet build BookTranslator.slnx` is green; the existing `Projects.Slug` scenarios still pass (`dotnet test tests/BookTranslator.Specs --filter "Description=Projects"`).
- [x] **2. Scenario for `FromText` under `Projects.Slug`** (rule description stays as is; add a scenario or Examples rows): `"Dune (Qwen3.6 35B)"` → `dune-qwen3-6-35b` (dots are separators, not an extension); taken slug → `-2`.
  - **Verification:** the new scenario fails without task 1's dot handling and passes with it; feature file `Projects.feature`, rule `Projects.Slug`.
- [x] **3. `ProjectPaths.Trials`** (the folder holding all `trials/<profileId>`); `Trial(profileId)` uses it. (`ProjectPaths.cs`)
  - **Verification:** build green; trial scenarios still pass (`--filter "Description=Trial"` or the full suite).
- [x] **4. Verify trial chunk writes are atomic** (spec §4). Read where a trial chunk is written: it must go through `ChunkStore` → `AtomicFile.WriteAllText`.
  - **Verification:** a note under this task: "atomic via `AtomicFile`, no `*.tmp` filter needed", or, if not, a task to ignore `*.tmp` while copying.
  - **Done:** `ChunkStore.Write` calls `AtomicFile.WriteAllText`; trial runs write through `ChunkStore` (`TranslationRun.ChunkFolder`). No `*.tmp` filter needed.
- [x] **5. `IProjectStore.CloneWithProfile(slug, profileId, title)` + `FileProjectStore`:** `Existing(slug)`, new slug via `FromText(title, exists)`, copy `source/`, `glossary.txt`, `trials/` byte for byte, save `project.json` last (`with { Slug, Title, ProfileId, CreatedAt = now }`), on failure `DeleteFolder` best effort and rethrow. (`ProjectStore.cs`)
  - **Verification:** build green; covered by the scenarios of tasks 9–11.
- [x] **6. `ProjectService.CloneAsync(slug, profileId, title)`:** `jobs.EnsureIdle(slug)`, `profiles.Existing(profileId)`, blank title → `"<Title> (<profile name>)"` else trimmed, copy in `Task.Run`, returns the new project, queues nothing. (`ProjectService.cs`)
  - **Verification:** build green; covered by the scenarios of tasks 9–11.

## Test plumbing (`tests/BookTranslator.Specs/Steps`)

- [x] **7. Profiles for the service's `FakeProfileStore`** in `ProjectServiceSteps.cs` (today `() => []`): a `Given` step that registers profiles (id, name), e.g. `"p2"` named `"P2 name"`.
  - **Verification:** a step using it runs; existing scenarios unchanged (full suite green).
- [x] **8. Steps for contents** (`ProjectSteps.cs` / `ProjectServiceSteps.cs`): write a trial chunk through `ChunkStore` into `trials/<profileId>`; write run state files (`chunks/`, `run.json`, `accepted.json`, `output/`, `archive/`); lock a file in `trials/` with `FileShare.None` (the existing "a file is open" step shares-read and does not stop a copy); `Then` steps comparing the bytes of every file under `source/` and `trials/` of both projects, and "has no `<path>`". Reuse the existing vocabulary where it fits; a new phrase needs a reason.
  - **Verification:** each step is used by at least one scenario in tasks 9–11 and fails when the behaviour is wrong (temporarily break `CloneWithProfile`, see red, restore).
  - **Done:** new file `Steps/ProjectCloneSteps.cs` (profiles via `ScenarioProfiles`, its own service). New phrases are needed because no existing step sets these settings on a stored project or writes a trial/run for a named slug. Mutation check: copying `run.json` and skipping the cleanup turned two scenarios red; restored.

## Rules and scenarios (`Projects.feature`)

- [x] **9. `Rule: Projects.Clone`** (description as approved in `spec.md` §5): scenarios for source file, supporting source, `SourceSha256`, glossary, languages, chunk settings, `PdfPagesPerChapter`, translated title, authors carried over; `ProfileId`, `Title`, new `CreatedAt`; original unchanged; blank title → `"The Hobbit (P2 name)"`; `"  Hobbit Qwen  "` → `"Hobbit Qwen"`; taken slug → `the-hobbit-p2-2`; `"Dune (Qwen3.6 35B)"` → `dune-qwen3-6-35b`; project without supporting sources, glossary, authors → none, no error.
  - **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"` green; every example of the Example Mapping row has a scenario.
- [x] **10. `Rule: Projects.CloneContents`:** original with a run → no `chunks/`, `run.json`, `accepted.json`, `output/`, `archive/` in the clone; `trials/p1` with 2 chunks → same 2 chunks, all files byte for byte equal (also under `source/`); no trials → none, no error; original's files unchanged.
  - **Verification:** same filter green; scenarios fail if `CloneWithProfile` copies a run file.
- [x] **11. `Rule: Projects.CloneRefused`:** job running → refused with `"A job is running"`, no new folder; unknown profile `"nope"` (also null, blank) → `"There is no profile nope"`, no new folder; unknown project `"dune"` → `"Project not found"`; locked file in `trials/` → refused, no new folder left, original unchanged.
  - **Verification:** same filter green; no leftover folder asserted in every refusal scenario.
- [x] **12. Regenerate the rules overview:** `$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`, then run the full suite.
  - **Verification:** `.doc/rules-overview.md` lists the three new rules; `dotnet test BookTranslator.slnx` fully green, `Meta` scenarios included.

## UI (`src/BookTranslator.App/Components/Pages/Project.razor`)

- [x] **13. Clone… button and panel:** `@inject IProfileStore`; button next to "Delete project…", disabled while the Source tab has unsaved changes; panel with profile `<select>` (default: first profile that is not the current one), title box prefilled `"<Title> (<profile name>)"`, **Clone** and **Cancel**; `_cloning` flag and "Cloning…" text; success navigates to `projects/<new slug>`; a refusal shows its message in the panel; panel and fields reset when `Slug` changes.
  - **Verification:** `dotnet build BookTranslator.slnx` green with no new warnings (the App has no test project; behaviour is proved in task 14).
  - **Done:** built with 0 errors, 0 warnings into a scratch `OutDir`, because the running `BookTranslator.exe` (pid 93252) locks the real `bin` folder.

## Manual check

- [x] **14. (manual, with the user) Guided manual check** per `spec.md` §5: a copy of a book folder with one trial of profile A; clone to profile B in the real app.
  - **Verification:** `manual-check.md` records: new project opens with profile B and the next free slug on a second clone; Run tab empty, no output; glossary present; Trial tab shows A's trial column; cloning while a run is active shows the "A job is running" message; log `%LOCALAPPDATA%\BookTranslator\logs\app-YYYYMMDD.log` has no error for these steps.

  - **Done:** see `manual-check.md`. Step 11 skipped by the user; the rest ok. Added after the check: numbered default title + duplicate-title warning (service `DefaultCloneTitle`, `IsTitleTaken`; scenarios under `Projects.Clone`).

## Phase 4 follow-ups (`review.md` F1, F2)

- [x] **15. User guide: "Clone a project"** (`docs/user-guide.md`, F1): when to use it, what is copied and what is not, the trials on the Trial tab, the numbered default title; a pointer from step 7 of "Get another model" and from "Where your work is".
  - **Verification:** the guide names `Clone…` on the project page and is not mixed up with the profile `Clone`.
- [x] **16. Spec text to the as-built** (`spec.md`, F2): §2/§3 name `DefaultCloneTitle`, `IsTitleTaken`, the duplicate-title warning and `ProjectCloneSteps.cs`; §5 `Projects.Clone` examples match the feature file; §6 flow updated.
  - **Verification:** spec, rule description in `Projects.feature` and code agree; no code change.

## Phase 5 follow-ups (`test-quality.md` T1, T2)

- T1 (case-only example for `IsTitleTaken`) dropped by the user: a case-only difference is no difference; the `"  twin  "` row covers it together with the trim.
- [x] **17. `Projects.Slug` description names the title** (T2, wording approved by the user); rules overview regenerated.
  - **Verification:** `Meta` scenarios green.
- T4 (original keeps its run) skipped by the user.
