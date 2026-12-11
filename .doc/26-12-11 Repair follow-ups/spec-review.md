# Spec review — Repair follow-ups

Reviewed: `001 issue.md`, `spec.md`, and the code the spec names (`IStringTableFormat`, `Rdr2StringTableFormat`,
`StringTableSource` incl. `BatchTranslator`, `LineWarnings`, `NumberedLines`, `TokenCheck`, `SupportingTexts`,
`ILineRepairer`, `TranslationSource`, `ProjectService`, `ReviewTab.razor`, `StringTable.feature`, the step classes,
`docs/user-guide.md`). Nothing was changed except this file.

## 1. Summary & verdict

**Verdict: needs changes** (small ones; no blocker). The design holds against the real code:

- Every model answer, in all three paths (batch, alone, via a supporting source), goes through
  `BatchTranslator.Request` (`StringTableSource.cs:453-480`), so one repair step after `Parse`/`Salvage` reaches
  `TokensDiffer` in `AskBatchAsync` (`:411`) and `AskAloneAsync` (`:442`).
- Repairing against the asked text is enough in the supporting path. `SupportingTexts.Usable` (`SupportingTexts.cs:178-183`)
  accepts a supporting text only when `TokenCheck.Check(...).Failure is null`, and that compares the sorted
  multisets of *structural* tokens (`TokenCheck.cs:20-29`). `~sl:1.0~` and `~sl:1.0:~` are different strings, so the
  colon form of every structural token is identical between primary and supporting text. The guarantee covers
  structural tokens only (see finding 9).
- `AnyToken` (`~[A-Za-z0-9_:.]*~`, `Rdr2StringTableFormat.cs:37`) matches `~sl:1.0:~`, `~sl:1.0~`, `~sl:~`, `~sl~`.
  `Regex.Matches` is non-overlapping and left to right, so adjacent tokens (`~z~~sl:0.0:3.5~`) are separate matches
  and "left to right" is well-defined.
- All 8 unit examples in §5 were counted by hand and are correct (details in section 3 below).
- Implementers/callers of the changed signatures: `IStringTableFormat` has one implementer (`Rdr2StringTableFormat`),
  `ILineRepairer` one (`StringTableSource`), `ProjectService.SaveLineAsync` one caller (`ReviewTab.razor:249`); no test
  fake implements them. §2 is complete for the files; it only misses the private ReviewTab methods that must change.
- Stored data: the existing run.json entries (28 lines in the German run) already have the exact `TranslatedVia`
  format and parse; no migration is needed.

What needs changing: two scenario/example formulations that cannot be written with the existing step vocabulary
(findings 1, 2), and a handful of gaps in rule 2's examples and the ReviewTab wiring.

## 2. Findings

### 1. Major — the list examples contain double quotes, but `ListArg` cannot hold them

§5, rule `TranslatedViaList`: item form `0001_0001 line 2: English "English Translation.xml"`. The step takes a
`ListArg`; `BookArgumentTransformations.ToList` accepts only `^"[^"]*"(, "[^"]*")*$`
(`BookArgumentTransformations.cs:25-29`), so an inner quote makes the step throw `FormatException`. (The existing
scenarios that show `translated via English "English Translation.xml"` use `TextArg`, which only strips the outer
quotes.) Fix: an item form without quotes, e.g. `0001_0001 line 2: English, English Translation.xml`, or
`0001_0001 line 2: English via English Translation.xml`. The wording is the user's; both are proposals.

### 2. Major — scenario 4 (restore via a supporting source) cannot be scripted with `the model cannot translate`

§5 scenario 4: "primary `~sl:1.0:~Bravo` cannot be translated, supporting `~sl:1.0:~Delta`, answer for it
`[1] ~sl:1.0~x`". `the model cannot translate {}` only makes the fake answer `no idea` for requests that contain the
text (`StringTableSteps.cs:425-431`); the answer for the supporting ask would then be `FakeLlmClient.Numbered`
(`hu ~sl:1.0:~Delta`), never `~sl:1.0~x`. No step answers a given text with a given line. It is writable with existing
steps through the queue, because a batch of one is asked alone right away (`StringTableSource.cs:283-284`) and a failed
ask uses `RetryPolicy.Attempts = 3` requests:

