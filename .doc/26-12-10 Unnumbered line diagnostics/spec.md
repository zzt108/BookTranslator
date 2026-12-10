# Spec — Unnumbered line diagnostics

Issue and decisions D1–D4: `001 Unnumbered line diagnostics.md`.

## 1. Context & Goal

17 of 129 RDR2 batches (2026-12-10) failed three times in a row with `unnumbered line` and fell back to asking every
string one by one (34 % of the run time). The rejected answer is not kept anywhere and the message names neither the
line nor its text, so the cause cannot be found.

Goal: diagnostics only, no change to what is translated or how often the model is asked.

- **A (D4)** — the `unnumbered line` message names the line and the start of its text:
  `unnumbered line 1 of 23: "Íme a fordítás:"`.
- **B (D1–D3)** — every string table answer rejected for broken numbering is saved as a text file in
  `%LOCALAPPDATA%\BookTranslator\logs\rejected\`, with what was asked and the raw answer. The files are pruned after
  14 days, like the logs.

Refinement of D3 (to keep the file logic testable, since the Specs project does not reference the App): the hook
carries the answer out of the translator as agreed, but the file name, content, write and prune live in a small Core
class `RejectedAnswerFile`; the App only wires it to its log folder and logs a line.

## 2. Affected Files

Core:
- `src/BookTranslator.Core/StringTables/NumberedLines.cs` — **modify**: the `unnumbered line` message (A).
- `src/BookTranslator.Core/StringTables/StringTableSource.cs` — **modify**: `BatchTranslator.Request` counts its
  attempts and reports a `NumberedLinesException` from `Parse` through `job.OnRejected`.
- `src/BookTranslator.Core/Translation/TranslationSource.cs` — **modify**: `ChunkJob` gets
  `Action<RejectedAnswer>? OnRejected = null` (last parameter, optional).
- `src/BookTranslator.Core/Translation/RejectedAnswer.cs` — **create**: the `RejectedAnswer` record and the static
  `RejectedAnswerFile` (name, content, write, prune).
- `src/BookTranslator.Core/Translation/TranslationRun.cs` — **modify**: `ExecuteAsync` and `RetranslateAsync` take an
  optional `Action<RejectedAnswer>? rejected = null`; `Job(...)` passes it into `ChunkJob`.

App:
- `src/BookTranslator.App/Hosting/AppSettings.cs` — **modify**: `AppPaths.RejectedAnswers` =
  `Path.Combine(Logs, "rejected")`.
- `src/BookTranslator.App/Services/JobService.cs` — **modify**: a `SaveRejected` local next to `LogNote` writes the
  file and logs `"{Project} {Chunk}: rejected answer saved as {File}"`; passed to both run calls.
- `src/BookTranslator.App/Program.cs` — **modify**: `RejectedAnswerFile.Prune(paths.RejectedAnswers, DateTime.Now)`
  next to `LogCleanup.Prune`.

Tests:
- `tests/BookTranslator.Specs/Features/StringTable.feature` — **modify**: `StringTable.NumberedLines` examples; new
  rule `StringTable.RejectedAnswer`.
- `tests/BookTranslator.Specs/Features/Diagnostics.feature` — **create**: rule `Diagnostics.RejectedAnswerFile`.
- `tests/BookTranslator.Specs/Steps/RunSteps.cs` — **modify**: collect `RejectedAnswer`s from the run (like `_notes`).
- `tests/BookTranslator.Specs/Steps/StringTableSteps.cs` — **modify**: an exact-message step for the refused response.
- `tests/BookTranslator.Specs/Steps/DiagnosticsSteps.cs` — **create**: steps for file name, content, prune, write failure.
- `.doc/rules-overview.md` — regenerated.

Docs: `.doc/plans-issues.md` — the backlog entry points to this folder (its "first step" is this feature).

## 3. Architecture & Data Flow

### 3.1 Message (A)

`NumberedLines.Parse` works on the non-blank lines after `StripThinking`. When line *i* (1-based, among those lines)
does not match `[n] text`, it throws

```
NumberedLinesException($"unnumbered line {i} of {lines.Count}: \"{Excerpt(line)}\"")
```

`Excerpt`: the line trimmed; every `char.IsControl` character replaced by `?`; longer than 60 characters → the first
60 and `…`. The other messages (`missing n`, `duplicate n`, …) stay as they are. The message reaches the log
(`retry n (…)`, `asking … one by one (…)`), the run warnings (`source text kept (…)`) and the Review save refusal
(`Not saved, the numbered lines are broken: …`) without further change.

### 3.2 Hook (B, D3)

```csharp
public sealed record RejectedAnswer(ChunkId Chunk, int Attempt, int Attempts, string Reason, string Asked, string Answer);

