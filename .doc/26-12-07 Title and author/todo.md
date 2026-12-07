# Todo — Title and author

Spec: `spec.md` (this folder). Branch: `feature/title-and-author` (from `main` at `62f668f`). Rules:
`Projects.AuthorList` and `Projects.Metadata` (new) in `tests/BookTranslator.Specs/Features/Projects.feature`;
`Output.Authors` and `Output.Refresh` (new), `Output.Metadata` (changed: description, author scenarios moved) in
`tests/BookTranslator.Specs/Features/Output.feature`.

Note: `.doc/26-12-07 App icon/` is another feature's untracked folder; it is never staged on this branch.

- [x] **1. The authors field text is parsed and formatted.** Create `src/BookTranslator.Core/Books/AuthorList.cs`:
  `Parse(string? text)` splits at `&`, trims every part, drops blank parts, returns `null` when nothing is left;
  `Format(IReadOnlyList<string> authors)` joins with `" & "`. Add `Rule: Projects.AuthorList` with the approved
  description and the spec §5 examples: `"Terry Pratchett & Neil Gaiman"`, `"  Le Guin, Ursula K.  "`, `"A && B"`,
  `""`, `" & "`, and the format example `"A"`, `"B"` → `"A & B"`. New steps (no existing phrase parses a field text):
  `When the authors field text {} is read`, `Then the authors are {}` (list cell, `(null)` allowed),
  `When the authors {} are shown in the field`, `Then the field text is {}`.
  Rule: `Projects.AuthorList` · Feature: `Projects.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"` green, count not 0; the
  `"A && B"` and `" & "` rows are red without the blank-part filter (checked once, then restored).
  Done note (task 14): `Then the authors are {}` is now `Then the field gives the authors {}`.

