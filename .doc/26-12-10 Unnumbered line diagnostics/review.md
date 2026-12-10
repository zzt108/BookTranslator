# Review — Unnumbered line diagnostics

Phase 4, 2026-12-10. Compared: working tree of `feature/unnumbered-line-diagnostics` (uncommitted) against `main`,
with `spec.md` and `todo.md`.

## 1. Summary & Verdict

Both parts of the feature are built as agreed: the `unnumbered line` message names the line and the start of its text
(A), and every string table answer refused for its numbering goes through `ChunkJob.OnRejected` to
`RejectedAnswerFile`, which the App writes to `logs\rejected\` and prunes after 14 days (B). Nothing that changes the
translation was touched; `RunFingerprint` is unchanged.

- `dotnet build BookTranslator.slnx`: succeeded, 0 warnings, 0 errors.
- `dotnet test BookTranslator.slnx`: 513 passed, 0 failed, 0 skipped.
- `.doc/rules-overview.md`: lists `StringTable.RejectedAnswer` (6 scenarios, 8 cases) and
  `Diagnostics.RejectedAnswerFile` (5 scenarios, 6 cases) as ✅; `StringTable.NumberedLines` grew to 3 scenarios /
  16 cases.

**Verdict: ready to merge after todo task 8** (the manual RDR2 run, still open). No blocking findings; three Low
findings (F1–F3) and two nits.

## 2. Spec Compliance Checklist

| Spec item | Status | Note |
|---|---|---|
| §3.1 message `unnumbered line {i} of {m}: "{excerpt}"` | ✅ | `i`/`m` count non-blank lines after `StripThinking` |
| §3.1 excerpt: trimmed, control chars → `?`, > 60 → 60 + `…` | ✅ | cut by UTF-16 chars (Q2) |
| §3.1 other messages unchanged | ✅ | existing examples untouched |
| §3.2 `RejectedAnswer` record, `ChunkJob.OnRejected` optional last | ✅ | |
| §3.2 counter per `Request` closure, report and rethrow | ✅ | |
| §3.2 empty, cut off, structural tokens not reported | ✅ | the alone path's own `StructuralFailure` is thrown outside `Request` |
| §3.2 `ExecuteAsync` / `RetranslateAsync` take `rejected` | ✅ | |
| §3.3 `Name`, `Content`, `Write` (null on IO/UA), `Prune` (14 days, `*.txt`) | ✅ | |
| §3.4 `AppPaths.RejectedAnswers`, `SaveRejected`, `Prune` at start | ✅ | not covered by tests (App); task 8 |
| §4 single-string asks reported too (Q1) | ✅ | scenario "A string asked alone is handed over too" |
| §4 name collision accepted | ⚠️ | see F2: the accepted case was a retranslate; single-string asks collide more easily |
| §4 "diagnostics never fail a run" | ⚠️ | holds for `Write`; see F1 for the hook itself |
| §5 all listed examples present | ✅ | plus a retranslate scenario and a missing-folder prune scenario |
| todo task 8 manual check | ❌ open | user's task |

Deviations (all recorded in `todo.md`, all harmless):

- Step `the refusal reads {}` instead of `the response is refused with exactly {}`, which would bind ambiguously with
  `the response is refused with {}`.
- `JobService` keeps `_rejectedFolder` instead of `AppPaths`, since it keeps no `AppPaths`.
- Extra scenarios: retranslation hands over its answers; pruning a missing folder does nothing.

## 3. Findings

### F1 — Low — An exception from the hook replaces the refusal

`BatchTranslator.Request` calls `job.OnRejected?.Invoke(...)` inside its `catch (NumberedLinesException)` without a
guard (`src/BookTranslator.Core/StringTables/StringTableSource.cs`). If the callback throws, that exception replaces
the `NumberedLinesException`. `RetryPolicy` then treats it as a server failure (10 s pause), and on the last attempt it
is not a `BadAnswerException`, so `AskBatchAsync` / `AskAloneAsync` do not catch it and the chunk, and with it the run,
fails.

Today the App's `SaveRejected` can only throw for what `Write` does not catch (an `ArgumentException` or
`NotSupportedException` from an odd path, a logger failure), so it is unlikely; but the rule says "a failed save never
stops a run" and nothing in Core enforces that for the hook.

Recommendation: guard the call in `Request` (catch and ignore an exception from the hook, rethrow the original
`NumberedLinesException`) and add one scenario under `StringTable.RejectedAnswer`: a hook that throws → the batch
falls back exactly as without a hook. Testable in Specs, unlike a guard in the App.

### F2 — Low — File names of single-string asks can collide

The name is `{slug}[-trial]-{chunk}-{yyyyMMdd-HHmmss}-a{attempt}.txt`. Every `AskAloneAsync` has its own `Request`
closure, so its counter starts at 1 again. Two strings of the same batch refused on their first attempt within the
same second get the same name, and the second file overwrites the first, with a different string in it. Spec §4
accepted a collision only for "a retranslate right after", where the content is most likely the same.

Impact is small: single strings rarely break their numbering (backlog: "Single strings do not show it"), and short
single-string asks are where it would happen.

Recommendation: add milliseconds to the time part (`yyyyMMdd-HHmmssfff`); changes the two `Name` examples in
`Diagnostics.feature`. Alternative: accept and record it in spec §4.

### F3 — Low — README does not mention `logs\rejected\`

The folder table in `README.md` (around line 159) lists `logs\` as "app and `llama-server` logs". The new folder holds
book text and is the place a user must look in for the task 8 check.

Recommendation: extend the row, e.g. "app and `llama-server` logs; `rejected\` holds string table answers refused for
their numbering (14 days)".

### N1 — Nit — `Excerpt` trims twice

`NumberedLines.Excerpt` calls `line.Trim()` twice (length and state of `string.Create`). Trim once into a local.

### N2 — Nit — `rejected answer {int} was asked …` indexes without a check

`RunSteps.ThenRejectedText` reads `_rejected[number - 1]` with no count check and without `NotRefused`. A regression
shows as `ArgumentOutOfRangeException` instead of an assertion message. In practice every scenario using it first
runs `the rejected answers are …`, which checks the count.

### Not covered by automated tests (by design)

- App wiring: `SaveRejected` log lines, `Prune` at start (Specs do not reference the App) — task 8.
- `Prune` skipping a locked file (same pattern as `LogCleanup`, not required by spec §5).

## 4. Recommended Follow-ups

1. Task 8: the manual RDR2 run (open, user).
2. F1, F2, F3 as small tasks appended to `todo.md` if accepted (Phase 2 → 3).
3. N1, N2 can ride along with F1/F2 or be left.

Phase 5 (test review): skipped by the user (2026-12-10).

## 5. Diagrams (as built)

Main flow, one attempt. Matches spec §6, with the alone path made explicit: its `StructuralFailure` is thrown after
`Request` returns, so it is never reported.

```plantuml
@startuml
participant "AskBatchAsync /\nAskAloneAsync" as Ask
participant "RetryPolicy" as Retry
participant "Request closure\n(attempt counter)" as Req
participant "ILlmClient" as Llm
participant "NumberedLines.Parse" as Parse
participant "JobService.SaveRejected" as Save
participant "RejectedAnswerFile" as File

