# Spec review — Translation check

Reviewed: `001 Translation check.md`, `spec.md`, and the code the spec names (`StringTableSource.cs`, `NumberedLines.cs`,
`TokenCheck.cs`, `TranslationRun.cs`, `TranslationSource.cs`, `RunManifest.cs`, `RetryPolicy.cs`, `JobService.cs`,
`ProjectService.cs`, `ReviewTab.razor`, `JobPanel.razor`, `RunTab.razor`, `StringTableSteps.cs`, `RunSteps.cs`,
`StringTable.feature`). Date: 2026-12-10.

## Summary & verdict

**Needs changes (small) — then ready for Phase 2.**

**Status (2026-12-11):** all findings applied to `spec.md` (D5; S4 option (b); S12 as D6). Ready for Phase 2.

**Round 2 (2026-12-11):** a second review against `main` after PR 18 was merged; see the section at the end. No High
or Medium finding. All round 2 findings applied to `spec.md` and `todo.md` (D7; T1 option (a)). Ready for Phase 2.

The design is sound and matches D1–D4: one pure check, used in the run (`AskBatchAsync` / `AskAloneAsync`) and on stored
chunks (`ILineRepairer`), with no change to the prompt, the fingerprint, the batch plan or the chunk format. The job
slot reuse for `Repair` fits `JobService` as it is (`IsInteractiveBusy`, `Request`, `IsBusyWith` cover a new
non-`Full` kind without extra code). The rule IDs are new and do not clash; the existing rules `StringTable.BatchRetry`
and `StringTable.Fallback` stay true as worded.

No High finding. Five Medium findings: the spec sits on an unmerged branch (S1), the old-warning merge is not
specified precisely enough to implement or test (S2), the stored check has no layout guard (S3), lines that rightly
stay unchanged are flagged forever (S4, a decision for the user), and a repair holds the job slot for half an hour
(S5, to be stated).

| # | Severity | Area | Finding |
|---|---|---|---|
| S1 | Medium | Scope / process | Built on the uncommitted work of `bug/unclosed-line-prefix` (PR 18) |
| S2 | Medium | §3.3 `LineWarnings.Merge` | Splitting the old warning on `; ` is ambiguous; the new entry of a repaired line is not defined; no example |
| S3 | Medium | §3.3 / §3.4 `FindSuspects` | No `EnsureSameLayout`: a changed batch plan gives wrong findings |
| S4 | Medium | §4 | A line that rightly stays unchanged is listed and re-asked forever |
| S5 | Medium | §3.4 / §4 | A repair holds the interactive slot for the whole repair; a full run waits 20–30 minutes |
| S6 | Low | §3.4 | `needsModel` is always true for `Repair`: the engine starts even when nothing is suspect |
| S7 | Low | §3.1 | "Quotation marks and closing brackets" is not an exact character set |
| S8 | Low | §5 Suspect lines | Boundary examples missing (3 words, edge whitespace, equal is not echoed) |
| S9 | Low | §5 Steps | `batch {int} is edited to {}` cannot seed "one line missing"; it is refused |
| S10 | Low | §3.2 / §5 Run | A line both token-mismatched and suspect: which reason the note names; Run example 3 needs its sentence to differ from every source |
| S11 | Low | §3.3 / §4 | Retry counter during a repair: §4 and §3.3 disagree |
| S12 | Low | Wording | Reason `untranslated` collides with rule `StringTable.Untranslated`; `source text kept (untranslated)` reads circular |
| S13 | Info | §3.2 | Suspect answers are not handed to the rejected-answer diagnostics |
| S14 | Info | §6 | The repair diagram leaves out the layout check and how the chunks with suspects are found |
| S15 | Info | §3.3 | `RepairAsync(plan, ct, progress, …)` parameter order differs from `ExecuteAsync(plan, progress, ct, …)` |

## Findings

### S1 — Medium — Depends on the unmerged bug branch

