# Spec — Version display

Issue: `001 Version display.md`. Spec review: `spec-review.md` (F1–F11 accepted 26-12-09 and applied here; rule
wording of F8 approved 26-12-09). Reference: JobTracker `.doc/26-12-08 Version display/` (spec, spec review, review).

## 1. Context & Goal

No project sets a version; the exe shows `1.0.0.0` and the app shows nothing. The user wants a version that only
grows and is easy to follow, with the same scheme as JobTracker.

Goal:
- The version text `v<major>.<feature> · <yyyy-MM-dd HH:mm> UTC`, for example `v1.10 · 2026-12-09 13:32 UTC`:
  - `major` is fixed (`1`) in `Directory.Build.props`.
  - `feature` is the highest N among the files `.version/pr-<N>` (0 when there is none; other names are ignored).
    Each feature adds its own marker with its PR number in Phase 2 (already in the project `CLAUDE.md`).
  - The date is the last commit's, in UTC, seconds cut; the build time (UTC) when git gives no usable commit date.
- The short version `v<major>.<feature>` (`v1.10`).
- Shown at the right end of the `nav` bar on every page (the commit sha as its tooltip), and as the short version
  on the first line of the tray tooltip (`BookTranslator v1.10`).
- The exe's file version is `<major>.<feature>.<yy*1000+day of year>.<HH*100+mm>` (`1.10.26343.1332`; 09:05 gives
  `905`).
- The rules exist once, in a source file shared by the build task and Core.

Out of scope: an About page, the browser tab title, release packaging, `AssemblyVersion` (stays `1.0.0.0`).

## 2. Affected Files

Create:
- `src/BookTranslator.Core/Versioning/VersionRules.cs` — feature number, date and file-version rules; compiled into
  Core and used as the source of the build task (§3.2). The task class in it sits under `#if !BOOKTRANSLATOR_CORE`.
- `src/BookTranslator.Core/Versioning/AppVersion.cs` — the version value, its texts, reading the facts back from an
  assembly (§3.1).
- `tests/BookTranslator.Specs/Features/Version.feature` — rule `Version.Number`.
- `tests/BookTranslator.Specs/Steps/VersionSteps.cs` — the version computation steps.
- `.version/pr-<N>` — this feature's own marker, created when its draft PR is opened (empty file).

Modify:
- `Directory.Build.props` — `MajorVersion`, `IncludeSourceRevisionInInformationalVersion=false`,
  `UpToDateCheckInput`, the `UsingTask` and the `BookTranslatorVersion` target conditioned on `BookTranslator.App`
  (§3.2). The existing properties stay.
- `src/BookTranslator.Core/BookTranslator.Core.csproj` — `<DefineConstants>$(DefineConstants);BOOKTRANSLATOR_CORE</DefineConstants>`.
- `src/BookTranslator.Core/Status/TrayStatus.cs` — `TrayStatusInput` gets `string? Version = null` (last parameter);
  the first line is `BookTranslator` + `" " + Version` when it is not blank.
- `src/BookTranslator.App/Hosting/TrayTooltip.cs` — constructor parameter `string? version`, passed into
  `TrayStatusInput`.
- `src/BookTranslator.App/Program.cs` — reads the version once, registers it as a singleton when not null, passes
  `version?.ShortText` to `TrayTooltip` (§3.3).
- `src/BookTranslator.App/Components/Layout/MainLayout.razor` — the version at the right end of the `nav` (§3.3).
- `src/BookTranslator.App/wwwroot/app.css` — `nav .version` style (pushed right, small, muted).
- `tests/BookTranslator.Specs/Features/Tray.feature` — `Tray.StatusTooltip` description and examples,
  `Tray.TooltipLength` example (§5).
- `tests/BookTranslator.Specs/Steps/TraySteps.cs` — the app version step, passed into `TrayStatusInput`.
- `.doc/plans-issues.md` — the "app shows no version" entry moved to Done with a pointer here.
- `.doc/rules-overview.md` — regenerated.
- Project `CLAUDE.md` (gitignored, mirrored) — the `Version:` line points to this folder and drops "not
  implemented yet".

No change: `TrayIcon.cs` (it already shows `TrayTooltip.Current`), `BookTranslator.Specs.csproj` (it references Core
only; App is `net10.0-windows`, see §5.3).

## 3. Architecture & Data Flow

### 3.1 `VersionRules` and `AppVersion` (Core, pure)

