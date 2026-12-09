# Test quality: XML string table translation (Phase 5)

Scope: every scenario and step definition in the diff of `feature/xml-translation` against `main` (working tree):
`Features/StringTable.feature` (new, 19 rules), `Projects.feature` (`Projects.Storage`), `Run.feature`
(`Run.SettingsDrift`), `Steps/StringTableSteps.cs` (new) and the changed `DriftSteps`, `Fakes`, `OutputSteps`,
`ProjectSteps`, `RunContext`, `RunSteps`, `TranslationSteps`. Checklist: test-review `process.md` §5; only failing
items are recorded. `review.md` findings are referred to, not repeated.

## 1. Summary & verdict

The suite is in good shape: the scenarios read as behaviour, almost every assertion is exact (`Be`, `Equal`, byte
compare), the oracles are literals in the feature file, every example of spec §5 has a scenario, and the risky cells
(edge whitespace, empty text, `\n`) are quoted. 438 tests green, `Meta` green.

No `[BUG]` or `[HIGH]`. Two `[MED]` (an untested behaviour; a step phrase that means two different things), the rest
`[LOW]`. **Verdict: acceptable as is; T1 and T2 are worth fixing together with `review.md` F1/F4/F5.**

## 2. Findings

### T1 — [MED] — `NumberedLines.Parse` refuses characters XML cannot hold, with no scenario (checklist 1, 12)

Phase 3 added the check (`invalid character in <n>`, done note 6–16) so a control character from the model cannot
break the XML writer. No scenario covers it, and the `StringTable.NumberedLines` description does not mention it. If
the check were removed, every test stays green and the first such answer crashes the output write.

Proposed: one row in "Anything else is refused" (a response holding `\u0001`, reason `"invalid character in 1"`;
needs a way to write the character in a cell, e.g. the existing `LinesArg` escape if it has one, otherwise a small
`\u` escape). Rule wording (the user decides):

```diff
-A batch is sent as numbered lines and its response must hold exactly the same numbers, once each and in order.
+A batch is sent as numbered lines and its response must hold exactly the same numbers, once each and in order, with text the file can hold.
```

### T2 — [MED] — "chunk N" means two different chunks (checklist 10, 12)

- `the run warns {} for chunk {int}` (existing, `RunSteps`) reads `ChunkId(number, 1)`: chunk N = chapter N.
- `chunk {int} is stored as {}` (new, `RunSteps`) reads `ChunkId(1, number)`: chunk N = the N-th chunk of chapter 1.
- `batch {int} has the warning {}` / `batch {int} is stored as {}` / `batch {int} is edited to {}` (new) also mean
  `ChunkId(1, number)`.

The string table scenarios only use number 1, where both readings meet, so everything is green today. A later
`the run warns "…" for chunk 2` on a string table looks at `0002_0001` and fails with a `KeyNotFoundException` that
does not explain itself. Proposed: for string tables use the `batch` phrases only (`batch 1 has the warning …` in
`StringTable.Fallback` instead of `the run warns … for chunk 1`; a `batch {int} is stored as` Then instead of
`chunk {int} is stored as`), and remove the new `chunk {int} is stored as` binding, or make it take the chunk file
name as the book steps do.

### T3 — [LOW] — Fallback scenarios do not assert the warning side (checklist 1)

- "A batch with a missing line is asked string by string" and "A cut-off batch is asked string by string": the
  strings end up translated, so the chunk must have **no** warning; not asserted.
- "A batch of one is not asked in smaller pieces": the source text is kept, so there must be a warning
  ("line 1: source text kept (…)"); not asserted (= `review.md` F4, second point).

The first two are also near-duplicates differing only in the `Given` (checklist 8); a Scenario Outline with the
failure as a column would cover both, plus the warning assertion.

### T4 — [LOW] — Fallback: the transport error while asking alone has no scenario

= `review.md` F4, first point. The rule says "Only a failure to reach the model stops the run"; only the batch-level
HTTP error is checked.

### T5 — [LOW] — Layout drift: Review Save and Translate again have no scenario

= `review.md` F5. `Run.SettingsDrift` checks the run and the rebuild; `TranslationSources.SaveEdit` and
`TranslationRun.RetranslateAsync` refuse too, untested.

### T6 — [LOW] — `StringTable.Request` checks the system message loosely (checklist 4)

