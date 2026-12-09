# Test quality — Version display (Phase 5)

Scope: the scenarios in the diff against `origin/main` — `Features/Version.feature` (rule `Version.Number`, 6
scenarios / 13 cases), the new scenarios in `Features/Tray.feature` (`Tray.StatusTooltip` +2 / +4 cases,
`Tray.TooltipLength` +1 / +3 cases), `Steps/VersionSteps.cs` and the `TraySteps.cs` change. Checklist:
`test-review` skill, `process.md` §5; only failing items are recorded. Reviewed 2026-12-09.

## 1. Summary & verdict

The tests are good: literal oracles, exact assertions, explicit whitespace, null and culture cells, a time seam
(`buildUtc` is a parameter, no wall clock), and every boundary of the tray length rule (85 fits, 86 shortens). Most
examples are able to fail on a plausible bug: string instead of numeric compare (`pr-9` vs `pr-10`), rounding instead
of cutting (`13:32:59`), a leading zero (`905`), a day of year without padding (`26005`), the culture's time
separator (`fi-FI` writes `13.32`), `IsNullOrEmpty` instead of `IsNullOrWhiteSpace` (`"   "`), a length budget that
forgets the version (200 characters).

One medium finding: the "ignored names" row cannot fail for most of the names it lists (TQ1). Three low gaps.

**Verdict: acceptable as is; TQ1 is worth fixing, TQ2–TQ4 are optional.**

## 2. Findings

### TQ1 — [MED] — The ignored-names row cannot fail for most of its names (checklist 1)

`Only marker names count for the feature number`, row 1:
`"pr-10", "readme.txt", "PR-30", "pr-x", "pr-", "pr-10.txt", "pr-99999999999"` → `10`.

Because `pr-10` is in the same row and gives the expected 10, a wrongly accepted name goes unnoticed unless it gives
more than 10:

| Name | A wrong implementation that stays green |
|---|---|
| `pr-10.txt` | strips the extension first (`Path.GetFileNameWithoutExtension`) → 10, row still 10 |
| `pr-` | treats an empty number as 0 → row still 10 |
| `pr-x`, `readme.txt` | can only turn red by throwing |
| `PR-30` | case-insensitive prefix → 30 ✅ caught |
| `pr-99999999999` | `long` parse → huge ✅ caught; but a saturating parse to `int.MaxValue` is caught too |

`pr-10.txt` matters: the MSBuild glob `pr-*` does include it, so it is a real input of the task.

Proposed change (rule wording unchanged): one row per ignored name, each alone, expected `0`, and the mixed row kept
as the "highest of the valid ones" example. A name that is not ignored then turns its own row red.

```diff
     Examples:
       | markers                                                                           | feature |
       | "pr-10", "readme.txt", "PR-30", "pr-x", "pr-", "pr-10.txt", "pr-99999999999"      | 10      |
       | "pr-007"                                                                          | 7       |
+      | "pr-10.txt"                                                                       | 0       |
+      | "PR-30"                                                                           | 0       |
+      | "pr-"                                                                             | 0       |
+      | "pr-x"                                                                            | 0       |
+      | "readme.txt"                                                                      | 0       |
+      | "pr-99999999999"                                                                  | 0       |
```

### TQ2 — [LOW] — `NumberStyles.None` has no example (checklist 11)

The spec chose `NumberStyles.None` so that a sign or whitespace in the number makes the name invalid. With the default
`NumberStyles.Integer` `pr-+11` and `pr- 11` would count as 11; no example tells the two apart. Proposed rows (fit the
TQ1 shape): `"pr-+11"` → `0`, `"pr- 11"` → `0`. The second has a space inside the quotes, which `ListArg` keeps.

### TQ3 — [LOW] — The empty commit date is not an example (checklist 11)

The props clear `_CommitDate` to `""` when git fails, and the task passes that `""` straight to
`VersionRules.UtcDate`; that is the real "no git" input of the build. The examples have `(null)` and
`"fatal: not a git repository"`, but not `""`. It works today (`TryParse("")` is false); a refactoring to
`commitDateIso is null ? build : Parse(commitDateIso)` would throw only in the build. Proposed row for
`Without a usable commit date the build time is shown`: `| "" |`.

