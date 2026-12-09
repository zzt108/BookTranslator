# Spec Review — Version display

Reviewed: `001 Version display.md`, `spec.md` (26-12-09), the code it names (working tree of
`feature/translation-queue`, uncommitted queue work included), and the JobTracker reference
(`C:\Git\JobTracker\Directory.Build.props`, `JobTracker.Core/Versioning/VersionRules.cs`, `JobTracker.Core/AppVersion.cs`,
`.doc/26-12-08 Version display/` spec, spec review, review). Phase 1b, fresh session.

## 1. Summary & verdict

**Verdict: needs changes** (three medium findings, all cheap to fix in the spec; no high finding).

The spec copies JobTracker's as-built design faithfully, including the lessons of JobTracker's own spec review and QA
review: exit-code handling of the git `Exec`, `%25%25cI`, `BuildDate` only without a usable commit date,
`AssemblyVersion` pinned to `1.0.0.0`, the target conditioned on the App, `UpToDateCheckInput`, invariant formatting,
`GetService` instead of `[Inject]`. The tray decision (version as an optional last input of `TrayStatusInput`) is the
simplest design that keeps the 127-character rule in one pure place.

Verified:

- Arithmetic: 2026-12-09 is day 343 (`26343`); `14:32:05+01:00` → `13:32` UTC; `09:05` → `905`; 2026-01-05 → `26005`;
  `2027-01-01T00:30:00+01:00` → `2026-12-31 23:30` UTC, day 365 → `1.10.26365.2330`. All correct.
- Tooltip length: `"BookTranslator v1.10"` (20) + `\n` + title + `": 42/180 chunks (23%)"` (21) = 127 → the title gets
  85 characters (84 × `x` + `…`). The `Tray.TooltipLength` example (127, starts with `BookTranslator v1.10 / x`,
  ends with `…: 42/180 chunks (23%)`) is correct; `ThenStartsWith` turns ` / ` into `\n` (`TraySteps.cs:29`).
- Callers are complete: `TrayStatusInput` is constructed only in `TrayTooltip.cs:26` and `TraySteps.cs:70`; the
  `TrayTooltip` constructor is called only in `Program.cs:120`. `TrayIcon.cs` reads `tooltip.Current` (`TrayIcon.cs:89`)
  and needs no change. The Specs project references Core only, so the build wiring stays manual (§5.3) — correct.
- `MSBuildProjectName` is `BookTranslator.App` while `AssemblyName` is `BookTranslator` (`BookTranslator.App.csproj`):
  the condition on the project name is right.
- A probe (scratchpad project with BookTranslator's `Directory.Build.props` properties, `TreatWarningsAsErrors` on,
  SDK 10) compiled JobTracker's `VersionRules.cs` (renamed) into a Core project with `BOOKTRANSLATOR_CORE` and as the
  `RoslynCodeTaskFactory` task source: 0 warnings, task output `1.10.26343.1332` for
  `pr-9;pr-10;PR-30;pr-10.txt` + `2026-12-09T14:32:05+01:00`. The shared-file design works under `TreatWarningsAsErrors`
  — but only with the file's header kept as JobTracker has it (F1).
- `.version/` is not matched by `.gitignore`; the folder does not exist yet; the last PR is #8.

## 2. Findings

| ID | Severity | Title |
|---|---|---|
| F1 | Medium | The shared source file must carry its own usings and `#nullable enable`; the spec does not say so |
| F2 | Medium | The `hu-HU` example is silent green, and a culture step already exists |
| F3 | Medium | Branch base: the spec is written against the queue work, which is not on `main` |
| F4 | Low | Marker list: the existing `ListArg` uses `(none)`, not `none` |
| F5 | Low | Date steps: three overlapping phrases, input format not fixed |
| F6 | Low | `VersionRules.TryParseDate` and `DateTimeStyles.AssumeUniversal` missing from §3.1 |
| F7 | Low | Some examples are not complete; two boundary examples missing |
| F8 | Low | Rule wording does not cover the blank-sha and culture examples; tray wording without a version |
| F9 | Low | `MainLayout` needs the `Versioning` namespace; `TrayTooltip` call in §3.3 names the wrong `engine` |
| F10 | Info | In-flight features have no marker |
| F11 | Info | Guard comment in `TrayStatus` and the 2066 limit under `TreatWarningsAsErrors` |

