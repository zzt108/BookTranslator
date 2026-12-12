# Review — A book run never stops on one bad answer

Phase 4, 2026-12-12. Branch `bug/book-cut-off-chunk` (draft PR #28) against `main`; the implementation is uncommitted
in the working tree.

## 1. Summary & verdict

**Verdict: ready to commit, with small test follow-ups.** The code does what `spec.md` (option B) asks, in the two
places the spec names, without a new type. No logic error found. The open points are missing scenarios for three
branches of the new code and one process gap in `todo.md`; none of them changes behaviour.

- Build: `dotnet build BookTranslator.slnx` — 0 warnings, 0 errors.
- Tests: `dotnet test BookTranslator.slnx` — 985 passed, 0 failed, 0 skipped.
- `.doc/rules-overview.md` is regenerated: `Run.BadAnswer` (9 scenarios), `Run.Resume` (7),
  `Translation.PreviousContext` (8), `Translation.Retry` (wording only).
- Task 7 (manual check against the real model on a copy of "The Holotropic Mind") is still open.

## 2. Spec compliance checklist

| Spec item | Status | Where |
|---|---|---|
| After a bad answer the chunk is asked again without the previous passage; 3 attempts in all | ✅ | `ChunkedBook.cs` `TranslateAsync` (catch rebuilds `messages` with `null`) |
| A server failure alone keeps the passage; after a bad answer it stays dropped | ✅ (second half untested, F4) | same; `messages` is captured by the retried lambda |
| Covers full run, trial and "Translate again" | ✅ | one `TranslateAsync` for all three |
| No usable answer → source text stored, warning `Not translated, the source text is kept: <reason>`, note via `job.OnNote` | ✅ (note untested, F2) | `TranslationRun.ExecuteAsync` catch |
| `Kept` counter; title not proposed twice (`Translated + Kept > 0`) | ✅ (untested, F1) | `RunState.Kept`, `ProposeTitleOnceAsync` |
| `RunResult.NotTranslated`, `Summary` appends `, N not translated` | ✅ | `RunResult` |
| Three first-time failures in a row fail the job; the third is not stored | ✅ | `FailedInARow`, `NoUsableAnswer` |
| A usable answer resets the count; a chunk read from disk leaves it | ✅ (disk case untested, F3) | `ExecuteAsync` |
| Failure message text, full run and trial, word for word as §3 | ✅ | `NoUsableAnswer`; `docs/user-guide.md` matches |
| Full run re-asks stored chunks with the `Not translated` warning; re-asks never count toward three | ✅ | `Unanswered`, `again` |
| Same test in `NeedsModel` and `remainingWords` | ✅ (estimate untested, F5) | `Unanswered` used in all three places |
| A stored text equal to its source is no context (loop, resume, `RetranslateAsync`) | ✅ | `AsContext` |
| `RetranslateAsync` does not fall back | ✅ | unchanged; scenario keeps old text and warning |
| HTTP failure still fails the job; cancel unchanged | ✅ | only `BadAnswerException` is caught |
| String tables not affected | ✅ | `StringTableSource` catches every `BadAnswerException` itself (`StringTableSource.cs:426`, `:451`), so none reaches the new catch |
| Edit and Save of the source text accepts it | ✅ | scenario; the Review `Save` button is enabled without a change (`ReviewTab.razor:162`) |
| Docs: user guide rows, backlog entry moved to Done | ✅ | `docs/user-guide.md`, `.doc/plans-issues.md` |
| Affected files as listed in §2 | ⚠️ | `RetrySteps.cs` changed but not listed (F6) |

## 3. Findings

### F1 — Low · missing test: the `+ Kept` part of the title condition

`ProposeTitleOnceAsync` skips the title when `Translated + Kept > 0`. Every kept-source scenario runs with the default
project, which has a translated title (`RunContext.cs:22`, `TranslatedTitle = "Könyv"`), so the title check returns
before it reaches the counters. Dropping `+ state.Kept` keeps the suite green; the effect would be a second title request
before chunk 2 when chunk 1 was kept and the title request failed.

**Proposal:** a scenario under `Translation.Title`: project without a title, title request answers badly, chunk 1 cut
off three times, chunk 2 answered → the title is asked once.

### F2 — Low · missing test: the kept-chunk note

The note `not translated, the source text is kept (<reason>)` goes to the log through `job.OnNote`, but no scenario
asserts it. `Run.RetryLog` already has the step vocabulary (`the notes are ...`).

**Proposal:** one scenario under `Run.BadAnswer` (or `Run.RetryLog`) that checks the notes of a kept chunk: two retries,
then the kept note.

### F3 — Low · missing test: a chunk read from disk keeps the in-a-row count

Spec §3: "a chunk already on disk leaves it as it is". No scenario has a stored chunk between failures, so an
implementation that resets the count on a disk chunk would pass. A re-asked kept chunk that now gets an answer resets the
count; that is not tested either.

**Proposal:** `kept, kept, stored, new failure` → the job fails at the new failure.

### F4 — Low · missing test: a server failure after a bad answer keeps the passage dropped

Spec §4 "Server failure between bad answers". Correct by construction (`messages` is replaced only in the catch and never
restored), but a scenario would pin it: cut off, server error, answer → request 3 has no previous passage.

### F5 — Low · missing test: kept chunks in the remaining-time estimate

Task 5 put `Unanswered` into `remainingWords` so a run that re-asks kept chunks estimates them. No `Run.RemainingTime`
scenario covers a kept chunk. The wrong behaviour would only be a too-short estimate.

### F6 — Low · process: new step phrases without a done note, `RetrySteps.cs` not in §2

CLAUDE.md asks for a reason in the task's done note for each new step phrase. Task 1 has one; tasks 3–5 added these
without a note:

- `chunk {int} kept its source text`, `chunk {int} is edited to {}`, `chunk {int} is stored as {}`
- `the run needs the model`, `the run does not need the model`
- `a trial of {int} chunks is run and fails`, `chunk {int} is translated again and it fails`
- `the model's answer is cut off {int} times` (its reason is in the doc comment only)

Each looks justified (no existing step writes a kept chunk, edits a chunk or asks `NeedsModel`). `RetrySteps.cs` now
shares the run's fake model (`context.Llm`); spec §2 does not list it.

**Proposal:** add the done notes to tasks 3–5 and the file to spec §2.

### F7 — Info · an engine restart re-asks the chunks kept earlier in the same job

`JobRunner` runs the job a second time when the engine failed mid-run (`JobRunner.cs:99`). The new `ExecuteAsync`
counts a chunk kept in the first attempt as unanswered, so the second attempt asks it again (three more requests) and
starts the in-a-row count from 0. Only after an engine crash; arguably helpful (the crash may have caused the bad
answers). No change proposed.

### F8 — Info · a correct verbatim answer counts as "no context"

`AsContext` treats any stored text equal to its source as not translated. A bibliography or a list of names the model
rightly left unchanged therefore gives the next chunk no previous passage. This is the agreed design (spec §3); the cost
is one chunk without context.

### F9 — Info · a trial does not re-ask its kept chunks

In a trial `Unanswered` checks only the file, and the trial's warnings are not kept between runs, so a chunk kept by an
earlier trial is read as it is and is not in the next trial's summary. Matches spec ("Re-run from scratch asks every
chunk again").

## 4. Recommended follow-ups

1. Add the scenarios of F1–F4 (F5 optional) under their rules; loop back to Phase 2.
2. Fix the process gaps of F6 in `todo.md` and `spec.md`.
3. Commit the implementation with `.version/pr-28` (still untracked), then task 7 with the user.

## 5. As-built diagrams

One chunk in a full run, as built. Deviations from the spec's flow diagram are in notes: the three-in-a-row check comes
before the chunk is stored (the spec diagram draws it after storing, its text says "not stored"), and the re-ask of a
kept chunk is a branch of its own.

```plantuml
@startuml
start
if (stored, and not kept by an earlier full run?) then (yes)
  :read it from disk;
  note right: in-a-row count unchanged
else (no)
  :ask with the previous passage;
  if (bad answer?) then (yes)
    :ask again without it (up to 2 more tries);
  endif
  if (usable answer?) then (yes)
    :store the translation;
    :in-a-row count = 0;
  else (no)
    if (first time asked, and 3rd in a row?) then (yes)
      :fail the job with the next step;
      note right: deviation from the spec diagram:\nchecked before storing, the third is not stored
      stop
    endif
    :store the source text,\nwarn "Not translated";
    note right: a re-asked kept chunk\nnever counts toward three
  endif
endif
:next chunk\n(no context when the stored text equals the source);
stop
@enduml
```

Who does what, as built:

```plantuml
@startuml
participant JobRunner
participant TranslationRun
participant BookTranslator
participant "model server" as Model

JobRunner -> TranslationRun : NeedsModel(plan)
note right: true also for a chunk\nkept by an earlier run
JobRunner -> TranslationRun : ExecuteAsync
TranslationRun -> BookTranslator : TranslateAsync(chunk, previous)
BookTranslator -> Model : request with previous
Model --> BookTranslator : cut off
BookTranslator -> Model : request without previous
Model --> BookTranslator : cut off
BookTranslator -> Model : request without previous
Model --> BookTranslator : cut off
BookTranslator --> TranslationRun : BadAnswerException
TranslationRun -> TranslationRun : keep source, warn, Kept++, FailedInARow++
TranslationRun --> JobRunner : RunResult (NotTranslated = 1)
JobRunner -> JobRunner : "Done: 3/3 chunks, 1 not translated."
@enduml
```
