# Test quality — Drag and drop a book to create a project, and delete a project

Phase 5, 2026-12-07. Scope: the scenarios and steps in `git diff main` —
`tests/BookTranslator.Specs/Features/Projects.feature` (rules `Projects.Duplicate`, `Projects.Storage`,
`Projects.Delete`), `Steps/ProjectSteps.cs`, `Steps/Fakes.cs` (`RecordingFolderRecycler`). Checklist: `process.md`
§5 of the `test-review` skill; only failing items are recorded. Findings already in `review.md` are referred to, not
repeated.

## 1. Summary

16 scenarios checked (5 `Projects.Duplicate`, 4 new + 1 extended `Projects.Storage`, 6 `Projects.Delete`). Most are
sound: exact list assertions, a per-scenario temp folder, a fake recycler that really moves the folder, and the round 1
examples were each checked red without their fix. One scenario cannot fail on what its name says (T1, HIGH); the
`Projects.Duplicate` decision is tested on a copy of the production logic in a step (T2, MED). The rest are LOW.

| ID | Severity | Item | Scenario / step |
|---|---|---|---|
| T1 | [HIGH] | 1, 3 | `Projects.Delete` — "A deleted book can be uploaded again" |
| T2 | [MED] | 10 | `Projects.Duplicate` (all 5), `Projects.Storage` discard examples — step `the book {} with content {word} …` |
| T3 | [LOW] | 4 | `Projects.Delete` — "does not exist", "folder part", "file in use" |
| T4 | [LOW] | 8 | `Projects.Delete` — "does not exist" and "A name with a folder part" |
| T5 | [LOW] | 6 | `Projects.Duplicate` — two scenarios with equal titles depend on folder enumeration order |
| T6 | [LOW] | 6 | `Projects.Delete` — "A project with a file in use" depends on Windows rename semantics |
| T7 | [LOW] | 12 | two upload phrases with different meanings (`the file …` / `the book … with content …`) |
| T8 | [LOW] | 4 | `Projects.Storage` — "A project asked for after a discard" does not assert the refusal (= `review.md` R6) |

## 2. Findings

### T1 — [HIGH] "A deleted book can be uploaded again" cannot fail

```gherkin
Given the book "The Hobbit.epub" with content A was uploaded
And the project "the-hobbit" was deleted
When the book "The Hobbit.epub" with content A is uploaded
Then the projects are "the-hobbit"
```

The `Given` uses the same step as the `When` of the other delete scenarios, which catches the refusal into
`_refusal` and goes on. If the delete were refused, the upload finds the old project, reports a duplicate, creates
nothing, and the list is still `"the-hobbit"`: green. The same holds if the store still reported the deleted project
as a duplicate for any other reason (a cache, a scan that includes the recycled folder): the duplicate path also
leaves exactly `"the-hobbit"` in the list. So the `Then` cannot tell "created again" from "reported as a duplicate",
which is exactly what the title claims.

Recommended: assert that the upload was not a duplicate, and that the `Given` delete did not fail. With existing
vocabulary, for example:

```gherkin
Given the book "The Hobbit.epub" with content A was uploaded
And the project "the-hobbit" was deleted
When the book "The Hobbit.epub" with content A is uploaded
Then the book is in no project yet
And the projects are "the-hobbit"
```

`the book is in no project yet` is a new phrase (reason: `the book is already in the projects {}` cannot express an
empty list), or the existing step accepts an empty list. Also make the `Given` form of `the project {} was deleted`
fail on a refusal (a `Given` sets up a state; it must not swallow errors), e.g. split it from the `When` form.
Verification: red when `FindBySource` is changed to include the recycled folder, or when the delete is refused.

### T2 — [MED] The duplicate decision is tested on the step's copy, not on production

`WhenUploadedWithContent` re-implements `ProjectService.UploadAsync`: receive → `FindBySource` → `CreateFrom` when
nothing matches. The `Projects.Duplicate` rule ("… creates no project, unless the user asks for another one") is
decided by that `if` in the step; the production `if` in `ProjectService` (App project, not referenced by the Specs)
is not run by any scenario. A change in `UploadAsync` (for example creating before checking, or forgetting the
`catch → Discard`) keeps all scenarios green. Checklist item 10: a step should only call production code and assert.

This is a known and documented trade-off (todo intro, spec §5: the Specs project references Core only).
Recommended (follow-up, not urgent): move the decision into Core — a small `ProjectUploader` (or
`IProjectStore.UploadAsync` returning `Created` / `Duplicate`, with the two result records moved to Core) — so
`ProjectService` and the step both call it. Then the step body is one call and the rule is tested on production code.

### T3 — [LOW] "Refused" does not say why

`the delete is refused and nothing went to the Recycle Bin` checks only that some refusal was caught. The step
catches `ArgumentException`, `InvalidOperationException` and `IOException` alike, so:
- "A name with a folder part is refused" stays green if `PathsFor` stopped refusing `../x`, because `Load` checks
  `ProjectSlug.IsValid` and the delete then fails as "not found";
- "A project that does not exist is refused" and "A project with a file in use is refused" would stay green if they
  were refused for each other's reason.

The behaviour of the rule ("refused, nothing moved") still holds in each case, so the risk is low. Recommended:
reuse `the refusal names {}` (added in task 10) with a distinctive word of each message ("not found", "in use"), as
the leftover scenario already does.

### T4 — [LOW] Two near-duplicate scenarios