### TQ4 — [LOW] — The build time's seconds cut is not observable (checklist 1)

The rule says the date is cut to the minute, and the spec says the build time gets "the same cut". `Given the build
time {}` accepts only `yyyy-MM-dd HH:mm`, so a build time can never carry seconds and a rounding bug in the fallback
path stays green (the commit-date path is covered by `13:32:59`). Proposal: let the step also accept
`yyyy-MM-dd HH:mm:ss` (one `ParseExact` with two formats) and add `(null)` + build time `"2026-12-09 13:32:59"` →
`"… 13:32 UTC"`. This widens an existing phrase, not a new one. Optional: the code path is the same `new DateTime(…,
0)` line for both inputs.

### Referred to `review.md` (not repeated)

- `AppVersion.FromAssembly` and the props wiring have no automated test (accepted in spec §5.3; checked by hand in
  `review.md` §2). Its failure modes are `review.md` F2 and F3.
- git stderr in the commit date / sha: `review.md` F1. No scenario should pin today's behaviour (build time shown on
  a `warning: …;<date>` value); if F1 is fixed, that input no longer reaches the rules.

## 3. Vocabulary

All new phrases are those of spec §5.2, and both done notes give the reason (no version vocabulary existed; the
version is a new input of `TrayStatusInput`):

- `TraySteps`: `Given the app version is {}`.
- `VersionSteps`: `Given the version markers {}`, `Given the last commit date {}`, `Given the build time {}`,
  `Given the commit sha {}`, `When the version is computed`, `Then the version text is {}`, `Then the short version is
  {}`, `Then the file version is {}`, `Then the feature number is {int}`, `Then the commit sha is {}`.

Reused: `Given the system culture is {}` (restored by `MonitoringSteps.Dispose`, which Reqnroll calls at the end of
the scenario), `ListArg` with `(none)`, `TextArg` with `(null)`, `TitleArg` `(n characters)`, the tray `Then` steps.
No step holds logic beyond calling `AppVersion.From` / `TrayStatus.Compose` and asserting; `VersionSteps.Utc` only
parses the input cell.

## 4. Silent-green risks

- **Edge whitespace:** `"   "` for the version and the sha are quoted; `TextArg` keeps edge whitespace. ✅
- **Null:** `(null)` for the version, commit date and expected sha; `(none)` for the empty marker list. ✅
  Empty string `""` missing for the commit date: TQ3.
- **Culture:** `fi-FI` (time separator `.`) for `Text`. `ShortText` and `FileVersion` hold only integers, which
  `fi-FI` writes the same, so one culture scenario is enough. ✅
- **Dates:** every commit date is ISO with an explicit offset or `Z`; the build time is parsed invariant as UTC in
  the step. ✅
- **Unquoted cells:** `TextArg` and `ListArg` throw on a cell without quotes. ✅

## 5. Declarative steps

The scenarios read as behaviour (markers + commit date → version text), not as call scripts. Titles match their
assertions. The `Version.Number` description and the `Tray.StatusTooltip` description agree with their scenarios.

## 6. Rules overview

`.doc/rules-overview.md` matches the diff: total ✅ 53 → 54; `Version.Number` ✅ 6 scenarios / 13 cases;
`Tray.StatusTooltip` 11/29 → 13/33 (+2 scenarios, +4 cases); `Tray.TooltipLength` 3/5 → 4/8 (+1 scenario,
+3 cases); the new `Tray.StatusTooltip` description is in. `Meta` scenarios green (351/351).

## 7. Recommended follow-ups

1. TQ1: one row per ignored name, expected `0`.
2. TQ2 and TQ3: three more rows (`"pr-+11"`, `"pr- 11"`, commit date `""`).
3. TQ4 (optional): seconds in `Given the build time {}`.

All are example rows in `Version.feature` (TQ4 also touches `VersionSteps.Utc`); rule wording unchanged.
