# Spec — Translation check

Request, evidence and decisions D1–D14: `001 Translation check.md`. Spec review: `spec-review.md` (all findings of
both rounds applied, D5 and D7).

## 1. Context & Goal

A string table batch is accepted when its numbering and its structural tokens are right. A line left in the source
language, a line with the source repeated in front of its translation, or one sentence standing for many sources
passes both checks and is stored without a warning (about 760 lines in 1407 chunks of the RDR2 run).

Goal: one pure check that names such **suspect lines**, used in two places:

- **During a run:** a suspect line of a batch answer is asked again alone, like a line with differing tokens today.
- **For stored chunks:** the Review tab of a string table project lists the suspect lines (`Check translation`) and
  asks only those again (`Translate open lines again`).

A suspect line can be right (a company name, one sentence that several sources rightly share). The user can
**accept** such a line (D8): it stays on the list, marked, and is not asked again while its translation stays the same.

Not changed: the prompt, the run fingerprint, the stored chunk format, the batch plan (no drift for a started run),
book projects.

Depends on: the unclosed line prefix fix (`.doc/26-12-10 Unclosed line prefix bug/`, PR 18). The feature branch is
cut from `main` after that PR is merged.

## 2. Affected Files

Core:
- `src/BookTranslator.Core/StringTables/SuspectLines.cs` — **new**: the check.
- `src/BookTranslator.Core/StringTables/LineWarnings.cs` — **new**: formats, parses and merges the per-line warnings
  of a chunk.
- `src/BookTranslator.Core/Translation/ILineRepairer.cs` — **new**: the interface, `SuspectLine`, `ChunkRepair`,
  `RepairResult`.
- `src/BookTranslator.Core/StringTables/StringTableSource.cs` — **modify**: implements `ILineRepairer`;
  `BatchTranslator` uses the check in `AskBatchAsync` and `AskAloneAsync`, and `LineWarnings` in `TranslateAsync`.
- `src/BookTranslator.Core/Translation/TranslationRun.cs` — **modify**: `RepairAsync`.
- `src/BookTranslator.Core/StringTables/AcceptedLines.cs` — **new** (D8): the accepted translations of a project.
- `src/BookTranslator.Core/Projects/ProjectPaths.cs` — **modify** (D8): `AcceptedJson`.
- `src/BookTranslator.Core/Translation/TranslationSource.cs` — **modify** (D12): `TranslationSources.SaveLine`.

App:
- `src/BookTranslator.App/Services/JobService.cs` — **modify**: `JobKind.Repair`, `Repair(slug)`, the branch in
  `RunAsync`, drift check as for `Retranslate`, `needsModel` from the suspect lines, the "already running" message.
- `src/BookTranslator.App/Services/ProjectService.cs` — **modify**: `SuspectsAsync(project)`.
- `src/BookTranslator.App/Components/ProjectTabs/ReviewTab.razor` — **modify**: the two buttons and the list.
- `src/BookTranslator.App/Components/Shared/JobPanel.razor` — **modify**: the yielding text names the repair.
- `src/BookTranslator.App/Services/Plural.cs` — **new** (review F7): singular and plural counts.
- `src/BookTranslator.App/wwwroot/app.css` — **modify** (D13): the sticky error box and the height of the list.

Tests:
- `tests/BookTranslator.Specs/Features/StringTable.feature` — **modify**: four new rules (§5).
- `tests/BookTranslator.Specs/Steps/StringTableSteps.cs`, `tests/BookTranslator.Specs/Steps/RunSteps.cs` —
  **modify**: the new steps.
- `tests/BookTranslator.Specs/Steps/BookArgumentTransformations.cs` — **modify** (D10): `Unescape` knows `\u00A0`.
- `.doc/rules-overview.md` — regenerated.

Docs:
- `README.md` — the string table section and the Review step.
- `docs/images/string-table.svg` — the check box of the flow.
- `docs/user-guide.md` — **new**: the user's guide (a docs commit of its own).
- `.doc/plans-issues.md` — the backlog entry points to this folder.

