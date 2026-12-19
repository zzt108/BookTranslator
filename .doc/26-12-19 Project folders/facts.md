# Facts: project folders on the Projects tab

## Requirement
- User: "group projects in folders and subfolders on the Projects tab (for example by author, series or topic)".
- Phase 1 started 2026-12-19. No decision made yet on real vs virtual folders.

## Today
- A project = one folder directly under `projectsRoot` (default `Documents\BookTranslator`, inside OneDrive).
  Folder name = `slug`, validated by `ProjectSlug.IsValid` (`^[a-z0-9]+(-[a-z0-9]+)*$`, `ProjectSlug.cs:12`).
- `FileProjectStore.List()` (`src/BookTranslator.Core/Projects/ProjectStore.cs:405`) enumerates the root's direct
  sub-folders, loads each `project.json`, skips folders without one (`OfType<TranslationProject>`).
- `PathsFor(slug)` (`ProjectStore.cs:416`) = `Path.Combine(projectsRoot(), slug)`. Callers outside the store: 
  `JobRunner.cs:33`, `JobService.cs:261`, `ProjectMetadata.cs:25`, `ProjectService.cs:48`, `RunSettings.cs:16,34,43`.
  Everything (queue `queue.json`, jobs, URLs `projects/{slug}`) identifies a project by slug only.
- New slugs: `ProjectSlug.Create/FromText(..., s => Directory.Exists(Path.Combine(projectsRoot(), s)))`
  (`ProjectStore.cs:137,188`): uniqueness is checked against the root only.
- The root also holds an `incoming` folder (received uploads, `ProjectStore.cs:42`).
- `TranslationProject` (`TranslationProject.cs`) is a record saved as `project.json`: Slug, Title, SourceFile, From, To,
  ChunkWords, ProfileId, CreatedAt, SourceSha256, SupportingSources, ...
- Projects tab (`src/BookTranslator.App/Components/Pages/Projects.razor:60-90`): one flat table (Name, Languages,
  Created), sort by Name/Created, a title filter; pure helper `ProjectListView.Apply` (`ProjectListView.cs`). The page
  also takes book drops (drag-and-drop upload overlay) and shows a duplicate book check (same SHA-256).
- Duplicate title check: `ProjectService.cs:112` over `store.List()`.
- Project clone (`CloneWithProfile`, `ProjectStore.cs:184`) creates a new slug next to the original.
- Delete: recycles the project folder (`ProjectStore.cs:224`).
- Scale: about 14 projects (2026-12-12), growing slowly; one user, loopback Blazor Server app.

## Related plans
- Backlog "Archive and restore projects to Google Drive": archive = folder move of a project folder to another root.
- Project folders on disk are also opened by the user in Explorer (manual check copies a book folder).
