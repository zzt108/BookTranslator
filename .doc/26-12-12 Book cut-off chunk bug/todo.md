# TODO — A book run never stops on one bad answer

Source: `spec.md` (option B). Branch: `bug/book-cut-off-chunk`. One task at a time; each ends with a green build and
tests, and a regenerated `.doc/rules-overview.md` when a feature file changed.

- [x] **1. No previous passage after a bad answer** — `BookTranslator.TranslateAsync` in `ChunkedBook.cs`: once an
  attempt threw `BadAnswerException`, the following attempts are built with `PreviousTranslated: null`.
  Rules: `Translation.PreviousContext`, `Translation.Retry` (wording only: "fails the job" → "fails the request") in
  `Translation.feature`.
  Done: new step `request {int} holds {}` (a retried chunk has several requests, so "the request for chunk {int}"
  cannot pick one); `RetrySteps` now scripts the run's shared fake model, so "the model's answer is cut off" works in runs.
  **Verification:** scenarios "cut off, then an answer → request 2 has no previous passage" and "server error, then an
  answer → request 2 keeps it" pass; the existing `Translation.Retry` scenarios pass unchanged.

- [x] **2. A chunk stored as its source text gives no context** — `TranslationRun.cs`: a stored text equal to its
  chunk's source text is not passed on as the previous passage, in `ExecuteAsync` (resume included) and in
  `RetranslateAsync`.
  Rule: `Translation.PreviousContext` in `Translation.feature`.
  **Verification:** scenarios "stored chunk equal to its source on resume → no previous passage" and "translate again
  after such a chunk → none" pass.

- [x] **3. Keep the source text when there is no usable answer** — `TranslationRun.cs`: catch `BadAnswerException` in
  `ExecuteAsync`, store `chunk.Text`, set the warning `Not translated, the source text is kept: <reason>`, report the
  note, add the `Kept` counter (also in the title condition: `Translated + Kept > 0`), `RunResult.NotTranslated` and
  its part of `Summary`. `RetranslateAsync` stays as it is.
  Rules: `Run.BadAnswer` (new) in `Run.feature`, `Translation.PreviousContext` in `Translation.feature`.
  **Verification:** scenarios pass for: cut off 3 times on chunk 2 of 3 (source stored, warned, chunk 3 translated,
  output written, summary `3/3 chunks, 1 not translated`); empty 3 times; trial (`trial 2/2, 1 not translated`); HTTP
  error 3 times fails the job; translate again cut off 3 times keeps the old translation and warning; chunk 1 kept →
  chunk 2 has no previous passage.

- [x] **4. Three chunks in a row fail the job** — `TranslationRun.cs`: count the chunks asked for the first time that
  got no answer one after another; a usable answer resets it, a chunk read from disk leaves it. The third one is not
  stored; the run throws `InvalidOperationException` with the message of spec §3 (full run and trial endings differ).
  Rule: `Run.BadAnswer` in `Run.feature`.
  **Verification:** scenarios pass for: 3 in a row (job fails, message holds the next step, third chunk not stored), in
  a full run and in a trial; 2 kept, 1 good, 2 kept → the run finishes.

- [x] **5. Running again asks the kept chunks** — `TranslationRun.cs`: in a full run a stored chunk with the
  `Not translated` warning is asked again and its warning replaced; such a re-ask never counts toward the three.
  The same "needs the model" test must serve `ExecuteAsync`, `NeedsModel` (else a book with only kept chunks left
  never starts the engine) and `remainingWords` (else the time estimate is wrong).
  Rules: `Run.Resume` (changed wording), `Run.BadAnswer` in `Run.feature`.
  **Verification:** scenarios pass for: stored chunk marked `Not translated` is asked again, the other stored chunks are
  not; only the kept and the missing chunks are asked; 2 re-asked chunks and 1 new one fail → the run goes on; a run
  with only a kept chunk left needs the model; after "Edit and Save" of the source text the chunk is not asked again.

- [x] **6. Documentation** — `docs/user-guide.md`: a short troubleshooting paragraph on "Not translated" and the
  three-in-a-row failure. `.doc/plans-issues.md`: the entry moves to Done.
  **Verification:** the paragraph matches the messages in the code word for word; `.doc/rules-overview.md` is current
  and the `Meta` scenarios pass; `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx` are green.

- [x] **7. Check against the real model** (manual, with the user) — on a copy of "The Holotropic Mind", finish the two
  missing chunks through the app.
  **Verification:** the run ends with `Done: 122/122 chunks` (with or without "not translated"), and the log of chunk
  `0016_0001` shows at most one retry before an answer, or the kept-source note.
  Done 2026-12-12: the run asked the two missing chunks (`0016_0001`, `0017_0001`) and ended with
  `Done: 122/122 chunks.`; `0016_0001` was cut off once and answered on the retry; nothing was kept as source.

## Test review follow-ups (`test-quality.md`, T1–T7)

Test tasks only: no production code changes. Each scenario must turn red under its mutant (`test-quality.md` §3).

- [x] **8. (T1) A re-ask replaces the old warning** — `Run.Resume` in `Run.feature`.
  **Verification:** "A chunk that kept its source text is asked again" also checks that the run no longer needs the model.

- [x] **9. (T2) An empty answer drops the passage too** — `Translation.PreviousContext` in `Translation.feature`.
  **Verification:** scenario "empty answer → request 2 has no previous passage" passes.

- [x] **10. (T3) A chunk on disk leaves the in-a-row count** — `Run.BadAnswer` in `Run.feature`.
  **Verification:** scenario "4 chunks, chunk 3 stored, 9 cut-offs → the run fails at chunk 4" passes.

- [x] **11. (T4) A server failure after a bad answer keeps the passage dropped** — `Translation.PreviousContext` in
  `Translation.feature`.
  **Verification:** scenario "cut off, server error, answer → request 3 has no previous passage" passes.

- [x] **12. (T5) A kept first chunk does not ask the title again** — `Translation.Title` in `Translation.feature`.
  **Verification:** scenario "title fails, chunk 1 kept → 7 requests" passes.

- [x] **13. (T6) The kept chunk is reported in the notes** — `Run.BadAnswer` in `Run.feature`.
  **Verification:** scenario "two retries, then the kept note" passes.

- [x] **14. (T7) The estimate counts kept chunks** — `Run.RemainingTime` in `Run.feature`.
  **Verification:** scenario "chunk 2 kept, 100 words → 100 seconds after chunk 1" passes.
