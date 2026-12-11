# Small fixes — QA review (Phase 4)

Branch `bug/small-fixes` (PR #20), compared with `main` (`git diff main...HEAD`, commits `31928b1`, `b65edd1`).

## 1. Summary & verdict

All four fixes are implemented as `spec.md` describes them, on the files §2 names and no others.
`dotnet build BookTranslator.slnx`: 0 warnings, 0 errors. `dotnet test BookTranslator.slnx`: **618 passed**, 0 failed.
`.doc/rules-overview.md` is regenerated (91 ✅, 1 ◐) and its `Meta` scenario is green.

No logic error, no leak, no blocking finding. Two low findings (an exception filter that is wider than needed for
truncated archives, one rule sentence without a scenario under its rule) and two test nits.

**Verdict: ready to merge after the manual check of `todo.md` task 8.** F3 has no automated test by design, so the
German test sentence is only proven by that check.

## 2. Spec compliance checklist

| Spec item | Status | Where |
|---|---|---|
| F1: length 0 refused with "The file is empty." for every format | ✅ | `ProjectStore.cs` `ReceiveAsync` |
| F1: `.xml` keeps the string table check | ✅ | `ReceiveAsync` |
| F1: unreadable EPUB/PDF → "The book cannot be read: <reason>" | ✅ | `EnsureBook` |
| F1: no chapter → "No text found in the book (a scanned PDF needs OCR first)." | ✅ | `EnsureBook` |
| F1: `IOException`, `UnauthorizedAccessException` pass through | ✅ (also `OutOfMemoryException`, see I1) | `EnsureBook` |
| F1: run through `Task.Run`, temporary folder deleted on refusal | ✅ | existing `catch` |
| F1: check before the duplicate search, `CreateAsync` covered | ✅ | `ReceiveAsync` is the single entry |
| F1: tests upload real minimal EPUB / PDF; fixed zip entry dates | ✅ | `ProjectSteps.cs` |
| F1: one new step `the book <file> without text is uploaded` | ✅ | `ProjectSteps.cs` |
| F2: `Line()` reads `[0-9]{1,9}` | ✅ | `NumberedLines.cs` |
| F2: rows `[１] A`, `[١] A` → "unnumbered line"; written as characters | ✅ | `StringTable.feature` |
| F3: `_testLanguage` default Hungarian, selector over `LanguageCodes.Names` | ✅ | `Setup.razor` |
| F3: result cleared on change, selector disabled while testing, not stored | ✅ | `@bind:after`, `disabled="@_testing"` |
| F4: `CloseBentPrefixes(response, count, token)`, conditions 1–4 | ✅ | `NumberedLines.cs` |
| F4: unchanged response returned when nothing is closed | ✅ | `(response, 0)` |
| F4: only caller is `BatchTranslator.Request`; `Parse` and `Salvage` unchanged | ✅ | `StringTableSource.cs:374` |
| F4: rejected answer keeps the answer as the model sent it | ✅ | `result.Text` in `RejectedAnswer` |
| F4: note `closed 1 broken prefix` / `closed n broken prefixes` on a used answer only | ✅ | after `Parse` / `Salvage` |
| F4: nine pure rows, five translation scenarios, eleven step lines changed | ✅ | `StringTable.feature` |
| Rule wordings as approved (`Projects.Storage`, `StringTable.NumberedLines`, `StringTable.BentPrefix`) | ✅ | feature files, overview |
| `.version/pr-20` | ✅ | |
| `.doc/plans-issues.md`: five issues to Done, translation check out of "Waiting", task 8 in | ✅ | |
| Manual check (task 8) | ⏳ open | `todo.md` |

## 3. Findings

### L1 — Low — a truncated archive can bypass the "cannot be read" message

`EnsureBook` lets every `IOException` through, as §3 asks. But `EndOfStreamException` and some archive errors derive
from `IOException`, so a truncated EPUB that fails that way is still refused (the `catch` in `ReceiveAsync` deletes the
folder, `Projects.razor` lists it under "refused") but shows the raw .NET message without the prefix
"The book cannot be read:". Not reproduced; the scenario with a garbage file gets the expected message
(`InvalidDataException` is not an `IOException`).
**Recommendation:** accept. Optional: let through only `FileNotFoundException`, `DirectoryNotFoundException`, a sharing
violation and `UnauthorizedAccessException`, and wrap the rest.

### L2 — Low — "a stored batch is never repaired" has no scenario under its rule

The rule `StringTable.BentPrefix` says an edit on the Review tab and a stored batch are never repaired. The edit is
covered by the existing scenario "An edit that loses the bracket of a prefix is refused" (`StringTable.feature:599`,
under `StringTable.ReviewSave`); the stored batch has no scenario. Today the guarantee is structural: the function has
one caller, `BatchTranslator.Request`.
**Recommendation:** accept, or add one scenario under `StringTable.BentPrefix` (a stored chunk with `[2~y` is skipped as
edited outside the app) — a good item for Phase 5.

### N1 — Nit — `the project <slug> records the content <x>` assumes an EPUB

`ThenRecords` hashes `Epub(Content(content))` whatever the uploaded file's extension was. All callers upload `.epub`
today; a future `.pdf` scenario would fail loudly (not silently green), so this is a readability point only.

### N2 — Nit — PDF test books are not known to be byte-stable

`Pdf(text)` relies on `PdfDocumentBuilder` writing the same bytes for the same text. No duplicate scenario uses a PDF,
so nothing depends on it yet. Worth knowing before a PDF duplicate scenario is added.

### I1 — Info — `OutOfMemoryException` also passes through `EnsureBook`

Not in §3, but right: running out of memory is not a broken book.

## 4. Edge cases checked against the code

- **Token guard and `Regex.Match(line, at)`:** the RDR2 token regex (`~[A-Za-z0-9_:.]*~`) has no anchor or lookbehind,
  so `found.Index == at` is the correct "a token starts here" test. `[2~ text ~1~` is closed (the token found later does
  not start at `at`); `[2~1~text` is not.
- **Leading whitespace:** `Bent()` allows `^\s*`, and `at` is the group index, so the replacement hits the right character.
- **No new duplicates or order errors:** a prefix is closed only under its own position number, so closing can never
  make `Parse` fail on `duplicate` or `wrong order`.
- **Thinking block and blank lines:** when something is closed, the text handed to `Parse`/`Salvage` is the joined
  `SplitLines` result; both functions split it the same way again, so the outcome equals parsing the raw answer with the
  brackets fixed.
- **Note only on a used answer:** a closed answer that is still refused and retried writes no note (spec Q2: "an answer
  that is used").
- **F1 order:** the empty check runs before the format checks, so an empty `.xml` says "empty", not a string table
  error.

## 5. Recommended follow-ups

1. Run the manual check of `todo.md` task 8 (the user).
2. Optional Phase 5 (test review): L2 and N1 are its kind of findings.
3. L1 only if a truncated EPUB is ever seen with a raw message.

## 6. Diagrams (as built)

Model answer handling (F4, F2). Matches the spec diagram; the note placement is now explicit.

```plantuml
@startuml
start
:Model answer (result.Text);
:CloseBentPrefixes(text, count, format token);
note right: only caller: BatchTranslator.Request
if (Parse accepts closed text?) then (yes)
else (no)
  :HandOver RejectedAnswer
  with result.Text (as it came);
  if (Salvage accepts closed text?) then (yes)
    note right: batches only
  else (no)
    :rethrow NumberedLinesException:
    retry, then one by one;
    stop
  endif
endif
if (closed > 0?) then (yes)
  :Note "closed n broken prefix(es)";
endif
:Token check and suspect line check;
stop
@enduml
```

Upload (F1). Matches the spec diagram; the pass-through exceptions are shown as a deviation note.

```plantuml
@startuml
start
:Copy the upload to .incoming/<id>/ and hash it;
if (0 bytes?) then (yes)
  :Refused: "The file is empty.";
  stop
elseif (.xml?) then (yes)
  :EnsureStringTable;
else (no)
  :EnsureBook: BookReader.Read;
  note right
    IOException, UnauthorizedAccessException
    and OutOfMemoryException pass through
    (I1, L1); still refused, folder deleted
  end note
  if (throws or no chapter?) then (yes)
    :Refused: cannot be read / no text;
    stop
  endif
endif
:ReceivedBook, then duplicate check, then project;
stop
@enduml
```
