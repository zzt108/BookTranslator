# Test review — Clone a project (Phase 5)

Base: `944e189` (merge of PR #30). Head: `feature/clone-project`. Scope: the scenarios and steps in the diff (`Projects.feature` rules `Projects.Clone`, `Projects.CloneContents`, `Projects.CloneRefused`, the outline added under `Projects.Slug`; `Steps/ProjectCloneSteps.cs`, one step in `ProjectSteps.cs`).
Build green; full suite **1075 passed, 0 failed**. Process: `test-review` skill `process.md` §5, §11.

## 1. Summary & verdict

**Sound. No `[BUG]` or `[HIGH]` finding.** Every scenario can go red (the `Then` steps compare against the original's values or literals, not against production helpers). Seven low-severity points, none blocking; two of them (T1, T2) are cheap and worth a small Phase 2 task. Coverage of the clone code in Core is complete by line; the only large risk is the UI page, which no test project can measure (C1).

## 2. Checklist findings (only failures are listed)

| # | Sev | Where | Finding | Proposal |
|---|---|---|---|---|
| T1 | `[MED]` | `Whether a title is already taken` | `IsTitleTaken` ignores case (`CurrentCultureIgnoreCase`), but no example differs in case only: rows are `"Twin"`, `"  twin  "` (the created title is `Twin`, so the second row does prove case, but only together with the trim) and `"The Hobbit"`. A change to `Ordinal` would stay green only if the trim row is read as the case proof; a change that drops the trim is caught, one that drops case is **not isolated**. Silent-green risk (item 11). | Add the row `"TWIN"` (case only). |
| T2 | `[LOW]` | `Projects.Slug` rule | The new outline `A title becomes a project name, its dots are separators` sits under a rule whose description says "named after its file". Rule text and scenario disagree (item 12). The same behaviour is also covered by `The dots of a title are separators, not an extension` under `Projects.Clone`. | Either extend the `Projects.Slug` description ("…after its file or its title") — the wording is the user's — or drop the outline and keep the `Projects.Clone` scenario. Also align the outline's table columns (cosmetic). |
| T3 | `[LOW]` | `A clone has the content and the settings…` | The line `has the profile "qwen36-35b-a3b-q6k"` copies the id of the built-in default profile as a literal. If the default profile changes, the scenario breaks for a reason unrelated to cloning (item 7). | Read it from the setup (the profile the upload got) or drop the line: `the original is unchanged` is already proved by title and creation time. |
| T4 | `[LOW]` | `Projects.CloneContents`, `The run of the original is not copied` | The rule says "stay with the original", but nothing asserts the original still has its run. A clone that **moved** run files would pass (item 1). `CloneWithProfile` only copies, so the risk is small. | Add `And the project "the-hobbit" has the file "run.json"` (one `Then`), or accept. |
| T5 | `[LOW]` | `Projects.CloneRefused`, `An unknown profile` outline | The refusal text is asserted only for `"nope"`. For `""`, `"   "` and `(null)` the text is `There is no profile .` (review F5, accepted); the outline only proves "refused, nothing made" (item 4). | Accept (F5), or assert a message once the text is decided. |
| T6 | `[LOW]` | `ThenCreatedAfter` | `was created after "2020-01-01"` passes for any current time; it proves "not copied from the original" only because the original is set to 2020. Fine as written; the oracle is the fixed date. | None. |
| T7 | `[LOW]` | `IsTitleTaken` | `StringComparison.CurrentCultureIgnoreCase` depends on the machine's culture (Turkish `I`/`ı` and similar); no example pins a culture (item 6). | Use `OrdinalIgnoreCase` in production, or accept: titles are free text and the effect is one missed warning. |

Checked and fine: no thinking-aloud comments; no shared paths (`TempFolder` per scenario); the lock step releases its handles in `[AfterScenario]`; exact assertions (`Equal`, `Be`, `BeEquivalentTo` on keys, `OnlyContain`); the byte comparison asserts `source.Should().NotBeEmpty()` first, so it cannot pass on two empty folders; `no folder was added` can fail on a leftover half-made folder (a folder without `project.json` does not `Load`); the failure scenario also checks the original's trial chunks.

**Vocabulary.** All new phrases are in `ProjectCloneSteps.cs` plus one in `ProjectSteps.cs` (`a project name is made for the title`). `todo.md` task 8 gives the reason (no existing step sets these settings on a stored project or writes a trial or run for a named slug). Steps hold no logic beyond setup and assertion. The phrase `the project {} has the translated title {} and the authors {}` is used as `Given` and `Then`; Reqnroll separates them by keyword, so it is not a clash.

**Declarative steps.** Scenarios read as behaviour (`is cloned with the profile … and the title …`, `has the settings of the project …`). The compound step `has the settings of the project {}` hides nine assertions; acceptable, since the rule lists exactly those settings.

**Silent-green cells.** Edge whitespace is explicit (`"   "`, `"  Hobbit Qwen  "`, `"  twin  "`), null is written `(null)`. Only the case-only gap (T1) and the culture point (T7) remain.

**Rules overview.** `.doc/rules-overview.md` matches the diff: header `✅ 131` (was 128), `Projects.Clone` 9 scenarios / 14 cases, `Projects.CloneContents` 3 / 3, `Projects.CloneRefused` 5 / 8, `Projects.Slug` 2 / 8. The three rule descriptions equal the feature file text; the `Meta` scenarios are green.

## 3. Coverage

Command: `dotnet test BookTranslator.slnx --collect "Code Coverage;Format=cobertura" --results-directory <scratchpad>\cov`, summary `Get-CoverageSummary.ps1 -Base 944e189`. No baseline from an earlier report (first measurement for this feature).

| Assembly | Lines | Branches |
|---|---|---|
| BookTranslator.Core | 90.5 % (4309/4760) | 84.3 % (2533/3003) |

The numbers per changed file include old code of the file. The new code, by line numbers:

- `ProjectStore.CloneWithProfile` and `CopyFolder` (lines 176–215): **fully covered**, no partly covered branch.
- `ProjectService.CloneAsync`, `DefaultCloneTitle`, `IsTitleTaken` (lines 86–113): all lines covered; two partly covered branches.
- `ProjectSlug.FromText`, `ProjectPaths.Trials`: 100 % (the one uncovered line in `ProjectPaths.cs`, line 10, is old code).
- The other uncovered ranges in `ProjectService.cs` (14–17 … 284–307) and `ProjectStore.cs` are old code and not part of this feature.

| Location | What the code does | Risk if it is wrong | Sev | Proposal |
|---|---|---|---|---|
| `ProjectService.cs:104` branch `profileId ?? ""` in `DefaultCloneTitle` | A null profile id from the UI becomes "unknown profile" instead of a `NullReferenceException` | A null profile id in the clone panel gives a crash instead of the "There is no profile" message; the panel always has a selected id | `[LOW]` | Accept: the service entry point `CloneAsync` has the same guard and **is** covered by the `(null)` row; `DefaultCloneTitle` is only called with an id from the drop-down. |
| `ProjectService.cs:112` branch `title?.Trim()` in `IsTitleTaken` | A null title is "not taken" | The panel's title box could pass null | `[LOW]` | Accept, or add one `(null)` row to `Whether a title is already taken` (T1 task, one line). |

### C1. Changed file without coverage data — `[MED]`

`src/BookTranslator.App/Components/Pages/Project.razor` (+77 lines): no test project references the App, so nothing measured it. It holds real logic: Clone… disabled while Source is dirty; default profile (first one that is not the current one); the prefilled numbered title; the duplicate-title warning; the `_cloning` guard; navigation to the new slug; reset when `Slug` changes. The guided manual check covered it (`manual-check.md`, steps 1–10, with the numbered-title fix found there); **step 11** (the "A job is running" refusal shown in the real panel) was skipped, and the F3 performance point (`IsTitleTaken` on every render) is open in `review.md`.
Proposal: accept for the logic that is a pure delegation to the service (covered by rules). Optionally move the one decision that is pure logic — "default profile = first that is not the current one" — into Core as a small function with a scenario (a Phase 1 decision, only if the user wants it; YAGNI says one caller does not need it). Re-run step 11 when a run is available.

## 4. Proposed follow-ups

1. T1 — add the case-only row (and optionally `(null)`) to `Whether a title is already taken`. One line in the feature file.
2. T4 — one `Then` asserting the original still has `run.json`. Optional.
3. T2 / T3 — wording and literal clean-up; T2 needs the user's decision on the rule text.
4. C1 — accept, or rerun manual step 11.
5. T5, T6, T7 — accept (reasons above).

## 5. Follow-up status

- T1 dropped by the user (a case-only difference is no difference; `"  twin  "` covers it with the trim).
- T2 fixed (`todo.md` task 17): `Projects.Slug` description names the title; overview regenerated.
- T4 skipped by the user. T3, T5, T6, T7 and C1 accepted as listed.
