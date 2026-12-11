# Chinese as a source language

## Request (user, 2026-12-11)

Russian and Chinese are missing from the language selectors. The user may want to translate texts about the Tao from
Chinese (into Hungarian). Russian was added at once; Chinese needs this feature.

## Findings so far (2026-12-11)

Read from the code:

- `Chunker.CountWords` counts `\S+`, so a Chinese paragraph without spaces is one word: chunks and string batches grow
  far past the chunk size.
- `Chunker.SplitLong` splits only after `. ! ? …` followed by white space, not after `。！？`.
- `OutputLimit.For` gives `max(256, 1.5 × characters)` as `max_tokens` (thinking off).
- `BookReader.PdfTextToParagraphs` starts a new paragraph only before an upper-case letter, a quote or a dash, and ends
  a sentence only at `. ! ? … : ” " ’`. Chinese lines match neither, so only empty lines separate paragraphs.
- `SuspectLines` knows only `.!?…` as sentence ends.

Measured with the engine (Qwen3.6 35B Q6_K, temperature 0.3, thinking off, book prompt, three short Classical Chinese
passages: Tao Te Ching 1 and 8, the opening of Zhuangzi):

| Passage | Characters | Completion tokens | Tokens per character |
|---|---|---|---|
| Tao Te Ching 1 | 74 | 148 | 2.00 |
| Tao Te Ching 8 | 63 | 127 | 2.02 |
| Zhuangzi 1 | 77 | 139 | 1.81 |

- So a Chinese text longer than about 130 characters needs more tokens than the present limit allows, and the answer
  would be cut off. Not reproduced with a long chunk.
- Quality: readable and mostly faithful, with some grammar slips. Two of three answers start with a dialogue dash that
  does not belong there (the Hungarian dialogue rule of the prompt).

Existing data: the German Zhuangzi project (184 stored chunks) holds 1,024 Chinese characters in its EPUB. A counting
rule that looks at the characters of the text would move its chunk boundaries under the stored chunks.
