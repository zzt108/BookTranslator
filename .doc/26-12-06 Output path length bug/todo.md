# Todo — Output file name limited by the full path length

Spec: `spec.md` (this folder). Branch: `bug/output-name-path-length` (from `feature/output-name`, which holds
`OutputName` and is not merged into `main` yet). Rule: `Output.PathLength` (new) in
`tests/BookTranslator.Specs/Features/Output.feature`; `Output.FileName` stays unchanged.

- [x] **1. Name limit from the folder.** In `src/BookTranslator.Core/Books/OutputName.cs` add `MaxFullPath = 240`,
  `MinLength = 30`, the private longest suffix `".md" + AtomicFile.TempExtension`, and
  `MaxLengthFor(string folder)` = `min(MaxLength, MaxFullPath - Path.GetFullPath(folder).Length - 1 - suffix)`,
  at least `MinLength`. `Stem` gets the optional parameter `int maxLength = MaxLength` used in place of the fixed
  `MaxLength`; `maxLength < MinLength` → `ArgumentOutOfRangeException`. Add the `Rule: Output.PathLength` block with
  the approved description and the pure examples: limits for folders of 50 / 114 / 210 characters (150 / 118 / 30),
  the 40-word title in a 114-character folder (`"hu - "` + 19 × `alpha`), `"A hobbit"` / `"The Hobbit"` in a
  114-character folder (nothing cut). The folder is a made-up string (`C:\` padded with `x`), no real folder.
  Rule: `Output.PathLength` (examples 1–5) · Feature: `Output.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` green, count not 0; the
  existing `Output.FileName` scenarios pass unchanged.

- [x] **2. Output builder uses the limit and reports a long path.** `OutputFiles` gets `string? PathNote = null`.
  `OutputBuilder.Write` passes `OutputName.MaxLengthFor(paths.Output)` to `Stem`; after writing, when
  `Path.GetFullPath(markdown).Length + AtomicFile.TempExtension.Length > OutputName.MaxFullPath`, sets `PathNote`
  to the spec §3 text with the actual length. Add the rebuild scenarios: a 114-character output folder with a
  40-word title (full path of the Markdown temp name at most 240, no path warning); the same folder holding the old
  150-character EPUB and Markdown (only the new files remain); a 210-character output folder (files written, name
  30 characters, a path warning). The step nests padding folders under the temp projects root until `Output` has
  the given length.
  Rule: `Output.PathLength` (examples 6–8) · Feature: `Output.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` green, count not 0; the
  new scenarios are red with the limit call removed from `OutputBuilder` (checked once, then restored).

- [x] **3. App logs the path warning.** `JobService` (after a run, next to `NotDeleted`) and
  `ProjectService.RebuildOutputAsync` log `PathNote` as a warning with the project slug.
  Rule: none (log entries are not covered by scenarios, spec §5).
  **Verification:** `dotnet build BookTranslator.slnx` green with no new warnings; `dotnet test BookTranslator.slnx`
  green.

- [x] **4. Overview and full suite.** Regenerate the rules overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  In `.doc/plans-issues.md` mark cause 1 of "Output EPUB cannot be opened in Calibre…" as done by this bug; cause 2
  stays open.
  Rule: `Output.PathLength` in `.doc/rules-overview.md` · Feature: `Meta.feature`.
  **Verification:** `dotnet test BookTranslator.slnx` green, the `Meta` scenarios included; `.doc/rules-overview.md`
  lists `Output.PathLength`.

- [x] **5. Manual check.** Run the app with the OneDrive projects root, rebuild the "Antwort auf Hiob" project on the
  Output tab.
  **Verification:** the old 149-character EPUB and Markdown are gone; the new EPUB's full path is at most 240
  characters; it opens in Calibre (no "Unsupported format"); no path warning in the log.

## Follow-ups from the test review (`test-quality.md` T1–T4, accepted 2026-12-06)

Tests only, no production change. Task 5 stays the user's manual check; it does not depend on 6–9 and can be done
before or after them.

- [x] **6. Old-files scenario guards the fix (T1).** In "A rebuild with the shorter name removes the old long files"
  add `And the output EPUB is named "hu - alpha …"` (the existing phrase; the same 118-character name as in "A long
  title is cut to the room the folder leaves": `hu - ` + 19 × `alpha`).
  Rule: `Output.PathLength` · Feature: `Output.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` green, count not 0; the
  scenario is red with `OutputName.MaxLengthFor(paths.Output)` removed from `OutputBuilder.Write` (non-empty
  `git diff` shown before the run, then restored).

- [x] **7. Exact name and warning length in the too-long-folder scenario (T2, T3).** In "A folder too long for any
  name still gets the files and a warning" replace `the output name has at most 30 characters` with
  `the output EPUB is named "hu - alpha alpha alpha alpha"` (existing phrase), and `a path warning is reported`
  with `a path warning of 246 characters is reported` (new phrase: the step asserts the note contains both
  `"too long"` and the number; 246 = 210 + 1 + 28 + `.md.tmp`). Remove the step definitions of the two phrases that
  are no longer used (`the output name has at most {int} characters`, `a path warning is reported`).
  Rule: `Output.PathLength` · Feature: `Output.feature`.
  **Verification:** `--filter "Description=Output"` green, count not 0; the scenario is red with the expected name
  changed to 3 × `alpha` and with the expected length changed to 245 (each checked once, then restored).

- [x] **8. Independent oracle for the temp path (T4).** Replace
  `the full path of the temporary Markdown file is at most {int} characters` with
  `the full path of the temporary Markdown file is {int} characters` (exact; 240 in the 114-character scenario).
  The step adds the literal `".tmp"`, not `AtomicFile.TempExtension`; drop the then unused `using BookTranslator.Core;`
  if nothing else needs it.
  Rule: `Output.PathLength` · Feature: `Output.feature`.
  **Verification:** `--filter "Description=Output"` green, count not 0; red with the expected value changed to 239.

- [x] **9. Overview and full suite.** Regenerate the rules overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  Rule: `Output.PathLength` in `.doc/rules-overview.md` · Feature: `Meta.feature`.
  **Verification:** `dotnet build BookTranslator.slnx` green with no warnings; `dotnet test BookTranslator.slnx`
  green, `Meta` included; the overview still shows `Output.PathLength` ✅ 6 / 8 (no scenario added or removed).

## Done notes (Phase 3)

- Task 2: the 210-character scenario asserts "at most 30 characters", not exactly 30: the cut is at a whole word, so
  the stem is 28 characters (`hu - ` + 4 × `alpha`). The old-files scenario also passes without the limit call (the
  cleanup removes them anyway); it stays as a regression guard. The other two rebuild scenarios were red without it.
- New step phrases (all new, no existing phrase fits): `an output folder of {int} characters`,
  `the name limit for … is looked up`, `the name limit is {int}`, `the output name is built in that folder …`,
  `the project's output folder is {int} characters long`, `the project has that translated title`, the old-files and
  path-warning assertions. `RunContext.Paths` became settable so a scenario can nest the project folder.
- Task 5 (the user's manual check, 2026-12-06): passed.
- Tasks 6–9: the old-files scenario is now red without `MaxLengthFor` in `OutputBuilder.Write`; the 210-character
  scenario is red with 3 × `alpha` and with 245; the temp-path scenario is red with 239. All restored. New phrases:
  `a path warning of {int} characters is reported`, `the full path of the temporary Markdown file is {int} characters`
  (the two replaced phrases and their steps are gone). Full suite 200 green, build 0 warnings.
