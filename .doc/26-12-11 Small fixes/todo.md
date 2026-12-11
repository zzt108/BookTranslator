# Small fixes — tasks

Spec: `spec.md` (approved 2026-12-11, with its rule texts and the run log note of Q2). Branch: `bug/small-fixes`.

Every task ends with a green `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` (add
`-c Release` while the app is running: it holds the Debug DLLs). A task that changes a rule or its scenarios also
regenerates the overview:
`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`.

`.version/pr-<N>` is created right after the draft PR is opened and goes in with the commit of task 1.

## Line numbers (F2)

- [ ] **1. ASCII digits only.** `NumberedLines.Line()` reads `[0-9]{1,9}` instead of `\d{1,9}`. Rule
  `StringTable.NumberedLines` (`Features/StringTable.feature`): the added sentence of the wording (§5) and the rows
  `[１] A` and `[١] A` → refused "unnumbered line". Rule `StringTable.Salvage`: a not salvaged row with `[２]` at
  line 2.
  **Verification:** the new rows fail before the change and pass after it; the full-width and Arabic digits are in the
  file as characters, not as `\u` text; full suite green; overview regenerated.

## Book check at upload (F1)

- [ ] **2. Real test books.** `Steps/ProjectSteps.cs`: the upload steps build a minimal EPUB (fixed entry dates) or PDF
  (`PdfDocumentBuilder`) by extension, holding the content word; other extensions get bytes as today. No production
  code and no feature file changes.
  **Verification:** full suite green; `Projects.Duplicate` still passes (same content, same hash); a short throwaway
  check shows `BookReader.Read` gives one chapter for both the built EPUB and the built PDF.
- [ ] **3. Refuse empty, unreadable and textless books.** `FileProjectStore.ReceiveAsync`: the length check and
  `EnsureBook` (§3). Rule `Projects.Storage` (`Features/Projects.feature`): the added sentence of the wording and the
  examples of §5; one new step, `the book <file> without text is uploaded` (reason: no existing step can build a valid
  zip).
  **Verification:** the new scenarios fail before the change and pass after it; every refusal leaves no project and
  nothing in the temporary place; full suite green; overview regenerated.

## Bent prefixes (F4)

- [ ] **4. `NumberedLines.CloseBentPrefixes`.** The pure function of §3 with its token guard. New rule
  `StringTable.BentPrefix` (`Features/StringTable.feature`) with the table of §5 and the two new steps in
  `Steps/StringTableSteps.cs` (reason: no existing step reaches the function).
  **Verification:** all nine rows pass; `Parse` and `Salvage` and their rows are unchanged; full suite green; overview
  regenerated.
- [ ] **5. Use it on model answers.** `BatchTranslator.Request` closes the prefixes before `Parse` and `Salvage`; the
  rejected answer keeps the answer as it came; a used answer writes the note `closed n broken prefix(es)`.
  `Features/StringTable.feature`: the translation scenarios of §5 under `StringTable.BentPrefix`; the eleven step lines
  with `[2~y`, `[1~y`, `[1~x` become `[2 y`, `[1 y`, `[1 x`.
  **Verification:** the new scenarios fail before the change and pass after it; the changed scenarios keep their
  expectations; the edit scenario "An edit that loses the bracket of a prefix is refused" is untouched and passes; full
  suite green; overview regenerated.

## Setup test language (F3)

- [ ] **6. Language selector.** `Setup.razor`: `_testLanguage` (default Hungarian), the selector over
  `LanguageCodes.Names` beside "Translate a test sentence to", the result cleared on a change, the selector disabled
  while a test runs. No rule, no scenario.
  **Verification:** build and suite green; in the running app the Setup page shows the selector with Hungarian
  selected, and the selected language reaches `TestTranslationAsync`.

## Backlog

- [ ] **7. `.doc/plans-issues.md`.** Move to Done, as one-liners: the issues behind F1, F2, F4, the Setup test button
  issue, the "untranslated or repeated lines" issue; remove the translation check entry from "Waiting for a manual
  check". Add the manual check of task 8 there if it is not done by then.
  **Verification:** the diff touches only these entries.

## Manual check (last)

- [ ] **8. Manual check** with the app restarted from the new build (the user runs it):
  - dropping an empty `.epub` and a renamed text file as `.epub` is refused with the message, and no project appears;
  - an EPUB and a PDF that already are projects are reported as duplicates (so real books pass the check), then
    discarded;
  - Setup, "Translate a test sentence to" with German selected gives a German sentence;
  - optional, on the next long string table run: the log shows `closed … broken prefix` notes and no refused answer for
    a plain `[n>`.

  **Verification:** the user confirms each point; the result is noted here.
