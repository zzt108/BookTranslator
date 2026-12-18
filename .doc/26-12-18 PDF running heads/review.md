# QA review — PDF page numbers by numbering sequence

Date: 2026-12-18. Scope: the uncommitted working tree of `feature/pdf-page-numbers` for this feature only
(`PdfPageNumbers.cs` new, `PdfPageZones.cs` wiring, `PdfBookReader.cs` version bump, `Reading.feature` rule
`Reading.PdfPageNumbers` + description of `Reading.PdfRunningHeaders`, `PdfScaleInvarianceTests.cs`,
`.doc/rules-overview.md`, `.doc/plans-issues.md`). The merged PDF-title work is out of scope.

## 1. Summary & verdict

The implementation follows spec §3 closely: edge lines from the position stack, bare and long-line anchors, offset =
number − (list index + 1), confirmation only by another page within `HeaderReach`, at most one drop per page, the zone
rule's page-number drop blocks the page, the top candidate wins, text-level pages are skipped, and the drops sit
between the zone rule and the repetition rule. Build: 0 warnings, 0 errors. Tests: 1214 passed, 0 failed, 0 skipped.

One real defect: `\d` in .NET matches every Unicode decimal digit, but `int.Parse` accepts ASCII digits only, so an edge
line of full-width (`１２`) or other non-ASCII digits throws `FormatException` and the whole PDF read fails (verified
with `dotnet fsi`). Before this change such a line was only dropped by the zone rule; now it crashes the import.

**Verdict: accept after fixing F1** (one-line change, plus one scenario). The other findings are low/nit.

## 2. Spec compliance checklist

| Spec item | Status | Where |
|---|---|---|
| §3.1 Edge lines: first two and last two of the position stack, each once | OK | `PdfPageNumbers.cs:48-49` |
| §3.1 Pages without geometry skipped | OK (not tested, F5) | `PdfPageNumbers.cs:27-29` |
| §3.2 Bare 1–4 digit anchor, same pattern as `IsPageNumber` | OK, shares the Unicode-digit issue (F1) | `PdfPageNumbers.cs:16,52-62` |
| §3.2 Long-line anchors at start/end, whitespace-separated | OK (start form not tested, F5) | `PdfPageNumbers.cs:17-18` |
| §3.2 Offset = number − (list index + 1), empty pages count | OK; `PdfLayoutReader.Read` keeps every page, so index + 1 = page number | `PdfPageNumbers.cs:32,39` |
| §3.3 Only another page within ±2 confirms | OK | `PdfPageNumbers.cs:67-69` |
| §3.4 At most one drop per page, top wins | OK | `PdfPageNumbers.cs:35-43` (`break`) |
| §3.4 No drop when the zone rule dropped a page number | OK | `PdfPageZones.cs:54` |
| §3.4 3-line page: middle line counts once | OK (no duplicate index), but not observable (F3) | `PdfPageNumbers.cs:49` |
| §3.5 Order: zone drops, sequence drops, repetition rule | OK | `PdfPageZones.cs:29-69` |
| §2 `Clean` keeps its signature | OK | `PdfPageZones.cs:25` |
| §2 `PdfReaderVersion` 3 → 4 with comment; no test hardcodes it | OK | `PdfBookReader.cs:12-15` |
| §2 `Reading.PdfRunningHeaders` description changed, no scenario change | OK | `Reading.feature:228` |
| §5 Examples 1–7 | OK, all present | `Reading.feature:378-574` |
| §5 Extra shapes: odd pages, jump, < 4 lines, own anchor | OK (the < 4 lines case is weak, F4) | `Reading.feature` |
| §5 Scale invariance case | OK, fails without the new code (count would be 5) | `PdfScaleInvarianceTests.cs:151-168` |
| §5 Rules overview regenerated | OK (also picks up a `Reading.SourceTitle` count 39 → 40 from the merged work) | `.doc/rules-overview.md` |
| §2 Backlog: entry closed, related findings split out | OK | `.doc/plans-issues.md` |
| §5 Guided manual check on 5 books | Done, with limits (§4 below) | `manual-check.md` |

## 3. Findings