```gherkin
Given a string table project with the texts "~sl:1.0:~Bravo"
And the supporting source "English Translation.xml" in "English" with the texts "~sl:1.0:~Delta"
And the model then answers 3 times with the lines "no idea"
And the model then answers 1 time with the lines "[1] ~sl:1.0~x"
When the book is translated
Then batch 1 is stored as "[1] ~sl:1.0:~x"
And batch 1 has the warning "line 1: translated via English "English Translation.xml" (unnumbered line 1 of 1: "no idea")"
```

The spec should say this (one text, queued answers) instead of "cannot be translated", otherwise the task will hit it
in Phase 3. A new step ("the model answers {} when asked for {}") is the alternative, but the queue needs none.

### 3. Minor — rule `TranslatedViaList` states things no example tests

The description promises (a) refusal "when the batches changed since the run started", (b) "batch and line order",
(c) "a line that kept ... its source text is not listed". The six examples cover none of the three: example 4 is the
supporting-kept entry only, example 6 is the deleted batch only. Compare `StoredCheck`, which has a
"Changed batches refuse the check" scenario (`StringTable.feature`, StoredCheck rule). Add: a changed-layout refusal
(reuse `Given a chunk holds at most 1 word`, and the existing `Then the check is refused with`, or one new
`Then the list is refused with`), a two-batch / two-line ordering example, and a `source text kept` example.

### 4. Minor — `FindTranslatedVia` can index outside the batch

The spec yields "one line per warning entry that `ParseTranslatedVia` accepts". `LineWarnings.Entry` accepts any
`line [0-9]{1,9}:` (`LineWarnings.cs:73`), so an entry for line 0 or beyond `texts.Count` (hand-edited run.json,
a batch re-planned with the same hash is unlikely but a manual edit is not) would make `lines[line - 1]` throw and
take the whole Review tab down with a refused check. `FindSuspects` is safe because it iterates `texts`. Add to the
spec: an entry whose line is outside `1..texts.Count` is left out, with a rule example.

### 5. Minor — one line can be in both tables; ReviewTab edit state is shared

A translated-via line can also be a suspect (`SuspectLines.Check` runs on every stored line: `repeated`, or
`unchanged` for a name that stays). Then the same `(Chunk, Line)` is in both tables. `_editing` / `_editText`
(`ReviewTab.razor:136-137`) are single fields, so Edit on one row puts the row in the other table into edit mode and
both text areas bind the same field. The spec claim "its lines are not open and no Repair asks them" (§3 B) is also
not true for such a line (Repair would ask it again and, on success, replace its warning, which removes it from the
list: harmless, but the statement is wrong). Proposal: the edit key includes which table it is from (e.g.
`(bool Via, ChunkId, int)`), or say in §3 that both rows may open. Name the ReviewTab changes in §2 properly: the
private `Edit(SuspectLine)` and `SaveLineAsync(SuspectLine)` (`:237-261`) must take `(ChunkId, int, string)`; the
`_outcome` text after Save ("It is still listed") needs a via variant.

### 6. Minor — the load and the refusal path in ReviewTab

§3 B says the list is loaded "on Check translation, after a finished Repair or run, and after a saved line". All
three already go through `CheckAsync` (`ReviewTab.razor:184, 200, 258`), so it is one change: load both lists inside
`CheckAsync`. Two things the spec must add: (a) `CheckAsync`'s `catch` sets `_suspects = null` so that a refused check
leaves no old list (`:229-233`); the via list must be reset the same way, otherwise a refused layout leaves a table
of stale lines with Edit buttons. (b) Load both in one `ProjectService` call, or at least one `Task.Run`: each call
re-runs `TranslationSources.Load` (parses the whole RDR2 table) and re-reads every batch file; two separate calls
double that on every check of a 1400-batch project.

### 7. Minor — a chunk Save silently drops every translated-via entry of the chunk

`CheckEdit` (chunk-level Save, `StringTableSource.cs:85-102`) rebuilds the whole warning from token findings only, so
saving a chunk, even without touching a translated-via line, deletes all `translated via` entries of that chunk, and
the lines leave the new list. The spec says "an edited line loses the entry (`CheckLine` ...)" but not this. It is
consistent with today's behaviour (given-up entries go the same way), so it needs no code change, but state it in §4
and in the user guide, otherwise "the list is the stored warnings" reads as complete. Also §3 A should say `CheckEdit`
is not repaired either (`CheckLine` alone is named).

### 8. Minor — the restore is not limited to structural codes