- [x] **2. The project has authors, and each metadata field changes alone.** In
  `src/BookTranslator.Core/Projects/TranslationProject.cs` add `Authors` (`IReadOnlyList<string>?`) whose `init`
  accessor stores an empty list as `null`; add `WithTitle(string? translatedTitle)` (trimmed, blank → `null`) and
  `WithAuthors(IReadOnlyList<string>? authors)`, each changing only its own field. Add `Rule: Projects.Metadata`
  (approved wording) with the pure examples of spec §5: title `"  A babó "` → `"A babó"`; title `"   "` → (null);
  stored title `"A hobbit"` + authors `"C. G. Jung"` → title kept; stored authors `"C. G. Jung"` + title `"A babó"`
  → authors kept; a `project.json` with `"authors": []` → (null) (read through `Json.Read`). Reuse
  `the project has the translated title {}` and `the translated title is {}`; new steps only for the authors.
  Rule: `Projects.Metadata` (pure examples) · Feature: `Projects.feature`.
  **Verification:** `--filter "Description=Projects"` green, count not 0; the `"authors": []` row is red with the
  `init` normalisation removed (checked once, then restored); `dotnet build BookTranslator.slnx` has no new warnings
  (the record's `with` and the JSON options still compile and round-trip).
  Done note, new phrases: `Then the project authors are {}` (checks the stored project, not the parsed field text);
  `Given the project file holds an empty author list` and `When the project file is read` (no existing step writes or
  reads a raw `project.json`).

- [x] **3. The output's authors: the project's, or the usable source authors.** Create
  `src/BookTranslator.Core/Books/SourceAuthors.cs` with `Usable(IReadOnlyList<string> declared)`: drops `Unknown
  Author`, `Unknown`, `Ismeretlen` (whole value, case and edge whitespace ignored). In `OutputBuilder.Write` pass
  `project.Authors ?? SourceAuthors.Usable(book.Book.Authors)` to `EpubWriter.Write`. In `Output.feature`: add
  `Rule: Output.Authors` (approved wording); move the four author scenarios of `Output.Metadata` under it ("Every
  author of an EPUB source is listed, in order", "An EPUB source without an author gives an EPUB without one", "The
  author of a PDF source is listed as one author", "Authors are trimmed and blank ones are skipped"); change the
  `Output.Metadata` description to the approved wording. The "Characters that XML and file names treat specially"
  scenario stays under `Output.Metadata` (it checks the title too). New examples: project `"Carl Gustav Jung"` /
  source `"Unknown Author"`; source `"Unknown Author"`; `"unknown"`; `"Ismeretlen"`; `"Unknown Author"`,
  `"C. G. Jung"`; `"Anonymous"` kept. New step: `Given the project has the authors {}` (list cell).
  Rule: `Output.Authors`, `Output.Metadata` · Feature: `Output.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` green, count not 0; the
  placeholder rows are red without the `Usable` call, the project-authors row is red with `project.Authors` ignored
  (each checked once, then restored); the moved scenarios pass unchanged.

- [x] **4. Saving one metadata field refreshes an existing output.** Add `OutputBuilder.HasOutput(ProjectPaths)`
  (an `.epub` in the output folder, extension case ignored; `false` without the folder). Create
  `src/BookTranslator.Core/Projects/ProjectMetadata.cs` with `MetadataSaved(TranslationProject Project, OutputFiles?
  Output)` and `ProjectMetadata(IProjectStore store)`: `SaveTitle(slug, title)` and `SaveAuthors(slug, authors)` load
  the stored project, apply `WithTitle` / `WithAuthors`, save, and call `OutputBuilder.Write` only when `HasOutput`.
  A missing project throws `InvalidOperationException`. Add `Rule: Output.Refresh` (approved wording) with the spec §5
  examples (the renamed pair of files; the saved authors in the EPUB; no output folder → no file; only `"notes.txt"`
  → no file written), and the stored-project example of `Projects.Metadata` (stored From `"English"`, title saved →
  From still `"English"`). Scenarios use a `FileProjectStore` in the temp folder as the existing project steps do.
  New steps: `When the translated title {} is saved`, `When the authors {} are saved`.
  Rule: `Output.Refresh`, `Projects.Metadata` · Feature: `Output.feature`, `Projects.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs` green, count not 0; the "no output folder" and
  `"notes.txt"` rows are red with the `HasOutput` check removed (checked once, then restored).
  Done note, new phrases: `Then there is no output folder` (the folder steps need an existing folder);
  `Given the output is rebuilt` (alias of the `When`, to set up an existing output before a save).

- [x] **5. ProjectService saves the metadata under a per-project output lock.** In
  `src/BookTranslator.App/Services/ProjectService.cs`: `SaveTitleAsync(slug, title)` and `SaveAuthorsAsync(slug,
  authors)` call `EnsureIdle`, take the project's `SemaphoreSlim(1, 1)` (one per slug, kept in a
  `ConcurrentDictionary`), run `ProjectMetadata` on `Task.Run`, log not-deleted files and the path note as
  `RebuildOutputAsync` does, release the lock in `finally`. `RebuildOutputAsync` takes the same lock. `SourceInfo`
  gets `IReadOnlyList<string> Authors` = `SourceAuthors.Usable(book.Book.Authors)` from `AnalyzeAsync`. Register
  `ProjectMetadata` where `ProjectService` gets its store (or construct it inside, whichever matches the existing DI
  style).
  Rule: none (App; spec §5 manual check).
  **Verification:** `dotnet build BookTranslator.slnx` green, no new warnings; `dotnet test BookTranslator.slnx`
  green.

- [x] **6. The Source tab saves the title and the authors on change.** In
  `src/BookTranslator.App/Components/ProjectTabs/SourceTab.razor`:
  - an authors field under the translated title: `@bind` + `@bind:after="SaveAuthorsAsync"`, empty when
    `Project.Authors` is null, placeholder = `AuthorList.Format(_info.Authors)` or `Author One & Author Two` when
    there are none, tooltip with the spec §3 text (separator `&` as in Calibre; empty = the source's authors without
    placeholders such as `Unknown Author`);
  - the translated title field gets `@bind:after="SaveTitleAsync"`; the save is skipped while `(_from, _to)` differs
    from the saved pair (the `WithLanguages` comparison), with a hint next to the field that **Save** saves the title
    then;
  - both fields `disabled` while `Jobs.IsBusyWith(Project.Slug)` or while one of their saves runs;
  - after a save: `_loadedTitle` updated, the rebuild's notes (not-deleted files, path note) shown as on the Output
    tab, errors through `Try` / `ErrorBox`, the typed text kept on error;
  - **Save** also writes `Authors = AuthorList.Parse(_authors)`.
  Rule: none (UI; spec §5 manual check).
  **Verification:** `dotnet build BookTranslator.slnx` green, no new warnings; the app starts and the Source tab
  renders both fields (checked once with the `run` skill or by hand).

- [x] **7. Overview, backlog and full suite.** Regenerate the rules overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  In `.doc/plans-issues.md`: "A typed but unsaved translated title is lost…", "Edited title and author written into
  the finished output" and "Junk title and `Unknown Author`…" move to "Done" as one line pointing to this folder; a
  new issue "Unsaved changes of the other Source tab fields are not seen by a job" (languages, chunk size, PDF pages,
  profile); the manual check of task 8 goes to "Waiting for a manual check".
  Rule: all five · Feature: `Meta.feature`.
  **Verification:** `dotnet test BookTranslator.slnx` green, `Meta` included; `.doc/rules-overview.md` lists
  `Projects.AuthorList`, `Projects.Metadata`, `Output.Authors`, `Output.Refresh` and the new `Output.Metadata`
  wording.

- [x] **8. Manual check (the user).** The four checks of spec §5:
  1. type a title without Save, start a trial: the trial keeps it and asks for none;
  2. change the target language without saving, type a title, leave the field: nothing saved until **Save**;
  3. edit the authors with an existing output: the EPUB is rewritten and Calibre shows the authors;
  4. while a job runs, both fields are disabled.
  **Verification:** as described, reported by the user.

## Follow-ups from review.md (F1–F3, F5) and test-quality.md (T1–T7)

Added 2026-12-07 after Phase 4 and Phase 5. Task 8 (the manual check) is independent of these and can be done at any
time. Mutation checks: show a non-empty `git diff` of the mutation before trusting a red run, then restore it.

- [x] **9. The remaining metadata ideas are in the backlog (F1).** In `.doc/plans-issues.md` add the idea "More
  editable metadata: original title, publisher, date, series" (2026-12-07) with a pointer to this folder ("next up"
  of spec §1). No code.
  **Verification:** `grep -n "More editable metadata" .doc/plans-issues.md` finds the entry; nothing else in the file
  changed (`git diff .doc/plans-issues.md` shows only this addition on top of task 7).