### F1 — high — Non-ASCII digits crash the PDF read
`src/BookTranslator.Core/Books/PdfPageNumbers.cs:16-18` (regexes), `:39`, `:55`, `:58`, `:60` (`int.Parse`).
`\d` with `RegexOptions.CultureInvariant` still matches any Unicode `Nd` digit (full-width `０-９`, Arabic-Indic,
Devanagari, Thai…). `int.Parse` then throws `FormatException` (checked: `Int32.Parse("１２")` and `Int32.Parse("٣")`
both throw). Anchors are computed for every edge line of every geometry page, so one edge line such as `１２`, or a
Chinese head ending in ` １２`, fails the whole book. Chinese is a supported `TextRules` language and full-width page
numbers occur in CJK PDFs. Fix: use `[0-9]` (or `RegexOptions.ECMAScript`) in the three regexes; add a scenario with a
full-width page number. `PdfPageZones.IsPageNumber` (`PdfPageZones.cs:20-22`) has the same `\d` but does not parse, so
it does not crash; it drops a full-width number as a page number, which is pre-existing behaviour and arguably right.
Whether the sequence rule should also count full-width digits as page numbers is a product decision; if yes, parse
with `char.GetNumericValue` instead of restricting the pattern. Either way, the pattern and the parse must agree.

### F2 — low — `Top.Remove(i)` / `Bottom.Remove(i)` never change anything
`src/BookTranslator.Core/Books/PdfPageZones.cs:56-57`. `List<int>.Remove(int)` binds to `Remove(T item)` and removes
the value (not an index), so the semantics are right. But a bare-number candidate inside a zone is always dropped by
the zone rule first (same pattern, and the `FirstLine` fallback only adds a second line after a page number), which
sets `drop[p]` and skips the page at line 54. The two calls are dead in practice. Keep them as a guard or drop them;
if kept, the comment could say they guard an invariant.

### F3 — low — "A number in the middle of a page of three lines goes once" does not test "once"
`tests/BookTranslator.Specs/Features/Reading.feature:492`. It does test that the middle line of a 3-line page is an
edge line and is dropped by the sequence (it fails without the new code). It cannot observe "counts once": a duplicate
index in `EdgeIndices` would still drop the line once (the loop breaks, `drop` is a `HashSet`, anchor offsets are a
`HashSet`). "Counts once" has no observable effect at all; rename the scenario (e.g. "…of three lines is dropped")
rather than add a test.

### F4 — low — "A page of two lines is read without a second look" passes without the new code
`tests/BookTranslator.Specs/Features/Reading.feature:507`. The "4"/"5"/"6" are first lines, so the zone rule drops them
and the sequence rule is blocked; removing `PdfPageNumbers` or its "at most one" check keeps it green. It is a
regression guard for the zone rule, not for this rule. todo T6 claims each T6 scenario fails when the "at most one"
check is removed; that holds for the verse and tie scenarios only, not for this one or F3's. On a 2-line page both
lines are zone lines, so the sequence rule can never act there: accept the scenario as a zone-rule guard, say so in its
name, and correct T6's note.

### F5 — low — Untested branches named in the spec
No scenario covers: an empty page between numbered pages keeping its index (spec §4 "Empty and missing pages"; the
`Given a source PDF with the lines:` step already writes an empty page when a page number has no rows), a long-line
anchor at the start ("137 Introduction"), a text-level page not giving or taking anchors, and a 5-digit number in an
edge line staying. The first two are cheap and guard the offset arithmetic and `AtStart`.

### F6 — low — Manual check: no positive held-out evidence
`manual-check.md`. Buddhist Pilgrimage, the one held-out book "with the problem", changed by 0; Beyond Belief is a
control with 0 leaks. So the positive effect is shown only on the two books the rule was tuned on (Wallace, Magid);
the held-out books show "no harm", not "it works elsewhere". The 153 + 16 removed numbers were compared as text, not
against the printed page, so a verse or list number removed by mistake would not be seen. The Wallace "1 glyph (`�`)"
change is listed as "other text changed" but not explained (a number-only rule should not remove a glyph); it is
probably a head or footer that the repetition rule now finds under a dropped number (spec §3.5), but this is not shown.

### F7 — nit — Class summary of `PdfPageZones` does not mention the sequence step
`src/BookTranslator.Core/Books/PdfPageZones.cs:5-11`. The comment in `Clean` (lines 50-51) does; the class summary still
describes only zones and repetition.

### F8 — nit — Small duplicate work per page
`PdfPageNumbers.cs:28` builds a second `PdfPageStack` per page (one sort) after `PdfPageZones.Zones` built one;
`Trimmed` runs twice per candidate (`:38-39`); `Confirmed` allocates an `Enumerable.Range` per candidate. All linear in
pages and run once per book: no measurable cost, no change needed.