### F1 — The shared source file must carry its own usings and `#nullable enable` (Medium)

Evidence: spec.md:139–142 (§4 `TreatWarningsAsErrors`, .NET Framework MSBuild); `Directory.Build.props:3–4`
(`Nullable` and `ImplicitUsings` enabled for every project); JobTracker `VersionRules.cs:1–6`.

`Nullable` and `ImplicitUsings` come from `Directory.Build.props` and apply to Core, but not to the code
`RoslynCodeTaskFactory` compiles from `Type="Class"`: that source is compiled as-is. Probe results (same scratchpad
project as above):

- Without `using System;` and `using System.Collections.Generic;`, Core still compiles (implicit usings), but the App
  build fails: `CS0246 'DateTime' / 'IEnumerable<>' could not be found` → `MSB4036: The "BookTranslatorVersionTask"
  task was not found`. The error shows up only when the App is built, not when Core is.
- Without `#nullable enable`, the task compile prints `warning CS8632` for `string?` (not an error, since
  `TreatWarningsAsErrors` does not reach the task compile, but noise in every App build).
- With JobTracker's header (`#nullable enable`, explicit `using System; using System.Collections.Generic;
  using System.Globalization;`, block-scoped namespace, no newer APIs) Core and task both compile with 0 warnings.

Fix: state the file conventions in §3.1 and §4 (see §3 below).

### F2 — The `hu-HU` example is silent green, and a culture step already exists (Medium)

Evidence: spec.md:160 ("same as the first under hu-HU → same text"), spec.md:187 ("no culture step exists yet");
`MonitoringSteps.cs:11,14,28` (`Given the system culture is {}`, restores the culture in `Dispose`);
`Tray.feature:94–98` (uses `"fi-FI"` for the same purpose).

`hu-HU`'s time separator is `:` (checked: `"yyyy-MM-dd HH:mm"` under `hu-HU` gives `2026-12-09 13:32`), so the
example passes even when `Text` forgets `CultureInfo.InvariantCulture`. `fi-FI` uses `.` (`2026-12-09 13.32`), which is
why `Tray.feature` already uses it. The step `Given the system culture is {}` exists and restores the culture after the
scenario, so no new step is needed.

Fix: use `"fi-FI"` and the existing step; drop `Given the current culture is {}` from §5.2, add the existing step to §5.1.

### F3 — Branch base: the spec is written against the queue work, which is not on `main` (Medium)

Evidence: spec.md:41–42 (`Version` "last parameter"), spec.md:150–151, spec.md:169 (rule wording with "the queue's
state"); `TrayStatus.cs:17–18` (working tree: `TrayQueue? Queue = null` is the current last parameter);
`origin/main:src/BookTranslator.Core/Status/TrayStatus.cs:14` (no `Queue`); `origin/main` `Tray.feature:4` (description
without the queue). Local `main` is at `62f668f` (PR #6), two merges behind `origin/main` (`1dc119b`, PR #8); on
local `main` `TrayStatus.cs` does not exist at all.

§4 says the branch "starts from `main` only after that work is committed". Committed is not enough: if the queue work is
still on its own branch, a branch from `main` has a `TrayStatusInput` without `Queue`, a different `Tray.StatusTooltip`
wording, and every file this feature shares with the queue work (`TrayStatus.cs`, `TrayTooltip.cs`, `Program.cs`,
`Tray.feature`, `TraySteps.cs`, `.doc/rules-overview.md`) conflicts at merge time. The rule wording in §5 is a diff on
the queue wording.

Fix (recommended): start the branch from an updated `main` after the translation-queue PR is merged (`git pull` first,
local `main` is stale). Alternative: branch from `feature/translation-queue` and merge after it. State the choice in §4.

### F4 — Marker list: the existing `ListArg` uses `(none)`, not `none` (Low)

Evidence: spec.md:183 ("comma-separated quoted list or `none`"); `BookArgumentTransformations.cs:7,22,27`
(`ListArg`: `"a", "b"` or `(none)`; anything else throws).

The JobTracker `TextListArg` with `none` does not exist here. `ListArg` does the same job.

Fix: `Given the version markers {}` takes a `ListArg`; `(none)` for no marker. Move it to §5.1 as existing vocabulary
(the argument type), and keep only the phrase in §5.2.

### F5 — Date steps: three overlapping phrases, input format not fixed (Low)

Evidence: spec.md:184–185 (`Given the last commit date {}` / `Given no commit date and the build time {}` /
`And the build time {}`); spec.md:160 (build time written `2026-12-09 13:32 UTC` in the table).

Two phrases set the build time; "no commit date" is already expressible as `Given the last commit date (null)` with
`TextArg`. The table writes the build time with a ` UTC` suffix, but the step's parse format is not stated (there is no
date transformation in `ArgumentTransformations.cs`; `TraySteps.At` parses `"yyyy-MM-dd HH:mm"` invariant).

Fix: two phrases — `Given the last commit date {}` (`TextArg`, passed to `AppVersion.From` unchanged, `(null)` for none)
and `Given the build time {}` (`TextArg`, `"yyyy-MM-dd HH:mm"`, `ParseExact` invariant, `DateTimeKind.Utc`). Defaults
when a scenario omits them: commit date `(null)`, build time `"2000-01-01 00:00"` (an obviously different date, so an
example that wrongly falls back is visible).

### F6 — `VersionRules.TryParseDate` and `AssumeUniversal` missing from §3.1 (Low)

Evidence: spec.md:65–70 (three methods), spec.md:88 (`TryParse(…, CultureInfo.InvariantCulture, …)`), spec.md:112–113
(`BuildDate` "only without a usable commit date"); JobTracker `VersionRules.cs:41–43`, JobTracker `review.md` §5
(deviation: `TryParseDate` made public so the task decides on `BuildDate` with the same parse).

The task needs the "usable commit date" decision; without a public `TryParseDate` it either duplicates the parse or
compares dates. The elided `DateTimeStyles` matters: without `AssumeUniversal`, a date without an offset is read as local
time, which makes the result machine-dependent.

Fix: add `public static bool TryParseDate(string? iso, out DateTimeOffset date)` to §3.1 with
`DateTimeStyles.AssumeUniversal`, and name it in §3.2 as the `BuildDate` condition.

### F7 — Some examples are not complete; two boundary examples missing (Low)

Evidence: spec.md:160–162.

- "no commit date, build 2026-12-09 13:32 UTC → "v1.10 · …"" does not state its markers (implicitly `pr-10`).
- "commit date "fatal: not a git repository", build 2026-12-09 13:32 UTC → that date" gives no full output.
- `Tray.StatusTooltip`: §2 says the version is used "when it is not blank", but no example has a blank version
  (`"   "`). `TraySteps` already has a blank-title example (`Tray.feature:16`), so the pattern exists.
- `Tray.TooltipLength`: the version moves the boundary from 91/92 (`Tray.feature:121–122`) to 85/86. One boundary pair
  with the version shows that the version is counted exactly, not only "somehow".

Fix: see the §5 table diff below.

### F8 — Rule wording does not cover two examples; tray wording without a version (Low)

Evidence: spec.md:166 (`Version.Number`), spec.md:169 (`Tray.StatusTooltip`); spec.md:160 (blank sha, culture examples).

The `Version.Number` description says nothing about the sha or the culture, yet two of its examples test exactly those.
An example should check something its rule states. `Tray.StatusTooltip` "names the app with its short version" reads as
if the version were always there; the `(null)` example shows it is not.

Fix: proposed wording in §3 below. The wording is the user's; proposal only.

### F9 — `MainLayout` needs the `Versioning` namespace; `TrayTooltip` call names the wrong `engine` (Low)

Evidence: spec.md:47, spec.md:117–122; `Components/_Imports.razor` (no `BookTranslator.Core.Versioning`);
`Program.cs:119` (`var engine = …ILlamaServerHost`), `Program.cs:120–121` (the tooltip gets
`app.Services.GetRequiredService<EngineService>()`).

- `MainLayout.razor` uses `AppVersion` from `BookTranslator.Core.Versioning`, which no `_Imports.razor` line brings in.
  Either `@using BookTranslator.Core.Versioning` in `MainLayout.razor` (keeps §2 as is) or a line in `_Imports.razor`
  (adds a file to §2). Recommended: in `MainLayout.razor`, the only user.
- §3.3 writes `new TrayTooltip(jobs, engine, time, version?.ShortText)`; in `Program.cs` `engine` is the
  `ILlamaServerHost`, not the `EngineService` the constructor takes. Wording only, but Phase 3 copies such lines.

### F10 — In-flight features have no marker (Info)

Evidence: spec.md:148–149; `CLAUDE.md:75–76`; untracked `.doc/26-12-09 XML translation/`, branches
`feature/translation-queue` (no PR yet), `feature/drag-and-drop-book`.

The marker rule starts in Phase 2, and these features are past it or parked. Merged without a marker, they do not raise
the feature number. Not a spec defect, but worth one line in §4: a feature already past Phase 2 adds its
`.version/pr-<N>` when its PR is opened (the translation queue's PR is not open yet, so it can still get one).

### F11 — Guard comment in `TrayStatus` and the 2066 limit under `TreatWarningsAsErrors` (Info)

Evidence: `TrayStatus.cs:33` ("with the lines above a one-character title always fits"); spec.md:145.

- The guard stays true for a short version (worst case without a job: 20 + 14 + ~54 + ~30 + 3 separators ≈ 121), but
  `Version` is free text: a long one would make the guard drop lines, down to an empty tooltip. Only `ShortText`
  (at most `v2147483647.2147483647`) is ever passed. No action; optionally one word in the comment
  ("…with a short version…").
- In 2066 `yy*1000+day` passes 65535. With `TreatWarningsAsErrors` the compiler's version-format warning for
  `AssemblyFileVersion` becomes a build error, not a warning. "Noted, not handled" still fits; the §4 line could say
  "the build fails from 2066".

## 3. Proposed spec changes

§3.1 (F1, F6):

```diff
 public static class VersionRules                       // .NET Framework-compatible APIs only
 {
     public static int FeatureNumber(IEnumerable<string> fileNames);           // max N of "pr-<N>", 0 if none
+    public static bool TryParseDate(string? iso, out DateTimeOffset date);    // git's strict ISO date; used by UtcDate and the task
     public static DateTime UtcDate(string? commitDateIso, DateTime buildUtc); // commit date in UTC, seconds cut; else buildUtc
     public static string FileVersion(int major, int feature, DateTime utc);   // "1.10.26343.1332"
 }
 ...
