# 001 — Unclosed line prefix

## Request (2026-12-10)

Found with the diagnostics of `.doc/26-12-10 Unnumbered line diagnostics/` (todo task 8, first batches with the new
build). The user: "it's about unclosed []". Of the fixes discussed, the user asked to combine two:

- **Salvage the good lines**: keep the lines of a batch answer that are fine and ask only the broken ones one by one,
  instead of asking the whole batch again and then every string alone.
- **Recognize the unclosed prefix**: a line that starts with `[n` but lost its `]` is still line n.

Agreed before Phase 1: the text after an unclosed `[n` is never used as the translation (see Evidence); that string is
asked alone.

## Evidence

`%LOCALAPPDATA%\BookTranslator\logs\rejected\`, RDR2 `german-translation`, 2026-12-10 21:03–21:08, about 10 batches
(1343–1352) since the new build:

| Batch | Line | Attempt 1 | Attempt 2 | Attempt 3 |
|---|---|---|---|---|
| 0001_1343 | 19 of 35 | `[19~Ez a selyemnyakkendő …` | `[19~ Ez a selyemnyakkendő …` | `[19~z~Ez a selyemnyakkendő …` |
| 0001_1349 | 23 of 34 | `[23~Készítsd elő a borotvát …` | `[23~Késztessük elő …` | `[23~Késztessük fel …` |

- The model writes `[n~` in place of `[n] `: the `]` and the space are lost, a `~` takes their place. The translation
  itself is fine.
- In both batches almost every line starts with `[n] ~z~`; the broken line's source has no `~z~`. Attempt 3 of 1343
  even adds the `~z~` and still drops the `]`. Other lines without `~z~` in the same batches came back fine.
- The same line fails on all three attempts: the two retries cost about 27 s each and change nothing. Then all 35
  (34) strings are asked one by one, though only one line was broken.
- Every other line of these answers is numbered correctly and in order.

### Second look (2026-12-10, 22:03–22:15, after a restart with the same build)

Batches 1356, 1365 and 1369; the earlier files (1343–1352) were removed by the user. All three fell back to one by one
after three attempts.

| Batch | Broken lines (attempt 1) | Attempt 3 |
|---|---|---|
| 0001_1356 | 17 of 36: `[17~Lásd el a ~o~széf~s~ tartalmát.` | 17 again: `[17~Lopd ki a ~o~széfet~s~.` |
| 0001_1365 | 22 and 33 of 40: `[22~Keress …`, `[33~Mentsd ki …` | 22 only |
| 0001_1369 | 25, 27, 28 and 34 of 40: `[25> Szarvasbőr mellény`, `[27> Befejezve +~1~`, … | the same four, now `[25>~z~Bakbőr mellény`, … |

- A second shape: `[n>` in place of `[n]`. The `]` is replaced by `>`, the space is kept.
- A broken line is always one whose source does not start with `~`, and it comes after a run of `[n] ~z~` lines. Such
  lines near the start of a batch come back fine (1369: 5, 12, 15, 18, 20); the break starts in the middle of the
  batch (17, 22, 25). Once a line broke, later lines without `~z~` in the same answer break the same way (1369: 27,
  28, 34). Attempt 3 of 1369 even adds a `~z~` the source does not have.
- The `reason` names only the first broken line, so `unnumbered line 25 of 40` hides that 27, 28 and 34 broke too.
- The retries never help: in all 9 attempts of the 3 batches the same line broke again, at about 27–30 s each.
- Not proven: the model seems to follow the `[n] ~z~` pattern of the lines around it and lose the `]` where the source
  has no `~z~`. Changing the prompt could avoid it; it is not part of this fix (the prompt stays unchanged, see
  `spec.md` §1).

Why the text after `[n` cannot be used: the RDR2 token pattern is `~[A-Za-z0-9_:.]*~` (no space inside), so a lone `~`
is not a token and the token check does not see it. `~Ez a …` would put a stray `~` into the game file; with the `~`
cut off, attempt 3 would leave `z~Ez a …`, which passes the check as well.

## Where it happens

- `NumberedLines.Parse` (`src/BookTranslator.Core/StringTables/NumberedLines.cs`): strict; any broken line throws.
- `StringTableSource.BatchTranslator` (`AskBatchAsync`, `AskAloneAsync`, `Request`): a `NumberedLinesException` makes
  `RetryPolicy` ask the batch again (up to 3 attempts), then every string alone. Lines whose structural tokens differ
  are already asked alone while the rest of the batch is kept: the salvage can use the same path.
- Rules touched: `StringTable.NumberedLines`, `StringTable.BatchRetry`, `StringTable.RejectedAnswer`.

## Decisions (Phase 1)

- **D1** (2026-12-10) Positional salvage, option A. When the strict parse fails, the answer is salvaged only if it has
  exactly as many non-blank lines as were asked and line i starts with `[i]` or the unclosed `[i` (the number right,
  not followed by a digit or `]`). Then the `[i] text` lines are kept (the token check runs on them as today) and these
  lines are asked alone: an unclosed prefix, an empty text, a character the file cannot hold. Anything else (missing,
  extra, duplicate, wrong order, a line with no prefix, a different line count) goes on as today. Rejected: B (also a
  line with no prefix at its place: a split plus a skip could pass a cut line), C (gaps, continuation and preamble
  lines: guesswork, not seen in the data). The `[i` match is the proof that the broken line is line i, not a moved
  continuation; its text is never used.
- **D2** (2026-12-10) A salvaged answer is not asked again as a batch, and there is no limit on the number of broken
  lines: every kept line is proven by its number, its place and the token check, and even an answer with every line
  broken only means today's one-by-one path without the two useless retries.
- **Example Mapping**: yes (2026-12-10).
- **D3** (2026-12-10) A salvaged answer is handed to the diagnostics (`OnRejected`) as well, with the reasons of its
  broken lines joined by `; `, e.g. `unclosed prefix in 19; empty text for 23`. The log note reads the same:
  `asking 1 string one by one (unclosed prefix in 19)`.
- **D4** (2026-12-10) `NumberedLines.Parse` stays strict (Review save and output build use it too); a new
  `NumberedLines.Salvage` is tried in the batch path only, after `Parse` failed. A string asked alone is not salvaged
  (salvaging one line means asking it again): it keeps today's retry. Rules: new `StringTable.Salvage`; wording of
  `StringTable.BatchRetry` ("… and cannot be salvaged …") and `StringTable.RejectedAnswer` ("refused or salvaged")
  changed; `StringTable.NumberedLines` unchanged. The example table of the Phase 1 discussion is approved.
- **Spec review** (2026-12-10) All findings S1–S10 of `spec-review.md` accepted and applied to `spec.md`, including the
  rule wording of `StringTable.Salvage` ("of two or more strings … A string asked alone is never salvaged"). S3: the
  diagnostics feature is closed first (its review findings F1 and F2 fixed, committed, PR #17 merged), then this bug
  gets `bug/unclosed-line-prefix` from `main`. S6: the latent non-ASCII digit bug of `Parse` is parked in
  `.doc/plans-issues.md`.
