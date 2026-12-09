# Test quality — User friendly UI (Phase 5)

Branch `feature/user-friendly-ui` (PR 15) at `639a526`, against `main`, reviewed 2026-12-09.
Checklist: `test-review` skill, `process.md` §5. Only failing items are recorded.

## 1. Summary & Verdict

The diff adds 18 examples under three rules in `Features/Projects.feature` (`Projects.CreatedAt` 5,
`Projects.Sort` 6, `Projects.Filter` 7) and nine step definitions in `Steps/ProjectSteps.cs`. The scenarios are
declarative, the time cells are explicit (`"yyyy-MM-dd HH:mm"`, UTC, parsed with the invariant culture), the filter
examples spell out edge whitespace, empty and `(null)`, and every `CreatedAt` example tells the file and the folder
apart with distinct dates.

One real gap: the two tie-break scenarios of `Projects.Sort` cannot fail. A mutation that removed both
`ThenBy` calls from `ProjectListView.Apply` left all 57 `Projects` tests green (T1).

- `dotnet test BookTranslator.slnx`: 473 passed (after the mutation was reverted and the build redone).
- `dotnet test tests/BookTranslator.Specs --filter "Description=Projects"`: 57 passed (count not 0).

**Verdict: fix T1 before merge** (a few lines in one step file); T2–T4 are optional.

## 2. Findings

| ID | Severity | Checklist item | Where | Finding |
|---|---|---|---|---|
| T1 | [MED] | 1 Can it fail? | `Projects.Sort`, two tie scenarios | Pass without the tie-break in `Apply` (mutation-proven) |
| T2 | [LOW] | 4 Exact assertions | `ThenCreatedAt`, `ThenFileHoldsCreationTime` | `DateTimeOffset` equality ignores the offset; "always UTC" is not pinned |
| T3 | [LOW] | 1 Can it fail? | `GivenMadeBefore` | Removal of `createdAt` is not asserted, unlike `sourceSha256` |
| T4 | [LOW] | 10 Vocabulary | `todo.md` task 4 | The promised done note with the reason for each new phrase is missing |

### T1 — Tie-break scenarios cannot fail [MED]

Scenarios "Projects created at the same time are listed by name, ascending" and "Projects with the same name are
listed by folder name" feed `ProjectListView.Apply` with `Store.List()`. `FileProjectStore.List()` already orders by
title (`CurrentCultureIgnoreCase`), then slug (ordinal). LINQ's `OrderBy` / `OrderByDescending` are stable, so equal
keys keep that input order, which is exactly the expected order. The tie-break in `Apply` is never exercised.

Mutation run (reverted with `git checkout`): both `.ThenBy(...)` lines removed from `ProjectListView.Apply` →
`--filter "Description=Projects"`: 57 passed, 0 failed.

The rule still holds in the app today, because the page also passes `List()` output. But `Apply` documents
(and the spec §3.2 requires) that it breaks ties itself, and nothing protects that: a later change of `List()`'s order
(e.g. by date, or unsorted) would silently break the page's tie order.

Recommended fix: the sort and filter steps hand `Apply` the store's list in reverse order, with a one-line comment
("`Apply` must not rely on the store's order"). Reversing is setup, not logic under test, so checklist item 10 still
holds. With reversed input, the mutation above turns both scenarios red: `beta, alpha` and
`the-hobbit-2, the-hobbit`. No new step phrase; no rule wording change. Verification: repeat the mutation, the two
scenarios fail; revert, all green.

### T2 — Offset not asserted [LOW]

