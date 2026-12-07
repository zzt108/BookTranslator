# Test quality — Title and author

Phase 5, 2026-12-07. Scope: the scenarios and steps in the diff of `feature/title-and-author` against `main`
(working tree): `Projects.feature` (`Projects.AuthorList`, `Projects.Metadata`), `Output.feature` (`Output.Authors`,
`Output.Refresh`, changed `Output.Metadata`), `MetadataSteps.cs`, `OptionalListArg` in
`BookArgumentTransformations.cs`, the `Given` alias in `OutputSteps.cs`. Checklist: `process.md` §5 of the
`test-review` skill; only failing items are recorded. Suite state: 264 passed, 0 failed.

## 1. Summary

The new scenarios are short and declarative, all text cells are quoted, and `(null)` / `(none)` are explicit. One
scenario cannot fail (T1), and two examples pass for a wrong implementation too (T2, T3). The rest are wording,
vocabulary and robustness issues.

| ID | Severity | Rule | Scenario / step | Checklist item |
|---|---|---|---|---|
| T1 | [HIGH] | `Projects.Metadata` | Saving the title keeps the saved languages | 1 Can it fail? |
| T2 | [MED] | `Output.Authors` | The project's authors replace the source's | 1, 3 |
| T3 | [MED] | `Output.Authors` | Placeholder authors of the source are left out | 1 |
| T4 | [LOW] | `Output.Refresh` | `Then the EPUB authors are {}` after a save | 4, 5 (robustness) |
| T5 | [LOW] | `Output.Metadata` | The translated title and the source author are in the output | 12 Declarative, rule agrees |
| T6 | [LOW] | all | new step phrases | 10 Vocabulary |
| T7 | [LOW] | `Output.Refresh`, `Projects.AuthorList` | missing examples | gaps |

## 2. Findings

### T1 [HIGH] — "Saving the title keeps the saved languages" cannot fail — fixed (todo task 11)

`Given the project translates from "English" to "Hungarian"` sets the record's **default** values
(`TranslationProject.From = "English"`, `To = "Hungarian"`). The scenario stays green for a `ProjectMetadata` that
keeps the stored languages, and also for one that builds a fresh project with defaults and loses them. It goes further
than review F4, where the only concern was that a stale snapshot cannot be expressed: as written, the example guards
nothing about the languages.

Fix: use a non-default pair and assert both languages:

```gherkin
Scenario: Saving the title keeps the saved languages
  Given the project translates from "German" to "Hungarian"
  When the translated title "Felelet Jóbnak" is saved
  Then the translated title is "Felelet Jóbnak"
  And the project translates from "German" to "Hungarian"
```

(The `Then` phrase is part of T6.)

### T2 [MED] — "The project's authors replace the source's" does not show replacement — fixed (todo task 12)

The source author is `"Unknown Author"`, which `SourceAuthors.Usable` drops anyway. An implementation that **merges**
the project's authors with the usable source authors writes `"Carl Gustav Jung"` too and passes. The name promises
"replace", but the assertion cannot tell replacing from merging.

Fix: a real source author, so a merge would show:

```gherkin
Scenario: The project's authors replace the source's
  Given a source EPUB titled "Answer to Job" by the authors "C. G. Jung"
  And the project has the authors "Carl Gustav Jung"
  ...
  Then the EPUB authors are "Carl Gustav Jung"
```

The current `"Unknown Author"` example may stay as a second row of an outline. That is the real "Antwort auf Hiob"
case.

### T3 [MED] — the placeholder rows do not pin the whole-value match — fixed (todo task 12)

Spec §3 says the whole value is compared. Every row of the outline is either an exact placeholder or a name without
the word "unknown", so a `Contains` or `StartsWith` implementation passes all of them and would drop a real name such
as `"Unknown Writers Guild"`.

Fix: add one kept row to the outline:

```gherkin
| "Unknown Writers Guild" | "Unknown Writers Guild" |
```

Note: "edge whitespace ignored" (spec §3) cannot be reached through this path, because `BookReader` trims the
authors before `Usable` sees them. `Usable`'s `Trim()` is defensive. No action is needed unless `Usable` gets another
caller.

### T4 [LOW] — the EPUB assertions read the file of the last rebuild, not of the save — fixed (todo task 13)

`OutputSteps.ThenEpubAuthors` (and `the EPUB title is`, `the EPUB navigation title is`) read `_path`, which only
`the output is rebuilt` sets. `MetadataSteps.Save` sets `context.LastOutput`, not `_path`. In "Saved authors reach
the existing EPUB" the assertion therefore opens the file written by the `Given` rebuild. It sees the new authors only
because the file name does not change with the authors. A future scenario that saves a title and checks the EPUB title
would read a deleted or stale file. That fails loudly, but for the wrong reason.