§3 A restores "every token `~X:~` of the source". The issue is about subtitle timing (D1). Any `~foo:~` the source
holds would be restored too (harmless but beyond the request), and the degenerate source token `~:~` has the
colonless form `~~`, which `AnyToken` also matches (zero-length body), so any `~~` in a translation could be "restored".
Proposal: restore only when `StructuralToken` matches the source token `~X:~` (`^~(z|sl:[0-9:.]*|[0-9]+[A-Za-z]*)~$`
matches `~sl:1.0:~` and `~sl:~`; not `~foo:~`, not `~:~`).

### 9. Minor — the pairing guarantee the restore relies on is untested

The supporting-path scenario works only because a supporting text with a different colon form is refused by
`SupportingPairing`. The existing examples cover different numbers (`0.0:1.7` vs `0.0:1.4`), not the colon form. A
one-row guard makes the assumption explicit (row for `StringTable.SupportingPairing`):
`"0x1=~sl:1.0:~Hallo"` paired with `"0x1=~sl:1.0~Hello"` gives `(null)`. Also state in §3 that the guarantee is for
structural tokens only; non-structural ones may differ between the two texts (the restore handles them uniformly).

### 10. Minor — unit examples miss the cases the design was built for

Counting by hand, the 8 examples are right (see section 3), but none has *adjacent tokens with a restore*, nor a
restore that does not make the line pass. Proposed extra rows for `StringTable.LostColon`:

| source | answer | repaired | count |
|---|---|---|---|
| `"~z~~sl:1.0:~Hallo"` | `"~z~~sl:1.0~Szia"` | `"~z~~sl:1.0:~Szia"` | 1 |
| `"~sl:1.0:~A~sl:1.0:~B"` | `"~sl:1.0~X~sl:1.0:~Y"` | `"~sl:1.0:~X~sl:1.0:~Y"` | 1 |
| `"~sl:1.0:~A"` | `"~sl:1.0~X~sl:1.0~Y"` | `"~sl:1.0:~X~sl:1.0~Y"` | 1 |
| `"~sl:1.0:~A~sl:2.0:~B"` | `"~sl:1.0~X~sl:2.0~Y"` | `"~sl:1.0:~X~sl:2.0:~Y"` | 2 |
| `"~foo:~A"` | `"~foo~X"` | `"~foo~X"` | 0 |

The third row restores the first of two surplus tokens (left to right) and the line still fails (the second
`~sl:1.0~` stays): it pins the "left to right" and "min(missing, surplus)" wording. The last row is only needed if
finding 8 is accepted.

### 11. Nit — wording

- §3 A, "Only the last colon is restored: `~sl:0.03.5~` for `~sl:0.0:3.5~` stays as it is." That example has no
  trailing colon at all. Say: "A colon lost inside a code is not restored."
- Conditions 2 and 3 overlap: when the source has no `~X~` (condition 3), "the translation has more `~X~` than the
  source" (condition 2) just means "the translation has at least one `~X~`". One condition is enough.
- The note `restored n broken token(s)` is written for every restored token, also when the line is still refused
  (surplus, or another code dropped). Acceptable; say so in §4 ("Note spam") so nobody reads it as "the line passes".
- Scenario 2 says "two lines with one lost colon each" without texts; give them (e.g. `"~sl:1.0:~Alpha"`,
  `"~sl:2.0:~Beta"`, answer `"[1] ~sl:1.0~x\n[2] ~sl:2.0~y"`, note `restored 2 broken tokens`). It is writable as is.
- `IStringTableFormat.RepairTokens` could be a default interface method returning `(translation, 0)`, so a future
  format without the problem implements nothing. Optional; §3 says "or a no-op" already.
- §2 housekeeping: moving "Word, Markdown and plain text source files" to Done in `.doc/plans-issues.md` is not part
  of this request (it says so itself: "left over from PR #23"); fine, but it is outside the issue.
- `docs/user-guide.md` currently says "A line it then translates leaves the list, and its chunk gets the warning
  `translated via <Language>`" (Review a string table, "Why a line is listed"). That sentence becomes wrong with the
  new table; name it in §2.

## 3. The unit examples counted by hand

Rule: restore `min(missing ~X:~, surplus ~X~)`, only when the source has no `~X~`.

