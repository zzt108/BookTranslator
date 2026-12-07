# Todo — Placeholder and catalogue titles in the source metadata

Spec: `spec.md` (this folder). Branch: `bug/placeholder-title` (from `main`). Rules: `Reading.SourceTitle` (new) in
`tests/BookTranslator.Specs/Features/Reading.feature`; `Translation.Title` (changed: description extended, two
scenarios) in `tests/BookTranslator.Specs/Features/Translation.feature`.

- [x] **1. Placeholder titles give the file name.** Create `src/BookTranslator.Core/Books/SourceTitle.cs` with
  `Resolve(string? declared, string path)` (spec §3 steps 1, 2 and 4: trim and collapse whitespace; empty or
  placeholder → file name without extension) and `IsPlaceholder(string title)` (one `Regex`, built once,
  `IgnoreCase | CultureInvariant`, whole-title match: `untitled`, `untitled document`, `untitled-<digits>`,
  `untitled <digits>`, `unknown`, `no title`, `title`, `document`). `BookReader.ReadEpub` and `ReadPdf` call
  `Resolve` instead of their own fallback. Steps: new `Given the source file is named {}` (sets
  `context.Project.SourceFile`), `When the source book is read` (`BookReader.Read` on the project's source),
  `Then the book title is {}`; the PDF step keeps a `.pdf` file name set before it and uses `book.pdf` otherwise.
  Add the `Rule: Reading.SourceTitle` block with the approved description and the spec §5 examples without ` -- `:
  The Hobbit, Untitled, ` untitled `, Untitled-1, Untitled 23, Unknown, `""`, `(null)`, Untitled Love Story,
  Untitled / `Untitled.pdf`.
  Rule: `Reading.SourceTitle` (examples 1–9, 13) · Feature: `Reading.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Reading"` green, count not 0; the
  Untitled and Unknown rows are red with the `IsPlaceholder` call removed from `Resolve` (checked once, then
  restored).

- [x] **2. Catalogue strings keep their first part.** In `SourceTitle.Resolve` add step 3 of spec §3: split on
  ` -- `, keep the first part that is not empty after trimming; step 4 still covers an empty result. Add the
  examples: `"Antwort auf Hiob -- Carl Gustav Jung -- 1967"` → `"Antwort auf Hiob"`; Untitled /
  `"The Holotropic Mind -- Stanislaw Grof -- 2011.pdf"` → `"The Holotropic Mind"`; `"Dune--Messiah"` unchanged.
  Rule: `Reading.SourceTitle` (examples 10–12) · Feature: `Reading.feature`.
  **Verification:** `--filter "Description=Reading"` green, count not 0; the Hiob and Holotropic rows are red without
  the cut (checked once, then restored).

- [x] **3. No title request for a placeholder title.** In `TranslationRun.ExecuteAsync`, before
  `ProposeTitleAsync`: when `SourceTitle.IsPlaceholder(book.Book.Title)`, no request; `titleNote` is the spec §3
  text with the book title in it. Extend the `Translation.Title` description with the approved sentence. New
  scenarios: a source PDF titled "Untitled" named "Grof.pdf" → the title request asks for "Grof" in "Hungarian";
  a source PDF titled "Untitled" named "Untitled.pdf" → the model was asked 1 time (the chunk only), the saved
  translated title is (null), the title note contains "no usable title". Existing phrases only, plus the new
  `the source file is named {}` from task 1.
  Rule: `Translation.Title` · Feature: `Translation.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Translation"` green, count not 0;
  the `Untitled.pdf` scenario is red without the check (checked once, then restored); all earlier `Translation.Title`
  scenarios pass unchanged.

- [x] **4. Title note on the "Last job" card.** In `src/BookTranslator.App/Components/Shared/JobPanel.razor` show
  `result.TitleNote`, when not null, as one line with class `warning` under the counters. `JobService` keeps logging
  it.
  Rule: none (UI text, not covered by scenarios; spec §5 manual check).
  **Verification:** `dotnet build BookTranslator.slnx` green with no new warnings; `dotnet test BookTranslator.slnx`
  green.

- [x] **5. Overview, backlog and full suite.** Regenerate the rules overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  In `.doc/plans-issues.md`, the entry "Junk title and `Unknown Author` copied from the source metadata": the title
  part is done by this bug, the author part stays open.
  Rule: `Reading.SourceTitle`, `Translation.Title` in `.doc/rules-overview.md` · Feature: `Meta.feature`.
  **Verification:** `dotnet test BookTranslator.slnx` green, `Meta` included; `.doc/rules-overview.md` lists
  `Reading.SourceTitle` with 13 examples.

### Follow-ups from `review.md` (Phase 4, accepted 2026-12-07)

The manual check moved to the end (task 9): task 6 changes `Resolve`, so the check runs on the final code.
F4 (the PDF step overriding a non-`.pdf` name) stays optional and is not planned.

- [x] **6. A placeholder left by the catalogue cut gives the file name (F1).** In `SourceTitle.Resolve`, after the
  ` -- ` cut: when the result `IsPlaceholder`, use the file name without extension, with the same cut applied
  (step 4 still covers an empty result). Update `spec.md` §3 (the order of `Resolve`: a re-check after the cut; the
  sentence "Only a file name that is itself a placeholder … can produce such a title" stays true with the fix) and
  §6 (activity diagram). Add the example row to the PDF outline: `"Untitled -- Stanislaw Grof"` / `"Grof.pdf"` →
  `"Grof"`; add it to the spec §5 table.
  Rule: `Reading.SourceTitle` · Feature: `Reading.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Reading"` green, count not 0; the
  new row is red without the re-check (checked once, then restored).

- [x] **7. The rest of the placeholder list and of `Resolve` has examples (F2).** Add rows (no code change expected):
  EPUB `"Untitled Document"`, `"No title"`, `"Title"`, `"Document"` / `"book.epub"` → `"book"`;
  EPUB `"The   Hobbit"` (inner spaces) / `"book.epub"` → `"The Hobbit"`;
  PDF `(null)` / `" -- .pdf"` → `" -- "` (spec §3 step 4: nothing left after the cut gives the bare file name).
  Add them to the spec §5 table. If Windows refuses the ` -- .pdf` file name in the temp folder, report it in the
  done note and leave that row out instead of improvising another name.
  Rule: `Reading.SourceTitle` · Feature: `Reading.feature`.
  **Verification:** `--filter "Description=Reading"` green, count not 0; each placeholder row is red with its word
  removed from the regex, the whitespace row is red without the collapse (each checked once, then restored).

- [x] **8. The EPUB outline reads a file name of its own (F3), overview and full suite.** Add the EPUB row
  `"Unknown"` / `"Hiob.epub"` → `"Hiob"`. Regenerate the rules overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  Rule: `Reading.SourceTitle` · Feature: `Reading.feature`, `Meta.feature`.
  **Verification:** the row is red if `the source file is named` is skipped for EPUB (checked once by temporarily
  writing the EPUB to `book.epub`, then restored); `dotnet test BookTranslator.slnx` green, `Meta` included;
  `.doc/rules-overview.md` lists `Reading.SourceTitle` with 21 examples.

- [x] **9. Manual check (the user).** Open the "Holotropic Mind" project: the Source tab's info line shows
  `The Holotropic Mind`. Clear the translated title, Save, run a trial: the proposed title is a translation of
  "The Holotropic Mind". With a copy of a PDF named `Untitled.pdf` (metadata title `Untitled`), a trial leaves the
  translated title empty and the "Last job" card shows the note.
  **Verification:** as described; then type or keep the Holotropic title and "Rebuild from the chunks": the
  `hu - Névtelen (Untitled)` files are gone.

### Follow-ups from `test-quality.md` (Phase 5, accepted 2026-12-07: all of them)

- [x] **10. The re-check cuts the file name too (T1).** Add the PDF row `"Untitled -- Stanislaw Grof"` /
  `"The Holotropic Mind -- Stanislaw Grof.pdf"` → `"The Holotropic Mind"`; add it to the spec §5 table. No code change
  expected.
  Rule: `Reading.SourceTitle` · Feature: `Reading.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Reading"` green, count not 0; the
  new row is red with `first = FirstPart(fileName)` replaced by `first = fileName` (checked once, then restored).

- [x] **11. The title note names the book title (T2).** In `A book without a usable title gets no title request` add
  `And the title note contains "Untitled"` (existing phrase; the plain word avoids escaping quotes in the cell, and
  "Untitled" appears in the note only as the quoted book title).
  Rule: `Translation.Title` · Feature: `Translation.feature`.
  **Verification:** `--filter "Description=Translation"` green, count not 0; the scenario is red with the book title
  left out of the note text in `TranslationRun` (checked once, then restored).

- [x] **12. The PDF step refuses a non-`.pdf` name set by the scenario (T3, review F4).** In
  `SourceBookSteps.GivenSourcePdf`: the default `book.epub` still becomes `book.pdf`; any other name not ending in
  `.pdf` throws `InvalidOperationException` with a message naming the file. Keep the default as a test-side constant
  rather than a repeated literal if `RunContext` already exposes one.
  Rule: none (step hygiene) · Feature: —.
  **Verification:** `dotnet test tests/BookTranslator.Specs` green; a temporary scenario `Given the source file is
  named "Grof.epub"` + `a source PDF titled …` fails with that message (checked once, then removed).

- [x] **13. The file-name step refuses `(null)` (T4).** `GivenSourceFileName`: `name.Value ?? throw new
  ArgumentException(...)` with a clear message, instead of `name.Value!`.
  Rule: none (step hygiene) · Feature: —.
  **Verification:** `dotnet test tests/BookTranslator.Specs` green; a temporary `Given the source file is named
  (null)` fails in that step with the message (checked once, then removed).

- [x] **14. Aligned example tables (T5).** Realign both `Examples:` tables of `Rule: Reading.SourceTitle`
  (whitespace only).
  Rule: `Reading.SourceTitle` · Feature: `Reading.feature`.
  **Verification:** `git diff -w` of the table shows only task 10's row; `--filter "Description=Reading"` green.

- [x] **15. Rule wording, overview and full suite (§5 proposal).** The user approved "all of them" on 2026-12-07,
  which includes the wording change: append to the `Reading.SourceTitle` description, after "keeps only its first
  part", the words *"; a placeholder left after the cut also gives the file name"* (in `Reading.feature` and the
  spec §5 description). Regenerate the rules overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  Rule: `Reading.SourceTitle`, `Translation.Title` · Feature: `Reading.feature`, `Meta.feature`.
  **Verification:** `dotnet test BookTranslator.slnx` green, `Meta` included; `.doc/rules-overview.md` lists
  `Reading.SourceTitle` with 22 examples and the new wording, `Translation.Title` with 16 scenarios.

