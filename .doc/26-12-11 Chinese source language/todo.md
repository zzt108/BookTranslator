# Todo — Chinese as a source language

Spec: `spec.md`. Branch: `feature/chinese-source-language`, stacked on `feature/supporting-sources` (PR #21).
Baseline before the first task: 698 tests green.

Assumptions taken over from the spec: the Chinese sources are EPUB (O1); Example Mapping is on (O2) with the rule
wording proposed in `spec.md` §5.

Every task ends with `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` green. A task that
touches a rule or a scenario also regenerates `.doc/rules-overview.md`.

- [x] **1. `TextRules`.** New `src/BookTranslator.Core/Books/TextRules.cs` as in `spec.md` §3.1: `Spaced`, `Chinese`,
  `For(language)`, `CountWords`, `Sentences`, `SentenceGlue`, `CountIdeographs`. No caller yet. Add the rule
  `Chunking.WordCount` to `Chunking.feature` with the table "Word count", and its step in `ChunkingSteps.cs`
  (new phrase: no existing step counts the words of a given text).
  - Verification: all seven examples of "Word count" pass.
- [x] **2. Book chunking uses the rules.** `Chunker.Split` takes `TextRules` and uses its sentences and glue;
  `Chunker.CountWords` is removed. `BookSource.Load` (`ChunkedBook.cs`) and the source analysis in
  `ProjectService.cs` pass `TextRules.For(project.From)`. `TokenCheck.CountWords` passes `TextRules.Spaced` until
  task 3. `ChunkingSteps.cs` follows, with a step for a paragraph given as text in a named language. Rule
  `Chunking.LongParagraph` gets the new wording and the table "Long paragraph".
  - Verification: the three Chinese examples pass; the existing scenarios of `Chunking.feature` pass unchanged.
- [x] **3. String batches use the rules.** `TokenCheck.CountWords` and `StringBatcher.Plan` take a required
  `TextRules`; `StringTableSource.Load` passes the rules of `project.From` to the batch plan and the word count.
  `SuspectLines` passes `TextRules.Spaced` until task 4. `StringTableSteps.cs` follows. New example of
  `StringTable.BatchLimit`: the Chinese table of `spec.md` §5.
  - Verification: the Chinese table gives batches of 2 and 1; the existing batch scenarios pass unchanged.
- [x] **4. Suspect lines in a Chinese source.** `SuspectLines.Check` takes the rules of the source (the `repeated`
  check of the translations stays `Spaced`); `。！？` end a sentence, `」』）》` close one. `StringTableSource` passes
  `project.From` for the stored check and `job.From` for the answers of a request. Rule
  `StringTable.SuspectLines` gets the new wording and the table "Suspect".
  - Verification: the three examples of "Suspect" pass; the existing suspect scenarios pass unchanged.
- [x] **5. Token limit.** `OutputLimit.For` counts an ideograph as four characters. Rule `Translation.OutputLimit`
  in `Translation.feature` gets the new wording and the table "Limit".
  - Verification: the four new rows pass; the rows 6, 171, 175 and 2000 pass unchanged.
- [x] **6. Offer `Chinese`.** `LanguageCodes`: `Chinese` = `zh`. `Languages.feature`: `Chinese` before `Czech` in the
  three `Languages.SelectorOrder` rows. `Output.feature`: row `Chinese` → `zh`.
  - Verification: the `Languages` and `Output` scenarios pass.
- [x] **7. Docs.** `README.md`: `Chinese` in the language list, one sentence that a Chinese character counts as one
  word. `.doc/plans-issues.md`: "Chinese as a language" moves to Done; new entries for Chinese PDF paragraphs and the
  spurious dialogue dash.
  - Verification: `.doc/rules-overview.md` matches the features (`Meta` scenarios green); both files read through.
- [ ] **8. Manual check (the user).** Create a project from a Chinese EPUB, look at the word and chunk counts on the
  Source tab, run a trial, then a full run. This is the only check of the wiring in `BookSource`,
  `StringTableSource` and `ProjectService`.
  - Verification: the counts are close to the number of Chinese characters; no chunk is cut off.
