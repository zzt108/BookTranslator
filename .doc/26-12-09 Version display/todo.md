# Todo: Version display

Spec: `spec.md` (spec review F1–F11 applied, rule wording approved 2026-12-09). Branch: `feature/version-display`,
from `origin/main` after PR #9 (translation queue) was merged.
Test commands: `dotnet build BookTranslator.slnx` · `dotnet test BookTranslator.slnx` ·
feature only: `dotnet test tests/BookTranslator.Specs --filter "Description=Version"` and
`--filter "Description=Tray"` (check that the count is not 0).

The draft PR's marker `.version/pr-<N>` is created in Phase 2 right after the PR is opened and goes in with the
first Phase 3 commit.

## Core

- [ ] 1. `src/BookTranslator.Core/Versioning/VersionRules.cs`: `FeatureNumber`, `TryParseDate`, `UtcDate`,
  `FileVersion` (spec §3.1). File header as in §3.1: `#nullable enable`, explicit `using System;`,
  `System.Collections.Generic`, `System.Globalization`, block-scoped namespace `BookTranslator.Core.Versioning`;
  .NET Framework-compatible APIs only. The `BookTranslatorVersionTask` class (an MSBuild `Task` that sets `Version`,
  `FileVersion`, `InformationalVersion`, `BuildDate` from the markers, commit date and build time) under
  `#if !BOOKTRANSLATOR_CORE`. `BookTranslator.Core.csproj`: `<DefineConstants>$(DefineConstants);BOOKTRANSLATOR_CORE</DefineConstants>`.
  **Verification:** `dotnet build BookTranslator.slnx` green, 0 warnings (the task class is not compiled in Core).
- [ ] 2. `src/BookTranslator.Core/Versioning/AppVersion.cs`: record `AppVersion(Major, Feature, UtcDate, Sha)` with
  `Text`, `ShortText`, `FileVersion` (invariant culture), `From(...)` (blank sha → `null`), `FromAssembly(assembly)`
  (reads the `AssemblyMetadata` `MajorVersion`, `VersionMarkers`, `CommitDate`, `BuildDate`, `CommitSha`; `null`
  without `VersionMarkers`).
  **Verification:** build green, 0 warnings.
- [ ] 3. New `tests/BookTranslator.Specs/Features/Version.feature` with the `Version.Number` rule block (approved
  description, spec §5) and all its examples from the §5 table: two markers + offset date, no marker, ignored names,
  `pr-007`, no commit date, `fatal: …` commit date, seconds cut + file version, 09:05, January day of year,
  year change across UTC, `fi-FI` culture, blank sha, sha kept. New `tests/BookTranslator.Specs/Steps/VersionSteps.cs`
  with the step phrases of §5.2 (reuses `ListArg`, `TextArg`, `Given the system culture is {}`).
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Version"` green, count = number of
  examples; full suite green.
  **Done note:** reason for each new step phrase (no version vocabulary existed).

## Build

- [ ] 4. `Directory.Build.props` (spec §3.2), the existing properties kept: `MajorVersion` 1,
  `IncludeSourceRevisionInInformationalVersion=false`, `UpToDateCheckInput` for `.version\pr-*`, `UsingTask
  BookTranslatorVersionTask` (`RoslynCodeTaskFactory`, `Source=` the shared `VersionRules.cs`), target
  `BookTranslatorVersion` (`BeforeTargets="GetAssemblyVersion"`, only for `BookTranslator.App`): marker items, the two
  `git` `Exec`s (`IgnoreExitCode`, `ConsoleToMSBuild`, low importance, non-zero exit = no value), the task call,
  `AssemblyVersion` pinned to `1.0.0.0`, the `AssemblyMetadata` items.
  **Verification:** `dotnet build BookTranslator.slnx` green, 0 warnings; the App exe's
  `(Get-Item <exe>).VersionInfo` shows `FileVersion` `1.<N>.<yyddd>.<HHmm>` and `ProductVersion` `1.<N>`;
  Core's and Specs' dll versions unchanged (no task runs there); full suite green.

## Tray

- [ ] 5. `TrayStatusInput` gets `string? Version = null` as its last parameter; `TrayStatus.Compose` first line
  `"BookTranslator"` or `"BookTranslator " + Version` when not blank; guard comment says "with a short version"
  (F11). `Tray.feature`: new `Tray.StatusTooltip` description (approved wording) and its four examples
  (`v1.10` running, `(null)`, `"   "`, job `Hiob` stopping); `Tray.TooltipLength` three examples with
  version `v1.10` (200 / 85 / 86 characters). `TraySteps.cs`: new step `Given the app version is {}` (`TextArg`),
  passed into `TrayStatusInput`; the existing Tray examples unchanged.
  **Verification:** `dotnet test tests/BookTranslator.Specs --filter "Description=Tray"` green (count not 0); full
  suite green.
  **Done note:** reason for the new step phrase.

## App

- [ ] 6. `TrayTooltip` constructor parameter `string? version`, passed into `TrayStatusInput`. `Program.cs`:
  `var version = AppVersion.FromAssembly(typeof(App).Assembly);` after `builder` is created,
  `services.AddSingleton(version)` when not null, `version?.ShortText` to `new TrayTooltip(...)` (spec §3.3).
  **Verification:** build green, 0 warnings; full suite green.
- [ ] 7. `MainLayout.razor`: `@using BookTranslator.Core.Versioning`, `@inject IServiceProvider Services`,
  `Services.GetService<AppVersion>()`; last child of `nav`: `<span class="version" title="@version.Sha">@version.Text</span>`,
  nothing without a version. `app.css`: `nav .version { margin-left: auto; font-size: .8rem; opacity: .6; align-self: center; }`.
  **Verification:** build green, 0 warnings; the app starts and the Dashboard shows the version at the right end of
  the `nav` (a quick run; the full manual check is task 9).

## Docs

- [ ] 8. Regenerate `.doc/rules-overview.md`
  (`$env:UPDATE_RULES_OVERVIEW=1; try { dotnet test tests/BookTranslator.Specs } finally { Remove-Item Env:UPDATE_RULES_OVERVIEW }`).
  `.doc/plans-issues.md`: "The app shows no version" moved to Done with a pointer to this folder. Project `CLAUDE.md`:
  the `Version:` line points to this folder and drops "not implemented yet" (the mirror hook copies it; the
  AiPrompts commit is separate and needs approval).
  **Verification:** the overview lists `Version.Number` as ✅ and the changed `Tray.*` rules; `Meta` scenarios green;
  full suite green.

## Manual check (user)

- [ ] 9. Spec §5.3: the version at the right of the `nav` on Dashboard and Logs, the sha as its tooltip; the tray
  tooltip's first line `BookTranslator v1.<N>`; the exe's file properties (`FileVersion`, `ProductVersion`,
  `AssemblyVersion` `1.0.0.0`); a build from a copy without `.git` shows the build time and no tooltip; Visual Studio
  rebuilds after a new marker.
  **Verification:** the user confirms each point; findings go to Phase 4.