## 3. Architecture & Data Flow

### 3.1 `SuspectLines` (pure, D3)

```csharp
public static class SuspectLines
{
    public const string Unchanged = "unchanged";
    public const string SourceEchoed = "source echoed";
    public const string Repeated = "repeated";

    /// <summary>One entry per line: why it is suspect, or null. A null translation is skipped.</summary>
    public static IReadOnlyList<string?> Check(
        TokenRules rules, IReadOnlyList<string> sources, IReadOnlyList<string?> translations);
}
```

Source and translation are compared trimmed and ordinal, with every run of whitespace (a no-break space U+00A0
included) made one plain space (D10): the RDR2 source holds no-break spaces that the model gives back as plain ones.
The same holds when translations are grouped for **repeated**. Words are counted by `TokenCheck.CountWords` (tokens do not
count). A line gets the first reason that applies, in this order:

1. **Unchanged:** translation equals source, the source has 4 or more words, and it ends like a sentence: after
   removing tokens, then trailing whitespace and the characters `"` `'` `“` `”` `„` `‘` `’` `«` `»` `‹` `›` `)` `]`
   `}`, the last character is `.`, `!`, `?` or `…`.
2. **Source echoed:** the translation starts with the source and is longer, and the source has 3 or more words.
   "Starts with", not "contains": a name inside a good translation (`Die Hütte der hungernden Kinder`) is not an
   echo. A translation equal to its source is not longer, so it is never echoed.
3. **Repeated:** the translation has 3 or more words and 3 or more lines of the batch have the same translation. The
   sources of a batch are distinct already.

The check knows no language and no file format beyond `TokenRules`.

### 3.2 During a run

`BatchTranslator.AskBatchAsync`: `again` = gaps ∪ token mismatches ∪ suspect lines, in index order. The suspect check
looks only at lines that are neither gaps nor token mismatches (it gets null for them, so they do not count toward
`repeated`), so each line adds one reason. The reason of the note
joins, with `; `, the salvage reason, `structural tokens differ`, and the distinct suspect reasons in the order of
§3.1, for example `asking 22 strings one by one (unchanged; repeated)`.

`BatchTranslator.AskAloneAsync`: after the token check, a suspect answer (unchanged or echoed; one line cannot be
repeated) throws `NumberedLinesException(reason)`. The existing retry and fallback apply: at most 3 attempts, then the
source text is kept with `line n: source text kept (unchanged)`.

A suspect answer fails after `Request` has parsed it, so, like a token mismatch, it is not handed to `OnRejected`: the
note and the final warning are its only trace.

### 3.3 Stored chunks

```csharp
/// <summary>KeptBefore: the line is its source and already kept its source text with a warning, in a run or a fix.</summary>
public sealed record SuspectLine(ChunkId Chunk, int Line, string Reason, string Source, string Translation,
                                 bool KeptBefore, bool Accepted)
{
    /// <summary>A repair asks for it.</summary>
    public bool Open => !KeptBefore && !Accepted;
}

public sealed record ChunkRepair(string Text, string? Warning, int Asked, int Failed);

public sealed record RepairResult(int Chunks, int Lines, int Failed);

/// <summary>A source whose stored translations can be checked and fixed line by line.</summary>
public interface ILineRepairer
{
    /// <param name="warnings">The chunk warnings of <c>run.json</c>, chunk id to warning text.</param>
    IReadOnlyList<SuspectLine> FindSuspects(ChunkStore store, IReadOnlyDictionary<string, string> warnings);

    Task<ChunkRepair> RepairAsync(ChunkJob job, string stored, string? warning, CancellationToken ct);
}
```

`StringTableSource` implements it. `FindSuspects` first calls `TranslationSources.EnsureSameLayout` (as `CheckEdit` and
`WriteOutput` do), so a changed batch plan is refused with `The batches changed since the run started; reset the
run.` It skips a batch that is missing or whose numbered lines do not parse. A line is **kept before** when its reason
is `unchanged` and its warning entry starts with `source text kept (`: a run or a fix already gave up on it (D5, D7).
Saving a hand edit replaces the chunk's warning with the token findings of the edit, so every line of that chunk loses
the mark and is asked again by the next fix.