- [x] **10. The spec describes the as-built UI and service (F2, F3).** In `spec.md`:
  §1 decision 1 and §3 (Source tab): the fields are `disabled` while a job runs and `readonly` while a save runs
  (keeps the focus and tab order); §3 (App): `RebuildOutputAsync` writes from the stored project
  (`store.Load(slug) ?? project`); §3 (Source tab) and §4: **Save** first awaits a pending metadata save, because
  leaving a field by clicking Save fires `change` before `click`; §6 first diagram: the "fields readonly" step. No
  code.
  **Verification:** the plantuml skill's `-checkonly` on `spec.md` exits 0; the three points are findable in the spec
  (`grep -n "readonly\|store.Load(slug) ?? project\|awaits" spec.md`).

- [x] **11. Saving the title is shown to keep non-default languages (T1, part of T6).** In `Projects.feature`, rule
  `Projects.Metadata`, rewrite "Saving the title keeps the saved languages": `Given the project translates from
  "German" to "Hungarian"`, title `"Felelet Jóbnak"` saved, `Then the project translates from "German" to
  "Hungarian"`. Replace the step `Then the project translates from the language {}` by `Then the project translates
  from {} to {}` (pairs with the existing `Given`; reason: the old phrase checked only one language).
  Rule: `Projects.Metadata` · Feature: `Projects.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"` green, count not 0; red
  with `ProjectMetadata.Save` mutated to save `new TranslationProject { Slug, Title, SourceFile, TranslatedTitle }`
  built from the loaded one (defaults for the rest), checked once, then restored; `grep` finds no use of the old
  phrase.

