# DRY and SOLID — PDF endnotes, PR A (Phase 6, 2026-12-19)

Scope: production code in `git diff main`: `PdfEndnotes.cs` (new, 319 lines), `PdfEndnotePairs.cs` (new),
`PdfEndnoteLinking.cs` (new), and the changes in `PdfFootnoteMarks.cs`, `PdfFootnotes.cs`, `PdfBookReader.cs`.
DRY = Don't Repeat Yourself; SRP = Single Responsibility Principle; OCP = Open/Closed; DIP = Dependency Inversion;
YAGNI = You Aren't Gonna Need It. Read-only review: no code changed.

## Summary & verdict

**No finding needs a change before the merge.** The design follows the codebase style (internal static helpers, small
records, one `IEndnotePairing` seam for `PdfFootnoteMarks.Link`). Two small tidy-ups are worth doing; the rest is
accepted under YAGNI.

## Findings

| # | Location | Principle | Evidence | Severity |
|---|---|---|---|---|
| R1 | `PdfEndnoteLinking.cs`: `_keys`, `_notes`, `_usedBySlot`, `_used` | DRY | Four collections keyed by or derived from the same `(Page, Line, Number)` tuple (written out five times). `_used` is `_usedBySlot.Values`, so `LinkedCount` could be `_usedBySlot.Count`. | LOW |
| R2 | `PdfEndnoteLinking.Finish` | SRP / robustness | The note counter `k` is parsed back out of the key string (`key[(key.LastIndexOf(':') + 1)..]`) that the constructor built a few lines earlier: the key format is a hidden contract between two methods. | LOW |
| R3 | `PdfEndnotes.cs` `Finder` | DRY | `Math.Abs(e.Left - edge) <= _edgeTolerance` appears 4 times (lines 258, 291, 306, 313 in a centred variant). | LOW |
| R4 | `PdfEndnotes.cs` `Mode` vs `PdfBookMetrics.SteadyLeftOf` | DRY | Both pick "the most common left edge", one with a tolerance window, the other with bins. Different algorithms for different data (a handful of candidates on a page vs the whole page); merging would change measured behaviour. | accepted |
| R5 | `PdfEndnotes.cs` (319 lines: `PdfEndnote`, `PdfEndnoteRun`, the static class, the nested `Finder`) | SRP | The file holds the data types, the reading-order helpers and the finder. The `Finder` does labels, note extent and edges, but all three use one shared state (`_run`, `_note`, the page entries); splitting them would pass that state around. | accepted |
| R6 | `PdfEndnoteLinking` | SRP | Pairing facade, per-page lookup, the removal of linked lines and the read-note text in one class. Each part is 10-30 lines and shares the pair list. | accepted |
| R7 | static `PdfEndnotes`, `PdfEndnotePairs` | DIP / OCP | No interfaces behind them; the only seam is `IEndnotePairing`, which exists because `PdfFootnoteMarks.Link` needs it. An interface per step would have one implementation (YAGNI); the greedy pairing is replaceable at one call site (`PdfEndnoteLinking.Build`), which is what the backlog's F3 needs. | accepted |

## Proposed refactorings (optional)

- **R1 + R2 together (cost: about 30 lines, tests unchanged):** one small record `EndnoteSlot(PdfEndnoteMark Mark, PdfEndnote Note, string Key, int K)` and one dictionary `Dictionary<(int,int,int), EndnoteSlot>` plus a `HashSet` of used slots. `Finish` reads `K` from the record, `LinkedCount` is the used set's count. Benefit: the key format has one author, four collections become two.
- **R3 (cost: 3 lines):** a private `bool AtEdge(double left, double edge)` in `Finder`. Benefit: the tolerance rule has a name.

Neither is a merge blocker. Suggested time: with the F3 fix (the pairing change touches `PdfEndnoteLinking` anyway), so the file is edited once.
