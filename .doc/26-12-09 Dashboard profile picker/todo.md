# Todo — Dashboard profile picker removal

Spec: `spec.md`. No Example Mapping (no rule created or changed), so no feature-file tasks.

- [x] 1. Add the `.version/pr-<N>` marker created in Phase 2 to the first implementation commit.
  **Verification:** `git status` lists `.version/pr-<N>`; `dotnet build BookTranslator.slnx` shows feature number `<N>`
  in the version.
- [x] 2. `Dashboard.razor`: remove the `Profile` `<select>` and the **Start** button from the Engine card; keep
  `EngineStatusLine`, **Stop**, the Setup link and `ErrorBox`.
  **Verification:** `dotnet build BookTranslator.slnx` green.
- [x] 3. `Dashboard.razor` `@code` and directives: remove `_profileId`, its assignment in `OnInitialized` and the
  `@inject IProfileStore Profiles`; keep `Watch(Engine.Changes)`.
  **Verification:** `dotnet build BookTranslator.slnx` green with 0 new warnings; `grep -n "_profileId\|IProfileStore"`
  finds nothing in `Dashboard.razor`.
- [x] 4. Reword the Dashboard hint: "To translate a book, open Projects. Each project picks its own model; jobs start
  the engine by themselves."
  **Verification:** build green; text present in `Dashboard.razor`.
- [x] 5. Full suite run.
  **Verification:** `dotnet test BookTranslator.slnx` all green, `Meta` scenarios included.
- [x] 6. Manual check (user), spec §5 steps 1–4: Dashboard without picker/Start; a job shows its project's profile
  in the status line; Stop unloads after the job; Setup's picker and "Start the engine" still work.
  **Verification:** the user confirms.
