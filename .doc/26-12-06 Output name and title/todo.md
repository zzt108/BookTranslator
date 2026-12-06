# Todo — Output file name with the language and the translated title

Spec: `spec.md` (this folder). Branch: `feature/output-name`. Rules: `Output.FileName`, `Output.Metadata`,
`Output.Cleanup` in `tests/BookTranslator.Specs/Features/Output.feature`; `Translation.Title`,
`Translation.TitleLanguage` in `tests/BookTranslator.Specs/Features/Translation.feature`.

- [x] **1. `OutputName.Stem`.** Create `src/BookTranslator.Core/Books/OutputName.cs`: trim, "none" for a blank
  translated title, no brackets when equal to the original (ignoring case), invalid file-name characters removed,
  whitespace runs collapsed, trailing dots/spaces trimmed, 150-character limit (brackets dropped first, then cut on
  a whitespace boundary), blank original → caller's fallback. Add the `Rule: Output.FileName` block with its
  description and the 6 examples as a Scenario Outline.
  Rule: `Output.FileName` · Feature: `Output.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` green, count not 0; the
  6 examples pass.
  **Done:** `Stem` has a fourth optional parameter `fallbackTitle` (the caller's fallback for a blank original). Spec §3 says an equal translated title gives `<code> - <original>`, but the approved example `"  dune "` / `"Dune"` gives `hu - dune`: followed the example (the translated title stays the main part, only the brackets go). Two extra scenarios (140 characters; 40 words cut at a whole word). New step phrases: the output-name steps, there was no vocabulary for names.

- [x] **2. Source authors.** `Book` gets `Authors` (`IReadOnlyList<string>`, empty when unknown); `BookReader`
  reads every `dc:creator` of the EPUB OPF (trimmed, blanks skipped, document order) and the PDF's
  `Information.Author` (one author, not split). Update every `new Book(...)` caller.
  Rule: `Output.Metadata` (author examples 3–5; the assertions go through task 4's output) · Feature:
  `Output.feature`.
  **Verification:** `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` green; a step-level
  check reading a generated EPUB with two creators and a PDF with an author returns them (used by task 4's
  scenarios).
  **Done:** `Book(Title, Chapters, Authors)`, no default value. Checked with four throwaway scenarios (two EPUB creators
  in order, none, a PDF author, a PDF without one), then deleted: the rule `Output.Metadata` asserts through the output
  in task 4. `SourceBookSteps` writes the test source books (EPUB and PDF with title and authors) for those scenarios.

- [x] **3. `TranslatedTitle` and `WithLanguages`.** `TranslationProject` gets `TranslatedTitle` (`string?`) and
  `WithLanguages(from, to)` (clears the title when From or To changes, ignoring case and edge whitespace).
  `RunRestore.From` sets the languages through `WithLanguages`. `TranslatedTitle` stays out of `RunFingerprint`.
  Add the `Rule: Translation.TitleLanguage` block with its 3 examples.
  Rule: `Translation.TitleLanguage` · Feature: `Translation.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Translation"` green, count not 0;
  existing `RunRestore` scenarios still green.
  **Done:** `WithLanguages` returns the project unchanged when both languages are the same ignoring case and edge
  whitespace (so `" english "` does not rewrite `From`). Checked that the restore scenario is red when `RunRestore`
  goes back to `project with { From, To }`. New steps in `TitleSteps` (no title vocabulary existed). Because a new rule
  makes the generated overview stale, the overview is regenerated after every task that adds a rule, not only in
  task 9.

- [x] **4. Output name, title and authors.** `OutputBuilder.Write` names both files with `OutputName.Stem`
  (code from `LanguageCodes.For(project.To)`, translated title, `Book.Title`, fallback the source file stem); title =
  `TranslatedTitle` when set, else `Book.Title`, used for `dc:title`, the `nav` and the Markdown heading;
  `EpubWriter.Write` gets `authors` and writes one escaped `dc:creator` each. Remove `ProjectPaths.OutputFile`.
  Add the `Rule: Output.Metadata` block with its 5 examples; adjust existing `Output.*` scenarios that assert the old
  file name.
  Rule: `Output.Metadata` (and existing `Output.Epub`, `Output.LanguageCode`) · Feature: `Output.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` green, count not 0;
  `dotnet build BookTranslator.slnx` with no new warnings.
  **Done:** `ProjectPaths.OutputFile` is not removed but changed to `OutputFile(stem, extension)`: the folder layout
  stays in `ProjectPaths`, the name comes from `OutputName` (spec §2 says "replaced by a name from `OutputName`").
  No existing scenario asserted the old file name. The five `Output.Metadata` examples are scenarios, not an outline:
  each needs a different source book. New steps: "the output is rebuilt" and the EPUB/Markdown checks.

- [x] **5. Cleanup of old output files.** After writing, `OutputBuilder` deletes every other `*.epub` and `*.md` in
  the output folder; a file that cannot be deleted is skipped and listed in the new `OutputFiles.NotDeleted`; other
  file types are untouched. Add the `Rule: Output.Cleanup` block with its 3 examples (the "open in another program"
  example holds the file open with `FileShare.None` in the step).
  Rule: `Output.Cleanup` · Feature: `Output.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` green, count not 0.
  **Done:** `OutputFiles(Epub, Markdown, NotDeleted)`; extensions compared ignoring case, paths compared ignoring case
  (a title that only changes case must not delete the file just written). The open file is held with `FileShare.None`
  and closed in an `[AfterScenario]` hook, before the temporary folder is deleted.

- [x] **6. Title translation in the run.** In `TranslationRun.ExecuteAsync` (full run and trial, not
  `RetranslateAsync`): right before the first chunk actually translated, if `TranslatedTitle` is blank, translate
  `Book.Title` with the same strategy, glossary and languages, through `RetryPolicy`; strip surrounding quotes
  (`"…"`, `„…"`, `«…»`); accept one single-line paragraph of at most max(3 × original length, 30) characters; save
  `project.json` at once and use the title for a full run's output. A dropped answer or a failed request sets the new
  `RunResult.TitleNote` and the run goes on. `NeedsModel` unchanged. Add the `Rule: Translation.Title` block with its
  6 examples, using the existing `FakeLlmClient` (a new step phrase for "the model answers the title with ..." needs a
  reason in the done note).
  Rule: `Translation.Title` · Feature: `Translation.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Translation"` green, count not 0;
  existing `Run` scenarios still green (`--filter "Description=Run"`).
  **Done:** the answer check is its own class, `Core/Translation/TitleAnswer.cs` (not in the spec's file list; keeps
  `TranslationRun` readable and pure). `RunContext`'s default project now has `TranslatedTitle = "Könyv"`, otherwise
  every existing `Run` scenario would count the extra title request; the title scenarios start with the new step "the
  project has no translated title". No new phrase for the model's answer: the title is the first request, so "the
  first model response is ..." is reused. A title saved earlier by the same job (engine restart) is read back from
  `project.json` (`WithSavedTitle`) instead of asking again. Extra scenarios beyond the six examples: the 30/31/40
  character boundary, quotes around the answer, a failed request. New steps: saved title, output file name, title note,
  "the first N model requests fail with".

- [x] **7. Warnings in the App log.** `JobService` logs `RunResult.TitleNote` and `OutputFiles.NotDeleted` of a
  finished run as warnings; `ProjectService.RebuildOutputAsync` logs `NotDeleted` (needs a logger in its
  constructor).
  **Verification:** `dotnet build BookTranslator.slnx` green with no new warnings; `dotnet test BookTranslator.slnx`
  green.

- [x] **8. Source tab field.** `SourceTab.razor`: "Translated title" input next to "Title" with the hint from the
  spec, saved with the other settings; changing "From" or "To" applies `WithLanguages` at once so the field empties
  before saving.
  **Verification:** `dotnet build BookTranslator.slnx` green; by hand in the running app: the field saves, reloads,
  and empties when the target language is changed.
  **Done:** checked by hand in an isolated instance (`BOOKTRANSLATOR_DATA` and a projects root in the scratchpad,
  `fakeModel`, port 5199; the user's own data was not touched): a trial saved `translatedTitle` in `project.json`
  and the field showed it; changing "To" emptied the field at once; a typed title was saved; the full run wrote
  `de - Der Hobbit (The Hobbit).epub/.md` with `dc:title`, `dc:creator` and `dc:language`; after editing the title and
  "Rebuild" the old files were gone, `:` and `?` were dropped from the file name only, and the download links (spaces,
  brackets, accents) returned 200. Beyond the spec: the tab follows a title proposed by a job while it is open (only
  when the field was not edited), so a later Save cannot overwrite it with a stale blank.

- [x] **9. Rules overview and full suite.** Regenerate the overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`);
  `.doc/plans-issues.md`: mark "Translated title next to the original one" as done by this feature.
  **Verification:** `dotnet test BookTranslator.slnx` green including the `Meta` scenarios; the overview lists the
  five new rules as covered.
  **Done:** the overview was regenerated after each task that added a rule (the `Meta` scenario fails otherwise), and
  once more at the end.

- [ ] **10. Manual check (with the user).** In the running app: a short book end to end with the fake model
  (`"fakeModel": true`), then a trial with Qwen (title proposed); edit the title and rebuild (old files gone); add the
  EPUB to Calibre (title, author, language shown, sits next to the original under the same author) and open it in
  FBReader.
  **Verification:** the user confirms each point; findings go to `review.md` in Phase 4.
