# Small fixes — specification

## 1. Context & Goal

Four independent small fixes from the backlog, delivered on one branch and one PR:

| # | Fix | Where |
|---|---|---|
| F1 | An empty, unreadable or textless book is refused before it can become a project | Core, `FileProjectStore.ReceiveAsync` |
| F2 | A line number is written with `0`–`9` only; other digits no longer crash the parser | Core, `NumberedLines` |
| F3 | The Setup test sentence is translated into a selectable language | App, `Setup.razor` |
| F4 | A model answer with `[n>`, `[n~` or `[n\|` in place of `[n]` keeps its line | Core, `NumberedLines`, `StringTableSource` |

**Evidence for F4** (71 files in `logs\rejected\`, RDR2 run of 2026-12-11): 106 broken prefixes (`>` 60, `~` 45,
`|` 1). 104 are in answers with the right line count and have the expected number. In 4 of those the model wrote an
invented token in place of `]` (`[34~Z~Meg kell…`, source without any token): replacing the `~` alone would save
`Z~Meg kell…` without any warning. Hence the **token guard**: a character that starts a token of the format is not
taken for a bracket. With the guard, 100 lines are accepted; in 4 of them (`~z>Tudod mit?`) the existing structural
token check asks the string again, and 96 are kept.

## 2. Affected Files

Modify:

- `src/BookTranslator.Core/Projects/ProjectStore.cs` — F1.
- `src/BookTranslator.Core/StringTables/NumberedLines.cs` — F2, F4.
- `src/BookTranslator.Core/StringTables/StringTableSource.cs` — F4 (`BatchTranslator.Request` only).
- `src/BookTranslator.App/Components/Pages/Setup.razor` — F3.
- `tests/BookTranslator.Specs/Features/Projects.feature` — F1.
- `tests/BookTranslator.Specs/Steps/ProjectSteps.cs` — F1: uploads get real minimal books (§5).
- `tests/BookTranslator.Specs/Features/StringTable.feature` — F2, F4 (new rows, new rule, changed scenarios, §5).
- `tests/BookTranslator.Specs/Steps/StringTableSteps.cs` — F4, two new steps (§5).
- `.doc/rules-overview.md` — generated.
- `.doc/plans-issues.md` — move to Done: the three issues behind F1, F2, F4, the Setup test button issue (F3), the
  "untranslated or repeated lines" issue and the translation check manual check (closed by task 11 of
  `.doc/26-12-10 Translation check/`).

Create:

- `.version/pr-<N>` — Phase 2.

Not touched: `BookReader` (used as it is), `ProjectService`, `Projects.razor` (it already shows the refusal of an upload), `EngineService`
(`TestTranslationAsync(string to, …)` already takes the language), `LanguageCodes`, `README.md` ("translate the test
sentence" stays true).

## 3. Architecture & Data Flow

### F1 — empty, unreadable or textless book

`FileProjectStore.ReceiveAsync`, after the copy, refuses with `NotSupportedException`, in this order:

| Case | Check | Message |
|---|---|---|
| Length 0 (any format) | file length | `The file is empty.` |
| `.xml` | the existing string table check | as today |
| `.epub` / `.pdf` that cannot be read | `BookReader.Read` throws | `The book cannot be read: <reason>` |
| `.epub` / `.pdf` without text | `Read` gives no chapter | `No text found in the book (a scanned PDF needs OCR first).` |

The book check is a private `EnsureBook(path)` next to `EnsureStringTable`, run through `Task.Run` like it.
`IOException` and `UnauthorizedAccessException` pass through unchanged: a locked file or a full disk is not a broken
book. The existing `catch` deletes the temporary folder, and `Projects.razor` already lists the file as refused.
`CreateAsync` goes through `ReceiveAsync`, so it is covered. No new seam in the constructor: the tests upload real
books, as the string table scenarios already do.

### F2 — ASCII digits

`NumberedLines.Line()`: `\d{1,9}` becomes `[0-9]{1,9}` (`Unclosed()` is already written so). A line such as `[１] x`
is then an unnumbered line: a `BadAnswerException`, so the answer is asked again.

### F3 — test language

`Setup.razor`: a field `_testLanguage` (default `"Hungarian"`), a `<select>` over `LanguageCodes.Names` after the
button "Translate a test sentence to", passed to `Engine.TestTranslationAsync`. Not stored in the settings. A change
clears the shown result; the selector is disabled while a test runs. The source sentence stays English.

### F4 — bent prefixes

A new pure step in front of the parser, used for **model answers only**:

```csharp
/// <summary>The answer with every provably bent bracket closed, and how many were closed.</summary>
public static (string Text, int Closed) CloseBentPrefixes(string response, int count, Regex token)
```

A line is closed (its `>`, `~` or `|` becomes `]`) when all of these hold:

1. the answer has exactly `count` non-empty lines (after the thinking block is removed);
2. the line at position `i` starts with `[` and exactly the number `i`;
3. the character right after the number is `>`, `~` or `|`;
4. no match of `token` starts at that character.

With nothing to close the response is returned as it came. `token` is `format.Tokens.Token`, so `NumberedLines` stays
independent of the RDR2 format.

`BatchTranslator.Request`: `CloseBentPrefixes`, then `Parse`, then (if refused) `Salvage`, all on the closed text.
`RejectedAnswer` keeps the answer **as the model sent it**. An answer that is used (parsed or salvaged) and had
prefixes closed writes the note `closed 1 broken prefix` / `closed n broken prefixes`. The token check and the
suspect line check run on the lines as before.

Why a separate step (SOLID: the contract of `Parse` does not change):

- in `Parse` itself it would also accept a user's edit `[2~y` on the Review tab and bent lines in stored chunks;
- in `Salvage` it would not help a string asked alone, and a fully repaired answer would still be saved as rejected.

## 4. Edge Cases & Risks

- **Line count differs** (the model dropped a line and renumbered): nothing is closed, the answer is refused as today.
- **Wrong number** (`[23>` at line 2): not closed.
- **`[2> ` with no text**: closed, then `empty text for 2`; that line is asked alone.
- **A string asked alone** (`count` 1): closed the same way, so it no longer burns its three attempts on `[1> x`.
- **`[2~z~ text`** (the model dropped `]`, the token follows): token guard, not closed, asked alone.
- **Residual risk 1:** a broken token (`[5~Z>text`) for a source without a structural token would be saved as
  `Z>text`. Not seen in the 106 cases.
- **Residual risk 2:** the model drops `]` and the text itself starts with `>` or `|` (`[2> Next` for the source
  `> Next`): the character is lost. Not seen.
- **Stored data:** batches, hashes and chunk files do not change; no fingerprint drift. A stored chunk with `[１]` is
  now skipped as "edited outside the app" instead of throwing.
- **F1, upload time:** every EPUB/PDF is read once more at upload; a large PDF may add seconds. The upload already
  runs off the circuit.
- **F1, partly broken book:** a book the reader can get some text from is accepted, as today.
- **F1, existing projects** are not checked again.
- **F1, duplicates:** the check runs before the duplicate search, so a broken copy is refused, not reported as a
  duplicate.
- No new concurrency, culture or memory concerns.

## 5. Verification Strategy — Rules & Examples

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Projects.Storage` | Changed | empty `.epub` / `.pdf` / `.xml` → "empty"; garbage `.epub` / `.pdf` → "cannot be read"; EPUB without text → "No text found"; each: no project, nothing left | — | `Projects.feature` |
| `StringTable.NumberedLines` | Changed | `[１] A` → refused "unnumbered line"; `[١] A` → refused "unnumbered line" | — | `StringTable.feature` |
| `StringTable.BentPrefix` | New | see below | — | `StringTable.feature` |

F3 is UI wiring with no rule: it is checked by hand (select German, the test result is German).

### Rule texts to approve

`Projects.Storage`, one sentence added after "…which is checked when it is received.":

```diff
+An empty file is refused, and so is a book that cannot be read or holds no text.
```

`StringTable.NumberedLines`, one sentence added:

```diff
+A number is written with the digits `0` to `9`.
```

New rule:

```gherkin
Rule: StringTable.BentPrefix
  In a model answer with as many lines as were asked, a line that starts with `[`, its own number and `>`, `~` or `|`
  is read as if that character were `]`, unless a token of the string table starts there. The answer as it came is
  what gets saved when it is refused. An edit on the Review tab and a stored batch are never repaired.
```

### Test books for `Projects`

The upload steps now send 3 bytes (`[1, 2, 3]`) or the content word itself as the book; both would be refused. The
step definitions build real minimal books instead, so the feature file keeps its 40 upload lines:

- `.epub`: a zip with `container.xml`, an `.opf` and one XHTML paragraph holding the content word. The entry dates are
  fixed, so the same content gives the same bytes (`Projects.Duplicate` compares hashes).
- `.pdf`: one page with one line, written with PdfPig's `PdfDocumentBuilder`.
- Any other extension: the bytes as today.

Corrupt books use the existing step `the file <file> is uploaded with the content <content>`. A book without text
needs one new step, `the book <file> without text is uploaded`: no existing step can build a valid zip.

### Examples for `StringTable.BentPrefix`

Pure function (two new steps, `When the bent prefixes of <response> are closed for <count> lines` and
`Then the closed answer is <text> with <closed> closed`; no existing step reaches the function):

| response | count | closed answer | closed |
|---|---|---|---|
| `[1] a\n[2> b` | 2 | `[1] a\n[2] b` | 1 |
| `[1~a\n[2\| b` | 2 | `[1]a\n[2] b` | 2 |
| `[1] a\n[2> ~z~b` | 2 | `[1] a\n[2] ~z~b` | 1 |
| `[1] a\n[2~z~b` | 2 | unchanged | 0 |
| `[1] a\n[2~Z~b` | 2 | unchanged | 0 |
| `[1] a\n[23> b` | 2 | unchanged | 0 |
| `[1] a\n[2) b` | 2 | unchanged | 0 |
| `[1] a\n[2 b` | 2 | unchanged | 0 |
| `[1> a` | 2 | unchanged (a line is missing) | 0 |

Through a translation (existing steps):

- texts "Alpha", "Beta"; answer `[1] x\n[2> y` → asked once, stored `[1] x\n[2] y`, no warning, note
  `closed 1 broken prefix`, no rejected answer;
- texts "Alpha"; answer `[1~x` → asked once, stored `[1] x`;
- texts "~z~Alpha", "Beta"; answer `[1~z>x\n[2] y` → the first string is asked alone (structural tokens differ);
- an edit `[1] x\n[2~y` is still refused (existing scenario under `StringTable.ReviewSave`).

### Existing scenarios that change

Eleven step lines in `StringTable.feature` use `[2~y`, `[1~y` or `[1~x` as "a broken prefix"; with F4 those are repaired.
They get `[2 y`, `[1 y`, `[1 x` (a space is not a bent bracket), with the same expectations: scenarios under
`Salvage`, `RejectedAnswer`, `BatchRetry` and `Fallback`. The pure `Salvage` and `NumberedLines` rows keep `~` and
`>`, because those two functions stay strict.

### Decided (user, 2026-12-11)

- **Q1** — a corrupt or textless EPUB/PDF is refused too.
- **Q2** — a repaired prefix writes a note in the run log (§3), so the next long run shows how often it happens; no
  rejected answer file for it.

## 6. Diagrams

Model answer handling (F4, F2):

```plantuml
@startuml
start
:Model answer;
:CloseBentPrefixes;
note right: only in BatchTranslator.Request
if (Parse accepts?) then (yes)
else (no)
  :Hand over the answer as it came
  (rejected);
  if (Salvage accepts?) then (yes)
    note right: batches only
  else (no)
    :BadAnswerException:
    retry, then one by one;
    stop
  endif
endif
:Note "closed n broken prefixes" if n > 0;
:Token check and suspect line check;
stop
@enduml
```

Upload (F1):

```plantuml
@startuml
start
:Copy the upload to the temporary place;
note right: deleted on every refusal
if (0 bytes?) then (yes)
  :Refused: "The file is empty.";
  stop
elseif (.xml?) then (yes)
  :String table check;
else (no)
  :BookReader.Read;
  if (throws or no chapter?) then (yes)
    :Refused: cannot be read / no text;
    stop
  endif
endif
:Duplicate check, then project;
stop
@enduml
```