| # | source tokens | answer tokens | result | spec says | ok |
|---|---|---|---|---|---|
| 1 | `~sl:1.0:~` | `~sl:1.0~` | missing 1, surplus 1, restore 1 | 1 | yes |
| 2 | `~sl:~` | `~sl~` | restore 1 | 1 | yes |
| 3 | `~sl:1.0:~`, `~sl:2.0:~` | `~sl:1.0~`, `~sl:2.0:~` | 1.0: restore 1; 2.0: missing 0 | 1 | yes |
| 4 | 2 x `~sl:1.0:~` | 2 x `~sl:1.0~` | restore 2 | 2 | yes |
| 5 | `~z~`, `~sl:0.0:3.5~`, `~sl:1.0:~` | `~z~`, `~sl:0.0:3.5~` | `~sl:1.0:~` missing 1, surplus 0 | 0 | yes |
| 6 | `~sl:1.0~`, `~sl:1.0:~` | 2 x `~sl:1.0~` | source has `~sl:1.0~`: blocked | 0 | yes |
| 7 | `~sl:0.0:3.5~` (no `:~` token) | `~sl:0.03.5~` | nothing to restore | 0 | yes |
| 8 | `~sl:1.0~` (no `:~` token) | `~sl:1.0~` | nothing to restore | 0 | yes |

Scenario 1, 3, 5 of the Repair part check out too: scenario 1 stores `[1] ~sl:1.0:~x\n[2] y` with warning null
(`~sl:1.0:~` is structural, no format tokens differ), note `0001_0001: restored 1 broken token`; scenario 5 gives
`line 1: structural tokens differ` only (`~sl:1.0~` is structural, so no `format tokens differ`).

## 4. Step vocabulary

Existing and enough: `a string table project with the texts`, `the model then answers {int} time(s) with the lines`,
`the book is translated`, `the notes are`, `batch {int} is stored as`, `batch {int} has the warning`,
`batch {int} has the stored warning`, `line {int} of batch {int} is saved as`, `batch {int} is deleted`,
`the supporting source ... with the texts`, `the model cannot translate`, `the open lines are translated again`,
`a chunk holds at most {int} word(s)`, `the check is refused with`.

