# Spec — Repair follow-ups

Issue: `001 issue.md` (parts A and B, decisions D1–D4).

## 1. Context & Goal

**A. Lost colon.** RDR2 subtitle timing codes end with a colon before the closing tilde (`~sl:1.0:~`, `~sl:~`). The model
often drops that colon (`~sl:1.0~`), so `TokenCheck` reports `structural tokens differ` and the line falls back to
single requests, then to the supporting sources, and in the German RDR2 run finally keeps an untranslated text
(8 lines). Goal: restore a lost trailing colon in every model answer before the token check, when the source proves which
code was meant. A code dropped altogether stays a failure.

**B. Translated via list.** A line translated from a supporting source carries the warning
`translated via <Language> "<File>" (<reason>)` on its chunk, but is not listed anywhere line by line (28 such lines in the
German RDR2 run). Goal: the Review tab lists every such line, from the stored warnings, with the chunk, the line, the
supporting language, the source and the translation, and lets the user edit it.

## 2. Affected Files

Modify:
- `src/BookTranslator.Core/StringTables/IStringTableFormat.cs` — new member `RepairTokens`.
- `src/BookTranslator.Core/StringTables/Rdr2/Rdr2StringTableFormat.cs` — the colon restore.
- `src/BookTranslator.Core/StringTables/StringTableSource.cs` — `BatchTranslator.Request` applies `RepairTokens` and
  writes the note; `FindTranslatedVia` (implements the new `ILineRepairer` member).
- `src/BookTranslator.Core/StringTables/LineWarnings.cs` — `ParseTranslatedVia(string text)`.
- `src/BookTranslator.Core/Translation/ILineRepairer.cs` — new record `TranslatedViaLine` and member
  `FindTranslatedVia`.
- `src/BookTranslator.App/Services/ProjectService.cs` — `SuspectsAsync` becomes `CheckLinesAsync`, which returns both
  lists from one source load; `SaveLineAsync` takes a chunk id and a line number instead of a `SuspectLine` (both
  tables call it).
- `src/BookTranslator.App/Components/ProjectTabs/ReviewTab.razor` — the new table; `CheckAsync` loads and clears both
  lists; `Edit` and `SaveLineAsync` take `(ChunkId, int)` instead of a `SuspectLine`; edit state per table; the
  "It is still listed" outcome after a save names the table.
- `tests/BookTranslator.Specs/Features/StringTable.feature` — rules `StringTable.LostColon` and
  `StringTable.TranslatedViaList`; one guard row in `StringTable.SupportingPairing`.
- `tests/BookTranslator.Specs/Steps/StringTableSteps.cs` — steps for the restore and the list.
- `docs/user-guide.md` — the new list on the Review tab, including the sentence "A line it then translates leaves the
  list, and its chunk gets the warning …" in "Why a line is listed"; a chunk Save drops the entries; the restored
  colon in the run notes.