```csharp
public static class VersionRules                       // .NET Framework-compatible APIs only
{
    public static int FeatureNumber(IEnumerable<string> fileNames);           // max N of "pr-<N>", 0 if none
    public static bool TryParseDate(string? iso, out DateTimeOffset date);    // git's strict ISO date; used by UtcDate and the task
    public static DateTime UtcDate(string? commitDateIso, DateTime buildUtc); // commit date in UTC, seconds cut; else buildUtc
    public static string FileVersion(int major, int feature, DateTime utc);   // "1.10.26343.1332"
}

public sealed record AppVersion(int Major, int Feature, DateTime UtcDate, string? Sha)
{
    public string Text { get; }          // "v1.10 · 2026-12-09 13:32 UTC"
    public string ShortText { get; }     // "v1.10"
    public string FileVersion { get; }

    public static AppVersion From(int major, IEnumerable<string> markerFileNames, string? commitDateIso, DateTime buildUtc, string? sha);
    public static AppVersion? FromAssembly(Assembly assembly);   // null without the metadata of §3.2
}
```

- `FeatureNumber`: a name counts when it is exactly `pr-` + digits, parsed with
  `int.TryParse(…, NumberStyles.None, CultureInfo.InvariantCulture)`: `pr-007` → 7; `pr-`, `pr-x`, `PR-30`
  (case-sensitive here, because the MSBuild glob is not on Windows), `pr-10.txt`, `pr-99999999999` (overflow),
  `readme.txt` are ignored. Compared as numbers, so `pr-9` < `pr-10`.
- `UtcDate`: `commitDateIso` is git's strict ISO date with offset (`2026-12-09T14:32:05+01:00`);
  `TryParseDate` = `DateTimeOffset.TryParse(…, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, …)`
  → `UtcDateTime`; seconds and below cut, not rounded.
  Null, empty or unparsable → `buildUtc` (same cut).
- File conventions of `VersionRules.cs` (it is also compiled by `RoslynCodeTaskFactory`, which applies neither
  `ImplicitUsings` nor `Nullable` from `Directory.Build.props`): `#nullable enable` at the top, explicit
  `using System; using System.Collections.Generic; using System.Globalization;`, block-scoped namespace
  `BookTranslator.Core.Versioning`, the task class under `#if !BOOKTRANSLATOR_CORE`. A missing using compiles in Core
  but breaks the App build (`MSB4036`).