"The messages of a batch" asserts that the system message contains `"string table"`, `"Red Dead Redemption 2"` and the
glossary line. `"string table"` is in the first sentence, so dropping every generic rule ("one line per input line",
"copy control codes unchanged" …) keeps it green. Proposed: add one rule sentence that matters for correctness, e.g.
`"exactly one line for each input line"`, to the list. Not an exact compare: that would be a change detector on the
prompt text.

### T7 — [LOW] — `the output folder holds only the EPUB and Markdown just written` lost its independent oracle (checklist 2)

Before: the folder had to equal `[Epub, Markdown]`, two named files. Now: it must equal `_files.Files`, the list the
production code returns. If the book output ever returned and wrote a third file, the step stays green although its
name says "only the EPUB and Markdown". Proposed: assert two files, one `.epub` and one `.md`
(`_files.Epub()`, `_files.Markdown()`), as before.

### T8 — [LOW] — Environment-dependent expectations (checklist 6)

- `StringTable.UnknownFormat`, row `"<StringTable>"` expects `"Unexpected end of file"`: the text of `XmlException`,
  which .NET localizes when a language pack is installed. Proposed: assert only that it is refused (any reason), or
  check a stable part such as the line / position.
- `the string table output name is built for {} in a folder of {int} characters` builds `"C:/" + …`: Windows only.
  Acceptable for a Windows tray app; noted so a cross-platform CI does not surprise anyone.

### T9 — [LOW] — Small gaps in `StringTable.Rdr2Structure` (checklist 1)

- "An empty string is accepted" asserts only the format name, not that `0x1` is read with an empty text.
- Text directly inside `<StringTable>` (`unexpected text in <StringTable>`) is refused by the code but has no row.

### T10 — [LOW] — Logic in a step, with a dead branch (checklist 10)

`the string table path note is {word}` branches on `set` / `absent`; only `set` is used. Proposed: two plain phrases
(`… path note is set` / `… has no path note`), or reuse the book's `no path warning is reported`.

### T11 — [LOW] — "the book is translated" for a string table (checklist 12)

String table scenarios run with `When the book is translated` (and `… and the run fails`). Reusing the run phrase is
in line with "existing vocabulary first", but it reads oddly in `StringTable.feature`. Acceptable; if the vocabulary is
tidied later, `the source is translated` could bind both.

## 3. Vocabulary

New step phrases come with a general reason in `todo.md` (done note 6–16 and task 4): reading / writing a table,
tokens, batches, numbered lines, the request, a string table project and its stored or edited batches, the output
table and name, failing responses, a refused rebuild, an `.xml` upload, an old `run.json`. Checked: no existing book
phrase could state these cases. Exceptions are T2 (overlap of "chunk" and "batch") and T10 (logic in a step).

## 4. Silent-green risks

- Edge whitespace: `" x "`, `"[1]  A "` are quoted; the `EdgeWhitespace` and `NumberedLines` rows really carry the
  spaces. ✅
- Empty text: `""` cells in `Rdr2RoundTrip` and `CopyWithoutLetters` are quoted. ✅
- Null: `(null)` / `(none)` written explicitly in `StructuralTokens`, `FormatTokens`, `Rdr2Tokens`, `ReviewSave`. ✅
- Culture: word counts parsed with `InvariantCulture`; the only culture-sensitive expectation is T8's parser message.
- Line ends: the fixtures are protected by `Fixtures/.gitattributes` (`*.xml -text`); without it a checkout with
  `core.autocrlf` would turn the byte compare red, not green, so the risk is a false red. ✅
- `GivenOldRunFile` asserts the `sourceLayout` property existed before removing it, so the "old run.json" scenario
  cannot pass by removing nothing. ✅

## 5. Rules overview

`.doc/rules-overview.md` matches the diff: 19 `StringTable.*` rules, all ✅, with the scenario / example counts of
`StringTable.feature`; `Projects.Storage` shows the changed description (8 scenarios, 9 examples) and
`Run.SettingsDrift` 11 / 11. The `Meta` scenarios are green.

## 6. Recommended follow-ups

1. T1 (scenario + the proposed rule wording, if the user approves the wording).
2. T2 (one meaning per phrase).
3. T3–T5 together with `review.md` F1, F4, F5.
4. T6–T11 when convenient; none blocks the merge.
