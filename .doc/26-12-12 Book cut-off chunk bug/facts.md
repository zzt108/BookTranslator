# Facts

## Measured (2026-12-12, Qwen3.6 35B A3B Q6_K, temperature 0.3, the request of the failed chunk rebuilt)

| Request | Cut off (`finish_reason = length`) | Good answers |
|---|---|---|
| as sent by the app (with the previous passage) | 7 of 10 | 298-320 tokens |
| the same without the previous passage | 0 of 10 | 294-311 tokens |

- The chunk: the end of a bibliography, 5 paragraphs, 883 characters, limit 1324 tokens.
- A cut-off answer is a repetition loop ("Songer, L. Songer, E. Songer, D.:" until the limit), starting where the source
  has `___.` (a repeated author).
- Three identical attempts at 0.7 each would fail about one time in three.

## Code

- `ChunkedBook.cs`, `BookTranslator.TranslateAsync`: the messages are built once, so every retry sends the same request.
- `RetryPolicy`: 3 attempts, a `BadAnswerException` without a pause; after the third the exception ends the run.
- `LlmClient.ChatAsync` throws `ResponseCutOffException` and drops the text, so nothing of the answer is kept; rejected
  answers are saved only for string tables.
- String tables have a fallback (string by string, then supporting source, then the source text with a warning).
- The same `TranslateAsync` serves a trial and a retranslation from Review.