`RepairAsync` parses the stored text, asks each open suspect line (neither kept before nor accepted, §3.5) with `AskAloneAsync`, puts the
answer (or, after 3 failed attempts, the source text) in its place and returns the whole chunk. Other lines are not
changed (D1). A stored text whose numbered lines no longer parse is returned with `Asked` 0, and so is a chunk whose
file is gone: neither is written or counted, and the total shrinks with it.

`LineWarnings`:

- `Format(entries)` joins `line n: …` entries with `; `; null when there are none. `TranslateAsync` uses it.
- `Parse(warning)` splits a chunk warning at each `; ` that is followed by `line <n>: `, so a `; ` inside a quoted
  model excerpt does not split it.
- `Merge(old, repairedLines, newEntries)` keeps the parsed entries of untouched lines, drops those of repaired lines,
  adds the new entries and orders by line number; null when nothing is left. The new entry of a repaired line is made
  as in a run: the format-token warning of its answer, or `source text kept (<reason>)`; none when the answer is clean.

`TranslationRun.RepairAsync(plan, progress, ct, notes, rejected)`: refuses a trial plan (`run.json` and its warnings
belong to the full run), loads the source (refuses one that is not an `ILineRepairer`), runs `FindSuspects` (which checks the layout), then for each chunk with suspect lines that are not
kept before and not accepted, in order: repair, write the chunk, update and save its warning in `run.json`, report progress (completed
and total count those chunks). It does not change the run's retry count, like `RetranslateAsync`. With nothing to fix
it returns at once with an empty result. The note of a chunk reads as in a run: `asking 2 strings one by one
(unchanged)`. Each chunk is saved as soon as it is done, so a stopped or restarted repair continues by checking again:
no state of its own.

**One line by hand (D12).** `ILineRepairer.CheckLine(chunk, stored, warning, line, text)` puts the trimmed text in the
place of that line and returns the whole chunk. It refuses a line break, an empty text, a character XML cannot hold, a
chunk whose numbered lines are broken and a changed batch plan, each as `Not saved, …` or the layout message. The token
findings of the new text replace the entry of that line (`LineWarnings.Merge`); the entries of the other lines stay,
unlike a `Save` of the whole chunk. `TranslationSources.SaveLine` writes the chunk and its warning to `run.json`.

### 3.4 App

- `JobService.Repair(slug)` requests a `JobKind.Repair` job through the same slot as `Translate again`: it is not
  queued, a running full run steps aside after its current chunk and continues after the whole repair (for ~760
  lines, 20–30 minutes), and `Stop` stops it. The button's title says so.
- `needsModel` for `Repair` is true only when there is an open suspect line, so a stale list does not
  start the engine for nothing.
- The outcome message: `Fixed 58 chunks: 761 lines asked again, 12 kept their source text.`; with nothing to fix:
  `Nothing to fix.`
- `ProjectService.SuspectsAsync(project)` reads the warnings of `run.json` and runs `FindSuspects` on a worker thread.
- Review tab, string tables only: `Check translation` shows `761 suspect lines in 58 chunks (749 open, 12 translation failed)` and a
  list (chunk, line, reason, source, translation, `translation failed`); clicking a chunk selects it. `Translate open lines again` is
  disabled when no line is open (§3.5), or while an interactive job runs. When the job ends the
  list is computed again. The tab's hint already says to rebuild the output; a repair does not write it, like
  `Translate again`.

- Edit in the list (D12): `ProjectService.SaveLine` refuses while a job runs for the project, as `Save` does. One row
  is edited at a time. After a save the list is checked again without being emptied first.
- Feedback (D13): next to the buttons stands what happens now (`Checking…`, `Saving…`, the progress of the
  translation, or why it waits), else the last outcome; the summary ends with the time of the check. The buttons are
  disabled while a check or a save runs. The tab's error box stays at the top of the window when the tab is scrolled.