public sealed record ChunkJob(..., Action<string> OnNote, Action<RejectedAnswer>? OnRejected = null);
```

`BatchTranslator.Request` returns a closure that is called once per attempt. It keeps an attempt counter in the
closure; around `NumberedLines.Parse(result.Text, texts.Count)` it catches `NumberedLinesException`, calls
`job.OnRejected?.Invoke(new RejectedAnswer(job.Chunk.Id, attempt, RetryPolicy.Attempts, ex.Message, numbered,
result.Text))` and rethrows. `Answer` is `result.Text` unchanged (thinking included); `Asked` is the numbered user
text without the header. `EmptyResponseException` and `ResponseCutOffException` are not reported (D2). The
`structural tokens differ` check runs outside `Request`, so it is never reported.

The call is guarded: an exception thrown by `OnRejected` is ignored and the original `NumberedLinesException` is
rethrown, so the retries and the fallback behave as without a hook.

`TranslationRun.Job` passes the run's `rejected` action into `ChunkJob` unchanged. The book translator
(`ChunkedBook`) ignores `OnRejected`.

### 3.3 File (`RejectedAnswerFile`, static, Core)

- `Name(string slug, bool trial, RejectedAnswer a, DateTimeOffset time)` →
  `"{slug}{(trial ? "-trial" : "")}-{a.Chunk}-{time:yyyyMMdd-HHmmssfff}-a{a.Attempt}.txt"` (invariant culture).
- `Content(string slug, bool trial, RejectedAnswer a, DateTimeOffset time)`:

  ```
  project: german-translation
  trial: no
  chunk: 0001_1226
  attempt: 1 of 3
  reason: unnumbered line 9 of 23: "…"
  time: 2026-12-10 17:50:57
  ----- asked -----
  <a.Asked>
  ----- answer -----
  <a.Answer>
  ```

  `\n` line ends; `Answer` written verbatim.
- `Write(string folder, string slug, bool trial, RejectedAnswer a, DateTimeOffset time)` → the file name, or `null`
  when the write failed (`IOException`, `UnauthorizedAccessException`): diagnostics never fail a run. Creates the
  folder. Uses `File.WriteAllText` (UTF-8, no BOM); a half-written file is acceptable for a diagnostic.
- `Prune(string folder, DateTime today)` — deletes `*.txt` in the folder whose last write time is before
  `today.Date.AddDays(-14)`; a missing folder or a locked file is skipped (same as `LogCleanup`).

### 3.4 App wiring

`JobService` builds `SaveRejected(RejectedAnswer a)` per job: `RejectedAnswerFile.Write(_paths.RejectedAnswers,
job.Slug, plan.IsTrial, a, TimeProvider.GetLocalNow())`; on success logs at Information
`"{Project} {Chunk}: rejected answer saved as {File}"`, on `null` logs a Warning
`"{Project} {Chunk}: rejected answer not saved"`. It is passed to `ExecuteAsync` and `RetranslateAsync`.

SOLID: Core knows no log folder (the caller gives it); `ChunkJob` stays a plain record with one optional callback,
like `OnRetry` / `OnNote`; nothing changes for book projects.

## 4. Edge Cases & Risks

- **Attempt numbering**: the counter is per `Request` closure, so the batch ask and every single-string ask count
  from 1 on their own. A single-string ask (`AskAloneAsync`) also goes through `Request`; its numbering failures are
  reported too (Q1).
- **Thread safety**: a chunk is translated by one task at a time; the counter is not shared between chunks.
- **Name collision**: the time part has milliseconds, so two rejections of one chunk and attempt within the same
  second (a string asked alone right after another) get their own files.
- **Disk use**: worst case 3 files per batch of a few KB; 17 failing batches gave 51 files ≈ 0.3 MB. Pruned after 14
  days.
- **Privacy**: the files hold book text; they stay in `%LOCALAPPDATA%` (not synced), like the logs.
- **Write failure** (disk full, access denied): `Write` returns `null`, the run goes on; a warning line in the log. Any other
  failure of the hook is ignored by `BatchTranslator.Request` (§3.2).
- **Excerpt content**: quotes inside the excerpt are not escaped (the message is for humans); control characters are
  replaced so a log line stays one line. Surrogate pairs at the 60-character cut may be split (half a
  character at the end); accepted for a diagnostic, or cut by text elements instead (Q2).
- **Silent green**: the existing example checks `Contains("unnumbered line")`, which the new message still passes;
  the new examples compare the whole message (new exact step).
- **Fingerprint / drift**: nothing that changes the translation changes; `RunFingerprint` is untouched.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (agreed in Phase 1).

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `StringTable.NumberedLines` | Changed | `"Here it is:\n[1] A"`, 1 → `unnumbered line 1 of 2: "Here it is:"` · `"[1] A\nB"`, 1 → `unnumbered line 2 of 2: "B"` · `"[1] A\n\n  \nB"`, 1 → `unnumbered line 2 of 2: "B"` · 70 × `x` after `[1] A\n` → excerpt of 60 `x` and `…` · `"[1] A\nx\u0001y"` → `unnumbered line 2 of 2: "x?y"` · existing examples unchanged | Q2 | `StringTable.feature` |
| `StringTable.RejectedAnswer` | New | texts "Alpha", "Beta", model answers 3× `"[1] x"` → rejected answers `0001_0001 attempt 1 of 3: missing 2`, `… 2 of 3 …`, `… 3 of 3 …`; each asked `"[1] Alpha\n[2] Beta"`, answer `"[1] x"` · 1× `"[1] x"` then good → one rejected answer (attempt 1) · 3× `""` → none · cut off → none · `"[1] hu Alpha\n[2] Beta ~z~"` (token differs) → none · good answer → none | Q1 | `StringTable.feature` |
| `Diagnostics.RejectedAnswerFile` | New | slug `german-translation`, not trial, chunk 0001_1226, attempt 1, 2026-12-10 17:50:57.123 → `german-translation-0001_1226-20261210-175057123-a1.txt` · trial → `german-translation-trial-0001_1226-…-a1.txt` · content = header lines + `----- asked -----` + asked + `----- answer -----` + answer verbatim · prune on 2026-12-24: file written 2026-12-09 deleted, 2026-12-10 kept, non-`.txt` kept · write into a path that is a file → returns `(null)`, no exception | — | `Diagnostics.feature` |

Rule wording (proposed; the user approves):

- `StringTable.NumberedLines` — unchanged wording: "A batch is sent as numbered lines and its response must hold
  exactly the same numbers, once each and in order, with text the file can hold." The changed message is an example
  of it.
- `StringTable.RejectedAnswer` — "Every string table answer refused for its numbering is handed over with its attempt,
  its reason, what was asked and the answer as it came; an empty, cut-off or token-differing answer is not."
- `Diagnostics.RejectedAnswerFile` — "A rejected answer is saved as one file named after its project, chunk, time and
  attempt, holding a header, what was asked and the answer as it came; files older than 14 days are deleted at
  start, and a failed save never stops a run."

Steps: existing vocabulary (`a string table project with the texts`, `the model then answers … with the lines`,
`the next … responses are cut off`, `the book is translated`). New phrases, each with a reason: `the response is
refused with exactly {}` (the existing step only checks a substring), `the rejected answers are {}` (no step sees the
hook), and the `Diagnostics` steps (new area).

Spec, rule wording and both recommendations approved by the user (2026-12-10).

Open questions (resolved as recommended):
- **Q1** — Report numbering failures of single-string asks too? They go through the same `Request`; separating them
  costs a flag. **Recommendation: yes**, reported like batch ones (they are rare, and a single string's broken answer
  is equally useful).
- **Q2** — Cut the excerpt by UTF-16 chars or text elements? **Recommendation: chars**, after replacing control
  characters; a split surrogate at position 60 is harmless in a log.

Manual check (Phase 3, last task): resume the RDR2 run for at least 100 batches with the new build; `logs\rejected\`
holds files for the failing batches; the log names them; read a handful and record the kinds of failure in the done
note and in `.doc/plans-issues.md`.

## 6. Diagrams

Main flow (one batch attempt):

```plantuml
@startuml
participant "TranslationRun" as Run
participant "BatchTranslator.Request" as Req
participant "ILlmClient" as Llm
participant "NumberedLines.Parse" as Parse
participant "JobService.SaveRejected" as Save
participant "RejectedAnswerFile" as File

Run -> Req : attempt n
Req -> Llm : ChatAsync(numbered lines)
Llm --> Req : result.Text
Req -> Parse : Parse(result.Text, count)
alt numbering broken
  Parse --> Req : NumberedLinesException("unnumbered line i of m: \"...\"")
  Req -> Save : OnRejected(chunk, n, 3, reason, asked, answer)
  Save -> File : Write(logs\rejected, slug, trial, ...)
  File --> Save : file name or null
  Save -> Save : log line
  Req --> Run : rethrow (RetryPolicy asks again or falls back)
else numbering intact
  Parse --> Req : lines
end
@enduml
```

Components:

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
}
folder "%LOCALAPPDATA%\\BookTranslator\\logs\\rejected" as Dir

BT --> NL : Parse
TR --> BT : ChunkJob.OnRejected
JS --> TR : rejected callback
JS --> RAF : Write
P --> RAF : Prune
RAF --> Dir
@enduml
```
