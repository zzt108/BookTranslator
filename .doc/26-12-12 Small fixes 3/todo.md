# Small fixes 3 — Tasks

Spec: `spec.md`. No Rule IDs: Example Mapping is not needed and no new tests are written (§5).
Branch: `feature/small-fixes-3`.

Every code task is verified with `dotnet build BookTranslator.slnx` (no new warnings) and
`dotnet test BookTranslator.slnx` (stays green). The behaviour itself is proved by task 6.

- [x] **1. Title input reports on every keystroke** (`SourceTab.razor`): add `@bind:event="oninput"` to the Title
  input. The number inputs stay as they are.
  **Verification:** build and tests.

- [x] **2. One pending "leave" for the tab switch** (`Project.razor`): replace `_pendingTab` with
  `(string Title, Action Go)? _leave`. `Select` sets it, the card shows its `Title` as the tooltip of **Discard
  changes**; `SetSourceDirty(false)`, `Switch` and a `Slug` change clear it.
  **Verification:** build and tests; no `_pendingTab` left in `src/`.

- [x] **3. Guard navigation** (`Project.razor`): `NavigationLock` in the `else` branch, `OnLeaving` and `IsThisPage`
  (same absolute path, case-insensitive; a relative target is resolved first). A link to the open project passes.
  **Verification:** build and tests.

- [x] **4. No question after Delete** (`Project.razor`): after a successful delete, clear `_sourceDirty` and
  `_leave` before `NavigateTo("projects")`. A failed delete keeps both.
  **Verification:** build and tests.

- [x] **5. Projects hint and backlog** (`Projects.razor`, `.doc/plans-issues.md`): new hint text from spec §3; close
  the two backlog entries and correct the note that says leaving by another link is not covered.
  **Verification:** build and tests; the hint names every extension of the file inputs' `accept` list.

- [x] **6. Guided manual check (manual, with the user)**: the step table of spec §5 on a copy of a test book,
  recorded in `manual-check.md`.
  **Verification:** every step shows its expected result; `logs\app-YYYYMMDD.log` has no unhandled exception from
  the run.

- [x] **7. Warning text** (`SourceTab.razor`, asked by the user after the manual check): "Unsaved changes: press Save,
  or your changes will be discarded."
  **Verification:** build and tests.
