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
- [x] **8. Manual check (the user).** Create a project from a Chinese EPUB, look at the word and chunk counts on the
  Source tab, run a trial, then a full run. This is the only check of the wiring in `BookSource`,
  `StringTableSource` and `ProjectService`.
  - Verification: the counts are close to the number of Chinese characters; no chunk is cut off.
  - Done: the user reported on 2026-12-11 that the check with a Chinese EPUB passed.

## Review follow-ups (`review.md`, 2026-12-11)

F1 split into three wiring scenarios, one per place that picks the rules (string table `project.From`, book
`project.From`, supporting source `job.From`). Each is checked once against a mutation: pass `TextRules.Spaced` (or
`project.From` for task 11) at the wired line, see the scenario go red, revert. `ProjectService.AnalyzeAsync` stays
untested: it lives in `BookTranslator.App`, which the Specs project does not reference; task 8 covers it on the Source
tab. F2 is task 8. F3 waits for evidence from a real source, F6 and F7 need no action (PR #22 targets
`feature/supporting-sources`). Task 8 is best run after tasks 9–13.

- [x] **9. Wiring: string-table project (F1).** New scenario under `StringTable.BatchLimit` in `StringTable.feature`,
  from existing steps only: a string table project with the texts `"上善若水。", "水善利万物。", "道可道。"`, translated from
  `"Chinese"`, a chunk holds at most 10 words (after the project step, which sets 300), the book is translated → the
  model was asked 2 times. With `Spaced` every text is one word, so one batch and 1 call.
  - Verification: the scenario passes; with `TextRules.Spaced` in `StringTableSource.Load` it fails (asked 1 time).
- [x] **10. Wiring: book project (F1).** New scenario under `Chunking.LongParagraph` in `Chunking.feature`: a book
  whose one paragraph is `"上善若水。水善利万物。道可道。"`, translated from `"Chinese"`, a chunk holds at most 5 words, the
  book is translated → three chunk requests (4, 5 and 3 words) instead of one. New step in `RunSteps.cs`
  `a book with the paragraph {}`; reason: the existing book steps (`a book of {int} chunks`, `a book with chunks of {}
  words`) only write English text. Count the requests with `the model was asked {int} time(s)`, including a title
  request if the default project makes one (as the existing book-run scenarios in `Translation.feature` do).
  - Verification: the scenario passes; with `TextRules.Spaced` in `BookSource.Load` it fails (one chunk).
- [x] **11. Wiring: Chinese supporting source (F1).** New scenario under `StringTable.Repair`, modelled on "A suspect
  line that still fails goes to the supporting sources": a German project, a supporting source in `"Chinese"` whose
  line is `"这是一个很长的句子。"`, the model cannot translate the German line and answers the Chinese line unchanged. With
  `job.From` the answer is suspect ("unchanged") and is not accepted; with the project's German rules it is one word
  and would be accepted. The exact `Then` lines (stored batch, warning) are read off the run.
  - Verification: the scenario passes; with `TextRules.For(project.From)` in `AskAloneAsync` / `AskBatchAsync` it
    fails.
  - Done: the mutation used `TextRules.Spaced`, which is what the German `project.From` gives; the answer was then
    accepted. The scenario also checks that the Chinese line was asked (3 times), since a run that never asks it would
    store the same batch. New step `the model leaves {} untranslated`: the queued answers (`the model then answers`)
    would be taken by the German retries first.
- [x] **12. Tidy-up (F4).** `StringTableSource.AskAloneAsync`: look up `TextRules.For(job.From)` once, above
  `Retry.ExecuteAsync`, as `AskBatchAsync` does.
  - Verification: build and tests green, no scenario changed.
- [x] **13. Docs (F5).** `docs/user-guide.md`: "in characters" becomes the README's wording: each Chinese character
  counts as one word, a Latin word or a number as one, punctuation as none.
  - Verification: the paragraph read through; it agrees with `README.md`.