### Checked and fine
- `EdgeIndices` for short stacks: 0 → none, 1 → [a], 2 → [a,b], 3 → [a,b,c], 4 → all, 5+ → first two and last two,
  never a duplicate.
- Empty-text lines are excluded by `PdfPageStack.Order`; an empty page gives no edges but keeps its list index.
- A candidate that is the first or last line is always a zone line; if it is a bare number the zone rule drops it and
  the page is skipped, so the new rule effectively decides only the second line from each edge, as spec §3.4 says.
- `foreach (var (p, i) in Dictionary<int,int>)` uses `KeyValuePair.Deconstruct`: correct.
- Anchors are read from the lines before any drop, so a zone-dropped page number still confirms its neighbours (the
  Wallace/Magid case).
- Each positive scenario (examples 1, 2, 7, odd pages, jump, scale test) fails without the new code; the negative ones
  fail under a specific mutation: verse ← remove the zone block, tie ← remove the `break`, own anchor ← remove
  `other != page`, off by one / TOC ← any offset tolerance, odd pages ← reach 1.

## 4. Guided manual check (`manual-check.md`)

It shows a before/after word-level comparison of five books read by the diagnostic runner: Wallace 729 → 653
paragraphs, 153 numbers removed; Magid 697 → 697, 16 removed (glued numbers, so no paragraph count change); Schlutter,
Buddhist Pilgrimage and Beyond Belief unchanged. The claims are plausible: a removed paragraph-only number in Wallace
also re-joins a split sentence, so the drop of 76 paragraphs for 153 numbers fits; 16 Magid drops match spec §2's
"14 of the 16 Magid drops need long-line anchors". Limits: see F6 (no positive held-out result, numbers not verified
one by one against the printed page, one unexplained glyph change).

## 5. Recommended follow-ups

1. Fix F1 (`[0-9]` or a matching parse) and add a scenario with a full-width page number (must not throw).
2. Rename the F3 scenario; correct the T6 note or reframe the F4 scenario.
3. Add the empty-page and "137 Introduction" scenarios (F5).
4. Optional: explain the Wallace glyph change; spot-check ~10 of the removed numbers against the page images (F6).
5. Optional: update the `PdfPageZones` class summary (F7); keep or remove the dead `Remove` calls (F2).

## 6. As-built design

Flow of `PdfPageZones.Clean` with the new step. Deviation from the spec diagram (§6): the spec checks "page already
lost a page number" before looking for candidates; the code finds candidates for every page first (`Find`) and
applies the block afterwards in `Clean`. Same result, because `Find` returns at most one line per page and the block
discards it. The spec diagram also leaves out the repetition rule after the sequence drops; the code runs it there.

```plantuml
@startuml
start
:pages (list index + 1 = printed-page index);
partition "PdfPageZones.Clean" {
  :zone rule per page\n(geometry: zones by gap or first/last line;\ntext-level: bare numbers anywhere);
  :drop[p] = page numbers in zones;
  partition "PdfPageNumbers.Find" {
    :edge lines = first 2 + last 2 of the stack\n(geometry pages only);
    :anchors per page = offsets of bare numbers\nand of numbers at start/end of edge lines;
    :per page, top first: first bare-number edge line\nwhose offset is an anchor on another page within ±2;
  }
  while (next found (p, i)?) is (yes)
    if (drop[p] not empty?) then (yes)
      :skip (zone rule took a page number);
    else (no)
      :drop[p] += i; remove i from zones;
    endif
  endwhile (done)
  :repetition rule on the remaining zone lines;
  :remove drop[p] from each page;
}
:paragraphs, joins and notes as before;
stop
@enduml
```

Where the new code sits (component view; unchanged parts in grey):

```plantuml
@startuml
component "PdfBookReader.Paragraphs" as Reader
component "PdfPageZones.Clean" as Zones
component "PdfPageNumbers.Find\n(new)" as Numbers
component "PdfPageStack" as Stack #lightgrey
component "PdfBookMetrics" as Metrics #lightgrey
component "PdfFootnotes / joins" as Rest #lightgrey
Reader --> Zones : pages, metrics
Zones --> Numbers : pages, metrics
Numbers --> Stack : position order
Numbers --> Metrics : line pitch
Zones --> Stack : zones, gaps
Numbers ..> Zones : page -> line index
Reader --> Rest : cleaned pages
@enduml
```