Ask -> Retry : ExecuteAsync(ask)
Retry -> Req : attempt n
Req -> Llm : ChatAsync(numbered lines)
Llm --> Req : result.Text
Req -> Parse : Parse(result.Text, count)
alt numbering broken
  Parse --> Req : NumberedLinesException("unnumbered line i of m: \"...\"")
  Req -> Save : OnRejected(chunk, n, 3, reason, asked, answer)
  Save -> File : Write(logs\\rejected, slug, trial, ...)
  File --> Save : file name or null
  Save -> Save : log Information / Warning
  Req --> Retry : rethrow
  Retry --> Ask : next attempt, or BadAnswerException after 3
else empty / cut off
  Parse --> Req : EmptyResponseException / ResponseCutOffException
  Req --> Retry : not reported
else numbering intact
  Parse --> Req : lines
  Req --> Ask : lines
  Ask -> Ask : token check (StructuralFailure not reported)
end
@enduml
```

Components. Same as spec §6; the only difference is that `JobService` gets the folder once in its constructor.

```plantuml
@startuml
package "BookTranslator.Core" {
  [NumberedLines] as NL
  [StringTableSource.BatchTranslator] as BT
  [TranslationRun] as TR
  [RejectedAnswerFile] as RAF
}
package "BookTranslator.App" {
  [JobService] as JS
  [Program (start)] as P
  [AppPaths] as AP
}
folder "%LOCALAPPDATA%\\BookTranslator\\logs\\rejected" as Dir

BT --> NL : Parse
TR --> BT : ChunkJob.OnRejected
JS --> TR : rejected callback
JS --> RAF : Write
JS ..> AP : RejectedAnswers (ctor)
P --> RAF : Prune
P ..> AP : RejectedAnswers
RAF --> Dir
@enduml
```
