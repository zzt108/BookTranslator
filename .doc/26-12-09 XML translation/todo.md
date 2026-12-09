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

- [x] 1. `OutputFiles` becomes `OutputFiles(IReadOnlyList<string> Files, IReadOnlyList<string> NotDeleted,
  string? PathNote = null)` (spec §2). Callers: `OutputBuilder.Write`, `RunResult`, `MetadataSaved`,
  `SourceTab._output`; steps `OutputSteps.cs`, `RunSteps.cs`, `RunContext.LastOutput` use `Files` (the `.epub` /
  `.md` entry by extension).
  **Verification:** build green, 0 warnings; full suite green, same test count as before.
- [x] 2. `Translation/TranslationSource.cs`: `ITranslationSource`, `IChunkTranslator`, `ChunkJob`,
  `ChunkTranslation`, `ChunkCheck`, `TranslationSources.Load` (`.epub` / `.pdf` → `BookSource`). `SourceChunk`
  becomes `SourceChunk(ChunkId Id, string Text, int Words, bool IsOversized)`. `ChunkedBook.cs` → `BookSource`: its
  translator holds today's `TranslateAsync`, `ParagraphCountCheck` (`SetWarning` logic) and `Tail`, keeping the
  paragraph lists by chunk id; `OutputBuilder.Write` / `HasOutput` behind `WriteOutput` / `HasOutput`;
  `LayoutHash` null; `CheckEdit` = today's `SaveTranslation` paragraph check.
  **Verification:** build green, 0 warnings; full suite green, same count.
- [x] 3. `TranslationRun` (`ExecuteAsync`, `NeedsModel`, `RetranslateAsync`) works on `ITranslationSource`: title
  proposal only when `ProposesTitle`; translation by `source.Translator`; warning from `ChunkTranslation`; estimate
  from `SourceChunk.Words`. Callers moved: `ProjectService` (`AnalyzeAsync`, `ReviewAsync`, `SaveTranslation` via
  `CheckEdit`, `TrialsAsync`, `RebuildOutputAsync`), `ProjectMetadata`. `ChunkedBook.Load` / `OutputBuilder` are no
  longer referenced outside `BookSource`; step definitions that used them go through `TranslationSources.Load`.
  **Verification:** build green, 0 warnings; full suite green, same count; `Translation.PreviousContext`,
  `Translation.ParagraphCountCheck`, `Output.*`, `Run.*` among them.
