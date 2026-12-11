# Repair follow-ups: lost timing code colon, and the lines Repair translated

Two backlog entries of 2026-12-11 (`.doc/plans-issues.md`), done as one feature at the user's request. Both were reported
during Supporting sources / task 16 (German RDR2 run).

## A. The model drops the trailing colon of a subtitle timing code

**Actual:** the German RDR2 project keeps 8 lines as `English text kept` after Repair, each with
`structural tokens differ` for the German and the English text. **Expected:** they are translated.

Cause, from replaying the 8 English texts once against the engine (Qwen3.6 Q6_K): 4 answers write `~sl:1.0:~` as
`~sl:1.0~` (once `~sl:~` as `~sl~`), 2 drop a mid-sentence code altogether, 2 pass.

Idea: restore a colon the model lost when the source has exactly that code, as `StringTable.BentPrefix` does for line
prefixes; a code dropped altogether stays a failure. Whether German step 1 fails the same way is not measured.

## B. Lines that Repair translates leave the Review list without a trace

**Actual:** after Repair a line translated from a supporting source is no longer listed; its
`translated via <Language>` warning shows only on its chunk, among all other warnings (28 such lines in the German RDR2
run). **Expected:** the user can see what the last Repair translated.

Idea: a list or filter of these lines on the Review tab.

## Decisions

Agreed on 2026-12-11 (Phase 1):

- **D1** The colon restore lives in the format: `IStringTableFormat` gets a token repair step; the RDR2 format restores a
  lost `:` before the closing `~`. `TokenCheck` stays format-neutral.
- **D2** The restore runs on every model answer (batch, alone, via a supporting source), and writes a note to the run
  log, like `closed 1 broken prefix`. It does not run on a line the user edits (`CheckLine`). Lines already stored as
  given up need no migration: "Translate open lines again" asks them via the supporting sources again.
- **D3** Part B lists every line whose stored warning is `translated via …`, from the run, a Repair or a retranslation
  alike; nothing new is stored.
- **D4** The list is its own table on the Review tab, apart from the suspect lines (its lines are not open and are not
  asked again). The lines are found in Core, so the rule can be tested with Reqnroll.
- Example Mapping: yes, one rule for each part.
