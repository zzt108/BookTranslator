# Test quality — Atomic write access denied bug (Phase 5)

Scope: the six scenarios of `tests/BookTranslator.Specs/Features/Files.feature` and their steps in
`tests/BookTranslator.Specs/Steps/FileSteps.cs` (branch `bug/atomic-write-access-denied` vs `main`). No other test
changed. Checklist: test-review `process.md` §5; only failing items are recorded. Reviewed 2026-12-09.

## 1. Summary & Verdict

The scenarios are small, use a unique `TempFolder` per scenario, assert literal values, and each one was shown to go
red on the code it guards (todo tasks 2 and 3). No `[BUG]` or `[HIGH]` finding. Two `[MED]` findings are about what a
scenario proves versus what its rule says; the rest are `[LOW]`.

**Verdict: good enough to merge as is.** The `[MED]` items are worth a short loop (Phase 2 → 3) if you want the rule
and its scenarios to agree exactly; T1 needs your call on the rule wording.

Runs: `--filter "Description=Files"` 6 passed (≈1 s); `--filter "Description=Meta"` 21 passed.

## 2. Findings per scenario

| ID | Severity | Scenario / step | Checklist item | Finding | Proposal |
|---|---|---|---|---|---|
| T1 | [MED] | `Files.SharedRead` · "A file with a BOM reads without it" | 12 (rule and scenarios agree) | The rule says reading never keeps the app from replacing the file. The BOM scenario checks something else: that `ReadAllText` decodes like `File.ReadAllText` (spec §4 "Data already on disk"). A useful example with no rule sentence behind it. | Extend the rule wording (yours to approve, see §5), or move the scenario under a separate rule. Recommendation: extend the wording, it is one clause. |
| T2 | [MED] | `Files.SharedRead` · "A write waits for the app's read to end" | 1 (can it fail?) | It cannot fail on the share mode of `OpenRead`: `MoveFileEx` is blocked by any open handle (issue experiment), so the scenario passes with `FileShare.Read` too. It goes red only if the retry is removed, which makes it a near-twin of `Files.AtomicWrite` "A short lock is waited out". The only scenario that depends on the share mode is "The app's read lets another program write and rename the file". | Keep it (it states the rule's "for longer than the read takes" in plain words), but note in the scenario title or the done note that it guards the retry, not the share mode. No code change needed. |
| T3 | [LOW] | `When {} is written to the file {}` (all write scenarios) | 1, diagnostics | The `When` step catches every exception into `_error`. Scenarios that expect success never check `_error`, so an unexpected failure shows up only as "expected \"new\", found \"old\"" (or a missing file), and the real exception is lost. It still goes red, it is just hard to read. | An `[AfterScenario]` (or a check at the start of every `Then` except the lock-error one) that fails with `_error` when it was set and never asserted. |
| T4 | [LOW] | "A short lock is waited out", "A write waits for the app's read to end" | 6 (wall clock) | Real timing (decision D2): the 100 ms release timer must fire within the ~0.75 s retry budget, and the `When` must start before 100 ms pass. Under heavy load the first can make the scenario flaky red, the second silently green (review F2). | Accept (D2). Revisit together with the delay test hook if the suite ever runs on a loaded CI machine. |
| T5 | [LOW] | "A lock that outlasts the wait fails the write and keeps the old content" | 1 | No time bound: a regression to an endless or much longer retry hangs the suite instead of failing. todo task 2 verified "under ~1.5 s" once, by hand. | Optional: a `@timeout`-style guard is not in the vocabulary; accept, or assert the elapsed time in the `Then the write fails with a lock error` step (≤ 2 s). Recommendation: accept. |
| T6 | [LOW] | `Given … with the share {string}`, `Given the app is reading the file {string} …` | 10 (vocabulary), 11 | `{string}` steps sit next to `{}` + `TextArg` steps in one file. They still need quotes (a cell without quotes does not bind), so no silent-green risk, but they do not take `(null)`. Reason recorded in the task 3 done note (ambiguity with the timed forms). Same point as review F5. | Accept. |

## 3. Vocabulary

New phrases (all listed in spec §5 and justified there; wording deviations recorded in the todo done notes):

- `Given the file {} holds {}` / `Given the file {} begins with a UTF-8 BOM, then the text {}`
- `Given the file {} is open in another program with the share {string}` (+ `… for {int} ms`)
- `Given the app is reading the file {string}` (+ `… for {int} ms`)
- `When {} is written to the file {}` / `When the file {} is read`
- `Then the text read is {}` / `Then another program can write and rename the file {}` /
  `Then the write fails with a lock error` / `Then no half-written file is left`

Reused: `Then the file {} holds {}` (`QueueSteps.cs:111`), not redefined. Steps are thin adapters; the one probe with
more than a call (`another program can write and rename`) plays the foreign program, which is its purpose. The
misplaced XML comment on `GivenFileWithBom` is review F1.

## 4. Silent-green risks

- Edge whitespace: none in play; all text cells are quoted (`"old"`, `"new"`).
- Null: not in play; no `(null)` cell is needed.
- Culture: not involved (no formatting, file content passed through).
- Timing: T4 above (review F2).
- Exceptions swallowed by the `When`: T3 above; goes red, but with a misleading message.

## 5. Proposed rule change (for T1; the wording is yours)

```diff
 Rule: Files.SharedRead
-  Reading a file the app writes never keeps the app from replacing it for longer than the read takes.
+  Reading a file the app writes never keeps the app from replacing it for longer than the read takes, and reads it
+  the way the app always has, with or without a UTF-8 BOM.
```

## 6. Rules overview

`.doc/rules-overview.md` matches the diff: section **Files** with `Files.AtomicWrite` ✅ 3 scenarios / 3 cases and
`Files.SharedRead` ✅ 3 / 3, totals ✅ 75; `Meta` scenarios green. If the T1 wording is accepted the overview must be
regenerated.

## 7. Recommended follow-ups

1. T1: approve (or reword) the rule change in §5; then regenerate the overview.
2. T3: one hook in `FileSteps` that fails on an unasserted `_error`.
3. T2: a note in the task done note or the scenario title; no code.
4. T4, T5, T6: accept.
