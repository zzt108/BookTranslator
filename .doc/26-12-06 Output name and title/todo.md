# Todo — Output file name with the language and the translated title

Spec: `spec.md` (this folder). Branch: `feature/output-name`. Rules: `Output.FileName`, `Output.Metadata`,
`Output.Cleanup` in `tests/BookTranslator.Specs/Features/Output.feature`; `Translation.Title`,
`Translation.TitleLanguage` in `tests/BookTranslator.Specs/Features/Translation.feature`.

- [ ] **1. `OutputName.Stem`.** Create `src/BookTranslator.Core/Books/OutputName.cs`: trim, "none" for a blank
  translated title, no brackets when equal to the original (ignoring case), invalid file-name characters removed,
  whitespace runs collapsed, trailing dots/spaces trimmed, 150-character limit (brackets dropped first, then cut on
  a whitespace boundary), blank original → caller's fallback. Add the `Rule: Output.FileName` block with its
  description and the 6 examples as a Scenario Outline.
  Rule: `Output.FileName` · Feature: `Output.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` green, count not 0; the
  6 examples pass.

- [ ] **2. Source authors.** `Book` gets `Authors` (`IReadOnlyList<string>`, empty when unknown); `BookReader`
  reads every `dc:creator` of the EPUB OPF (trimmed, blanks skipped, document order) and the PDF's
  `Information.Author` (one author, not split). Update every `new Book(...)` caller.
  Rule: `Output.Metadata` (author examples 3–5; the assertions go through task 4's output) · Feature:
  `Output.feature`.
  **Verification:** `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` green; a step-level
  check reading a generated EPUB with two creators and a PDF with an author returns them (used by task 4's
  scenarios).

- [ ] **3. `TranslatedTitle` and `WithLanguages`.** `TranslationProject` gets `TranslatedTitle` (`string?`) and
  `WithLanguages(from, to)` (clears the title when From or To changes, ignoring case and edge whitespace).
  `RunRestore.From` sets the languages through `WithLanguages`. `TranslatedTitle` stays out of `RunFingerprint`.
  Add the `Rule: Translation.TitleLanguage` block with its 3 examples.
  Rule: `Translation.TitleLanguage` · Feature: `Translation.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Translation"` green, count not 0;
  existing `RunRestore` scenarios still green.

- [ ] **4. Output name, title and authors.** `OutputBuilder.Write` names both files with `OutputName.Stem`
  (code from `LanguageCodes.For(project.To)`, translated title, `Book.Title`, fallback the source file stem); title =
  `TranslatedTitle` when set, else `Book.Title`, used for `dc:title`, the `nav` and the Markdown heading;
  `EpubWriter.Write` gets `authors` and writes one escaped `dc:creator` each. Remove `ProjectPaths.OutputFile`.
  Add the `Rule: Output.Metadata` block with its 5 examples; adjust existing `Output.*` scenarios that assert the old
  file name.
  Rule: `Output.Metadata` (and existing `Output.Epub`, `Output.LanguageCode`) · Feature: `Output.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` green, count not 0;
  `dotnet build BookTranslator.slnx` with no new warnings.

- [ ] **5. Cleanup of old output files.** After writing, `OutputBuilder` deletes every other `*.epub` and `*.md` in
  the output folder; a file that cannot be deleted is skipped and listed in the new `OutputFiles.NotDeleted`; other
  file types are untouched. Add the `Rule: Output.Cleanup` block with its 3 examples (the "open in another program"
  example holds the file open with `FileShare.None` in the step).
  Rule: `Output.Cleanup` · Feature: `Output.feature`.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Output"` green, count not 0.

- [ ] **6. Title translation in the run.** In `TranslationRun.ExecuteAsync` (full run and trial, not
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

- [ ] **7. Warnings in the App log.** `JobService` logs `RunResult.TitleNote` and `OutputFiles.NotDeleted` of a
  finished run as warnings; `ProjectService.RebuildOutputAsync` logs `NotDeleted` (needs a logger in its
  constructor).
  **Verification:** `dotnet build BookTranslator.slnx` green with no new warnings; `dotnet test BookTranslator.slnx`
  green.

- [ ] **8. Source tab field.** `SourceTab.razor`: "Translated title" input next to "Title" with the hint from the
  spec, saved with the other settings; changing "From" or "To" applies `WithLanguages` at once so the field empties
  before saving.
  **Verification:** `dotnet build BookTranslator.slnx` green; by hand in the running app: the field saves, reloads,
  and empties when the target language is changed.

- [ ] **9. Rules overview and full suite.** Regenerate the overview
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`);
  `.doc/plans-issues.md`: mark "Translated title next to the original one" as done by this feature.
  **Verification:** `dotnet test BookTranslator.slnx` green including the `Meta` scenarios; the overview lists the
  five new rules as covered.

- [ ] **10. Manual check (with the user).** In the running app: a short book end to end with the fake model
  (`"fakeModel": true`), then a trial with Qwen (title proposed); edit the title and rebuild (old files gone); add the
  EPUB to Calibre (title, author, language shown, sits next to the original under the same author) and open it in
  FBReader.
  **Verification:** the user confirms each point; findings go to `review.md` in Phase 4.