"A project that does not exist is refused" and "A name with a folder part is refused" differ only in the name. They
could be one `Scenario Outline` with an `Examples` table (`"dune"`, `"../x"`), ideally with the expected reason from
T3 as a column.

### T5 — [LOW] Equal titles: the order comes from the file system

"The same name with other content is another book" and "Another project can be asked for" expect
`"the-hobbit", "the-hobbit-2"` in that order, both with the title "The Hobbit". `List()` orders by title only
(`CurrentCultureIgnoreCase`), so the tie keeps the order of `Directory.EnumerateDirectories`, which is alphabetical on
NTFS but not guaranteed by .NET (other file systems, a network drive as `%TEMP%`). Recommended: a tie-break by slug in
`List()` (`ThenBy(p => p.Slug, StringComparer.Ordinal)`), which also makes "Open existing" (first by title)
deterministic; or compare as a set in these two `Then`s.

### T6 — [LOW] The "file in use" example relies on Windows

The open file is a `FileStream` with `FileShare.Read`; the probe's rename fails only because Windows refuses to rename
a folder holding a file opened without delete sharing. On Linux or macOS the rename succeeds and the scenario is red.
The app is Windows-only and the Specs run on Windows, so this is acceptable; worth one line on the step
(`GivenFileOpen`) saying the behaviour is Windows' and not a seam.

### T7 — [LOW] Two upload phrases with different meanings

`the file {} was uploaded` calls `CreateAsync` (always creates, no duplicate check); `the book {} with content {word}
was uploaded` drives the duplicate flow. `Projects.Delete` uses both ("A deleted book can be uploaded again" uses the
second, the others the first). A reader cannot tell from the Gherkin that only one of them checks for duplicates.
Recommended: a sentence in the step vocabulary (or a summary comment on the steps) stating the difference; no rename
needed.

### T8 — [LOW] The refusal in the task 11 example is not asserted

Same as `review.md` R6. The outcome is checked (no project, no folder), the refusal itself is not.

## 3. Vocabulary

New phrases in this diff and where their reason is recorded:

| Phrase | Reason recorded |
|---|---|
| `the book {} with content {word} was uploaded / is uploaded` | todo task 2 (content named by a letter; see T2, T7) |
| `the book is already in the projects {}` | todo task 2 |
| `another project is asked for`, `the upload is discarded` | todo task 2 |
| `the project {} was made before this feature`, `the project {} records the content {word}` | todo task 2 |
| `the projects are {}` | not stated; no existing step listed the projects by slug (`there is no project` only checks emptiness) |
| `nothing is left in the temporary place`, `a book was left in the temporary place by an earlier run`, `the leftovers are cleared` | todo task 1 (the examples name them; no separate reason) |
| `a file of the project {} is open`, `the project {} was deleted / is deleted`, `the folder {} went to the Recycle Bin`, `the delete is refused and nothing went to the Recycle Bin`, `the project {} is complete` | todo task 4 |
| `a folder {} is in the way`, `the refusal names {}` | todo task 10 done note |
| `there is no folder {}` | todo task 11 done note |

All phrases are new for new behaviour; no existing phrase was duplicated. The only missing reason is
`the projects are {}`; it is a general list assertion and fits the vocabulary. Steps contain no logic beyond calling
the store and asserting, except `WhenUploadedWithContent` (T2) and the `Given`/`When` sharing of the delete step (T1).

## 4. Silent-green risks

- **Edge whitespace:** file names are quoted (`"hobbit copy.epub"`); no cell relies on trimming.
- **Null:** no `(null)` cells in this diff; `SourceSha256 = null` is produced by removing the JSON property, and the
  step asserts the property was really there (`json.Remove(...).Should().BeTrue()`), so a renamed property cannot make
  the backfill example silently pass.
- **Culture:** `List()` sorts by `CurrentCultureIgnoreCase`; only the tie in T5 matters, the titles in this diff are
  ASCII.
- **Hash format:** the expected hash is computed with `SHA256.HashData` + `Convert.ToHexStringLower` — an independent
  path from the production `IncrementalHash`, and it pins lower case.
- **Read-only leftovers:** the leftover file is made read-only, so the attribute clearing in `DeleteFolder` is really
  needed for the example to pass.

## 5. Declarative steps and rule agreement

The scenarios read as behaviour (what the user does and sees), not as call scripts. Each `Rule:` description agrees
with its scenarios; the only mismatch between a title and its assertion is T1.

## 6. Rules overview

`.doc/rules-overview.md` matches the diff: `Projects.Duplicate` (✅, 5 scenarios, 5 cases), `Projects.Storage` (✅, 6
scenarios, 7 cases), `Projects.Delete` (✅, 6 scenarios, 6 cases), descriptions identical to the `Rule:` blocks, total
40 ✅. The `Meta` scenarios that guard it are green (218 passed in the Phase 4 round 2 run).

## 7. Recommended follow-ups

1. T1 — fix the scenario and the `Given` form of the delete step (before merge; the scenario currently proves nothing).
2. T3 + T4 — one `Scenario Outline` for the refusals with the reason checked through `the refusal names {}`.
3. T5 — tie-break by slug in `List()` (production change, one line) or set comparison in the two `Then`s.
4. T8 (= R6), T6, T7 — small; can ride along with 2.
5. T2 — backlog: move the upload decision into Core so the `Projects.Duplicate` scenarios run production code.
