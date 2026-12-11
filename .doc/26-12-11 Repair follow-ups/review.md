# Review — Repair follow-ups

Branch `feature/repair-follow-ups` (PR #24), diff `main...HEAD` (commits `c1d8bbf`, `9477b14`), compared with
`spec.md`. Reviewed 2026-12-11.

## 1. Summary & Verdict

Both parts are implemented as specified: the RDR2 format restores a lost trailing colon in every model answer before
the token check (A), and the Review tab lists the lines translated via a supporting source in a table of their own,
built from the stored warnings (B). No logic error, leak or spec deviation found in the code.

- `dotnet build BookTranslator.slnx`: green, 0 errors (App included).
- `dotnet test BookTranslator.slnx`: **899 passed**, 0 failed, 0 skipped.
- `.doc/rules-overview.md`: lists `StringTable.LostColon` (6 scenarios, 18 examples) and `StringTable.TranslatedViaList`
  (10 / 10); `StringTable.SupportingPairing` went from 6 to 7 examples (the guard row).

**Verdict: ready to merge after the manual check of the Review tab (F1).** F2–F4 are small and can go in as
follow-ups in this PR or be accepted as they are.

## 2. Spec Compliance Checklist

| Spec item | Status | Where |
|---|---|---|
| §3 A `RepairTokens` as a default interface method returning `(translation, 0)` | ✅ | `IStringTableFormat.cs` |
| §3 A RDR2: structural `~X:~` only, source has no `~X~`, `min(missing, surplus)`, left to right | ✅ | `Rdr2StringTableFormat.RepairTokens` |
| §3 A colon inside a code, `~foo:~`, `~:~` never restored | ✅ | `EndsWith(":~")` + `StructuralToken` (`~:~` does not match it) |
| §3 A applied in `Request` after `CloseBentPrefixes` and `Parse`/`Salvage`, against `texts[i]`, null lines skipped | ✅ | `StringTableSource.cs` `Request` |
| §3 A one note per attempt, singular / plural | ✅ | `restored n broken token(s)` |
| §3 A rejected-answer hook gets the answer as it came | ✅ | `HandOver(... result.Text)` runs before the repair |
| §3 A `CheckLine` / `CheckEdit` not repaired | ✅ | untouched; scenario "An edit is not repaired" |
| §3 B `TranslatedViaLine`, `ILineRepairer.FindTranslatedVia` | ✅ | `ILineRepairer.cs` |
| §3 B `LineWarnings.ParseTranslatedVia` mirrors `TranslatedVia` | ✅ | `LineWarnings.cs` |
| §3 B walk `StoredBatches`, layout check, line in `1..Count`, batch and line order | ✅ | `StringTableSource.FindTranslatedVia` |
| §3 B `CheckLinesAsync` with one source load; `SaveLineAsync(slug, chunk, line, text)` | ✅ | `ProjectService.cs` |
| §3 B table under the suspects, hidden when empty, no Accept, edit key `(Via, Chunk, Line)`, both lists cleared on refusal, outcome names the table | ✅ code / ⚠ not checked by hand (F1) | `ReviewTab.razor` |
| §2 user guide, backlog, rules overview | ✅ | `docs/user-guide.md`, `.doc/plans-issues.md`, `.doc/rules-overview.md` |
| §5 all listed examples present | ✅ | `StringTable.feature` lines 1407–1550 |
| §2 "no new files in `src/`" | ✅ | |

## 3. Findings

### F1 — Medium: the Review tab was not checked in the running app

T8's done note says so: the App was compiled, but the new table, the per-table edit state and the "still listed"
outcome were not tried by hand, and the Review tab wiring has no automated test. The code reads correctly (both tables
use `_editing == (via, chunk, line)`, `CheckAsync` clears both lists on a refusal), but this is the only part of the
feature that no test touches.

**Recommendation:** the T8 manual check before merge: a project with a stored `translated via` warning shows the
table; Edit on a line that is in both tables opens only the clicked row; Save removes the line from the list; a
changed-layout project shows no stale rows. It can be combined with the after-merge model check (spec §5) if run on the
German RDR2 project from this branch.

### F2 — Low: `StringTable.TranslatedViaList` promises a chunk Save without an example

The rule says "every line of a chunk saved as a whole, leaves the list", and the user guide repeats it, but none of
the 10 examples saves a whole chunk (`CheckEdit`). It works today only because `CheckEdit` rebuilds the warning from
the token check; a later change there would break the promise silently.

**Recommendation:** one scenario with the existing vocabulary: the "translated again via a supporting source" setup,
then `batch 1 is edited to "[1] Ez egy teszt.\n[2] my Beta"`, then the list is `(none)`.

### F3 — Low: two claims of `StringTable.LostColon` have no example

- "The answer as it came is what gets saved when it is refused": no scenario where an answer with a lost colon is also
  rejected (broken numbering) and the saved rejected answer still holds `~sl:1.0~`. The code is right
  (`HandOver` gets `result.Text`, before the repair), and `StringTable.RejectedAnswer` covers the hook in general.
- Spec §3 A: the note counts a restored token "also on a line that is still refused afterwards". No example (for
  instance spec unit row 11 run as a batch: the note says `restored 1 broken token` and the line still falls back).

**Recommendation:** one scenario for the first claim under `StringTable.LostColon` (using the `RejectedAnswer`
steps); the second is a nit and can stay as prose.

### F4 — Low (process): an unrelated backlog entry is in the feature commit

`9477b14` adds "The job ETA stands still between chunks…" to `.doc/plans-issues.md`. The todo done note says that entry
was "uncommitted … left untouched", which no longer matches the history. The content is fine and the file is in spec
§2, so nothing breaks.

**Recommendation:** correct the done note in `todo.md` (the entry went in with `9477b14`), or keep it and mention it in
the PR description. Rewriting the commit is not worth it.

### F5 — Nit: one check walks the stored chunks twice

`CheckLinesAsync` loads the source once, as the spec asks, but `FindSuspects` and `FindTranslatedVia` each call
`EnsureSameLayout` and `StoredBatches`, so every stored chunk file is read and parsed twice per check. Compliant with
the spec (it promised one source load), and cheap next to the table parse. Only worth a change if "Check translation"
becomes slow on a large table.

## 4. Recommended Follow-ups

1. F1 manual check (before merge).
2. F2 scenario (one task, test only).
3. F3 first-claim scenario (one task, test only).
4. F4 done-note correction (doc only).

F5 needs no task.

## 5. As-built Diagrams

Part A as built: matches the spec diagram. The `closed n broken prefixes` note comes before the `restored n broken
tokens` note, and the rejected answer is handed over before the repair.

```plantuml
@startuml
start
:Model answer (result.Text);
:NumberedLines.CloseBentPrefixes;
if (NumberedLines.Parse succeeds?) then (yes)
else (no)
  :HandOver(RejectedAnswer with result.Text);
  if (salvage allowed?) then (yes)
    :NumberedLines.Salvage;
  else (no)
    :rethrow (retry / ask alone);
    stop
  endif
endif
if (closed > 0?) then (yes)
  :note "closed n broken prefix(es)";
endif
:format.RepairTokens(texts[i], line)\nfor every non-null line;
if (restored > 0?) then (yes)
  :note "restored n broken token(s)";
endif
:return answer with repaired lines;
:caller: TokenCheck / SuspectLines;
stop
@enduml
```

Part B as built: matches the spec diagram; the only detail the spec did not draw is that both queries walk the stored
chunks separately (F5).

```plantuml
@startuml
participant "ReviewTab" as UI
participant "ProjectService" as PS
participant "StringTableSource" as STS
database "Project folder" as PF

UI -> PS : CheckLinesAsync(project)
PS -> PF : TranslationSources.Load (once)
PS -> PF : RunManifest.Load (warnings)
PS -> STS : FindSuspects(store, warnings)
STS -> PF : EnsureSameLayout + StoredBatches
PS -> STS : FindTranslatedVia(store, warnings)
STS -> PF : EnsureSameLayout + StoredBatches
STS -> STS : LineWarnings.ParseTranslatedVia per entry
PS --> UI : CheckedLines(Suspects, TranslatedVia)
UI -> PS : SaveLineAsync(slug, chunk, line, text)
UI -> PS : CheckLinesAsync (refresh both tables)
@enduml
```
