# Small fixes 3 — Spec

Input: `001 Small fixes 3.md`. Agreed on 2026-12-12: the guard covers navigation inside the app and leaving the app in
the browser (option A); no Example Mapping.

## 1. Context & Goal

Two UI fixes in `BookTranslator.App` (Blazor Server, interactive router).

1. **Unsaved Source changes.** `SourceTab` keeps the title, languages, chunk size, PDF pages per chapter and profile
   as a draft until Save. `Project.razor` asks Stay / Discard changes only on a tab switch; a menu link, another
   project link or the back button drops the draft silently. Goal: every way of leaving asks first.
2. **Projects page hint.** It names EPUB, PDF and XML; the file inputs accept `.epub,.pdf,.docx,.md,.txt,.xml`.

## 2. Affected Files

| File | Change |
|---|---|
| `src/BookTranslator.App/Components/Pages/Project.razor` | `NavigationLock`, one pending "leave" for tab and link, no question after Delete |
| `src/BookTranslator.App/Components/ProjectTabs/SourceTab.razor` | the Title input reports on every keystroke, warning text |
| `src/BookTranslator.App/Components/Pages/Projects.razor` | hint text |
| `.doc/plans-issues.md` | close the two backlog entries |

Not changed: `BookTranslator.Core`, the feature files, `.doc/rules-overview.md`.

## 3. Architecture & Data Flow

### Guard (`Project.razor`)

`NavigationLock` is the built-in Blazor component that is asked before the app navigates away. It goes into the
`else` branch (a project exists), so it is gone together with the Source tab.

```razor
<NavigationLock OnBeforeInternalNavigation="OnLeaving" ConfirmExternalNavigation="_sourceDirty" />
```

```csharp
private (string Title, Action Go)? _leave;   // replaces _pendingTab

private void OnLeaving(LocationChangingContext context);
private bool IsThisPage(string location);     // same absolute path, case-insensitive
```

- `OnLeaving`: nothing to do when `_sourceDirty` is false or `IsThisPage(context.TargetLocation)`. Otherwise
  `context.PreventNavigation()` and set `_leave` with `Go` = clear `_sourceDirty`, then
  `Navigation.NavigateTo(target)`. The lock sees a clean state and lets it through.
- `Select(tab)`: sets `_leave` with `Go` = `Switch(tab)` where it set `_pendingTab` before.
- The card stays as it is: **Stay** clears `_leave`; **Discard changes** clears `_leave` and runs `Go`. Its tooltip
  comes from `Title`: "Drops the unsaved changes and opens the <tab> tab" or "Drops the unsaved changes and leaves
  this page".
- The last request wins: a link clicked while a tab question is open replaces it, and the other way round.
- `SetSourceDirty(false)`, `Switch` and a `Slug` change clear `_leave`, as they clear `_pendingTab` today.
- `DeleteAsync`: after a successful delete, clear `_sourceDirty` and `_leave` **before**
  `NavigateTo("projects")`. A failed delete keeps the draft and the guard.
- `ConfirmExternalNavigation`: closing the tab, F5 or a typed URL shows the browser's own prompt. Its text cannot
  be changed.

No new class or interface: one page owns the question, and there is one user of it (YAGNI).

### Title input (`SourceTab.razor`)

`@bind="_title"` reports the value when the field loses focus, so F5 while still typing would not count as unsaved.
Add `@bind:event="oninput"`. The number inputs keep the default: with `oninput` an emptied number field snaps back to
the old value while typing.

### Warning (`SourceTab.razor`)

"Unsaved changes: press Save, or your changes will be discarded." (asked by the user after the manual check; it
replaces "... or a job runs with the saved settings").

### Hint (`Projects.razor`)

"Drop EPUB, PDF, DOCX, Markdown, text or XML files anywhere on this page (up to @MaxFiles at a time)."

## 4. Edge Cases & Risks

- **Link to the project already open** (job panel, "Last job"): the Source tab is not recreated and the draft stays,
  so no question. Without this, Discard would clear the flag while the draft is still on screen.
- **Link to another project:** same page instance; the lock asks, and after Discard the existing `Slug` reset applies.
- **Delete with a draft:** no second question (see §3).
- **Project deleted elsewhere:** the lock is not rendered, so a stale flag cannot block leaving.
- **Draft set back to the saved values or saved while the card is open:** the card closes, the user clicks again.
- **Number field still focused at F5 / tab close:** no prompt, the typed value is not reported yet. Accepted.
- **Click right after typing:** the flag reaches the page after a render round trip. On loopback this is a few
  milliseconds; accepted, same as the tab guard today.
- **Browser without a prior user gesture** may skip the external prompt; a draft cannot exist without one.
- **App exit from the tray with a dirty tab:** the draft is lost; the browser page cannot stop the app. Out of scope.
- No concurrency, disposal or data-on-disk changes: `NavigationLock` disposes itself with the page.

Out of scope: a `SourceFormats` catalog (backlog D3), keeping or auto-saving drafts.

## 5. Verification Strategy — Rules & Examples

**Example Mapping:** not needed (agreed 2026-12-12). No rule is new or changed, and no test project references
`BookTranslator.App`.

**Automated:** `dotnet build BookTranslator.slnx` without new warnings; `dotnet test BookTranslator.slnx` stays green
(no new tests).

**Guided manual check** (proves the browser behaviour). Test data: a copy of a test book with its own `slug` and
`title`.

| Step (on the Source tab of the copy) | Expected |
|---|---|
| Change the title, click **Dashboard** | the card appears, the page stays |
| **Stay** | same page, the typed title is still there |
| Click **Dashboard** again, **Discard changes** | Dashboard; back on the project the old title is shown |
| Change the title, press the browser back button | the card appears |
| **Stay**, then press F5 while the cursor is in the Title field | the browser's own prompt; Cancel keeps the draft |
| Press **Save**, click **Dashboard** | no question |
| Change the title, switch to **Glossary** | the card as before; **Discard changes** opens Glossary |
| Change the title, **Delete project…** → **Delete** | Projects page, no question |
| Look at the Projects page hint | names EPUB, PDF, DOCX, Markdown, text and XML |

## 6. Diagrams

```plantuml
@startuml
start
:User leaves the Source tab;
if (Unsaved changes?) then (no)
  :Leave;
elseif (How?) then (close, reload, typed URL)
  :Browser's own prompt;
elseif (How?) then (tab button)
  :Stay / Discard card;
elseif (Link to this same project?) then (yes)
  :Allow, the draft stays;
else (no)
  :Prevent navigation;
  :Stay / Discard card;
endif
stop
@enduml
```

```plantuml
@startuml
actor User
participant "Project page" as Page
participant NavigationLock as Lock
participant NavigationManager as Nav
User -> Nav : click Dashboard
Nav -> Lock : location changing
Lock -> Page : OnLeaving(context)
Page -> Lock : PreventNavigation()
Page --> User : Stay / Discard changes
User -> Page : Discard changes
Page -> Page : _sourceDirty = false
Page -> Nav : NavigateTo(target)
Nav -> Lock : location changing
Lock -> Page : OnLeaving(context)
Page --> Nav : allowed
@enduml
```
