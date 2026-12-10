# String table runs spend about half their time on retries

## Request (user, 2026-12-10)

Full job "RDR2 German Translation" (string table, 5589 batches of up to 40 strings):

> Translating 1191 / 5589 chunks (last 0001_1191) · 31,3 token/s · ETA 100 h 26 min · 433 retries
>
> why are there so much retries?

Then: put it into the backlog, then start Phase 1 for it.

## Findings (2026-12-10, from code reading and the llama-server log)

Setup: built-in profile `qwen36-35b-a3b-q6k` (Qwen3.6 35B A3B, UD-Q6_K), temperature 0.3, thinking off, context
16384, chunk size 300 words. `run.json`: 811 retries for 1193 completed chunks (the panel's 433 counts only the
job started at 01:35).

Requests in `llama-server-20261210.log`:

| Kind | Count | Generated tokens |
|---|---|---|
| Batch, first ask | 716 | ~708k |
| Batch, identical re-ask (prompt fully cached, 4 tokens) | 429 | ~661k |
| Single string (fallback) | 4295 | ~99k |

Causes:

1. **Runaway generations.** 28 batch requests (8 first asks, 20 re-asks) generated 15–16k tokens: a repetition
   loop that stops only at the context limit and ends in `ResponseCutOffException`. About 9 min each at 30 t/s,
   about 4 h on that day. `LlmClient.ChatAsync` sends no `max_tokens`; `RequestSettings` holds only temperature,
   the thinking switch and the prompt kind.
2. **Whole-batch re-ask.** `StringTableSource.BatchTranslator.AskAsync` treats one structural token mismatch in any
   line as a failed attempt and asks the whole batch again (up to 3 times) before the mismatched lines are asked
   alone.
3. **Single-string fallback.** After 3 batch answers with broken numbering (`NumberedLinesException`), every string
   of the batch is asked alone, each with its own retries.
4. **Delay on bad answers.** `RetryPolicy` waits 10 s before every retry, including a bad answer the server
   returned fine (429 × 10 s, about 1.2 h on that day).
5. **No reason logged.** `onRetry` ignores the exception, so the causes above were inferred from token counts.

Model card (https://huggingface.co/Qwen/Qwen3.6-35B-A3B, read 2026-12-10), non-thinking mode: temperature 0.7,
top_p 0.8, top_k 20, min_p 0, presence_penalty 1.5, repetition_penalty 1.0. The card says presence_penalty 0–2
reduces endless repetition, and that high values may cause language mixing.

Backlog entry: `.doc/plans-issues.md`, "String table runs spend about half their time on retries (2026-12-10)".