- [x] **12. The output authors examples tell replacing and whole-value matching apart (T2, T3).** In
  `Output.feature`, rule `Output.Authors`:
  - turn "The project's authors replace the source's" into a Scenario Outline with the rows source `"C. G. Jung"` →
    project `"Carl Gustav Jung"` → listed `"Carl Gustav Jung"`, and source `"Unknown Author"` → project `"Carl Gustav
    Jung"` → listed `"Carl Gustav Jung"`;
  - add the row `"Unknown Writers Guild"` → `"Unknown Writers Guild"` to "Placeholder authors of the source are left
    out".
  Existing steps only.
  Rule: `Output.Authors` · Feature: `Output.feature`.
  **Verification:** `--filter "Description=Output"` green, count not 0; the `"C. G. Jung"` row is red with
  `OutputBuilder.Write` mutated to `[.. project.Authors ?? [], .. SourceAuthors.Usable(book.Book.Authors)]`, the
  `"Unknown Writers Guild"` row is red with `Usable` mutated to a `Contains("Unknown", OrdinalIgnoreCase)` check
  (each checked once, then restored).

- [x] **13. The EPUB and Markdown assertions read what was written last (T4).** In
  `tests/BookTranslator.Specs/Steps/OutputSteps.cs` the EPUB and Markdown `Then` steps (`the EPUB title is`, `the
  EPUB navigation title is`, `the EPUB authors are`, `the Markdown heading is`) read `context.LastOutput` (set by
  `the output is rebuilt` and by the metadata saves) when it is set, otherwise the EPUB written directly by `the
  EPUB is written`. Add `And the EPUB title is "A babó"` and `And the Markdown heading is "A babó"` to the
  `Output.Refresh` scenario "A saved title renames the existing output".
  Rule: `Output.Refresh` · Feature: `Output.feature`.
  **Verification:** the two new `Then` lines are red before the step change (they read the deleted file of the
  `Given`) and green after it; `dotnet test tests/BookTranslator.Specs` green, count not 0.

- [x] **14. Scenario names and step phrases agree with the rules (T5, T6).**
  - `Output.feature`, rule `Output.Metadata`: rename "The translated title and the source author are in the
    output" to "The translated title is in the output" and drop its `And the EPUB authors are "J. R. R. Tolkien"`
    (covered by `Output.Authors`).
  - `MetadataSteps.cs`: rename `Then the authors are {}` (the parsed field text) to `Then the field gives the authors
    {}`, in `Projects.feature` too (reason: the old phrase reads like `Then the project authors are {}`).
  - Record a done note with the reason for each new phrase of tasks 1–4 that has none: `Then the project authors are
    {}`, `Then there is no output folder`, `Given the project file holds an empty author list`, `When the project
    file is read`, `Given the output is rebuilt`.
  Rule: `Output.Metadata`, `Projects.AuthorList` · Feature: `Output.feature`, `Projects.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs` green, count not 0; `grep -rn "the authors are {}"
  tests/BookTranslator.Specs/Steps` finds only `the EPUB authors are` and `the project authors are`.

- [x] **15. Two missing examples (F5, T7).**
  - `Output.Refresh`: an output folder that holds `"hu - A hobbit (The Hobbit).EPUB"` is refreshed when the title
    is saved (Scenario Outline with the existing `.epub` scenario, or one new scenario).
  - `Projects.AuthorList`: `When the authors (none) are shown in the field` → `Then the field text is ""`.
  Existing steps only.
  Rule: `Output.Refresh`, `Projects.AuthorList` · Feature: `Output.feature`, `Projects.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs` green, count not 0; the `.EPUB` example is red with
  `HasOutput` mutated to `StringComparison.Ordinal` (checked once, then restored).

- [x] **16. Overview and full suite.** Regenerate the rules overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  Mark the addressed findings in `review.md` (F1, F2, F3, F5) and `test-quality.md` (T1–T7) as fixed, with the
  task number.
  Rule: all five · Feature: `Meta.feature`.
  **Verification:** `dotnet build BookTranslator.slnx` without warnings; `dotnet test BookTranslator.slnx` green,
  `Meta` included; the overview's example counts for `Output.Authors`, `Output.Refresh` and `Projects.AuthorList`
  grew by the new rows.
