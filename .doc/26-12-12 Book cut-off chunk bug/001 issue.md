# A book run dies on one chunk whose answer is cut off

## Request (user, 2026-12-12)

The second full run of "The Holotropic Mind" failed; the user did not understand why, because the book had been finished
by the first run. Analyse it and fix it.

## Seen

- 2026-12-11 22:24-22:25: chunk `0016_0001`, `retry 1`, `retry 2`, then `The model's answer was cut off at the length
  limit.`; the full run failed at 120 of 122 chunks (`app-20261211.log`).
- The first run (finished 20:26) had translated the same chunk.

## Expected

One chunk the model cannot answer does not stop the whole book.
