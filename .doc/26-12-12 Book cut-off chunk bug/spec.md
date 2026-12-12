# Spec — A book run never stops on one bad answer

## 1. Context & Goal

A book chunk is sent with the last two paragraphs of the previous translation as context. Every retry sends the same
request, and after the third bad answer (`BadAnswerException`: cut off, or empty) the exception ends the whole job.
Measured on the failed chunk of "The Holotropic Mind" (`facts.md`): 7 of 10 answers loop with the previous passage,
0 of 10 without it.

Agreed with the user (option B):

1. After a bad answer the chunk is asked again **without** the previous passage.
2. If all three attempts give a bad answer, the run **keeps the source text** for that chunk, warns, and goes on.
3. **Three chunks in a row** without a usable answer fail the job (a broken profile or model, not a bad chunk).
4. **The user is told what to do:** the failure message says the next step, and running the book again asks the kept
   chunks again. No chunk has to be repaired by hand.

A failure of the model server (HTTP error, engine down) still fails the job as today. String tables are not affected:
their translator already handles bad answers itself.

## 2. Affected Files

- `src/BookTranslator.Core/Translation/ChunkedBook.cs` — `BookTranslator.TranslateAsync`: no context after a bad answer.
- `src/BookTranslator.Core/Translation/TranslationRun.cs` — keep the source text, no context from a kept chunk,
  `RunResult.NotTranslated`.
- `tests/BookTranslator.Specs/Features/Translation.feature` — `Translation.Retry`, `Translation.PreviousContext`.
- `tests/BookTranslator.Specs/Features/Run.feature` — new rule `Run.BadAnswer`.
- `tests/BookTranslator.Specs/Steps/RunSteps.cs` — only for a step the existing vocabulary lacks.
- `.doc/rules-overview.md` — regenerated.
- `docs/user-guide.md` — short troubleshooting paragraph: "Not translated" and the three-in-a-row failure.
- `.doc/plans-issues.md` — the entry moves to Done.

## 3. Architecture & Data Flow

No new type or interface. Two places change.

**`BookTranslator.TranslateAsync`** (how one chunk is asked). It builds the messages with the previous passage, as
today. Inside the retried action: once an attempt threw `BadAnswerException`, the following attempts use the messages
built with `PreviousTranslated: null`. Attempts stay 3 in all (`RetryPolicy` unchanged). This covers the full run, the
trial and "Translate again".

**`TranslationRun.ExecuteAsync`** (what a run does when the chunk still has no answer):

- It catches `BadAnswerException` around `source.Translator.TranslateAsync`.
- It stores `chunk.Text` as the chunk, sets the warning `Not translated, the source text is kept: <reason>`, and reports
  the note `not translated, the source text is kept (<reason>)` through `job.OnNote`.
- The chunk counts as completed, not as translated: `RunState` gets a `Kept` counter. The title is not proposed a
  second time (`Translated + Kept > 0`).
- `RunResult` gets `int NotTranslated = 0`; `Summary` appends `, 1 not translated` when it is not 0, so the job's end
  message says it: `Done: 122/122 chunks, 1 not translated.`

**Three in a row.** `RunState` also counts the chunks asked for the first time that got no answer one after another; a
chunk with a usable answer sets the count to 0, a chunk already on disk leaves it as it is. The third such chunk is not
stored and the job fails. Trial and full run alike.

**What the user reads.** The job's message is the only new text on screen; it shows as "Last job" on the project page
and the Dashboard, and in the log. No UI change. For a full run:

> 3 chunks in a row got no usable answer. The model's answer was cut off at the length limit. Finished chunks are kept.
> Add the book to the queue again (Run tab). If it stops again, check the profile with a trial; a changed model, prompt,
> temperature or thinking setting needs "Reset run", which translates the whole book again.

For a trial it ends: "Try another profile; "Re-run from scratch" asks every chunk again."

**Running again retries the kept chunks.** In a full run a stored chunk that carries the `Not translated` warning is
asked again. Its warning is replaced by the new result. Such a re-ask never counts toward the three in a row, so
running again always gets further, also past three chunks the model really cannot answer.

**Context after a kept chunk.** A stored text equal to its chunk's source text is not a translation and is not sent as
"previous passage (already translated)". The same test serves the next chunk in `ExecuteAsync` (also after a resume)
and `RetranslateAsync`. No new file or manifest field.

**`RetranslateAsync` does not fall back:** after three bad answers it fails as today, so it never replaces a translation
with the source text.

SOLID: "how to ask" stays in the book translator, "what a run does with no answer" stays in the run.

## 4. Edge Cases & Risks