New phrases needed (each needs a reason in the task's done note):

- `When the tokens of {} are repaired against {}` and `Then the repaired answer is {} with {int} repaired`, for the
  unit table (modelled on `the bent prefixes of ... are closed`, `LinesArg` with `([\s\S]*)`).
- For rule 2: one `When` that calls `FindTranslatedVia` (e.g. `When the lines translated via a supporting source are
  listed`), then `Then the lines translated via a supporting source are {}` over a `ListArg` (finding 1), and a
  `refused` capture like `_checkRefusal` for the changed-layout example. The spec's single `Then` that runs the query
  itself would make the refusal example awkward.

## 5. Edge cases checked

- Null / empty: `Salvage` nulls are skipped (spec says so). An empty `warnings` dictionary or a missing run.json gives
  an empty list (as `FindSuspects`). OK.
- Whitespace: `Parse` trims each line before the repair; the repair is on the trimmed text. OK.
- Culture: ordinal only, restore is ASCII. OK.
- Concurrency: reads only; `AtomicFile` writes make a torn chunk unlikely; the spec's wording is fine.
- Error paths: refused layout is `InvalidOperationException` like the check (finding 6 for the UI side).
- Data on disk: existing `translated via` entries parse; already given-up lines go through "Translate open lines
  again" as the spec says; the repaired colon leaves no trace in the stored warning (only the run note), which D2
  accepts.
- Open questions: none left without a recommendation.

## 6. Proposed spec changes

Wording changes as diffs against `spec.md`. The rule texts stay the user's to edit.

```diff
 ### Rule: StringTable.LostColon
@@ §3 A
-- For every token `~X:~` of the source, `~X~` is its colonless form. Restore when all hold:
-  - the source has more `~X:~` than the translation;
-  - the translation has more `~X~` than the source;
-  - the source has no `~X~` at all (otherwise it is unclear which code the model meant).
+- For every structural token `~X:~` of the source (`IsStructural`), `~X~` is its colonless form. Restore when both hold:
+  - the source has more `~X:~` than the translation;
+  - the source has no `~X~` at all (otherwise it is unclear which code the model meant), and the translation has some.
 - Restore `min(missing ~X:~, surplus ~X~)` occurrences of `~X~` in the translation, left to right, each as `~X:~`.
-- Only the last colon is restored: `~sl:0.03.5~` for `~sl:0.0:3.5~` stays as it is.
+- A colon lost inside a code is not restored: `~sl:0.03.5~` for `~sl:0.0:3.5~` stays as it is.
```

```diff
 @@ §3 A, last paragraph
-the asked text is enough. Lines that `Salvage` set to null are skipped. ... `CheckLine` (a user's edit) does not call it.
+the asked text is enough (the pairing compares structural tokens, so their colon form is identical; the
+`StringTable.SupportingPairing` guard row pins it). Lines that `Salvage` set to null are skipped. ... `CheckLine` and
+`CheckEdit` (a user's edits) do not call it. The note counts restored tokens, also on a line that is still refused.
```

```diff
 @@ §3 B, FindTranslatedVia
-yields one line per warning entry that `ParseTranslatedVia` accepts, in batch and line order.
+yields one line per warning entry that `ParseTranslatedVia` accepts and whose line is within `1..texts.Count`,
+in batch and line order.
@@ §3 B, last ReviewTab paragraph
-`ReviewTab` loads it together with the suspect lines: on "Check translation", after a finished Repair or run
-(`OnChangedAsync`), and after a saved line.
+`ReviewTab` loads it in `CheckAsync`, together with the suspect lines (one `ProjectService` call, one source load),
+so it follows "Check translation", a finished Repair or run and a saved line; a refused check clears both lists.
@@
-It has no Accept: its lines are not open and no Repair asks them.
+It has no Accept. A line in both tables (a translated line that is also suspect) shows in both; its edit state
+belongs to the table it was opened in.
```

```diff
 @@ §4 Edge Cases, add
+- **Chunk Save**: saving a whole chunk rebuilds its warning from the token check, so the chunk's translated-via
+  entries (and its given-up entries, as today) are gone and its lines leave the list.
+- **Out-of-range entry**: a `translated via` entry for a line outside the batch is left out, not an error.
```

```diff
 @@ §5 Rule: StringTable.TranslatedViaList, examples
-item form `0001_0001 line 2: English "English Translation.xml"`):
+item form `0001_0001 line 2: English, English Translation.xml`; no quotes, a `ListArg` item cannot hold them):
@@
 4. A line that kept the English text (`English text kept from …`) → (none).
+4b. A line that kept its source text (`source text kept (…)`) → (none).
 5. The listed line saved by hand → (none).
 6. A deleted batch with a stored `translated via` warning → (none).
+7. Two batches, lines 3 and 1 of batch 2 and line 2 of batch 1 → listed as batch 1 line 2, batch 2 line 1, batch 2 line 3.
+8. A stored `translated via` entry for line 9 of a 2-line batch → (none).
+9. Batches re-planned since the run started → refused with "The chunks of the source changed since the run started".
```

```diff
 @@ §5 scenario 4
-4. An answer via a supporting source is repaired: primary `"~sl:1.0:~Bravo"` cannot be translated, supporting
-   `"~sl:1.0:~Delta"`, answer for it `"[1] ~sl:1.0~x"` → ...
+4. An answer via a supporting source is repaired: a one-text project `"~sl:1.0:~Bravo"`, supporting
+   `"~sl:1.0:~Delta"`; the model answers `"no idea"` 3 times (the primary fails), then `"[1] ~sl:1.0~x"` for the
+   supporting text → stored `"[1] ~sl:1.0:~x"` with the `translated via English …` warning.
```

```diff
 @@ §2 Affected Files, add / change
+- `tests/BookTranslator.Specs/Features/StringTable.feature` — also one guard row in `StringTable.SupportingPairing`:
+  `"0x1=~sl:1.0:~Hallo"` with `"0x1=~sl:1.0~Hello"` gives (null).
-- `src/BookTranslator.App/Components/ProjectTabs/ReviewTab.razor` — the new table, its load and refresh, edit.
+- `src/BookTranslator.App/Components/ProjectTabs/ReviewTab.razor` — the new table; `CheckAsync` loads and clears both
+  lists; `Edit` and `SaveLineAsync` take `(ChunkId, int)` instead of a `SuspectLine`; edit state per table.
-- `docs/user-guide.md` — the new list on the Review tab; the restored colon in the run notes.
+- `docs/user-guide.md` — the new list on the Review tab (and the sentence "A line it then translates leaves the
+  list, and its chunk gets the warning ..." in "Why a line is listed"); a chunk Save drops the entries; the restored
+  colon in the run notes.
```

Extra unit rows for `StringTable.LostColon` are in finding 10.