- Chunk button of the list (D14): the opened chunk gets the focus, which scrolls it into view.

### 3.5 Accepted lines (D8)

```csharp
/// <summary>accepted.json: source text to the translation the user accepted for it.</summary>
public sealed class AcceptedLines
{
    public static AcceptedLines Load(ProjectPaths paths);
    public bool Contains(string source, string translation);   // both ordinal, as stored
    public static void Accept(ProjectPaths paths, string source, string translation);
    public static void Undo(ProjectPaths paths, string source);
}
```

- The key is the source text: a string table translates each distinct text once, so it is unique and independent of the
  batch plan. The value makes the acceptance stop applying when the translation changes (hand edit, `Translate again`),
  and a hand `Save` of another line of the chunk does not touch it.
- It is a file of its own, not part of `run.json`: a running full run rewrites `run.json` from memory, which would
  lose a click, and a hand `Save` replaces a chunk's warning.
- `FindSuspects` and `RepairAsync` load it and set `SuspectLine.Accepted`. `RepairAsync` loads it for each chunk, so a
  line accepted during a repair is skipped if its chunk is not done yet. A chunk with nothing left to ask when its turn
  comes is not written and not counted.
- `Accept` and `Undo` read, change and write the whole file under one lock, with the atomic write of `Json.Write`.
- App: `ProjectService.Accept` and `ProjectService.Undo` call them, also while a job runs (no job writes the file).
  Review tab: each row has `Accept` or `Undo`; an accepted row reads `accepted` (also when its translation failed); the
  summary reads `761 suspect lines in 58 chunks (746 open, 12 translation failed, 3 accepted)`, and an accepted line is not counted as
  translation failed. What §3 and §4 call `kept before` is what the user reads as `translation failed` (D9). `Translate open lines again` is disabled when no line is open. A click changes its row only; the list is not
  computed again.
- A run does not read the file: it translates only chunks that have no stored translation.

SOLID: the check is one pure function with one job; `ILineRepairer` is separate so that book sources need not
implement it; `TranslationRun` keeps owning files and the manifest, the string table source owns lines and prompts;
`LineWarnings` is the one place that knows the warning text format.

## 4. Edge Cases & Risks

- **A line that is rightly unchanged** (an English credit, a motto in a third language) and looks like a sentence: asked
  again, 3 attempts, then the source is kept with a warning. From then on it is listed as kept before and not asked
  again (D5).
- **Left German but not a sentence** (song lines ending with a comma, short labels): not flagged (D3).
- **A hand edit that is suspect**: `Translate open lines again` overwrites it. The list is shown before the button is useful.
- **A line that still fails** keeps the source text, also when the stored line was echoed or repeated, as in a run.
- **False positive of "echoed"**: a translation that begins with a long name taken over unchanged. None in the 1407
  chunks; it would lose to the source text with a warning.
- **A name list in one batch** translated to the same 3-word phrase three times: asked again alone; alone a line
  cannot be "repeated", so a good answer is accepted.
- **Repeated again after a fix** (D7, T1 option (a)): if the alone answers are again the same sentence, the stored
  check lists the lines again; they are never `kept before`, so each `Translate open lines again` asks them once more.
- **A hand Save** of any line of a chunk drops the `kept before` mark of every line of that chunk (§3.3): they are
  asked again by the next fix, 3 requests each, then marked again.
- **Retry counter**: in a run, failed attempts of suspect lines raise the run's retry count; a repair does not change
  it.
- **Time**: about 1.5 s per line; about 760 lines take 20–30 minutes, during which a full run waits. `Stop` keeps what
  is fixed.
- **Missing run.json** (deleted by hand): the chunks are fixed, no warning is stored; no line is kept before.
- **Settings drift**: the repair is refused like `Translate again`.
- **Changed batch plan**: the check and the repair are refused (`EnsureSameLayout`).
- **A chunk broken or deleted during a repair** (only an edit outside the app can do it): it is left out, as the check
  leaves it out, and the repair goes on.