- **No previous passage** (first chunk): the three requests are identical; then the source is kept.
- **Server failure between bad answers:** the context stays dropped after a bad answer; a server failure alone does not
  drop it. If the third attempt is a server failure, the job fails as today.
- **Resume:** kept chunks are asked again (see §3). "Translate again" on the Review tab still works for a single one.
  A finished book with a kept chunk: adding it to the queue again retries just that chunk and rewrites the output.
- **Edit and Save on the Review tab** recomputes the warnings, so saving the source text unchanged removes
  `Not translated`. That is how the user accepts a source text: the chunk is not asked again.
- **Broken setup** (every answer bad): the job fails at the third chunk. The two chunks before it stay stored as source
  text with their warning and are asked again by the next run.
- **Settings drift:** changing model, prompt, temperature or thinking after a run started still needs "Reset run"
  (existing rule `Run.SettingsDrift`). The message says so; this spec does not loosen it.
- **Style:** a chunk asked without context may differ in register from its neighbours. Better than no chunk.
- **Cancel:** `OperationCanceledException` is not a `BadAnswerException`; cancelling works as before.
- **Time:** a kept chunk costs three requests up to the output limit (the bibliography case: about 2 minutes).

### Open questions

None. Q1 (stop after several kept chunks in a row) was decided by the user on 2026-12-12: yes, after 3.

## 5. Verification Strategy — Rules & Examples

Rule wording is the user's; these are proposals.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Translation.Retry` | Changed | existing scenarios unchanged (they check the retry policy) | — | `Translation.feature` |
| `Translation.PreviousContext` | Changed | cut off then answer → request 2 has no previous passage; server error then answer → request 2 keeps it; chunk 1 kept as source → chunk 2 has none; stored chunk equal to its source on resume → none; retranslate after a kept chunk → none | — | `Translation.feature` |
| `Run.Resume` | Changed | stored chunk marked `Not translated` → asked again; other stored chunks → not asked | — | `Run.feature` |
| `Run.BadAnswer` | New | 3× cut off for chunk 2 of 3 → chunk 2 holds the source, warned, chunk 3 translated, output written, summary `3/3 chunks, 1 not translated`; 3× empty → same; trial → same, `trial 2/2, 1 not translated`; 3× HTTP error → job fails; retranslate 3× cut off → old translation and warning stay, job fails; 3 kept in a row → job fails with the next step in the message, the third is not stored; 2 kept, 1 good, 2 kept → run finishes; run again → only the kept and the missing chunks are asked; 2 re-asked chunks and 1 new one fail → run goes on | — | `Run.feature` |

Proposed wording:

- `Translation.Retry`: "A failed request is tried up to three times in all; only a failure of the model server waits 10
  seconds before the next try, a bad answer is asked again at once. The last error fails the request. A cancelled job is
  not retried." (only "fails the job" → "fails the request")
- `Translation.PreviousContext`: "Each request carries the last two paragraphs of the previous chunk's translation as
  context, also when that chunk was translated earlier. After a bad answer, and after a chunk that kept its source text,
  the request carries none."
- `Run.Resume`: "A run translates the chunks that are not there yet and those that kept their source text; half-written
  files are removed; the output is written even when nothing was left to translate."
- `Run.BadAnswer`: "A book chunk without a usable answer after three tries keeps its source text with a warning, and the
  run goes on; its summary counts such chunks. Three such chunks in a row fail the job. A failure of the model server still fails the job. Translating one chunk
  again never replaces its translation with the source."

The first chunk of a kept-source scenario must have no title request in the way (the project has a translated title).

Checks outside the suite: replay the failed request against the real model (`facts.md`) through the app, by finishing
the two missing chunks of a copy of "The Holotropic Mind".

## 6. Diagrams

One chunk in a full run:

```plantuml
@startuml
start
:ask with the previous passage;
if (bad answer?) then (yes)
  :ask again without it (up to 2 more tries);
  if (still bad?) then (yes)
    :store the source text,
    warn "Not translated";
  else (no)
    :store the translation;
  endif
else (no)
  :store the translation;
endif
if (3rd kept chunk in a row?) then (yes)
  :fail the job;
  stop
endif
:next chunk
(no context after a kept chunk);
stop
@enduml
```

Who does what:

```plantuml
@startuml
participant TranslationRun
participant BookTranslator
participant "model server" as Model

TranslationRun -> BookTranslator : TranslateAsync(chunk, previous)
BookTranslator -> Model : request with previous
Model --> BookTranslator : cut off
BookTranslator -> Model : request without previous
Model --> BookTranslator : cut off
BookTranslator -> Model : request without previous
Model --> BookTranslator : cut off
BookTranslator --> TranslationRun : BadAnswerException
TranslationRun -> TranslationRun : keep source, warn, count
@enduml
```
