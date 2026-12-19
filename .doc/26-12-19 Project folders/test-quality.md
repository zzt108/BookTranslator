# Test quality — Project tags (Phase 5)

Scope: the scenarios and steps in `git diff main...HEAD -- tests/` (rules `Projects.Tags`, `Projects.TagFilter`,
`Projects.TagChips` new; `Projects.BusyRefusal`, `Projects.CloneContents` changed; `ProjectTagSteps.cs`,
`ListedProjects.cs`, `ProjectSteps.cs`). Production code findings stay in `review.md`.

## 1. Summary & verdict

**Verdict: good, no `[BUG]` or `[HIGH]` finding in the scenarios.** Every scenario can fail, oracles are literals, names
match assertions, edge whitespace and accents are explicit. Four `[LOW]` items and one `[MED]` coverage gap (the App's
tag logic has no automated test at all, and finding F1 of `review.md` lived exactly there).

- `.doc/rules-overview.md` matches the diff: Tags 8 scenarios / 16 examples, TagFilter 5 / 9, TagChips 4 / 4,
  BusyRefusal 6 → 8 / 18, CloneContents 3 → 5 / 5, header ✅ 137 → 140. The `Meta` scenarios are green
  (`dotnet test BookTranslator.slnx`: 1315 passed, 0 failed).
- Rule wording is the approved wording of `spec.md` §5 (checked word for word).

## 2. Checklist findings (only failures)

| # | Sev. | Item | Where | Finding | Proposal |
|---|---|---|---|---|---|
| Q1 | `[LOW]` | 10 (no logic in a step) | `ProjectTagSteps.ThenChips` | The step adds "Untagged (n)" only when n > 0. The page shows `Untagged (n)` always, also with 0, and the rule says the chip "shows the number of projects without tags". So "every project tagged → Untagged (0)" is neither a scenario nor expressible: the step decides what the rule means. | Show `Untagged (n)` always in the step and fix the three existing expectations (`"Grof (3)"` → `"Grof (3)", "Untagged (0)"`), or accept: the manual check saw the chip with the real list. Rule wording stays the user's. |
| Q2 | `[LOW]` | 12 (declarative) / 7 | `ProjectTagSteps.Filter` | The step rebuilds the page's composition (`TagFilter.Apply`, then `ProjectListView.Apply`). If the page swaps or drops one call, the scenarios stay green. | Same cause as C1 below: move the composition into Core (one call both use). Otherwise accept. |
| Q3 | `[LOW]` | 8 (near-duplicates) | `TagFilter`: "Untagged shows only…", "Untagged wins…", "…and the name" | Three scenarios of the same shape (select, expect list), kept separate because each has its own step phrase. | Accept: one Outline would need one phrase with optional parts, which is worse to read. |
| Q4 | `[LOW]` | 11 (silent-green) | `Projects.Tags` examples | No example removes or adds a `(null)` tag, so `Clean(null)` for `Remove` is untested (see C2). | Add `| (null) |` row to "A tag is removed ignoring case" (`Then` stays the unchanged list), or accept (the editor never passes null on remove). |

Not findings, checked: items 1–6, 9 (no comments, temp folder via `TempFolder`, no clock or culture reliance; the sort
order `"A", "b"` uses `CurrentCultureIgnoreCase`: it is stable for en-US and hu-HU, ordinal tie-break covers the rest).
New step phrases: two differ from the spec list, both with the reason recorded in `todo.md` tasks 4 and 7.
`BusyRefusal` scenarios run under the Background `a job runs for the project "the-hobbit"`, so they would fail if
`AddTag` called `EnsureIdle` (item 1 satisfied).

## 3. Coverage

Command: `dotnet test BookTranslator.slnx --no-build --collect "Code Coverage;Format=cobertura" --results-directory <scratchpad>\cov`
then `Get-CoverageSummary.ps1 -Path <out> -Base main` (no earlier report to compare with: this is the baseline).

| Assembly | Lines | Branches |
|---|---|---|
| BookTranslator.Core | 92.2 % (5373/5830) | 86.5 % (3415/3947) |
| BookTranslator.App | no data (no test project references it) | |

Changed files: the script lists the uncovered ranges of whole files. Compared with the changed hunks, **every changed
line of `ProjectService.cs` (44, 176–206), `ProjectStore.cs` (181–196), `TagsFile.cs` (100 %) and `ProjectPaths.cs`
(line 10) is covered**; the other uncovered ranges of those files are older code outside the diff. The remaining
uncovered spots in changed code are two rows, plus the App.

| Id | Location | What the code does | Risk if it is wrong | Sev. | Proposal |
|---|---|---|---|---|---|
| C1 | `Projects.razor` (`OnParametersSet`, `ToggleTag`, `ToggleUntagged`, `Select`, `ShownChips`, `NoMatch`, `LoadProjects`) — **no coverage data** | Reads the query (`tag`, `untagged`), toggles tags (Untagged clears tags and back), builds the new URL, adds a 0-count chip for an unknown selected tag, words the "no match" line | A wrong toggle or query makes chips select the wrong set or loop; F1 (`?untagged=yes` killed the circuit) was found here only by hand. This is pure logic that belongs in Core | `[MED]` (rule says HIGH for logic that belongs in a testable assembly; lowered because the manual check covered it end to end and F1 is fixed) | **Seam:** move the pure parts to Core: `TagSelection.Toggle(tag)`, `TagSelection.ToggleUntagged()`, `ProjectTags.ShownChips(chips, selection)` and the `untagged` text parsing, with scenarios under `Projects.TagFilter` and `Projects.TagChips` (rule wording is yours). The page keeps only `NavigateTo`. Cost: about 1 task for the move, 1 for scenarios. Alternative: accept with the reason "manual check covers it" |
| C2 | `ProjectTags.cs:39` `Remove`, branch `clean is null` | Removing a blank or null tag changes nothing | A blank remove could throw | `[LOW]` | Q4 row, or accept: the editor's remove button always passes a real tag |
| C3 | `ProjectTags.cs:85` `TagSelection.None`, `:90` `tags ?? []` null branch | `None` and a missing `?tag` (null array) are used by the page whenever no tag is selected, which is the default view | A null tag array would throw on every plain list view | `[LOW]` | Covered in practice by the manual check (step 1: the list opens with no query). Accept, or close it with C1's seam (a scenario with no tags selected passes `(null)`) |
| C4 | `TagEditor.razor` — **no coverage data** | Add (Enter and button), remove, error line, datalist | A failed add shows no error or keeps stale input | `[MED]` | Only the call into `ProjectService` is logic, and that is covered (`Projects.Tags`). Accept: UI wiring, manual check steps 2, 3, 7 passed |
| C5 | `Project.razor` — **no coverage data** | Places `TagEditor` above the tabs, new clone card text | Editor in the wrong place or hidden while a job runs | `[LOW]` | Accept: manual check step 7 added a tag during a run |

## 4. Recommended follow-ups

1. **C1 (with Q2, C3):** decide: seam in Core with scenarios, or accept with the written reason above. Recommended:
   accept for this PR (the manual check passed and F1 is fixed), log the seam in the backlog.
2. Q1: decide the `Untagged (0)` meaning with the rule wording (user's call).
3. Q3, Q4, C2, C4, C5: accept.

## 5. Decisions

- C1 (with Q2, C3): **accepted** for this PR by the user on 2026-12-19, reason: the manual check covered the page end to end and F1 is fixed. The seam is logged in `.doc/plans-issues.md` ("Tag selection logic lives in `Projects.razor`, untested").
- Q1 (`Untagged (0)` in the step) and 2c (Phase 6): open.