- **Engine failure mid-repair**: the existing restart calls the repair again, which checks again.
- **Reading while a run writes**: chunk writes are atomic, the check sees a snapshot.
- **A `; ` inside a warning** (a quoted model excerpt): `LineWarnings.Parse` splits only before `line <n>: `.
- **`accepted.json` unreadable** (edited by hand): the check and the repair treat it as empty, and `Accept` and `Undo`
  refuse with `accepted.json cannot be read; repair or delete it.`, so nothing in it is overwritten.
- **Reset run**: `accepted.json` stays in the project. An acceptance applies again only if the new run stores the very
  same translation for the same source.
- **Stale list**: accepting a line whose stored translation changed since the check stores the old pair; the next
  check lists the line as open.
- **`Translate again`** on a chunk with an accepted line: the run's check does not know about acceptances, so a suspect
  answer is asked again alone, as for any line.
- **Chunk warning**: accepting a line does not change the chunk's warning or its ⚠ mark.
- **Other whitespace in the source** (D10): a no-break space, a tab or two spaces count as one plain space, so a German
  line the model gave back with plain spaces is found. A translation is never changed by the check.
- **German rewritten into German** (for example `Belastbare` → `Strapazierfähige`): not equal to the source, so not
  found. Detecting it needs a language check; out of scope.
- **Null safety**: salvaged gaps are null translations and are skipped by the check.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (D4, D8, D10). All rules go to `tests/BookTranslator.Specs/Features/StringTable.feature`. D8
adds one rule and changes the wording of `StringTable.Repair`; D10 adds examples to `StringTable.SuspectLines` and
changes its wording.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `StringTable.SuspectLines` | New, wording changed by D10 | Table "Suspect lines" | — | `StringTable.feature` |
| `StringTable.SuspectRetry` | New | Table "Run" | — | `StringTable.feature` |
| `StringTable.StoredCheck` | New, wording changed by D9 | Table "Stored check" | — | `StringTable.feature` |
| `StringTable.Repair` | New, wording changed by D8 | Table "Repair" | — | `StringTable.feature` |
| `StringTable.Accepted` | New (D8) | Table "Accepted" | — | `StringTable.feature` |

Rule wording (proposed; the user owns it):

- `StringTable.SuspectLines` — "A translated line is suspect when it is its source unchanged although the source has
  four or more words and ends like a sentence; when it starts with a source of three or more words and goes on; or
  when it has three or more words and three or more lines of its batch have it."
- `StringTable.SuspectRetry` — "In a run, a suspect line of a batch answer is asked again alone and the other lines are
  kept; a suspect answer to a line asked alone counts as a failed attempt."
- `StringTable.StoredCheck` — "The check of a stored translation lists every suspect line with its batch, line and
  reason, and marks an unchanged line that already kept its source text with a warning as kept before; a batch that is
  missing or unreadable is left out, and the check is refused when the batches changed since the run started."
- `StringTable.Repair` — "Fixing a stored translation asks only its suspect lines that are not kept before, each
  alone; the other lines and their warnings stay as they are, and a line that still fails keeps its source text with a
  warning."

**Suspect lines**