- `FileVersion`: `$"{major}.{feature}.{yy*1000 + DayOfYear}.{Hour*100 + Minute}"`, invariant, no leading zeros.
- `Text` and `ShortText`: invariant culture (`:` in a custom format is the culture's time separator).
- `From` turns a blank sha into `null`.
- `FromAssembly`: reads the `AssemblyMetadataAttribute`s `MajorVersion`, `VersionMarkers` (`;`-joined),
  `CommitDate`, `BuildDate`, `CommitSha` and calls `From`. `null` when `VersionMarkers` is absent.

### 3.2 Build (`Directory.Build.props`)

Same as JobTracker's as-built props, with the names adapted:

1. `<MajorVersion>1</MajorVersion>`, `<IncludeSourceRevisionInInformationalVersion>false</IncludeSourceRevisionInInformationalVersion>`
   (every project; no `+sha` tail).
2. `<UpToDateCheckInput Include="$(MSBuildThisFileDirectory).version\pr-*" />` — Visual Studio rebuilds after a new
   marker.
3. `UsingTask BookTranslatorVersionTask`, `RoslynCodeTaskFactory`, `Source="$(MSBuildThisFileDirectory)src\BookTranslator.Core\Versioning\VersionRules.cs"`.
4. Target `BookTranslatorVersion`, `BeforeTargets="GetAssemblyVersion"`,
   `Condition="'$(MSBuildProjectName)' == 'BookTranslator.App'"`:
   - items `$(MSBuildThisFileDirectory).version\pr-*`;
   - `Exec git log -1 --format=%25%25cI` and `git rev-parse --short HEAD` in the repository root, `ConsoleToMSBuild`,
     `IgnoreExitCode`, `IgnoreStandardErrorWarningFormat`, low importance, `ExitCode` as output; non-zero = no value;
   - the task sets `Version` (`1.10.0`), `FileVersion`, `InformationalVersion` (`1.10`) and `BuildDate` (UTC ISO, only
     when `VersionRules.TryParseDate` rejects the commit date);
   - `AssemblyVersion` pinned to `1.0.0.0` (otherwise the SDK derives it from `Version`);
   - `AssemblyMetadata` items `MajorVersion`, `VersionMarkers`, `CommitDate`, `BuildDate` (only without a usable
     commit date), `CommitSha`.

### 3.3 Display

- `Program.cs`, after `builder` is created: `var version = AppVersion.FromAssembly(typeof(App).Assembly);`,
  `services.AddSingleton(version)` when not null. At the tray start (`Program.cs:120`):
  `new TrayTooltip(jobs, app.Services.GetRequiredService<EngineService>(), app.Services.GetRequiredService<TimeProvider>(), version?.ShortText)`.
- `MainLayout.razor`: `@using BookTranslator.Core.Versioning`, `@inject IServiceProvider Services`, `Services.GetService<AppVersion>()` (a plain `[Inject]`
  throws for a missing service); as the last child of `nav`:
  `<span class="version" title="@version.Sha">@version.Text</span>`, nothing when there is no version. Blazor drops a
  `null` attribute, so no empty tooltip.
- `app.css`: `nav .version { margin-left: auto; font-size: .8rem; opacity: .6; align-self: center; }`.
- `TrayStatus.Compose`: first line `"BookTranslator"` or `"BookTranslator " + Version`. The length rule is unchanged:
  the version counts toward the 127 characters, only the book title is shortened.

### 3.4 SOLID notes

- `VersionRules` and `AppVersion` are pure; the props file only wires facts in and out.
- One source for the rules: the build task and Core compile the same file.
- `TrayStatus` stays pure; it gets the text, not the `AppVersion`.

## 4. Edge Cases & Risks

- **No git** (zip copy, not on PATH): build time, no sha, no `title`. The build never fails because of git.
- **Uncommitted changes** carry the last commit's date. Accepted.
- **Clock changes:** UTC, never backwards. **Culture:** all texts invariant.
- **`TreatWarningsAsErrors`, `Nullable`, `ImplicitUsings`:** they apply to the projects, not to the code the task
  factory compiles. A warning in `VersionRules.cs` fails Core; a missing using fails only the App build (the task is
  not found). Keep the file's own header (§3.1). Verified by a probe: 0 warnings in both compilations with it.
- **.NET Framework MSBuild** (Visual Studio): `VersionRules.cs` uses only APIs that exist there (no spans, no
  `DateOnly`, no `string.Create` with a culture). `AppVersion` is not compiled into the task and may use anything.
- **Visual Studio up-to-date check:** a commit alone does not refresh the version until something is rebuilt.
  `dotnet build` always runs the target. Accepted.
- **Version limits:** `yy*1000+day` passes 65535 in 2066; with `TreatWarningsAsErrors` the build then fails. Noted,
  not handled.
- **Marker names:** a typo (`pr-1O`) is ignored silently. Acceptable.
- **Parallel features:** each branch shows its highest marker; merges never conflict on markers.
- **The first number:** no marker exists before this feature, so its own PR's marker is the first. Older PRs (#1–#8)
  get no marker.
- **Branch:** this spec is written against the translation-queue code (`TrayQueue`, the queue wording of
  `Tray.StatusTooltip`), which is not on `main` yet. The feature branch starts from an updated `main` (`git pull`; the
  local `main` is behind `origin/main`) after the translation-queue PR is merged.
- **Features already past Phase 2** (translation queue, XML translation) add their `.version/pr-<N>` when their PR is
  opened; otherwise their merge does not raise the number.
- `.version/` is not gitignored; empty files are committed.

## 5. Verification Strategy — Rules & Examples

Example Mapping: yes (approved 26-12-09). Rule descriptions approved 26-12-09.

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Version.Number` | New | pr-9, pr-10 + 2026-12-09T14:32:05+01:00 → "v1.10 · 2026-12-09 13:32 UTC", short "v1.10" · (none) + 2026-12-09T13:32:00Z → "v1.0 · 2026-12-09 13:32 UTC" · pr-10, readme.txt, PR-30, pr-x, pr-, pr-10.txt, pr-99999999999 → feature 10 · pr-007 → feature 7 · pr-10 + no commit date, build "2026-12-09 13:32" → "v1.10 · 2026-12-09 13:32 UTC" · pr-10 + commit date "fatal: not a git repository", build "2026-12-09 13:32" → "v1.10 · 2026-12-09 13:32 UTC" · pr-10 + 2026-12-09T13:32:59Z → "… 13:32 UTC", file version 1.10.26343.1332 · pr-10 + 2026-12-09T09:05:00Z → 1.10.26343.905 · pr-10 + 2026-01-05T10:00:00Z → 1.10.26005.1000 · pr-10 + 2027-01-01T00:30:00+01:00 → "v1.10 · 2026-12-31 23:30 UTC", 1.10.26365.2330 · pr-9, pr-10 + 2026-12-09T14:32:05+01:00 under fi-FI → "v1.10 · 2026-12-09 13:32 UTC" · sha "   " → sha (null) · sha "abc1234" → "abc1234" | — | `Version.feature` |
| `Tray.StatusTooltip` | Changed | version "v1.10", engine Running → "BookTranslator v1.10 / Engine running" · version (null), engine Running → "BookTranslator / Engine running" · version "   ", engine Running → "BookTranslator / Engine running" · version "v1.10", job "Hiob" Stopping → "BookTranslator v1.10 / Hiob: stopping" | — | `Tray.feature` |
| `Tray.TooltipLength` | Changed (examples only) | version "v1.10", 42 of 180, title of 200 characters → 127 characters, starts with "BookTranslator v1.10 / x", ends with "…: 42/180 chunks (23%)" · same, title of 85 characters → ends with "x: 42/180 chunks (23%)" · same, title of 86 characters → ends with "x…: 42/180 chunks (23%)" | — | `Tray.feature` |

```gherkin
Rule: Version.Number
  The version reads "v<major>.<feature> · <date> UTC" in every culture, the short version "v<major>.<feature>". The feature number is the highest N among the .version/pr-<N> files (0 when there is none; other names are ignored); the date is the last commit's in UTC as yyyy-MM-dd HH:mm, seconds cut (the build time when git gives no usable commit date). A blank commit sha counts as none. The file version is <major>.<feature>.<yy*1000+day of year>.<HH*100+mm>.

Rule: Tray.StatusTooltip
  The tray tooltip names the app, with its short version when there is one, then the running job's state; without a job, the engine's state, the queue's state and the last job's outcome.
```

### 5.1 Existing step vocabulary used

- Tray: `Given a job for {} in phase {}`, `Given the engine state is {}`, `When the tooltip is composed`,
  `Then the tooltip lines are {}`, `Then the tooltip has {int} characters`, `Then the tooltip starts with {}`,
  `Then the tooltip ends with {}`, `And it has translated {int} of {int} chunks with {} left`.
- The existing `(200 characters)` and `(null)` argument transformations.
- `Given the system culture is {}` (`MonitoringSteps`, restores the culture after the scenario).
- `ListArg` (`"pr-9", "pr-10"` or `(none)`) for the marker list.

### 5.2 New step phrases (each needs its reason in the task's done note)

- `Given the app version is {}` (`TraySteps`) — new input of `TrayStatusInput`; `(null)` for none.
- In `VersionSteps`:
  - `Given the version markers {}` — file names (`ListArg`).
  - `Given the last commit date {}` — `TextArg`, passed unchanged (`(null)` for none; default `(null)`).
  - `Given the build time {}` — `TextArg` `"yyyy-MM-dd HH:mm"`, parsed invariant as UTC (default `"2000-01-01 00:00"`).
  - `Given the commit sha {}` — for the blank-sha example; default `"abc1234"`.
  - `When the version is computed` — calls `AppVersion.From` with major 1.
  - `Then the version text is {}`, `Then the short version is {}`, `Then the file version is {}`,
    `Then the feature number is {int}`, `Then the commit sha is {}`.

### 5.3 Other checks

- The build wiring (exe file version, `AssemblyMetadata`, `FromAssembly`) is not automated: the Specs project
  targets `net10.0` and cannot reference the `net10.0-windows` App. Manual check instead.
- `.doc/rules-overview.md` regenerated; `Meta` scenarios green.
- Manual check (user): the version at the right of the `nav` on Dashboard and Logs (tooltip = sha); the tray tooltip
  first line; the exe's file properties (`FileVersion`, `ProductVersion`, `AssemblyVersion 1.0.0.0`); a build from a
  copy without `.git` shows the build time and no tooltip; Visual Studio rebuilds after a new marker.

## 6. Diagrams

Where the version comes from and where it goes:

```plantuml
@startuml
folder ".version" {
  [pr-9]
  [pr-10]
}
database "git" {
  [last commit date + sha]
}
package "Build (Directory.Build.props, App only)" {
  [BookTranslatorVersion target]
}
package "BookTranslator.Core" {
  [VersionRules.cs]
  [AppVersion]
  [TrayStatus]
}
package "BookTranslator.App" {
  [Assembly: FileVersion + metadata]
  [MainLayout nav]
  [TrayTooltip]
}
[pr-9] --> [BookTranslatorVersion target]
[pr-10] --> [BookTranslatorVersion target]
[last commit date + sha] --> [BookTranslatorVersion target]
[VersionRules.cs] ..> [BookTranslatorVersion target] : compiled as the task
[AppVersion] --> [VersionRules.cs]
[BookTranslatorVersion target] --> [Assembly: FileVersion + metadata]
[Assembly: FileVersion + metadata] --> [AppVersion] : FromAssembly
[AppVersion] --> [MainLayout nav] : Text, Sha
[AppVersion] --> [TrayTooltip] : ShortText
[TrayTooltip] --> [TrayStatus] : Compose
@enduml
```

Start-up wiring:

```plantuml
@startuml
start
:AppVersion.FromAssembly(App assembly);
if (metadata present?) then (yes)
  :Register AppVersion singleton;
else (no)
  :No version (nav shows nothing);
endif
:Build and start the web app;
:new TrayTooltip(..., version?.ShortText);
:TrayStatus.Compose first line\n"BookTranslator v1.10" or "BookTranslator";
stop
@enduml
```