-- `UtcDate`: `commitDateIso` is git's strict ISO date with offset (`2026-12-09T14:32:05+01:00`);
-  `DateTimeOffset.TryParse(…, CultureInfo.InvariantCulture, …)` → `UtcDateTime`; seconds and below cut, not rounded.
+- `UtcDate`: `commitDateIso` is git's strict ISO date with offset (`2026-12-09T14:32:05+01:00`);
+  `TryParseDate` = `DateTimeOffset.TryParse(…, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, …)`
+  → `UtcDateTime`; seconds and below cut, not rounded.
   Null, empty or unparsable → `buildUtc` (same cut).
+- File conventions of `VersionRules.cs` (it is also compiled by `RoslynCodeTaskFactory`, which applies neither
+  `ImplicitUsings` nor `Nullable` from `Directory.Build.props`): `#nullable enable` at the top, explicit
+  `using System; using System.Collections.Generic; using System.Globalization;`, block-scoped namespace
+  `BookTranslator.Core.Versioning`, the task class under `#if !BOOKTRANSLATOR_CORE`. A missing using compiles in Core
+  but breaks the App build (`MSB4036`).
```

§3.2 (F6):

```diff
-   - the task sets `Version`, `FileVersion`, `InformationalVersion` (`1.10`) and the build date;
+   - the task sets `Version` (`1.10.0`), `FileVersion`, `InformationalVersion` (`1.10`) and `BuildDate` (UTC ISO, only
+     when `VersionRules.TryParseDate` rejects the commit date);
```

§3.3 (F9):

```diff
-- `Program.cs`, after `builder` is created: `var version = AppVersion.FromAssembly(typeof(App).Assembly);`,
-  `services.AddSingleton(version)` when not null. At the tray start:
-  `new TrayTooltip(jobs, engine, time, version?.ShortText)`.
-- `MainLayout.razor`: `@inject IServiceProvider Services`, `Services.GetService<AppVersion>()` (a plain `[Inject]`
+- `Program.cs`, after `builder` is created: `var version = AppVersion.FromAssembly(typeof(App).Assembly);`,
+  `services.AddSingleton(version)` when not null. At the tray start (`Program.cs:120`):
+  `new TrayTooltip(jobs, app.Services.GetRequiredService<EngineService>(), app.Services.GetRequiredService<TimeProvider>(), version?.ShortText)`.
+- `MainLayout.razor`: `@using BookTranslator.Core.Versioning`, `@inject IServiceProvider Services`,
+  `Services.GetService<AppVersion>()` (a plain `[Inject]`
```

§4 (F1, F3, F10, F11):

```diff
-- **`TreatWarningsAsErrors`:** it applies to the projects, not to the code the task factory compiles; but a warning
-  in `VersionRules.cs` fails Core. Keep the file warning-free under both compilers.
+- **`TreatWarningsAsErrors`, `Nullable`, `ImplicitUsings`:** they apply to the projects, not to the code the task
+  factory compiles. A warning in `VersionRules.cs` fails Core; a missing using fails only the App build (the task is
+  not found). Keep the file's own header (§3.1). Verified by a probe: 0 warnings in both compilations with it.
 ...
-- **Version limits:** `yy*1000+day` passes 65535 in 2066. Noted, not handled.
+- **Version limits:** `yy*1000+day` passes 65535 in 2066; with `TreatWarningsAsErrors` the build then fails. Noted,
+  not handled.
 ...
-- **Branch:** `feature/translation-queue` has uncommitted work; this feature's branch starts from `main` only after
-  that work is committed (Phase 2).
+- **Branch:** this spec is written against the translation-queue code (`TrayQueue`, the queue wording of
+  `Tray.StatusTooltip`), which is not on `main` yet. The feature branch starts from an updated `main` (`git pull`; the
+  local `main` is behind `origin/main`) after the translation-queue PR is merged.
+- **Features already past Phase 2** (translation queue, XML translation) add their `.version/pr-<N>` when their PR is
+  opened; otherwise their merge does not raise the number.
```

§5 table (F2, F7; the user approves the list):

```diff
-| `Version.Number` | New | … · no commit date, build 2026-12-09 13:32 UTC → "v1.10 · 2026-12-09 13:32 UTC" · commit date "fatal: not a git repository", build 2026-12-09 13:32 UTC → that date · … · same as the first under hu-HU → same text · sha "   " → sha (null) | — | `Version.feature` |
-| `Tray.StatusTooltip` | Changed | version "v1.10", engine Running → "BookTranslator v1.10 / Engine running" · version (null), engine Running → "BookTranslator / Engine running" · version "v1.10", job "Hiob" Stopping → "BookTranslator v1.10 / Hiob: stopping" | — | `Tray.feature` |
-| `Tray.TooltipLength` | Changed (example only) | version "v1.10", job of 200 characters, 42 of 180 → 127 characters, starts with "BookTranslator v1.10 / x", ends with "…: 42/180 chunks (23%)" | — | `Tray.feature` |
+| `Version.Number` | New | … · pr-10 + no commit date, build "2026-12-09 13:32" → "v1.10 · 2026-12-09 13:32 UTC" · pr-10 + commit date "fatal: not a git repository", build "2026-12-09 13:32" → "v1.10 · 2026-12-09 13:32 UTC" · … · pr-9, pr-10 + 2026-12-09T14:32:05+01:00 under fi-FI → "v1.10 · 2026-12-09 13:32 UTC" · sha "   " → sha (null) · sha "abc1234" → "abc1234" | — | `Version.feature` |
+| `Tray.StatusTooltip` | Changed | version "v1.10", engine Running → "BookTranslator v1.10 / Engine running" · version (null), engine Running → "BookTranslator / Engine running" · version "   ", engine Running → "BookTranslator / Engine running" · version "v1.10", job "Hiob" Stopping → "BookTranslator v1.10 / Hiob: stopping" | — | `Tray.feature` |
+| `Tray.TooltipLength` | Changed (examples only) | version "v1.10", 42 of 180, title of 200 characters → 127 characters, starts with "BookTranslator v1.10 / x", ends with "…: 42/180 chunks (23%)" · same, title of 85 characters → ends with "x: 42/180 chunks (23%)" · same, title of 86 characters → ends with "x…: 42/180 chunks (23%)" | — | `Tray.feature` |
```

Rule wording (the user's; proposal only, not applied) (F8):

```diff
 Rule: Version.Number
-  The version reads "v<major>.<feature> · <date> UTC", the short version "v<major>.<feature>". The feature number is the highest N among the .version/pr-<N> files (0 when there is none; other names are ignored); the date is the last commit's in UTC as yyyy-MM-dd HH:mm, seconds cut (the build time when git gives no commit date). The file version is <major>.<feature>.<yy*1000+day of year>.<HH*100+mm>.
+  The version reads "v<major>.<feature> · <date> UTC" in every culture, the short version "v<major>.<feature>". The feature number is the highest N among the .version/pr-<N> files (0 when there is none; other names are ignored); the date is the last commit's in UTC as yyyy-MM-dd HH:mm, seconds cut (the build time when git gives no usable commit date). A blank commit sha counts as none. The file version is <major>.<feature>.<yy*1000+day of year>.<HH*100+mm>.

 Rule: Tray.StatusTooltip
-  The tray tooltip names the app with its short version, then the running job's state; without a job, the engine's state, the queue's state and the last job's outcome.
+  The tray tooltip names the app, with its short version when there is one, then the running job's state; without a job, the engine's state, the queue's state and the last job's outcome.
```

§5.1 / §5.2 (F2, F4, F5):

```diff
 ### 5.1 Existing step vocabulary used
 ...
 - The existing `(200 characters)` and `(null)` argument transformations.
+- `Given the system culture is {}` (`MonitoringSteps`, restores the culture after the scenario).
+- `ListArg` (`"pr-9", "pr-10"` or `(none)`) for the marker list.

 ### 5.2 New step phrases (each needs its reason in the task's done note)
 ...
-  - `Given the version markers {}` — file names, comma-separated quoted list or `none`.
-  - `Given the last commit date {}` / `Given no commit date and the build time {}` / `And the build time {}` — dates;
-    the build time is taken as UTC.
+  - `Given the version markers {}` — file names (`ListArg`).
+  - `Given the last commit date {}` — `TextArg`, passed unchanged (`(null)` for none; default `(null)`).
+  - `Given the build time {}` — `TextArg` `"yyyy-MM-dd HH:mm"`, parsed invariant as UTC (default `"2000-01-01 00:00"`).
   - `Given the commit sha {}` — for the blank-sha example; default `"abc1234"`.
-  - `Given the current culture is {}` — no culture step exists yet; the step restores the culture after the scenario.
```