| Source | Translation | Result |
|---|---|---|
| `Steige in den Zug.` | the same | unchanged |
| `~z~Du bist betrunken, Morgan.` | the same | unchanged |
| `Er sagte: „Komm sofort mit mir.“` | the same | unchanged |
| `Er rief: »Lauf jetzt sofort!«` | the same | unchanged |
| `~z~Lass uns jetzt gehen ...~sl:1.0~` | the same | unchanged |
| ` Ich bin gleich zurück. ` (edge spaces) | `Ich bin gleich zurück.` | unchanged (compared trimmed) |
| `Ich habe es geschworen ...` with a no-break space before `...` | the same with a plain space | unchanged (D10) |
| `Ich gehe  jetzt los.` (two spaces) | `Ich gehe jetzt los. -> Most indulok.` | source echoed (D10) |
| `Shady Belle, Bayou Nwa, LE` | the same | (none): not a sentence |
| `Das ist gut.` | the same | (none): 3 words |
| `Nein, danke.` | the same | (none): 2 words |
| `Ein sammelbares Vogelei.` | `Ein sammelbares Vogelei. -> Gyűjthető tojás.` | source echoed |
| `Komm mit mir.` | `Komm mit mir. -> Gyere velem.` | source echoed (3 words) |
| `~z~Ich gehe jetzt.` | `~z~Ich gehe jetzt. ~z~Most megyek.` | source echoed |
| `Hütte der hungernden Kinder` | `Die Hütte der hungernden Kinder` | (none): starts differently |
| `Das ist ein Test.` | `Ein Test. Das ist ein Test.` | (none): does not start with the source |
| `Nein, danke.` | `Nein, danke. -> Nem, köszönöm.` | (none): 2 words |
| three texts | `Ich nem kérdeztelek téged.` for all three | repeated, repeated, repeated |
| three texts | `Ich nem kérdeztelek téged.`, the second with a no-break space | repeated, repeated, repeated (D10) |
| two texts | the same 4-word translation for both | (none) |
| three texts | `Nem.` for all three | (none): 1 word |

**Run** (the default fake answer for a line is `hu <text>`)

| Texts, model answers | Expected |
|---|---|
| "Das ist ein Test.", "Beta"; once `"[1] Das ist ein Test.\n[2] hu Beta"` | asked 2 times; stored `"[1] hu Das ist ein Test.\n[2] hu Beta"`; note `0001_0001: asking 1 string one by one (unchanged)`; no warning; 0 retries |
| "Das ist ein Test.", "Beta"; once `"[1] Das ist ein Test. -> Ez teszt.\n[2] hu Beta"` | asked 2 times; note `… (source echoed)` |
| "Eins zwei drei vier", "Fünf sechs sieben acht", "Neun zehn elf zwölf"; once `Ich nem kérdeztelek téged.` on all three lines | asked 4 times; note `0001_0001: asking 3 strings one by one (repeated)` |
| "Das ist ein Test."; 3 times `"[1] Das ist ein Test."` | asked 3 times; stored `"[1] Das ist ein Test."`; warning `line 1: source text kept (unchanged)`; notes `0001_0001: retry 1 (unchanged)`, `0001_0001: retry 2 (unchanged)`; 2 retries |

**Stored check**

| Project state | Expected suspect lines |
|---|---|
| translated, batch 1 edited to `"[1] Das ist ein Test.\n[2] hu Beta"` | `0001_0001 line 1: unchanged` |
| translated, nothing edited | (none) |
| batch 1 stored with one line missing | (none) |
| batch 1 stored as `"[1] Das ist ein Test.\n[2] hu Beta"` with the warning `line 1: source text kept (unchanged)` | `0001_0001 line 1: unchanged, translation failed` |
| translated, then the chunk size changed | refused with `The batches changed since the run started` |

**Repair**

| Given | Expected |
|---|---|
| texts "Das ist ein Test.", "Beta"; batch edited to `"[1] Das ist ein Test.\n[2] my Beta"` | one more request; stored `"[1] hu Das ist ein Test.\n[2] my Beta"`; no warning |
| texts "Das ist ein Test.", "~1~ Beta"; batch edited to `"[1] Das ist ein Test.\n[2] y"` | line 1 fixed; warning stays `line 2: structural tokens differ` |
| texts "Das ist ein Test.", "Beta"; batch edited to `"[1] Das ist ein Test. ~s~ Ez teszt.\n[2] my Beta"` (warning `line 1: format tokens differ`) | stored `"[1] hu Das ist ein Test.\n[2] my Beta"`; no warning |
| texts "Das ist ein Test.", "~1~ Beta"; batch edited to `"[1] Das ist ein Test.\n[2] y"`; the model then answers 3 times `"[1] Das ist ein Test."` | stored line 1 is the source; warning `line 1: source text kept (unchanged); line 2: structural tokens differ` |
| texts "Das ist ein Test.", "Beta"; batch 1 stored as `"[1] Das ist ein Test.\n[2] Beta"` with the warning `line 2: source text kept (unnumbered line 1 of 1: "a; b")` | line 1 fixed; warning stays `line 2: source text kept (unnumbered line 1 of 1: "a; b")` |
| a line kept before (as in Stored check row 4) | the model is not asked; text and warning unchanged |
| nothing suspect | the model is not asked |
| two batches; batch 2 is broken, or deleted, while the model answers for batch 1 | batch 1 fixed; batch 2 neither written nor counted |

