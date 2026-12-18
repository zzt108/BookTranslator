# Spec review — Clone a project (Phase 1b)

Reviewed: `spec.md`, `001 issue.md` against `ProjectStore.cs`, `ProjectService.cs`, `ProjectPaths.cs`, `ProjectSlug.cs`,
`StoreGuards.cs`, `TranslationProject.cs`, `Project.razor`, `IProjectJobs.cs`, `JobService.cs`, `ProfileStore.cs`, the
test steps/fakes and `Projects.feature`.

## Summary and verdict

**Verdict: needs changes, then ready for Phase 2.** The design is sound and small (one method per layer, allow-list copy,
`project.json` written last). It matches the issue decisions, and the diagrams match §3. Two points would produce real
bugs, and three would make Phase 2 tests wrong or impossible as written:

- the slug is derived with `Path.GetFileNameWithoutExtension`, which mangles titles with a dot or slash, and the default
  title contains the profile name, which very likely has dots (F1);
- the "failed copy" scenario cannot be built with the existing "a file is open" step (F3);
- the "busy" refusal wording and the `WithRecordedHash` claim do not match the code (F2, F4).

Good news for completeness: **there is exactly one `IProjectStore` implementation, `FileProjectStore`** (DI in
`Program.cs:65`). `QueuePanel.razor`, `JobRunner`, `JobService`, `ProjectMetadata`, `RunSettings`, `ProjectService` only
consume it. There is no in-memory store double; the specs run the real store over a temp folder (`TestStores.Projects`).
So folder copying is directly testable, and §2's "search at Phase 2" can be closed now.

## Findings

| # | Severity | Finding |
|---|---|---|
| F1 | High | Slug from a title goes wrong for dots and slashes |
| F2 | Medium | Refusal wording `"busy"` does not exist |
| F3 | Medium | The half-way failure scenario needs an exclusive lock; the existing step does not give one |
| F4 | Medium | `WithRecordedHash` claim is wrong, and calling it would touch the original |
| F5 | Medium | Slug race paragraph is vague and contradicts the "simple" design |
| F6 | Medium | UI: unsaved Source draft, double click, profile store injection, panel reset |
| F7 | Low | Cleanup "like `CreateFrom`" is too weak; reuse `DeleteFolder` |
| F8 | Low | Unknown profile: use `profiles.Existing` for the one wording |
| F9 | Low | Whitespace title, trimming, rule naming and a missing queued-book example |
| F10 | Low | Test plumbing missing from §2 (profiles in `ProjectServiceSteps`, new steps) |
| F11 | Low | A job can start while the copy runs |
| F12 | Info | Name clash with `IProfileStore.Clone`; duplicate card now lists the clone too |

### F1 — Slug from a title (High)

`ProjectSlug.Create(fileName, exists)` starts with `Path.GetFileNameWithoutExtension(fileName)`. For a **title** this
cuts at the last dot and at any `/` or `\`:

- `"Mr. Smith (Qwen 3.5)"` → `"Mr. Smith (Qwen 3"` → slug `mr-smith-qwen-3`
- `"Dune (Qwen3.6 35B)"` → `"Dune (Qwen3"` → slug `dune-qwen3`
- `"Fate/Zero (P2)"` → `"Zero (P2)"`

The default title is `<Title> (<profile name>)` and model profile names normally contain dots, so this hits the main
path, not a corner. The spec example (`"The Hobbit (Qwen)"`) hides it. Two clones with different profile names can then
collide on the same slug and fall back to `-2`, which is confusing but not data loss.

Proposal: split `ProjectSlug.Create` into `FromText(text, exists)` (no file-name handling) and keep `Create(fileName, exists)`
as `FromText(Path.GetFileNameWithoutExtension(fileName), exists)`. Clone calls `FromText`. Add `ProjectSlug.cs` to §2 and
an example `"Dune (Qwen3.6 35B)"` → `dune-qwen3-6-35b`.

```diff
 Modify:
+- `src/BookTranslator.Core/Projects/ProjectSlug.cs`: `FromText(text, exists)`; `Create(fileName, exists)` calls it after
+  removing the folder part and extension. `Clone` uses `FromText`, because a title is not a file name.
```
```diff
-1. Load the original (`this.Existing(slug)`), compute the new slug with `ProjectSlug.Create(title, exists)` (the title is the file-name argument, so `"The Hobbit (Qwen)"` becomes `the-hobbit-qwen`, `-2`, `-3` when taken).
+1. Load the original (`this.Existing(slug)`), compute the new slug with `ProjectSlug.FromText(title, exists)` (`"The Hobbit (Qwen)"` becomes `the-hobbit-qwen`, `-2`, `-3` when taken; dots and slashes in the title are separators, never a file extension or folder part).
```

### F2 — Refusal wording (Medium)

`EnsureIdle` throws `InvalidOperationException("A job is running for this project.")`. §5 rule `Projects.CloneRefused` says
refused `"busy"` and lists the wording as an open question. It is not open: it is that message. Existing steps assert
with `the refusal names "..."`; use `"A job is running"`. Unknown slug: `"Project not found"` (`StoreGuards`). Unknown
profile: see F8.

```diff
-| `Projects.CloneRefused` | New | a job running on the original → refused `"busy"` (the same wording as delete/save), no new folder; unknown profile `"nope"` → refused, no new folder; unknown project slug → refused; a copy that fails half-way → no new folder left, the original unchanged | exact refusal wordings: reuse existing job-busy message | `Projects.feature` |
+| `Projects.CloneRefused` | New | a job running on the original → refused, the refusal names `"A job is running"` (the existing `EnsureIdle` message), no new folder; unknown profile `"nope"` → refused, names `"There is no profile nope"`, no new folder; unknown project `"dune"` → refused, names `"Project not found"`; a copy that fails half-way (a file in `trials/` is locked) → refused, no new folder left, the original unchanged | — | `Projects.feature` |
```

### F3 — Testing a failed copy (Medium)

The existing step "a file of the project {} is open" opens the **source** file with `FileShare.Read`. `File.Copy` reads
the source with a shared read lock, so the copy would **succeed**. (It works for Delete only because Windows refuses to
rename a folder with an open handle.) To test the rollback, Phase 2 needs a new step, e.g. "a file in the trials of the
project {} is locked": create `trials/p1/1-1.txt` and open it with `FileShare.None`; close it in the existing
`[AfterScenario]`. Mention it in §2/§5 so the scenario is not planned around the old step.

### F4 — `WithRecordedHash` (Medium)

§4 says "`WithRecordedHash` fills it when read, so the clone gets it too". `Load` does **not** call it; only
`FindBySource` and `AddSupportingAsync` do. And calling it inside `Clone` would **write the original's `project.json`**,
which contradicts "the original is never touched". Simplest and consistent: the clone carries `SourceSha256` as the
original has it (null for an old project); `FindBySource` fills it later for both.

```diff
-  `SourceSha256` was recorded: `WithRecordedHash` fills it when read, so the clone gets it too.
+  `SourceSha256` was recorded: the clone gets the same null; `FindBySource` fills it later, for the original and the clone alike. Clone does not write the original.
```

### F5 — Slug race and "one place" (Medium)

§4 says a same-moment clash "must be treated as taken; the slug check and the folder creation happen in one place", but
§3 never says how. `Directory.CreateDirectory` on an existing folder succeeds silently, so as written two clones could
share a folder and the failure cleanup would delete the other clone's data. `CreateFrom` has the same latent race and
nobody cares, because one Blazor user clicks one button at a time. Two options, recommend the first:

1. **Accept it like `CreateFrom`** and delete the paragraph; keep a one-line note. Cleanup only ever deletes a folder this
   call created (it was absent from `exists(slug)` a moment before).
2. Make it real: a `lock` around slug choice + `Directory.CreateDirectory`, and create the root with a `Directory.Exists`
   re-check inside the lock. More code for a one-user local app.

```diff
-- **Concurrency:** two clones of the same project at the same moment could pick the same slug. The Blazor Server circuit
-  handles one click at a time per user, and `Directory.CreateDirectory` of an existing slug folder must be treated as
-  taken; the slug check and the folder creation happen in one place.
+- **Concurrency:** two clones at the same moment could pick the same slug; same limit as `CreateFrom` (one user, one click at a time, the panel disables its button while a clone runs). Not handled further.
```

### F6 — UI details (Medium)

`Project.razor` today: only `ProjectService` and `NavigationManager` are injected; there is a `NavigationLock`, a
`_sourceDirty` flag and `_deleting`/`Try(...)` helpers.

- **Unsaved Source draft:** Clone copies the *saved* `project.json`. A dirty Source tab means the clone differs from what
  the user sees. Then `NavigateTo` goes through `OnLeaving` and shows the "Discard changes" card on the original page
  (Delete resets `_sourceDirty`/`_leave` first). State the behaviour: disable **Clone…** (or show a note) while
  `_sourceDirty`; recommend the disable, it is one condition.
- **Double click / slow copy:** add `_cloning` like `_deleting`: ignore a second click, show "Cloning…".
- **Profiles:** the page needs `IProfileStore` (`@inject`) or a `ProjectService.Profiles()` pass-through; `ProjectService`'s
  `profiles` is a private primary-constructor parameter. Recommend `@inject IProfileStore`, no service change.
- **Reset:** `_confirmClone` and the form fields must reset when `Slug` changes (the page instance is reused, see
  `OnParametersSet`), and the default title must follow `_project.Title`.

```diff
-**UI** (`Project.razor`): a **Clone…** button opens an inline panel (the same pattern as the delete confirmation): a profile
+**UI** (`Project.razor`): a **Clone…** button (disabled while the Source tab has unsaved changes: the clone copies the saved settings) opens an inline panel (the same pattern as the delete confirmation, with a `_cloning` flag against a second click): a profile
```

### F7 — Cleanup (Low)

"Delete the half-made new root (best effort, like `CreateFrom`)": `CreateFrom` only removes an *empty* folder. A half copy
is not empty, and OneDrive/read-only attributes are exactly what `DeleteFolder` (private, retrying, clears read-only)
handles. Say "with `DeleteFolder`". `File.Copy` keeps read-only attributes, which `DeleteFolder` clears, so the retry
path is covered.

```diff
-4. On any failure, delete the half-made new root (best effort, like `CreateFrom`) and rethrow; the original is never touched.
+4. On any failure, delete the half-made new root with `DeleteFolder` (best effort) and rethrow; the original is never touched. `project.json` is written last, so a crash before it leaves a folder `List()` does not show.
```

### F8 — Unknown profile (Low)

Use `profiles.Existing(profileId)` (`ProfileStoreGuards`): one wording ("There is no profile X."), one line, and a
null/blank id is refused the same way (`Get` is the existing lookup; check in Phase 2 that `Get(null!)` and a `../x` id
do not throw something else than `InvalidOperationException`; `FakeProfileStore` is safe). `ProfileId` is also used as a
folder name by `Trial(profileId)`, so a profile that does not exist must never be accepted.

```diff
-- Unknown profile id: refused (`profiles.Get(profileId) is null`).
+- Unknown profile id (also null or blank): refused with `profiles.Existing(profileId)`, the existing "There is no profile X." message.
```

### F9 — Title handling and examples (Low)

- "Blank" should say `string.IsNullOrWhiteSpace`; a non-blank title is trimmed (as `WithTitle` does for the translated
  title). Add example `"  Hobbit Qwen  "` → title `"Hobbit Qwen"`.
- `Projects.CloneRunState` also tests that trials are copied: the name hides that. Suggest `Projects.CloneContents` (kept
  and left-out parts).
- §4 says a queued, not running book is allowed, but no example covers it. Add: the original waits in the queue (not
  `Busy`) → clone succeeds, the queue is untouched. With `FakeProjectJobs` this is simply "no `Busy` entry", so the
  value is documentation only; consider dropping the claim from the examples and keeping it as a §4 note.
- The default-title example `"The Hobbit (P2 name)"` is right but confusing next to `"The Hobbit (P2)"`; say the
  profile `p2` has the name `"P2 name"`.
- Add an example for the carried-over `SourceFile`, `PdfPagesPerChapter` and a project with **no** supporting sources.

### F10 — Test plumbing for §2 (Low)

- `ProjectServiceSteps.Service` is built with `new FakeProfileStore(() => [])`: no profile exists, so `CloneAsync` is
  refused for every profile. Phase 2 needs a profile list step (a `Given` that fills a list the lambda reads), or a
  service built with those profiles for the Clone scenarios.
- New steps: a project with a glossary, a trial folder with N chunks of text (`ChunkStore` layout is
  `trials/<profileId>/<chunk file>`; write through `new ChunkStore(paths.Trial(id))` instead of guessing names), run state
  files, `Then` steps comparing both folders, "the project X has no `chunks`...". `SupportingSteps` already creates
  supporting sources on a real store.
- `ProjectService.CloneAsync` is exercised by `ProjectServiceSteps` (jobs, profiles); store-level copy rules fit
  `ProjectSteps`. State which rule goes where: refusals through the service, contents through the store or the service,
  but say it once.
- The "same text" check should compare file bytes of every file under `source/` and `trials/`, not only chunk text.

```diff
-- `tests/BookTranslator.Specs/Steps/ProjectServiceSteps.cs` (or `ProjectSteps.cs`): steps for the new scenarios; reuse the existing fake stores in `Fakes.cs`.
+- `tests/BookTranslator.Specs/Steps/ProjectServiceSteps.cs` (refusals, via `CloneAsync`) and `ProjectSteps.cs` (contents): steps for the new scenarios. The specs use the real `FileProjectStore` over a temp folder, so copying is checked on disk. New: profiles for the service's `FakeProfileStore` (it is built with an empty list today), a step that writes a trial chunk through `ChunkStore`, a step that locks a file in `trials/` with `FileShare.None` (the existing "a file is open" step only shares-read and does not stop a copy).
-- Every other `IProjectStore` implementation or test double (search at Phase 2; the interface grows by one member).
+- No other `IProjectStore` implementation or test double exists (`FileProjectStore` only); the interface grows by one member.
```

### F11 — Job starts during the copy (Low)

`EnsureIdle` is a check, not a lock. The queue can start the original during the copy, and a trial writes into
`trials/`. Worst case: the clone holds a half-written trial chunk file. `ChunkStore` writes look atomic (`AtomicFile`
exists in the code base), so likely fine; verify in Phase 2 and add one line to §4 ("a job starting during the copy is
not blocked; trial files are written atomically"). If they are not atomic, copy trials, ignore `*.tmp`.

### F12 — Naming and side effects (Info)

- `IProfileStore.Clone(id)` already exists with another meaning. In the same code base `IProjectStore.Clone` is fine by
  type, but a reader can mix them up; `CloneWithProfile` or `CloneAs` costs nothing. Optional.
- The clone has the same `SourceSha256`, so uploading that book again now shows the Duplicate card with two projects.
  That is correct and wanted; add it to §4 in a line so Phase 4 does not file it as a bug.
- `.deleting` leftovers: `<slug>.deleting` is not a valid slug and is not seen by `exists(slug)`; a leftover for the
  original does not block clone. `.incoming` is a dot folder, `IsValid` rejects it, so no slug collision. Nothing to do.
- Projects without `project.json` (no `Load`) are refused as "Project not found"; consistent with `List()` hiding them.
- `SupportingSources` paths are relative (`source/supporting/<sha12>/<file>`) and live inside `source/`, so one recursive
  copy of `source/` keeps them valid. Confirmed against `ProjectPaths.Supporting`.
- Culture: slug creation is invariant; `List()` sorts by current culture, unchanged.
- Trial column ids are profile ids; a trial of a profile that was deleted later is copied but never shown. Harmless.

## Checks that passed

- Issue decisions (copy list, run state exclusion, trials copied, Clone button + panel with profile, title, confirm,
  Example Mapping) are all in the spec; no extra scope.
- §3 flow and the data-flow diagrams match the §3 text; the second diagram matches §1's copy lists.
- Allow-list copy (source, glossary, trials) is simpler and safer than copy-all-minus-excluded (new run files would leak).
- `TranslationProject` is a record with `with`, so `Slug`, `Title`, `ProfileId`, `CreatedAt` are the only changed fields;
  `Authors`' empty-list rule is preserved by `with`.
- The three rules have concrete examples; every rule is testable with the existing real-store setup, once F3 and F10 are
  done.
- Open questions: only one is listed and F2 resolves it with a recommendation.