- [x] 4. `RunFingerprint.SourceLayout` (nullable) and `Create(project, profile, glossary, sourceLayout)`; callers
  `TranslationRun.OpenManifest` (from `source.LayoutHash`), `JobService.Drift` (loads the source), `RunRestore`
  (the manifest's own `SourceLayout`), `DriftSteps.cs`. Rule `Run.SettingsDrift` (Run.feature): new example "a
  book's `run.json` without `SourceLayout` → no drift".
  **Verification:** build green; `dotnet test tests/BookTranslator.Specs --filter "Description=Run"` green; full
  suite green.
- [x] 5. `LlmClient`: the `finish_reason == "length"` case throws `ResponseCutOffException : InvalidDataException`.
  **Verification:** the existing scenario "A response cut off at the length limit is an error" green unchanged
  (the new type is still an `InvalidDataException`); full suite green.
  **Done note:** `InvalidDataException` is sealed, so `ResponseCutOffException` derives from `Exception` (same
  message; nothing in `src` catches `InvalidDataException`); the step's `catch` names the new type.

Done note (1–5): tasks 2 and 3 were done as one step (the new `SourceChunk` breaks `TranslationRun` at once).
`ChunkJob` also carries the `ILlmClient` and the `RetryPolicy` (the source is loaded without them). `ProjectMetadata`
reads the source only when an output folder exists. `TranslationSources.LayoutHashOf` spares reading a book for the
drift check. New step "the run file was written before the source layout was recorded": no existing phrase can make
an old `run.json`.

## Generic string pipeline and RDR2 adapter

- [x] 6. `StringTables/StringUnit.cs` (`StringUnit`, `StringTableDocument`, `InvalidStringTableException`),
  `IStringTableFormat.cs` (with `TokenRules(Regex Token, Func<string, bool> IsStructural)`),
  `StringTableFormats.cs` (`All`, `Detect`), `Rdr2/Rdr2StringTableFormat.cs` (`Name`, `Recognizes`, `Read` with all
  refusals of spec §3 *Reading*, layout = final newline). Fixtures under `tests/BookTranslator.Specs/Fixtures/`: a
  small table with a final newline and one without. New `Features/StringTable.feature`, new
  `Steps/StringTableSteps.cs`. Rules `StringTable.UnknownFormat`, `StringTable.Rdr2Structure`.
  **Verification:** `--filter "Description=StringTable"` green, count = examples of the two rules; full suite green.
  **Done note:** reason for each new step phrase.
- [x] 7. `Rdr2StringTableFormat.Write` (spec §3 *Writing*: declaration by hand, `XmlWriter` settings, full end
  tags, final newline as the layout, `AtomicFile`). Rule `StringTable.Rdr2RoundTrip`.
  **Verification:** StringTable filter green; both fixtures round-trip byte for byte; full suite green.
- [x] 8. `TokenCheck.cs` (`HasLetter`, word count without tokens, `Check` → structural fail / format warning) and the
  RDR2 `TokenRules` + `PromptNotes`. Rules `StringTable.Rdr2Tokens`, `StringTable.StructuralTokens`,
  `StringTable.FormatTokens`.
  **Verification:** StringTable filter green; full suite green.
- [x] 9. `StringBatcher.cs`: distinct texts in first-occurrence order, no-letter texts out, batches by words and the
  40 limit, oversized, `Words` without tokens and prefixes, the layout hash. Rule `StringTable.BatchLimit`; the
  batching examples of `StringTable.TranslateOnce` and `StringTable.CopyWithoutLetters` ("sent once" / "not sent").
  **Verification:** StringTable filter green; full suite green.
- [x] 10. `NumberedLines.cs`: `Format` (throws on a line break), `Parse` (`<think>` removal, exact numbers, trim,
  `NumberedLinesException` reasons). Rule `StringTable.NumberedLines`.
  **Verification:** StringTable filter green; full suite green.
- [x] 11. `StringTablePrompt.cs`: generic system message + adapter notes + glossary, user message under
  `TextHeader`. Rule `StringTable.Request` (the message examples).
  **Verification:** StringTable filter green; full suite green.
- [x] 12. `StringTableSource` translator with the fallback ladder (spec §3 *Fallback ladder*): bad answer vs
  transport error, asking alone, source text + warning; no previous batch, no title.
  `TranslationSources.Load` returns `StringTableSource` for `.xml`. `Steps/Fakes.cs`: a numbered-lines answer helper;
  `RunContext`: a string table project. Rules `StringTable.Fallback`, `StringTable.NoTitle`, the "nothing of the
  first batch" example of `StringTable.Request`.
  **Verification:** StringTable filter green; full suite green.
- [x] 13. Output assembly: `textFor` (translation + edge whitespace, source text when copied / untranslated /
  unreadable), `OutputName.ForStringTable` (whole word, never cut, `PathNote`), `.xml` cleanup. Rules
  `StringTable.SameIdsAndOrder`, `StringTable.EdgeWhitespace`, `StringTable.Untranslated`,
  `StringTable.OutputName`, `StringTable.OutputCleanup`, the output examples of `StringTable.TranslateOnce` and
  `StringTable.CopyWithoutLetters`.
  **Verification:** StringTable filter green; `Output.*` still green; full suite green.
- [x] 14. Drift for string tables (spec §3 *The batch plan is guarded*): the run, the output write and Review refuse
  on a changed `SourceLayout`. Rule `Run.SettingsDrift`: the string table example.
  **Verification:** Run and StringTable filters green; full suite green.
- [x] 15. `StringTableSource.CheckEdit` (drift, parse, token warnings). Rule `StringTable.ReviewSave`.
  **Verification:** StringTable filter green; full suite green.
- [x] 16. Upload: `FileProjectStore` accepts `.xml`, `ReceiveAsync` validates it (refusal as
  `NotSupportedException`, received folder discarded), `CreateFrom` sets `ChunkWords = 300` for `.xml`; the error
  message lists `.xml`. `Steps/ProjectSteps.cs`: an `.xml` upload with given content. Rule `Projects.Storage`
  (Changed: description per spec §5, the three examples).
  **Verification:** `--filter "Description=Projects"` and StringTable filter green; full suite green.

Done note (6–16): `ReviewSave` goes through `TranslationSources.SaveEdit` (Core), so the stored file and warning are
testable; `ProjectService` calls it. `NumberedLines.Parse` also rejects characters XML cannot hold. The output is
written even with no translated batch (the source copy). `Fixtures/.gitattributes` keeps the fixtures byte-exact.
`FakeLlmClient` moved into `RunContext`, so the run steps serve string tables too. New step phrases exist where no
book phrase can state the case: reading / writing a table, tokens, batches, numbered lines, the request, a string
table project and its stored or edited batches, the output table and name, failing responses, a refused rebuild, an
`.xml` upload.

## App

- [x] 17. `ProjectService`: `SourceInfo` gets `Kind`, `FormatName`, `Strings`, `DistinctTexts`, `CopiedUnchanged`
  and the string table values of spec §2 (no `source.md`); `OutputFiles` lists `.xml`; the upload shows the store's
  refusal reason.
  **Verification:** build green, 0 warnings; full suite green.
- [x] 18. UI: `Projects.razor` (`accept`, hint), `SourceTab.razor` (string table: no translated title / authors /
  PDF pages; format name and string statistics), `ReviewTab.razor` ("lines" wording; refused vs warning on Save),
  `OutputTab.razor` (hint names the `.xml`).
  **Verification:** build green, 0 warnings; the app starts and the three tabs render for a book project as before
  (checked in the browser pane).
- [x] 19. `DebugLlmClient`: a numbered-lines request is answered `[n] [fake] text` line by line; a book request as
  before.
  **Verification:** build green; with `"fakeModel": true` a full run of the 26-string German sample (copied into a
  test project) finishes with no warning and writes `hu - GermanMini Translation.xml` with the same ids and order.

Done note (18–19): checked with isolated data (`BOOKTRANSLATOR_DATA`) and the fake model: 26/26 ids in order, no
warning, `hu - GermanMini Translation.xml`; Source, Review and Output of a book project render as before.

## Closing

- [x] 20. Regenerate `.doc/rules-overview.md`; `Meta` scenarios green. Measure `TranslationSources.Load` on the full
  English file (21.8 MB) and record the time in this task's done note; over ~2 s → report, do not optimize here (the
  parked backlog item).
  **Verification:** full suite green; overview lists every `StringTable.*` rule as ✅.
  **Done note:** `TranslationSources.Load` (Release): English 1.5 s cold, 0.6–0.9 s warm, 5,534 batches; German
  1.6 s cold, 5,589 batches. Under 2 s, nothing optimized. Both full files rewritten untranslated are byte-identical
  (write ~0.4 s).