Wording for D8 (proposed; the user owns it):

- `StringTable.Accepted` — "A suspect line the user accepted is listed as accepted and is not asked again while its
  stored translation is the one that was accepted; taking the acceptance back makes it open again."
- `StringTable.Repair`:

```diff
-Fixing a stored translation asks only its suspect lines that are not kept before, each alone;
+Fixing a stored translation asks only its suspect lines that are neither marked translation failed nor accepted, each alone;
```

- `StringTable.Repair` (review F2, approved by the user 2026-12-11):

```diff
-and a line that still fails keeps its source text with a warning.
+and a line that still fails keeps its source text with a warning. A batch that became missing or unreadable since the check is left out.
```

- `StringTable.SuspectLines` (D10):

```diff
-or when it has three or more words and three or more lines of its batch have it.
+or when it has three or more words and three or more lines of its batch have it. Any run of whitespace counts as one plain space.
```

- `StringTable.StoredCheck` (D9):

```diff
-with a warning as kept before;
+with a warning as translation failed;
```

**Accepted** (texts "Das ist ein Test.", "Beta"; batch edited to `"[1] Das ist ein Test.\n[2] my Beta"`, line 1 accepted)

| Then | Expected |
|---|---|
| the stored translation is checked | `0001_0001 line 1: unchanged, accepted` |
| the open lines are translated again | the model is not asked; text unchanged |
| batch edited to `"[1] Das ist ein Test.\n[2] other Beta"`, checked | `0001_0001 line 1: unchanged, accepted` |
| batch edited to `"[1] Das ist ein Test. -> Ez teszt.\n[2] my Beta"`, checked | `0001_0001 line 1: source echoed` |
| the acceptance is taken back, checked | `0001_0001 line 1: unchanged` |
| `accepted.json` holds `"x"`, then line 1 is accepted | refused with `accepted.json cannot be read` |

For the last row the acceptance comes after the broken file, not before it.

In the D10 rows of "Suspect lines" a cell writes the no-break space as `\u00A0`, as `StringTable.NumberedLines` already
writes `\u0001`. `Unescape` in `tests/BookTranslator.Specs/Steps/BookArgumentTransformations.cs` knows only `\u0001`
today, so it learns `\u00A0` too (that file joins §2).

New steps for D8, each because no step does it: `suspect line {int} of batch {int} is accepted`,
`the acceptance of line {int} of batch {int} is taken back`, `the accepted lines file holds {}`,
`the acceptance is refused with {}`. The listed line ends with `, accepted`.

Steps: existing vocabulary for the run examples. New phrases, each with a reason:
`the translations {} of the string table texts {} are checked` (no step runs the check alone),
`the stored translation is checked` and `the open lines are translated again` (no step runs a repair),
`the suspect lines are {}` (their result). `batch {int} is edited to {}` (after `the book is translated`) seeds a
defect with its warning; `batch {int} is stored as {}` seeds an unreadable batch. A kept-before line and a warning
with `; ` inside need a stored warning without an edit, and an edit would clear the warnings of the other lines
(§3.3), so a new `batch {int} has the stored warning {}` (Given) writes it into `run.json`.

A Repair scenario queues the model's answers after its `When` steps: those steps take an explicit `Given` keyword (an
`And` would be a `When` and find no binding), as `Run.feature` already does. `the model was asked {int} times` counts
the run's requests too, so "one more request" is written as a total.

Not covered by specs (App layer, as for `Translate again`): the job slot, `needsModel` and the Review tab.