Spec §3.1: `CreatedAt` is "always UTC (offset zero)". `DateTimeOffset.Equals` compares instants only, so
`2026-12-09T11:00+01:00` equals `2026-12-09T10:00Z`. If `CreateFrom` switched to `GetLocalNow()`, or `FolderTime`
built a local offset, both `Then` steps would stay green. Impact is small (the page converts with `ToLocalTime()`),
but the file format would change unnoticed. Recommended: in `ThenCreatedAt` and `ThenFileHoldsCreationTime` also
assert `Offset == TimeSpan.Zero` (or compare the round-trip string `"O"`). Note: `FakeTimeProvider` has a UTC local
zone by default, so a `GetLocalNow()` mutation would not show even then; the assertion mainly guards `FolderTime`
and the stored text.

### T3 — `GivenMadeBefore` does not assert the removal [LOW]

`json.Remove("sourceSha256").Should().BeTrue()` is asserted, `json.Remove("createdAt")` is not. If a project were
ever created without `createdAt`, "made before this feature" would silently do nothing for that field. Scenario
"A new project records its creation time" catches the cause today, so this is consistency only. Recommended:
`.Should().BeTrue()` as for the hash.

### T4 — Missing done note for new phrases [LOW]

Todo task 4 says "Done note records the reason for each new phrase (spec §5)"; the task has no done note. The reasons
are in spec §5 ("Step vocabulary") and three of the steps carry a `<summary>` saying why they exist, so nothing is
unexplained. Recommended: a one-line done note pointing to spec §5.

## 3. Vocabulary

New phrases (9): `the clock shows {}`, `the folder of the project {} was created at {}`,
`the translated title of the project {} is saved as {}`, `the project {} was created at {}`,
`the project file of {} has no creation time`, `the project file of {} holds the creation time {}`,
`the projects are sorted by {word} {word}`, `the projects are filtered by {}`, `the list shows {}`.
All are listed with reasons in spec §5. Each step only calls production code (`FileProjectStore`,
`ProjectMetadata`, `ProjectListView`) or reads `project.json`, and asserts. The direction word of the sort step is
now strict (review F6, todo task 16). Reused: `the file {} was uploaded`, `the project {} was made before this feature`,
`the project folder {} is copied to {}`, `the project {} is loaded`.

## 4. Silent-green risks

- **Edge whitespace:** `"  hob  "` is a quoted cell; Gherkin trimming cannot hide it. OK.
- **Null / empty:** `""` and `(null)` are separate examples, `(none)` for an empty result. OK.
- **Culture:** the filter uses the invariant culture in production and `"unnepi"` against the title
  `"Ünnepi könyv"` (the title comes from the file name) checks accent and case folding together. The name sort uses
  `CurrentCultureIgnoreCase` by design (spec §3.2); the examples `Alpha`, `beta`, `Gamma` order the same in every
  culture the app runs in, and the lower-case `beta` proves case-insensitivity (ordinal would put it last). OK.
- **Dates:** cells parsed with `ParseExact` and the invariant culture, offset zero; see T2 for the assertion side.
- **Clock:** `FakeTimeProvider` per scenario; scenarios without `the clock shows` get its default start time
  (2000-01-01), which is harmless because those scenarios remove or ignore `createdAt`.
- **File system:** `Directory.SetCreationTimeUtc` needs Windows (documented on the step, as the app).
- **Order:** see T1 — the store's own order hides the tie-break.

## 5. Declarative steps and rule agreement

The scenarios read as behaviour; none scripts calls. Each `Rule:` description agrees with its scenarios. Not
covered, by decision: a project without `CreatedAt` sorting as the oldest (spec §3.2: cannot happen after `Load`).

## 6. Rules overview

`.doc/rules-overview.md` matches the diff: `Projects.CreatedAt` ✅ 5 scenarios / 5 examples, `Projects.Sort` ✅ 3 / 6,
`Projects.Filter` ✅ 1 / 7, total ✅ 78. The `Meta` scenarios are green in the full run.

## 7. Recommended follow-ups

1. T1: reverse the store's list in the sort and filter steps; prove it with the mutation. (Before merge.)
2. T2, T3: two small assertions in `ProjectSteps.cs`. (Optional, same task is fine.)
3. T4: a done note on todo task 4. (Docs only.)
