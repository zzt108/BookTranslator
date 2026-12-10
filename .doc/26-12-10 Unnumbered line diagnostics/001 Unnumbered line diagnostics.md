# 001 — Unnumbered line diagnostics

## Request (2026-12-10)

"unnumbered line diagnosztika." Then, of the two variants offered (A: line number and excerpt in the exception
message; B: save the rejected answer to a file), the user chose **B (save file)**.

## Background

Backlog entry: `.doc/plans-issues.md`, "String table batches fail with `unnumbered line` (2026-12-10)".

Findings from the RDR2 run of 2026-12-10 (`app-20261210.log`, batches 1214–1342, 129 batches):

- 17 batches failed three times in a row with `unnumbered line` and were then asked string by string:
  1226, 1243, 1247, 1249, 1265, 1267, 1268, 1278, 1294, 1304, 1313, 1316, 1317, 1324, 1328, 1338, 1341.
- 19 more batches failed once or twice with `unnumbered line` and then succeeded.
- The same batch fails on every attempt, which points to its content rather than chance.
- The rejected answer is not kept anywhere: `llama-server-*.log` holds timings only, and the chunk file holds the
  final translation from the one-by-one fallback. So the cause cannot be found from what exists today.
- Ruled out by comparing the stored batches (failed against succeeded): long lines (failed batches have shorter
  ones), the RDR2 `~n~` token, inner `[`/`]`, a leading dash, quote or parenthesis, digit-only lines.
- The prompt already asks for "exactly one line for each input line, starting with its [n] prefix, and nothing else"
  (`StringTablePrompt.cs`).

## Decisions (Phase 1)

- **D1** (2026-12-10) The rejected answer is saved in the app's log folder, `%LOCALAPPDATA%\BookTranslator\logs\rejected\`,
  not in the project folder (diagnostic material, not project state; no OneDrive sync; Reset need not know).
  `LogCleanup` prunes it after the same 14 days as the logs.
- **D2** (2026-12-10) Saved on every numbering failure of a batch answer (`NumberedLinesException` from `Parse`:
  unnumbered line, missing, duplicate, extra, wrong order, empty text, invalid character). Not saved: structural
  tokens differ (numbering intact), cut off, empty answer.
- **D3** (2026-12-10) A new hook on `ChunkJob` (`OnRejected`: chunk, attempt, reason, raw answer) carries it out of
  Core; the App writes the file. Core stays free of the log folder; Specs capture the calls in a list.
- **D4** (2026-12-10) Variant A as well: the `unnumbered line` message names the line and the start of its text, for
  example `unnumbered line 1 of 23: "Íme a fordítás:"`, so the log line alone shows the kind of failure.

## Where it happens

- `NumberedLines.Parse` (`src/BookTranslator.Core/StringTables/NumberedLines.cs`) throws
  `NumberedLinesException("unnumbered line")` with no line number and no text.
- `StringTableSource.BatchTranslator.Request` calls `Parse` on `result.Text`; the raw text is lost when it throws.
- `RetryPolicy` reports attempts 1–2 through `ChunkJob.OnRetry`; the last failure is caught in `AskBatchAsync`.