- [ ] 21. Manual check by the user (waits for the user): upload `English Translation.xml` and `German
  Translation.xml` (each as its own project, To = Hungarian, glossary with the setting line); trial of the first 3
  chunks with the real model; review warnings and the Hungarian text; the output name and a byte compare of an
  untranslated rebuild with the source. Add the open item to `.doc/plans-issues.md` "Waiting for a manual check" if it
  cannot be done at once.
  **Verification:** the user's verdict recorded here.
  **Verdict (user, 2026-12-09):** the translation from the German source is much better; the English source is full of
  slang that Qwen cannot handle. Not reported yet: warnings, output name, byte compare in the app. Parked by the user
  (2026-12-09) in `.doc/plans-issues.md` "Waiting for a manual check"; does not block the merge.

- [x] 22. (user request, 2026-12-09, from task 21) `GlossaryTab.razor`: the description says a line may also be a
  plain sentence about the text (setting, style, slang), with the frontier-slang example that worked in the user's
  trial.
  **Verification:** build green, 0 warnings (the app built into a separate folder, the running app held the exe);
  438 tests green. Not looked at in the running app.

## Review follow-ups (`review.md` F*, `test-quality.md` T*)

Not planned: F2 (accepted by the spec, no change recommended), T11 (acceptable as is), the Windows-only path of T8
(Windows tray app). Task 21 stays open and does not block these.

- [x] 23. F1: a layout drift that Restore cannot fix is reported. `RunRestore` (Core, not `JobService`, so a scenario
  can reach it) compares the layout of the restored settings with the manifest's `SourceLayout` and adds an
  `Unrestored` line: "The batches of the string table changed (new app version); reset the run." Callers:
  `JobService.RestoreSettings`, `DriftSteps.cs`. Rule `Run.SettingsDrift` (Run.feature): a layout drift not caused by
  `ChunkWords` → reported; a `ChunkWords` drift → restored, nothing reported.
  **Verification:** `--filter "Description=Run"` green with the new examples; full suite green.