Fix: the EPUB and Markdown `Then` steps read `context.LastOutput` (`Epub`, `Markdown`), which both the rebuild and the
save set. `the output EPUB is named {}` already does this.

### T5 [LOW] — an `Output.Metadata` scenario still asserts the authors — fixed (todo task 14)

The changed `Output.Metadata` description no longer mentions authors, but "The translated title and the source author
are in the output" still has `And the EPUB authors are "J. R. R. Tolkien"` and says "source author" in its name.
Output.Authors ("Every author of an EPUB source is listed, in order") covers it.

Fix: drop the author step and rename to "The translated title is in the output". The "Characters that XML and file
names treat specially" scenario keeps its author step on purpose (todo task 3: it checks escaping in both fields).

### T6 [LOW] — vocabulary — fixed (todo task 11, 14)

The todo names `the authors field text {} is read`, `the authors are {}`, `the authors {} are shown in the field`,
`the field text is {}`, `the project has the authors {}`, `the translated title {} is saved` and
`the authors {} are saved`. The following new phrases have no reason recorded (todo has no done notes):

- `Then the project translates from the language {}`: asymmetric to the existing
  `Given the project translates from {} to {}`. Replace it with `Then the project translates from {} to {}` (see T1).
- `Then the project authors are {}` next to `Then the authors are {}`: two near-synonyms for different subjects
  (the stored project versus the parsed field text). Rename the field one to `Then the field gives the authors {}`.
- `Then there is no output folder`, `Given the project file holds an empty author list`,
  `When the project file is read`: needed, fine. Only the reason is missing.
- `Given the output is rebuilt` (a `Given` alias of the existing `When`): fine. Record the reason.

Fix: rename the two phrases above, and add one done-note line per new phrase to todo task 1, 2 or 4.

### T7 [LOW] — gaps — fixed (todo task 15)

- `Output.Refresh`: no example with an upper-case `.EPUB` extension (review F5).
- `Projects.AuthorList`: `Format` of an empty list (`(none)` → `""`), which is what the Source tab shows for
  `Authors = null`. Cheap and documents the empty-field convention.

## 3. Silent-green risks — checked, no finding

- **Edge whitespace:** `"  A babó "`, `"   "`, `"  Le Guin, Ursula K.  "`, `" & "` are quoted and survive Gherkin
  trimming.
- **Null versus empty:** `(null)` (`OptionalListArg`) and `(none)` (`ListArg`) are distinct. `ListArg` throws on an
  unquoted cell, and `OptionalListArg` delegates to it, so a lost quote fails loudly.
- **JSON key:** the empty-list example writes `"authors"`; `Json.Options` uses `JsonSerializerDefaults.Web`
  (camelCase, case-insensitive), so the key is the real one. Todo task 2 records the mutation check (red without the
  `init` normalisation).
- **Culture:** placeholder matching uses `StringComparer.OrdinalIgnoreCase`; nothing depends on the machine culture.
- **Shared paths:** `MetadataSteps` uses the scenario's `TempFolder` and a `RecordingFolderRecycler` inside it.

## 4. Declarative steps

The scenarios read as behaviour ("When the translated title "A babó" is saved", "Then the output folder holds exactly
the files ..."). The one technical pair, "the project file holds an empty author list" / "the project file is read",
mirrors the rule's own JSON example and is acceptable. Rule descriptions and scenarios agree, except T5.

## 5. Rules overview

`.doc/rules-overview.md` matches the diff: ✅ 45 · ◐ 1. `Output.Metadata` has the new wording with 4 scenarios / 5
examples (8 / 9 before, minus the 4 moved). `Output.Authors` has 6 / 10, `Output.Refresh` 4 / 4,
`Projects.AuthorList` 2 / 6 and `Projects.Metadata` 5 / 6, which matches a count of the feature files. The `Meta`
scenarios are green.

## 6. Recommended Follow-ups

1. T1: non-default languages in the `Projects.Metadata` example, asserting both languages.
2. T2, T3: a real source author in the replace example; an `"Unknown Writers Guild"` row.
3. T4: EPUB and Markdown `Then` steps read `context.LastOutput`.
4. T5, T6: rename the scenario and the two step phrases; done notes for the new phrases.
5. T7: optional rows (`.EPUB`, `Format` of an empty list).

Together with review F1–F3 (backlog entry, spec wording) these are one Phase 2 round of small tasks.