## Done notes (Phase 3)

- **1.** 22 `Reading` tests green; without the `IsPlaceholder` call 5 rows were red. The regex is a
  `[GeneratedRegex]`, so `SourceTitle` is `partial`.
- **2.** 25 green; without the cut the Hiob and Holotropic rows were red.
- **3.** 46 `Translation` tests green; with the check disabled the `Untitled.pdf` scenario was red.
- **4.** `dotnet build BookTranslator.slnx` could not copy the DLLs: a running BookTranslator (PID 143080) locked
  them. The App was built into a temporary folder instead: 0 warnings, 0 errors.
- **5.** `dotnet test BookTranslator.slnx`: 233/233 green; the overview lists `Reading.SourceTitle` with 13 examples.
- **6.** 26 `Reading` tests green; before the re-check the new row was red (`Untitled`). The cut moved into a private `FirstPart`.
- **7.** 32 `Reading` tests green; each of the four words and the collapse removed gave 1 red row. Windows accepted ` -- .pdf`.
- **8.** With the EPUB step forced to `book.epub` the Hiob row was red. `dotnet test BookTranslator.slnx`: 241/241 green;
  21 examples in the overview. The solution build could not copy the DLLs (a running BookTranslator locked them); the
  App was built into a temporary folder instead.
- **9.** Manual check passed (reported by the user).
- **10.** 34 `Reading` tests green; with `first = fileName` the new row was red.
- **11.** 46 `Translation` tests green; without the book title in the note the scenario was red.
- **12.** The temporary `Grof.epub` scenario failed with the new message. `RunContext.DefaultSourceFile` added. The only
  red test in the suite was `TheCommittedOverviewIsCurrent`, stale since task 10 until task 15.
- **13.** The temporary `(null)` scenario failed in the file-name step with the message; same overview note as 12.
- **14.** Both tables aligned (whitespace only).
- **15.** `dotnet test BookTranslator.slnx`: 242/242 green; the overview lists `Reading.SourceTitle` with 22 examples and
  the new wording, `Translation.Title` with 16 scenarios.