- [x] 24. F5 / T5: Review Save (`TranslationSources.SaveEdit`) and `TranslationRun.RetranslateAsync` refuse a changed
  layout. Rule `Run.SettingsDrift` (Run.feature): one example each; nothing is stored.
  **Verification:** Run filter green; full suite green.
- [x] 25. F4 / T3 / T4: Rule `StringTable.Fallback` (StringTable.feature): a transport error while asking a string
  alone fails the run; "missing line" and "cut-off" merge into one Scenario Outline asserting no warning; "A batch of
  one…" asserts the "source text kept" warning.
  **Verification:** StringTable filter green; full suite green.
- [x] 26. T2: one meaning per step phrase. String table scenarios use the `batch` phrases only (`batch 1 has the
  warning …`, a new Then `batch {int} is stored as`); the `chunk {int} is stored as` binding is removed if no book
  scenario uses it.
  **Verification:** full suite green, no unused or ambiguous binding for these phrases.
- [x] 27. T1: Rule `StringTable.NumberedLines` (StringTable.feature): a response holding a control character is
  refused with `invalid character in 1` (a `\u` escape in the cell if `LinesArg` has none). The rule description
  changes only if the user approves: "…once each and in order, with text the file can hold."
  **Verification:** StringTable filter green; the example fails with the check removed (try once, restore).
- [x] 28. T6, T9, T10: `StringTable.Request` also expects "exactly one line for each input line";
  `StringTable.Rdr2Structure` asserts the empty text of `0x1` and refuses text directly inside `<StringTable>`; the
  path note step becomes a plain phrase without the unused `absent` branch.
  **Verification:** StringTable filter green; full suite green.
- [x] 29. T7, T8: `the output folder holds only the EPUB and Markdown just written` (OutputSteps, Output.feature)
  expects exactly one `.epub` and one `.md` again; the `"<StringTable>"` row of `StringTable.UnknownFormat` does not
  depend on the localized `XmlException` text.
  **Verification:** `--filter "Description=Output"` and StringTable filter green; full suite green.
- [x] 30. F3: `JobService.Drift` returns early without a `run.json`; `RunTab` computes the drift off the UI thread
  (a late result must not overwrite a newer one or touch a disposed component). Add the "read three times at a full
  run start" note to the `NeedsModel` item in `.doc/plans-issues.md`.
  **Verification:** build green, 0 warnings; full suite green; in the app with the fake model the Run tab of a string
  table project still shows drift and Restore.
- [x] 31. F6, F7: `SourceTab.razor` Title tooltip does not mention the EPUB for a string table;
  `StringTableSource.DistinctTexts`, `CopiedUnchanged` and `Words` are computed once (`Lazy`).
  **Verification:** build green, 0 warnings; full suite green.
- [x] 32. Regenerate `.doc/rules-overview.md`.
  **Verification:** full suite green, `Meta` included; every touched rule ✅.

Done note (23-32): new step phrases where none could state the case: `batch {int} is translated again`,
`translating again is refused with`, `the string table entries are`, `the string table is refused` (the parser text is
localized); `chunk {int} is stored as` became `batch {int} is stored as`. The `` escape covers only that
character; the `StringTable.NumberedLines` description is unchanged (the user has not approved new wording).
Task 30, checked in a try-out copy of the app (own mutex name, port and data folder; the user's app kept running):
drift, Restore and Reset work. Found there: the restore note was never visible, because the reload after a restore
cleared `Error`; `RunTab` now keeps it in its own field.

## Review round 2 follow-ups (`review.md` R2-F*)

Not planned: R2-F2, R2-F3 (Nits, accepted as is).

- [x] 33. R2-F1: when the drift read of `RunTab.LoadAsync` fails, `_drift` becomes `[]`, so the tab shows the error
  box and the Start / Schedule card instead of "Checking the settings…" for good.
  **Verification:** build green, 0 warnings; full suite green (App only, no scenario).
  **Done note:** `_drift ??= []` in the `finally` of `LoadAsync`. App built into a separate folder (the running app
  holds `bin`): 0 errors, 0 warnings; 445 tests green. Not looked at in the running app.
- [x] 34. T1 wording (approved by the user, 2026-12-09): `StringTable.NumberedLines` description ends "…once each and
  in order, with text the file can hold." in `StringTable.feature` and `spec.md` §5; overview regenerated.
  **Verification:** full suite green (445), `Meta` included.
