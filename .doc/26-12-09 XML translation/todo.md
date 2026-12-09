# Todo: XML string table translation

Spec: `spec.md` (spec review H1, M1–M6, L1–L5, N1–N4 applied; rule wording approved 2026-12-09). Branch:
`feature/xml-translation`, from `main` after PR #10 (version display) was merged.
Test commands: `dotnet build BookTranslator.slnx` · `dotnet test BookTranslator.slnx` ·
feature only: `dotnet test tests/BookTranslator.Specs --filter "Description=StringTable"` (check that the count is
not 0). Overview: `$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.

The draft PR's marker `.version/pr-<N>` is created in Phase 2 right after the PR is opened and goes in with the
first Phase 3 commit.

Order: first the seam as a pure refactor (the book suite stays green and unchanged), then the generic string
pipeline bottom-up with its rules, then the RDR2 adapter pieces they need, then the run, upload and UI.

## Refactor behind the seam (no behaviour change)

- [ ] 1. `OutputFiles` becomes `OutputFiles(IReadOnlyList<string> Files, IReadOnlyList<string> NotDeleted,
  string? PathNote = null)` (spec §2). Callers: `OutputBuilder.Write`, `RunResult`, `MetadataSaved`,
  `SourceTab._output`; steps `OutputSteps.cs`, `RunSteps.cs`, `RunContext.LastOutput` use `Files` (the `.epub` /
  `.md` entry by extension).
  **Verification:** build green, 0 warnings; full suite green, same test count as before.
- [ ] 2. `Translation/TranslationSource.cs`: `ITranslationSource`, `IChunkTranslator`, `ChunkJob`,
  `ChunkTranslation`, `ChunkCheck`, `TranslationSources.Load` (`.epub` / `.pdf` → `BookSource`). `SourceChunk`
  becomes `SourceChunk(ChunkId Id, string Text, int Words, bool IsOversized)`. `ChunkedBook.cs` → `BookSource`: its
  translator holds today's `TranslateAsync`, `ParagraphCountCheck` (`SetWarning` logic) and `Tail`, keeping the
  paragraph lists by chunk id; `OutputBuilder.Write` / `HasOutput` behind `WriteOutput` / `HasOutput`;
  `LayoutHash` null; `CheckEdit` = today's `SaveTranslation` paragraph check.
  **Verification:** build green, 0 warnings; full suite green, same count.
- [ ] 3. `TranslationRun` (`ExecuteAsync`, `NeedsModel`, `RetranslateAsync`) works on `ITranslationSource`: title
  proposal only when `ProposesTitle`; translation by `source.Translator`; warning from `ChunkTranslation`; estimate
  from `SourceChunk.Words`. Callers moved: `ProjectService` (`AnalyzeAsync`, `ReviewAsync`, `SaveTranslation` via
  `CheckEdit`, `TrialsAsync`, `RebuildOutputAsync`), `ProjectMetadata`. `ChunkedBook.Load` / `OutputBuilder` are no
  longer referenced outside `BookSource`; step definitions that used them go through `TranslationSources.Load`.
  **Verification:** build green, 0 warnings; full suite green, same count; `Translation.PreviousContext`,
  `Translation.ParagraphCountCheck`, `Output.*`, `Run.*` among them.
- [ ] 4. `RunFingerprint.SourceLayout` (nullable) and `Create(project, profile, glossary, sourceLayout)`; callers
  `TranslationRun.OpenManifest` (from `source.LayoutHash`), `JobService.Drift` (loads the source), `RunRestore`
  (the manifest's own `SourceLayout`), `DriftSteps.cs`. Rule `Run.SettingsDrift` (Run.feature): new example "a
  book's `run.json` without `SourceLayout` → no drift".
  **Verification:** build green; `dotnet test tests/BookTranslator.Specs --filter "Description=Run"` green; full
  suite green.
- [ ] 5. `LlmClient`: the `finish_reason == "length"` case throws `ResponseCutOffException : InvalidDataException`.
  **Verification:** the existing scenario "A response cut off at the length limit is an error" green unchanged
  (the new type is still an `InvalidDataException`); full suite green.

## Generic string pipeline and RDR2 adapter

- [ ] 6. `StringTables/StringUnit.cs` (`StringUnit`, `StringTableDocument`, `InvalidStringTableException`),
  `IStringTableFormat.cs` (with `TokenRules(Regex Token, Func<string, bool> IsStructural)`),
  `StringTableFormats.cs` (`All`, `Detect`), `Rdr2/Rdr2StringTableFormat.cs` (`Name`, `Recognizes`, `Read` with all
  refusals of spec §3 *Reading*, layout = final newline). Fixtures under `tests/BookTranslator.Specs/Fixtures/`: a
  small table with a final newline and one without. New `Features/StringTable.feature`, new
  `Steps/StringTableSteps.cs`. Rules `StringTable.UnknownFormat`, `StringTable.Rdr2Structure`.
  **Verification:** `--filter "Description=StringTable"` green, count = examples of the two rules; full suite green.
  **Done note:** reason for each new step phrase.
- [ ] 7. `Rdr2StringTableFormat.Write` (spec §3 *Writing*: declaration by hand, `XmlWriter` settings, full end
  tags, final newline as the layout, `AtomicFile`). Rule `StringTable.Rdr2RoundTrip`.
  **Verification:** StringTable filter green; both fixtures round-trip byte for byte; full suite green.
- [ ] 8. `TokenCheck.cs` (`HasLetter`, word count without tokens, `Check` → structural fail / format warning) and the
  RDR2 `TokenRules` + `PromptNotes`. Rules `StringTable.Rdr2Tokens`, `StringTable.StructuralTokens`,
  `StringTable.FormatTokens`.
  **Verification:** StringTable filter green; full suite green.
- [ ] 9. `StringBatcher.cs`: distinct texts in first-occurrence order, no-letter texts out, batches by words and the
  40 limit, oversized, `Words` without tokens and prefixes, the layout hash. Rule `StringTable.BatchLimit`; the
  batching examples of `StringTable.TranslateOnce` and `StringTable.CopyWithoutLetters` ("sent once" / "not sent").
  **Verification:** StringTable filter green; full suite green.
- [ ] 10. `NumberedLines.cs`: `Format` (throws on a line break), `Parse` (`<think>` removal, exact numbers, trim,
  `NumberedLinesException` reasons). Rule `StringTable.NumberedLines`.
  **Verification:** StringTable filter green; full suite green.
- [ ] 11. `StringTablePrompt.cs`: generic system message + adapter notes + glossary, user message under
  `TextHeader`. Rule `StringTable.Request` (the message examples).
  **Verification:** StringTable filter green; full suite green.
- [ ] 12. `StringTableSource` translator with the fallback ladder (spec §3 *Fallback ladder*): bad answer vs
  transport error, asking alone, source text + warning; no previous batch, no title.
  `TranslationSources.Load` returns `StringTableSource` for `.xml`. `Steps/Fakes.cs`: a numbered-lines answer helper;
  `RunContext`: a string table project. Rules `StringTable.Fallback`, `StringTable.NoTitle`, the "nothing of the
  first batch" example of `StringTable.Request`.
  **Verification:** StringTable filter green; full suite green.
- [ ] 13. Output assembly: `textFor` (translation + edge whitespace, source text when copied / untranslated /
  unreadable), `OutputName.ForStringTable` (whole word, never cut, `PathNote`), `.xml` cleanup. Rules
  `StringTable.SameIdsAndOrder`, `StringTable.EdgeWhitespace`, `StringTable.Untranslated`,
  `StringTable.OutputName`, `StringTable.OutputCleanup`, the output examples of `StringTable.TranslateOnce` and
  `StringTable.CopyWithoutLetters`.
  **Verification:** StringTable filter green; `Output.*` still green; full suite green.
- [ ] 14. Drift for string tables (spec §3 *The batch plan is guarded*): the run, the output write and Review refuse
  on a changed `SourceLayout`. Rule `Run.SettingsDrift`: the string table example.
  **Verification:** Run and StringTable filters green; full suite green.
- [ ] 15. `StringTableSource.CheckEdit` (drift, parse, token warnings). Rule `StringTable.ReviewSave`.
  **Verification:** StringTable filter green; full suite green.
- [ ] 16. Upload: `FileProjectStore` accepts `.xml`, `ReceiveAsync` validates it (refusal as
  `NotSupportedException`, received folder discarded), `CreateFrom` sets `ChunkWords = 300` for `.xml`; the error
  message lists `.xml`. `Steps/ProjectSteps.cs`: an `.xml` upload with given content. Rule `Projects.Storage`
  (Changed: description per spec §5, the three examples).
  **Verification:** `--filter "Description=Projects"` and StringTable filter green; full suite green.

## App

- [ ] 17. `ProjectService`: `SourceInfo` gets `Kind`, `FormatName`, `Strings`, `DistinctTexts`, `CopiedUnchanged`
  and the string table values of spec §2 (no `source.md`); `OutputFiles` lists `.xml`; the upload shows the store's
  refusal reason.
  **Verification:** build green, 0 warnings; full suite green.
- [ ] 18. UI: `Projects.razor` (`accept`, hint), `SourceTab.razor` (string table: no translated title / authors /
  PDF pages; format name and string statistics), `ReviewTab.razor` ("lines" wording; refused vs warning on Save),
  `OutputTab.razor` (hint names the `.xml`).
  **Verification:** build green, 0 warnings; the app starts and the three tabs render for a book project as before
  (checked in the browser pane).
- [ ] 19. `DebugLlmClient`: a numbered-lines request is answered `[n] [fake] text` line by line; a book request as
  before.
  **Verification:** build green; with `"fakeModel": true` a full run of the 26-string German sample (copied into a
  test project) finishes with no warning and writes `hu - GermanMini Translation.xml` with the same ids and order.

## Closing

- [ ] 20. Regenerate `.doc/rules-overview.md`; `Meta` scenarios green. Measure `TranslationSources.Load` on the full
  English file (21.8 MB) and record the time in this task's done note; over ~2 s → report, do not optimize here (the
  parked backlog item).
  **Verification:** full suite green; overview lists every `StringTable.*` rule as ✅.
- [ ] 21. Manual check by the user (waits for the user): upload `English Translation.xml` and `German
  Translation.xml` (each as its own project, To = Hungarian, glossary with the setting line); trial of the first 3
  chunks with the real model; review warnings and the Hungarian text; the output name and a byte compare of an
  untranslated rebuild with the source. Add the open item to `.doc/plans-issues.md` "Waiting for a manual check" if it
  cannot be done at once.
  **Verification:** the user's verdict recorded here.