Manual check (Phase 3, last task): on `german-translation`, `Check translation` lists about 760 lines; `Translate open
lines again` runs with the progress and `Stop` visible; a second check lists only lines marked `translation failed` (and, rarely,
repeated lines whose alone answers are again the same), and with only kept-before lines `Translate open lines again` is
disabled; a resumed run logs `(unchanged)` or `(repeated)` notes when it meets one. D8: `Accept` on the
`Wheeler, Rawson & Co.` line marks it `accepted` and survives a restart of the app; `Undo` takes the mark back.
D10: `Check translation` lists about 86 `unchanged` and 8 `source echoed` lines before the next fix (measured
2026-12-11), among them `0001_0260` line 30.

**Line edit** (D12; texts "Das ist ein Test.", "~1~ Beta"; batch edited to `"[1] Das ist ein Test.\n[2] y"`)

Rule wording (proposed; the user owns it): `StringTable.LineEdit` — "A line edited by hand changes only that line and
its warning, and a line that cannot be stored is refused."

| Edit | Expected |
|---|---|
| line 1 saved as `Ez egy teszt.`, checked | stored `"[1] Ez egy teszt.\n[2] y"`; warning stays `line 2: structural tokens differ`; no suspect line |
| line 2 saved as `~1~ jó` | no warning |
| line 1 saved as `Ez ~s~ teszt.` | warning `line 1: format tokens differ; line 2: structural tokens differ` |
| line 1 saved as an empty text | refused with `Not saved`; text unchanged |

## 6. Diagrams

One line of a batch answer in a run:

```plantuml
@startuml
start
:line of a batch answer;
if (gap, token mismatch or suspect?) then (no)
  :keep the line;
  stop
else (yes)
  :ask the string alone;
  if (tokens right and not suspect\nwithin 3 attempts?) then (yes)
    :keep the answer;
  else (no)
    :keep the source text;
    :warning "source text kept (reason)";
  endif
  stop
endif
@enduml
```

Fixing stored chunks:

```plantuml
@startuml
actor User
participant "Review tab" as UI
participant "JobService" as Jobs
participant "TranslationRun" as Run
participant "StringTableSource" as Source
participant "ChunkStore" as Store
participant "ILlmClient" as Llm

User -> UI : Check translation
UI -> Source : FindSuspects (via ProjectService)
Source -> Source : EnsureSameLayout
Source -> Store : read stored chunks
Source --> UI : suspect lines, kept before and accepted marked
User -> UI : Translate open lines again
UI -> Jobs : Repair(slug)
Jobs -> Run : RepairAsync(plan)
Run -> Source : FindSuspects (checks the layout)
loop each chunk with open suspect lines
  Run -> Store : read
  Run -> Source : RepairAsync(stored, warning)
  loop each open suspect line
    Source -> Llm : the line alone
    Llm --> Source : translation
  end
  Source --> Run : chunk text and merged warning
  Run -> Store : write
  Run -> Run : save warning in run.json
end
Run --> Jobs : RepairResult
@enduml
```

Accepting a line (D8):

```plantuml
@startuml
actor User
participant "Review tab" as UI
participant "AcceptedLines" as Accepted
database "accepted.json" as File
participant "StringTableSource" as Source

User -> UI : Accept a listed line
UI -> Accepted : Accept(source, translation)
Accepted -> File : read, change, write
UI -> UI : the row reads "accepted"
User -> UI : Translate open lines again
UI -> Source : FindSuspects, RepairAsync (via the repair job)
Source -> Accepted : Load
Accepted -> File : read
Source -> Source : ask only open lines
@enduml
```

Editing a line in the list (D12):

```plantuml
@startuml
actor User
participant "Review tab" as UI
participant "TranslationSources" as Sources
participant "StringTableSource" as Source
database "chunk, run.json" as Files

User -> UI : Edit a row, Save
UI -> Sources : SaveLine(chunk, line, text)
Sources -> Files : read chunk and warning
Sources -> Source : CheckLine
Source --> Sources : chunk text and warning
Sources -> Files : write
UI -> Source : FindSuspects (via ProjectService)
Source --> UI : the list, checked again
@enduml
```