- `.doc/rules-overview.md` — regenerated.
- `.doc/plans-issues.md` — both issues move to Done; "Word, Markdown and plain text source files" moves from Ideas to
  Done (left over from PR #23; outside this issue, kept here by the user's choice as a one-line housekeeping).

No new files in `src/`.

## 3. Architecture & Data Flow

### A. Token repair in the format (D1, D2)

```csharp
// IStringTableFormat
/// <summary>The translation with the tokens the model provably bent put right, and how many.</summary>
(string Text, int Repaired) RepairTokens(string source, string translation);
```

`TokenCheck` and `TokenRules` stay format-neutral. `Rdr2StringTableFormat.RepairTokens` restores a lost trailing colon:

- Count the tokens of `source` and `translation` (`AnyToken`, ordinal, as multisets).
- For every structural token `~X:~` of the source (`Tokens.IsStructural`), `~X~` is its colonless form. Restore when
  both hold:
  - the source has more `~X:~` than the translation;
  - the source has no `~X~` at all (otherwise it is unclear which code the model meant), and the translation has some.
- Restore `min(missing ~X:~, count of ~X~ in the translation)` occurrences of `~X~`, left to right (`Regex.Matches`
  is non-overlapping, so adjacent tokens such as `~z~~sl:1.0~` are separate), each as `~X:~`.
- A colon lost inside a code is not restored: `~sl:0.03.5~` for `~sl:0.0:3.5~` stays as it is. A non-structural
  token (`~foo:~`) and the degenerate `~:~` are never restored.

`BatchTranslator.Request` applies it to every parsed line, after `CloseBentPrefixes` and `Parse` (or `Salvage`), against
the text that was asked (`texts[i]`). A supporting text has the same structural tokens as its primary text
(`StringTable.SupportingPairing` compares the structural token multisets, so their colon form is identical; a new guard
row pins it), so the asked text is enough. The guarantee is for structural tokens only, which is all the restore
touches. Lines that `Salvage` set to null are skipped. When the sum over the lines is above zero, one note per attempt:
`restored 1 broken token` / `restored 2 broken tokens`; it counts restored tokens, also on a line that is still refused
afterwards. The rejected-answer hook still gets the answer as it came. `CheckLine` and `CheckEdit` (the user's edits)
do not call it.

`RepairTokens` is a default interface method returning `(translation, 0)`, so a format without the problem implements
nothing; `Rdr2StringTableFormat` overrides it.

Already stored given-up lines need no migration: "Translate open lines again" asks them via the supporting sources,
and that answer goes through `Request`.

### B. The translated via list (D3, D4)

```csharp
// ILineRepairer.cs
public sealed record TranslatedViaLine(ChunkId Chunk, int Line, string Language, string File,
                                       string Source, string Translation);

// ILineRepairer
IReadOnlyList<TranslatedViaLine> FindTranslatedVia(ChunkStore store, IReadOnlyDictionary<string, string> warnings);

// LineWarnings
/// <summary>The language and file of a "translated via" entry, or null for any other entry.</summary>
public static (string Language, string File)? ParseTranslatedVia(string text);
```

`StringTableSource.FindTranslatedVia` walks `StoredBatches(store)` as `FindSuspects` does (same layout check, a missing
or unreadable batch is left out) and yields one line per warning entry that `ParseTranslatedVia` accepts and whose
line is within `1..texts.Count`, in batch and line order. `ParseTranslatedVia` mirrors `TranslatedVia`: `translated via ` + language (no quote) + ` "` + file (no
quote) + `" (`. Nothing new is stored: the list is the stored warnings, so it survives a restart and contains the lines
of a full run, a Repair and a retranslation alike. An edited line loses the entry (`CheckLine` replaces the line's
warning) and so leaves the list.

```csharp
// ProjectService, replaces SuspectsAsync
public sealed record CheckedLines(IReadOnlyList<SuspectLine> Suspects, IReadOnlyList<TranslatedViaLine> TranslatedVia);
public Task<CheckedLines> CheckLinesAsync(TranslationProject project);
```

`CheckLinesAsync` loads the source, the chunk store and the warnings once and asks both queries: the RDR2 table is
parsed once per check, not twice. `ReviewTab.CheckAsync` calls it, so the list follows "Check translation", a
finished Repair or run (`OnChangedAsync`) and a saved line; a refused check clears both lists, so no stale rows with
Edit buttons stay. The table, under the suspect table, is titled "Translated via a supporting source (N)" with the
columns Chunk (button: show the chunk), Line, Language, Source, Translation and Edit / Save / Cancel, as in the suspect
table. It is not shown when the list is empty. It has no Accept.

A line can be in both tables: a translated line that is also suspect (`repeated`, or `unchanged` for a name). It shows
in both; a Repair asks it as a suspect line, and if that succeeds its warning is replaced and it leaves this list. The
edit state is per table: the edit key is `(bool Via, ChunkId Chunk, int Line)`, so Edit in one table does not open the
row of the other.

`ProjectService.SaveLineAsync(string slug, ChunkId chunk, int line, string text)` replaces the `SuspectLine`
parameter; the suspect table passes `suspect.Chunk, suspect.Line`.

SOLID: the format owns its token knowledge (open/closed: a new format brings its own repair or a no-op); the list is a
query on `ILineRepairer` beside `FindSuspects`; the UI only draws.

## 4. Edge Cases & Risks

- **Ambiguity**: a source holding both `~X~` and `~X:~` is not repaired (rule example). A wrong restore would put a
  timing code where the game does not expect it; not restoring only keeps today's behaviour.
- **Dropped code**: the count rule never invents a token; a line with a missing code still fails.
- **Order of codes**: the restore changes a token in place, it never moves one. Order is not checked today either.
- **Note spam**: one note per attempt, not per line. A note does not mean the line passed: a surplus or a dropped
  code still fails the token check after the restore.
- **Chunk Save**: saving a whole chunk (`CheckEdit`) rebuilds its warning from the token check, so the chunk's
  translated-via entries (and its given-up entries, as today) are gone and its lines leave the list. No code change;
  the user guide says so.
- **Out-of-range entry**: a `translated via` entry for a line outside the batch (a hand-edited `run.json`) is left
  out, not an error that would take the whole check down.
- **Rejected answers**: unchanged; saved as they came (`StringTable.RejectedAnswer`).
- **Warning parsing**: a reason in parentheses may hold `; ` or quotes (an unnumbered-line excerpt); `LineWarnings.Parse`
  already splits only before `line n: `, and `ParseTranslatedVia` reads the language and file from the front only.
- **A `SupportingKept` entry** (`English text kept from …`) is not a translated via line; it stays in the suspect list
  as `given up`.
- **Concurrency**: the list is read on the UI's request like the suspect list; a job writing a chunk meanwhile may make
  a batch unreadable, which is left out. Edit is disabled while a job runs for the book, as today.
- **Changed batches**: refused with the same message as the check (`EnsureSameLayout`).
- **Culture**: ordinal comparisons only; the restore is ASCII.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (issue file). Both rules are new and go to `tests/BookTranslator.Specs/Features/StringTable.feature`.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `StringTable.LostColon` | New | see the Rule block below, 13 unit + 5 scenario examples | none | `StringTable.feature` |
| `StringTable.TranslatedViaList` | New | see the Rule block below, 10 examples | none | `StringTable.feature` |
| `StringTable.SupportingPairing` | Changed (one guard row, wording unchanged) | `"0x1=~sl:1.0:~Hallo"` paired with `"0x1=~sl:1.0~Hello"` → (null) | none | `StringTable.feature` |

New step phrases (each gets its reason in the task's done note):
- `When the tokens of {} are repaired against {}` and `Then the repaired answer is {} with {int} repaired`, for the
  unit table, modelled on `the bent prefixes of … are closed` (`LinesArg`, `([\s\S]*)`).
- `When the lines translated via a supporting source are listed` (captures a refusal like `_checkRefusal`) and
  `Then the lines translated via a supporting source are {}` over a `ListArg`; the refusal reuses
  `Then the check is refused with {}`.

### Rule: StringTable.LostColon

Description (draft, the user owns the wording):

> In a model answer, a token written without the colon before its closing `~` is read as the source's structural token
> with that colon, when the source has more of the token with the colon than the answer and never has it without the
> colon. As many are restored as are missing, left to right. A token dropped altogether, a colon lost inside a token and
> a non-structural token are not restored. The answer as it came is what gets saved when it is refused. An edit on the
> Review tab is never repaired.

Unit examples (`When the tokens of <answer> are repaired against <source>`, `Then the repaired answer is <repaired> with
<count> repaired`):

| source | answer | repaired | count |
|---|---|---|---|
| `"~sl:1.0:~Hallo"` | `"~sl:1.0~Szia"` | `"~sl:1.0:~Szia"` | 1 |
| `"~sl:~Hallo"` | `"~sl~Szia"` | `"~sl:~Szia"` | 1 |
| `"~sl:1.0:~A ~sl:2.0:~B"` | `"~sl:1.0~X ~sl:2.0:~Y"` | `"~sl:1.0:~X ~sl:2.0:~Y"` | 1 |
| `"~sl:1.0:~A~sl:1.0:~B"` | `"~sl:1.0~X~sl:1.0~Y"` | `"~sl:1.0:~X~sl:1.0:~Y"` | 2 |
| `"~z~~sl:0.0:3.5~A~sl:1.0:~B"` | `"~z~~sl:0.0:3.5~XY"` | `"~z~~sl:0.0:3.5~XY"` | 0 |
| `"~sl:1.0~A~sl:1.0:~B"` | `"~sl:1.0~X~sl:1.0~Y"` | `"~sl:1.0~X~sl:1.0~Y"` | 0 |
| `"~sl:0.0:3.5~A"` | `"~sl:0.03.5~X"` | `"~sl:0.03.5~X"` | 0 |
| `"~sl:1.0~A"` | `"~sl:1.0~X"` | `"~sl:1.0~X"` | 0 |
| `"~z~~sl:1.0:~Hallo"` | `"~z~~sl:1.0~Szia"` | `"~z~~sl:1.0:~Szia"` | 1 |
| `"~sl:1.0:~A~sl:1.0:~B"` | `"~sl:1.0~X~sl:1.0:~Y"` | `"~sl:1.0:~X~sl:1.0:~Y"` | 1 |
| `"~sl:1.0:~A"` | `"~sl:1.0~X~sl:1.0~Y"` | `"~sl:1.0:~X~sl:1.0~Y"` | 1 |
| `"~sl:1.0:~A~sl:2.0:~B"` | `"~sl:1.0~X~sl:2.0~Y"` | `"~sl:1.0:~X~sl:2.0:~Y"` | 2 |
| `"~foo:~A"` | `"~foo~X"` | `"~foo~X"` | 0 |

The third new row restores the first of two `~sl:1.0~` (left to right); the line still fails the token check.

Scenarios (existing run vocabulary):
1. A repaired line keeps its batch place: texts `"~sl:1.0:~Alpha"`, `"Beta"`; answer `"[1] ~sl:1.0~x\n[2] y"` → asked 1
   time, stored `"[1] ~sl:1.0:~x\n[2] y"`, warning (null), notes `"0001_0001: restored 1 broken token"`.
2. Every repaired token is counted: texts `"~sl:1.0:~Alpha"`, `"~sl:2.0:~Beta"`; answer
   `"[1] ~sl:1.0~x\n[2] ~sl:2.0~y"` → stored `"[1] ~sl:1.0:~x\n[2] ~sl:2.0:~y"`, notes
   `"0001_0001: restored 2 broken tokens"`.
3. A string asked alone is repaired too: text `"~sl:1.0:~Alpha"`; answer `"[1] ~sl:1.0~x"` → stored
   `"[1] ~sl:1.0:~x"`.
4. An answer via a supporting source is repaired: a one-text project `"~sl:1.0:~Bravo"`, supporting
   `"English Translation.xml"` in English with `"~sl:1.0:~Delta"`; the model answers `"no idea"` 3 times (the primary
   fails), then `"[1] ~sl:1.0~x"` for the supporting text → stored `"[1] ~sl:1.0:~x"`, warning
   `"line 1: translated via English "English Translation.xml" (unnumbered line 1 of 1: "no idea")"`. (A batch of one
   is asked alone at once; `the model cannot translate` cannot script this, the queued answers can.)
5. An edit is not repaired: line 1 saved as `"~sl:1.0~x"` for source `"~sl:1.0:~Alpha"` → warning
   `"line 1: structural tokens differ"`.

### Rule: StringTable.TranslatedViaList

Description (draft):

> The lines translated via a supporting source are listed with their batch, line, language and file, from the stored
> warnings, in batch and line order. A line that kept a supporting or its source text is not listed; an edited line,
> and every line of a chunk saved as a whole, leaves the list. A batch that is missing or unreadable, and an entry for a
> line outside its batch, are left out; the list is refused when the batches changed since the run started.

Examples (`Then the lines translated via a supporting source are <list>`, item form
`0001_0001 line 2: English, English Translation.xml` — no quotes, a `ListArg` item cannot hold them):
1. A given-up line translated by "Translate open lines again" via English → listed.
2. A line translated via a supporting source in the full run → listed.
3. A translation without such a line → (none).
4. A line that kept the English text (`English text kept from …`) → (none).
5. A line that kept its source text (`source text kept (…)`) → (none).
6. The listed line saved by hand → (none).
7. A deleted batch with a stored `translated via` warning → (none).
8. Stored entries for line 2 of batch 1 and lines 3 and 1 of batch 2 → listed as batch 1 line 2, batch 2 line 1,
   batch 2 line 3.
9. A stored `translated via` entry for line 9 of a 2-line batch → (none).
10. Batches re-planned since the run started (`a chunk holds at most 1 word`) → refused with "The chunks of the source
    changed since the run started".

Run `$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`
and keep the `Meta` scenarios green.

Manual check (after merge, with the real model): "Translate open lines again" on the German RDR2 project; the 8 lines
with `~sl:…:~` are translated or at least fewer stay `English text kept`; the new table lists the translated lines.

## 6. Diagrams

Part A: where the repair sits in one model request.

```plantuml
@startuml
start
:Model answer;
:CloseBentPrefixes;
if (Parse succeeds?) then (yes)
else (no)
  :Hand over rejected answer as it came;
  :Salvage or refuse;
endif
:format.RepairTokens per line\nagainst the asked text\n(structural tokens only);
note right: new
if (any token repaired?) then (yes)
  :Note "restored n broken token(s)";
endif
:TokenCheck and SuspectLines;
if (structural tokens differ?) then (yes)
  :Ask alone, then via supporting sources;
else (no)
  :Line stored;
endif
stop
@enduml
```

Part B: where the list comes from.

```plantuml
@startuml
component "ReviewTab" as UI
component "ProjectService" as PS
component "StringTableSource\n(ILineRepairer)" as STS
component "LineWarnings" as LW
database "Project folder" {
  [run.json warnings] as RJ
  [chunk files] as CF
}
UI --> PS : CheckLinesAsync
PS --> STS : FindSuspects + FindTranslatedVia\n(one source load)
STS --> RJ : read warnings
STS --> CF : read stored batches
STS --> LW : ParseTranslatedVia
UI --> PS : SaveLineAsync(chunk, line, text)
@enduml
```