The working tree is on `bug/unclosed-line-prefix` with uncommitted changes to `StringTableSource.cs`
(`NumberedLines.Salvage` with unclosed prefixes, the `Answer.Salvaged` reason), `NumberedLines.cs`,
`TranslationRun.cs`, `TranslationSource.cs`, `README.md`, `docs/images/string-table.svg`, `.doc/plans-issues.md` and
`StringTable.feature`. The spec describes `AskBatchAsync` with "the salvage reason" as it reads in that working tree.
Seven of the files in §2 are also touched by PR 18, so a branch cut from `main` today would conflict with it.

Proposed: state the dependency; Phase 2 cuts `bug/…`/`feature/translation-check` from `main` after PR 18 is merged.

```diff
 Not changed: the prompt, the run fingerprint, the stored chunk format, the batch plan (no drift for a started run),
 book projects.
+
+Depends on: the unclosed line prefix fix (`.doc/26-12-10 Unclosed line prefix bug/`, PR 18). The feature branch is
+cut from `main` after that PR is merged.
```

### S2 — Medium — `LineWarnings.Merge` needs an exact format

A chunk warning in `run.json` is one string: `line n: …` entries joined by `; ` (`TranslateAsync`, `CheckEdit`).
Merging means parsing it back. Splitting on `; ` alone is ambiguous: a fallback warning carries an exception message,
and `NumberedLines.Parse` puts a model excerpt into its message (`unnumbered line 1 of 1: "…"`), which can hold `; `.
The spec also does not say what the new entry of a repaired line is. And no example checks that a repaired line's old
entry is replaced (Repair example 2 checks only that an untouched line's entry stays).

Proposed:

```diff
-`LineWarnings.Merge(old, repairedLines, newEntries)` keeps the old `line n: …` entries of untouched lines, replaces
-those of repaired lines and orders by line number; null when nothing is left.
+`LineWarnings.Merge(old, repairedLines, newEntries)` splits the old warning at each `; ` that is followed by
+`line <n>: `, keeps the entries of untouched lines, drops those of repaired lines, adds the new entries and orders by
+line number; null when nothing is left. The new entry of a repaired line is made as in a run: the format-token warning
+of its answer, or `source text kept (<reason>)`; none when the answer is clean.
```

Add a Repair example:

| Given | Expected |
|---|---|
| texts "Das ist ein Test.", "Beta"; batch edited to `"[1] Das ist ein Test. ~s~ Ez teszt.\n[2] my Beta"` (source echoed, and warning `line 1: format tokens differ`) | stored `"[1] hu Das ist ein Test.\n[2] my Beta"`; warning (null) |

The point: a repaired line's old entry goes away.

### S3 — Medium — The stored check has no layout guard

`FindSuspects` maps stored chunks back to source texts by the batch plan. `CheckEdit` and `WriteOutput` call
`TranslationSources.EnsureSameLayout` first for exactly this reason; `TranslationRun.RepairAsync` does too (§3.3), but
`ProjectService.SuspectsAsync` → `FindSuspects` does not. After a chunk size change (drift not yet restored), `Check
translation` would compare lines with the wrong sources and list nonsense.

Proposed: `FindSuspects` calls `EnsureSameLayout` (it gets `ProjectPaths` from the source, as `CheckEdit` does), so the
Review tab shows `The batches changed since the run started; reset the run.` Add a Stored check example:

| Project state | Expected |
|---|---|
| translated, then the chunk size changed | refused with `The batches changed since the run started` |

### S4 — Medium — Lines that rightly stay unchanged never leave the list

§4 accepts that an English credit or a motto in a third language is asked 3 times and then kept with
`source text kept (untranslated)`. But the stored check flags it again at once, so: the list never gets empty, `Fix
flagged lines` stays enabled, and every later fix spends 3 more requests per such line. The manual check in §5
already expects this ("a second check lists only the lines that kept their source").

Options:

- **(a) Accept it** (as written). Simplest; the cost is 3 requests per such line per click, and a list that never
  empties.
- **(b) Remember the verdict in the warning.** A line whose current warning entry is exactly
  `source text kept (untranslated)` is listed as `kept before` and `Fix flagged lines` skips it. No new state: the
  warning in `run.json` already holds it. A hand edit clears the warning, so the line is checked normally again.

Recommendation: **(b)**. It needs one more example per rule (`StoredCheck`: listed as kept before; `Repair`: not
asked) and no new file. The user decides.

### S5 — Medium — A repair holds the job slot for 20–30 minutes

`Repair` uses the interactive slot like `Translate again`. For `Translate again` a full run steps aside for one
chunk; for a repair of ~760 lines it steps aside for 20–30 minutes (§4 "Time"), and the queue does not move. Nothing
is wrong with that, but the spec should say it, so the Phase 4 review does not report it as a surprise and the button
title can warn.

```diff
 - `JobService.Repair(slug)` requests a `JobKind.Repair` job through the same slot as `Translate again`: it is not
-  queued, a running full run steps aside after its current chunk and continues afterwards, and `Stop` stops it.
+  queued, a running full run steps aside after its current chunk and continues after the whole repair (for ~760
+  lines, 20–30 minutes), and `Stop` stops it.
```

### S6 — Low — The engine starts even when there is nothing to fix

§3.4 sets `needsModel` "as for `Retranslate`", which is always true. The list on the Review tab can be stale (computed
before a hand edit or another repair), so a click can start the engine for nothing. Proposed: `needsModel` for
`Repair` is "any suspect line", and `RepairAsync` with none returns at once with `Nothing to fix.` The Repair example
"nothing suspect → the model is not asked" already covers the Core part.

### S7 — Low — The sentence-end rule needs an exact set

"Removing … quotation marks and closing brackets" must name the characters, or the tests and the code will disagree
on `»…«` or `‚…‘`. Proposed: trailing `"`, `'`, `“`, `”`, `„`, `‘`, `’`, `«`, `»`, `‹`, `›`, `)`, `]`, `}` are removed,
then the last character is `.`, `!`, `?` or `…`. Add an example: `Er rief: »Lauf jetzt sofort!«` → untranslated.

### S8 — Low — Boundary examples

The Suspect lines table tests 2 words but not the boundary at 3 and 4. Add:

| Source | Translation | Result |
|---|---|---|
| `Das ist gut.` | the same | (none): 3 words |
| `Ich bin gleich zurück.` | `Ich bin gleich zurück.` with a trailing space in the source | untranslated (compared trimmed) |
| `Das ist ein Test.` | `Ein Test. Das ist ein Test.` | (none): does not start with the source |
| `Komm mit mir.` | `Komm mit mir. -> Gyere velem.` | source echoed (3 words, the lower bound) |

(`translation equals source` is not echoed because it is not longer: rows 1–4 of the spec already cover it.)

### S9 — Low — The seeding step for "one line missing"

§5 says `batch {int} is edited to {}` "seeds the stored defects". It goes through `TranslationSources.SaveEdit`, which
refuses a missing line (`missing 2`, see `StringTable.ReviewSave`). The Stored check row "batch 1 stored with one line
missing" needs the existing `Given batch {int} is stored as {}`, as `StringTable.Untranslated` does.

```diff
-`the suspect lines are {}` (their result). `batch {int} is edited to {}` exists and seeds the stored defects.
+`the suspect lines are {}` (their result). `batch {int} is edited to {}` (after `the book is translated`) seeds a
+defect with its warning; `batch {int} is stored as {}` seeds an unreadable batch.
```

### S10 — Low — Reasons in the batch note

§3.2 joins "the salvage reason, `structural tokens differ`, and the distinct suspect reasons". It does not say whether
a line that has differing tokens is also checked for suspects (it is asked again either way). Proposed: suspect
reasons come only from lines that are not already gaps or token mismatches, so each line adds one reason.

Run example 3 ("three 4-word texts; once the same sentence on all three lines") must use a sentence that differs from
every source, or line 1 is `untranslated` first and the note reads `(untranslated; repeated)`. Name the texts in the
row.

### S11 — Low — Retries during a repair

§4 says "failed attempts of suspect lines raise the run's retry count". §3.3 does not say `RepairAsync` updates
`run.json`'s `Retries`, and `RetranslateAsync` does not (it passes `() => { }`). Proposed: scope the §4 line to "In a
run"; a repair, like `Translate again`, does not change the run's retry count.

### S12 — Low — The word "untranslated"

The rule `StringTable.Untranslated` already means "not translated yet, keeps its source text". The new reason reuses
the word for a different thing, and the fallback warning becomes `source text kept (untranslated)`. Proposed reason
text: `unchanged` (`source text kept (unchanged)`, note `asking 3 strings one by one (unchanged)`). The constant name
can stay. Wording is the user's: proposal only.

### S13 — Info — No rejected-answer file for suspect answers

A suspect answer fails after `Request` has parsed it, so it is not handed to `OnRejected` (same as a token mismatch
today). The note and the final warning are the only trace. Fine for this feature; say it in §3.2 so Phase 4 does not
flag it.

### S14 — Info — Repair diagram

The sequence diagram starts the loop "each chunk with suspect lines" without showing where they come from. Add
`Run -> Source : EnsureSameLayout, FindSuspects` before the loop, to match §3.3.

### S15 — Info — Parameter order

`TranslationRun.RepairAsync(plan, ct, progress, notes, rejected)` vs `ExecuteAsync(plan, progress, ct, yieldAt, notes,
rejected)`. Proposed: `RepairAsync(plan, progress, ct, notes, rejected)`.

## Checked and fine

- **Completeness of §2:** `IsInteractiveBusy`, `Request`, `IsBusyWith`, `ReviewTab` Save (`IsBusyWith`) and the
  Output/Run tabs all treat any non-`Full` kind correctly with no change; `RunTab.razor` (`Kind != Full`) needs none.
  `JobPanel.razor` is listed for the yielding text. No caller of `ITranslationSource` or `IChunkTranslator` changes.
- **Consistency with D1–D4:** D1 (only suspect lines, hand edits of good lines untouched) — §3.3; D2 — §3.2 and
  §3.4; D3 — §3.1 rule 1; D4 — §5.
- **Existing rules:** `StringTable.BatchRetry` and `StringTable.Fallback` stay true as worded. Existing scenarios use
  1–2 word texts and the `hu <text>` default answer, so none should turn suspect; Phase 3 confirms with the full run.
- **Concurrency:** a stopped repair loses only the chunk in progress (chunks and `run.json` are saved per chunk); a
  full run that stepped aside reloads `run.json` when it starts again, so it does not overwrite the repair's warnings.
- **Null safety:** salvaged gaps are null and skipped (§4).
- **Diagram 1** matches §3.2.

---

# Round 2 — against `main` after PR 18

Reviewed: `spec.md` (with the round 1 changes), `todo.md`, `001 Translation check.md`, and the code on
`feature/translation-check` at `9e543d3` (PR 18 merged): `StringTableSource.cs`, `NumberedLines.cs`, `TokenCheck.cs`,
`Rdr2StringTableFormat.cs`, `TranslationRun.cs`, `TranslationSource.cs`, `RunManifest.cs`, `ChunkStore.cs`,
`RetryPolicy.cs`, `JobService.cs`, `ProjectService.cs`, `ReviewTab.razor`, `StringTableSteps.cs`, `RunSteps.cs`,
`Fakes.cs`, `StringTable.feature`, `Run.feature`. Date: 2026-12-11.

## Summary & verdict

**Ready for Phase 2 after small changes.** Round 1's findings S1–S15 are all in `spec.md`, and the spec now matches
the merged code: `AskBatchAsync` has the salvage reason as §3.2 says, `RetranslateAsync` passes `() => { }` for the
retry count, `EnsureSameLayout` and `SaveEdit` work as §3.3 assumes, and every example of §5 gives the stated result
when traced through the code and the `hu <text>` fake.

Six Low findings and three Info notes. Two of them touch the `kept before` marker of D5: a repeated line can never get
it (T1), and it is wider and more fragile than its wording says (T2, T3). One makes the conditional new step of §5
unconditional (T4).

| # | Severity | Area | Finding |
|---|---|---|---|
| T1 | Low | §4 / §5 manual check | A line that stays `repeated` after a fix is listed forever; the manual check expects an empty list |
| T2 | Low | §3.3 / rule `StoredCheck` | `kept before` also covers source text kept in a run, not only after a failed fix |
| T3 | Low | §3.3 | A hand Save of any line clears the `kept before` mark of every line of that chunk |
| T4 | Low | §5 Repair / Steps | `Merge`'s order and `Parse`'s `; ` rule have no example; the stored-warning step is needed anyway |
| T5 | Low | §3.2 | Do gap and token-mismatch lines count toward `repeated`? |
| T6 | Low | §5 Run | Run row 4 checks the fallback, but not that the note and the retry notes name `unchanged` |
| T7 | Info | §5 Steps | A Repair scenario seeds answers after `When`: needs an explicit `Given` keyword; request counts include the run's |
| T8 | Info | §3.3 | `RepairAsync` with a trial plan is not defined |
| T9 | Info | Process | Phase 2 is half done: `todo.md` and the branch exist, the folder is uncommitted, no draft PR or version marker |

## Findings

### T1 — Low — A repeated line never leaves the list

`kept before` is given only to `unchanged` lines (D5). A line flagged `repeated` is fixed by asking it alone, and an
answer to one line alone is never refused as repeated (§3.2). If the alone answers of three such lines are again the
same sentence (rare, but possible for near-identical sources), the stored check lists them again, they are not
`kept before`, `Fix flagged lines` stays enabled, and every click asks them again. The same cannot happen to
`source echoed`: an echoed alone answer fails, the source text is kept, and the line becomes `unchanged` and
`kept before`, or stops being suspect.

The manual check in §5 expects "a second check lists only lines marked kept before, and `Fix flagged lines` is then
disabled", which such a line would break.

Options:

- **(a) Accept and say so** (recommended). Rare, harmless, costs one request per line per click, and the user sees
  the lines in the list.
- **(b) Mark it too.** `RepairAsync` checks the repaired chunk once more and gives a still-repeated line the warning
  `line n: repeated after a fix`, which `FindSuspects` treats as `kept before`. A new warning text and two more
  examples, for a case not seen in the 1407 chunks.

```diff
 - **A name list in one batch** translated to the same 3-word phrase three times: asked again alone; alone a line
   cannot be "repeated", so a good answer is accepted.
+- **Repeated again after a fix**: if the alone answers are again the same sentence, the stored check lists the lines
+  again; they are never `kept before`, so each `Fix flagged lines` asks them once more.
```

```diff
-lines` runs with the progress and `Stop` visible; a second check lists only lines marked kept before, and `Fix flagged
-lines` is then disabled; a resumed run logs `(unchanged)` or `(repeated)` notes when it meets one.
+lines` runs with the progress and `Stop` visible; a second check lists only lines marked kept before (and, rarely,
+repeated lines whose alone answers are again the same), and with only kept-before lines `Fix flagged lines` is
+disabled; a resumed run logs `(unchanged)` or `(repeated)` notes when it meets one.
```

### T2 — Low — `kept before` is wider than its wording

§3.3 marks a line `kept before` when its reason is `unchanged` and its warning entry starts with `source text kept (`.
That entry is also written by a run for any failure of a line asked alone, for example
`source text kept (structural tokens differ)` or `source text kept (unnumbered line 1 of 1: "no idea")`
(`StringTable.Fallback`). Such a line was never asked because it looked untranslated, yet `Fix flagged lines` skips it.

This is the right behaviour: the model already failed three times on that line, and a narrower test (only
`source text kept (unchanged)`) would let an echoed line that fell back (`source text kept (source echoed)`) be asked
again forever. But the rule and the docstring say "after a fix", which is not what the code will do.

```diff
-/// <summary>KeptBefore: the line is its source and already kept its source text after a failed fix.</summary>
+/// <summary>KeptBefore: the line is its source and already kept its source text with a warning, in a run or a fix.</summary>
```

Rule wording (the user's; proposal only):

```diff
-  reason, and marks an unchanged line that already kept its source text after a fix as kept before; a batch that is
+  reason, and marks an unchanged line that already kept its source text with a warning as kept before; a batch that is
```

### T3 — Low — A hand Save clears the mark of the whole chunk

§3.3 says "A hand edit of the line clears the warning, so it is checked normally again." `SaveEdit` replaces the
chunk's whole warning with what `CheckEdit` finds, and `CheckEdit` only finds token differences. So saving an edit of
any line of a chunk drops the `source text kept (…)` entry of every line in it, and the next `Fix flagged lines` asks
those lines again (3 requests each, then they are kept before again). Nothing is lost; it costs requests. It is the
behaviour of `SaveEdit` today and needs no change, only the right sentence.

```diff
-is `unchanged` and its warning entry starts with `source text kept (`: a fix already gave up on it (D5). A hand edit of
-the line clears the warning, so it is checked normally again.
+is `unchanged` and its warning entry starts with `source text kept (`: a run or a fix already gave up on it (D5).
+Saving a hand edit replaces the chunk's warning with the token findings of the edit, so every line of that chunk loses
+the mark and is asked again by the next fix.
```

### T4 — Low — Two `LineWarnings` behaviours without an example

`todo.md` task 2 leaves `Parse` and `Merge` to the Repair scenarios. Two of their rules are not reached by any row:

- **Order:** no row has a new entry and a kept entry together, so ordering by line number is not checked.
- **`; ` inside an entry:** the reason `Parse` splits only before `line <n>: ` (round 1, S2) has no example.

Proposed: change Repair row 4 to use the texts of row 2, which checks the order at no cost, and add one row for the
`; `:

| Given | Expected |
|---|---|
| texts "Das ist ein Test.", "~1~ Beta"; batch edited to `"[1] Das ist ein Test.\n[2] y"`; the model then answers 3 times `"[1] Das ist ein Test."` | stored line 1 is the source; warning `line 1: source text kept (unchanged); line 2: structural tokens differ` |
| texts "Das ist ein Test.", "Beta"; batch 1 stored as `"[1] Das ist ein Test.\n[2] Beta"` with the warning `line 2: source text kept (unnumbered line 1 of 1: "a; b")` | line 1 fixed; warning stays `line 2: source text kept (unnumbered line 1 of 1: "a; b")` |

The second row cannot be seeded by a run and an edit: the edit would clear the line 2 entry (T3). So the step
`batch {int} has the stored warning {}` (Given) is needed for it, with that reason; it is no longer "only if no
existing step writes one". It also seeds the `kept before` row of Stored check and Repair row 5. (Those two could be
seeded by a run instead, as Run row 4 produces exactly that state; with the step needed anyway, the shorter seed
wins.)

```diff
-warning without an edit: if no existing step writes one, a new `batch {int} has the stored warning {}` (Given), with
-that reason.
+warning without an edit, and an edit would clear the warnings of the other lines (§3.3), so a new
+`batch {int} has the stored warning {}` (Given) writes it into `run.json`.
```

`todo.md` task 5 then drops "only if no existing step can write a warning without an edit".

### T5 — Low — What counts toward `repeated` in a run

§3.2 says the suspect check "looks only at lines that are neither gaps nor token mismatches". For `unchanged` and
`echoed` that is clear. For `repeated` it can mean two things: the other lines are passed as null (so they do not count
toward the 3), or they count but are not flagged. Example: three lines with the same sentence, one of them with a lost
structural token. In the first reading the other two are kept (only 2 left); in the second all three are asked alone.

Proposed: pass them as null, as gaps already are; `Check` needs no special case, and the token-mismatched line is
asked alone anyway. A sentence in §3.2:

```diff
 `BatchTranslator.AskBatchAsync`: `again` = gaps ∪ token mismatches ∪ suspect lines, in index order. The suspect check
-looks only at lines that are neither gaps nor token mismatches, so each line adds one reason.
+looks only at lines that are neither gaps nor token mismatches (it gets null for them, so they do not count toward
+`repeated`), so each line adds one reason.
```

No new example needed; the case is rare and either reading is safe.

### T6 — Low — Run row 4 does not show the reason of the retries

Run row 4 (a batch of one, 3 times the source) checks the stored text, the warning and 2 retries. The retry notes are
where the user sees why: `0001_0001: retry 1 (unchanged)`, `0001_0001: retry 2 (unchanged)`. Adding them to the row
checks that `AskAloneAsync` throws with the reason text, not a generic one, with an existing step (`the notes are {}`).

```diff
-| "Das ist ein Test."; 3 times `"[1] Das ist ein Test."` | asked 3 times; stored `"[1] Das ist ein Test."`; warning `line 1: source text kept (unchanged)`; 2 retries |
+| "Das ist ein Test."; 3 times `"[1] Das ist ein Test."` | asked 3 times; stored `"[1] Das ist ein Test."`; warning `line 1: source text kept (unchanged)`; notes `0001_0001: retry 1 (unchanged)`, `0001_0001: retry 2 (unchanged)`; 2 retries |
```

### T7 — Info — Writing the Repair scenarios

Repair rows 1–4 translate first, then edit, then queue the model's answers for the repair. `the model then answers …`
is a `Given` binding; after `When` steps it needs an explicit `Given` keyword (an `And` would be a `When` and find no
binding). `Run.feature` line 104 already does this. And `the model was asked {int} times` counts the run's requests
too, so "one more request" in the table is written as a total in the scenario (2 texts in one batch: 1 for the run,
then 1 per repaired line).

### T8 — Info — A repair of a trial

`TranslationRun.RepairAsync(plan, …)` takes a `RunPlan`, which can be a trial; `run.json` and its warnings belong to
the full run only. `JobService` always builds a full plan, so nothing breaks today. Proposed: one sentence in §3.3,
"a trial plan is refused", as `ExecuteAsync` refuses a full run from scratch.

### T9 — Info — Phase 2 is half done

`todo.md` exists and the branch `feature/translation-check` is cut from `main` after PR 18 (`9e543d3`), but the feature
folder is untracked: no commit, no draft PR, no `.version/pr-<N>`. Once the accepted findings are in `spec.md` and
`todo.md`, Phase 2 finishes with the commit, the push and `gh pr create --draft` (each approved first).

## Checked and fine (round 2)

- **Round 1 applied:** S1 (dependency, now met), S2 (`LineWarnings`), S3 (`EnsureSameLayout` in `FindSuspects`), S4
  (`kept before`), S5 (slot note), S6 (`needsModel`), S7 (character set), S8 (boundary rows), S9 (seeding), S10 (one
  reason per line, Run row 3 texts differ from the sentence), S11, S12 (`unchanged`), S13, S14 (diagram), S15.
- **Examples traced:** Suspect lines rows with tokens: `~sl:1.0~` is an RDR2 token (`~[A-Za-z0-9_:.]*~`), so it is
  removed before the sentence-end test; `~s~` in Repair row 3 is a format token, so the edit warns
  `format tokens differ` and the line is also echoed. Run rows 1–3: the `hu <text>` default never equals or starts
  with its source, so no existing scenario turns suspect (their texts are 1–2 words anyway).
- **Engine failure:** `AskAloneAsync` catches only `BadAnswerException`, so a lost engine during a repair leaves the
  chunk in progress unwritten and the restart checks again (§4).
- **Stop:** `ExecuteJobAsync` reports `Stopped.` for a cancelled interactive job; the chunks already written stay.
- **Review tab:** it reloads when the project's job ends (`OnChangedAsync`), the hook the list needs to be computed
  again.
