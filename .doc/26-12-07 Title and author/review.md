# Review — Title and author

Phase 4, 2026-12-07. Diff: working tree of `feature/title-and-author` against `main` (`62f668f`); nothing committed
yet. `.doc/26-12-07 App icon/` belongs to another feature and is not part of this review.

## 1. Summary & Verdict

**Verdict: approved, with the manual check (todo task 8) still open.** No blocking findings.

- `dotnet build BookTranslator.slnx`: 0 errors, 0 warnings.
- `dotnet test BookTranslator.slnx`: 264 passed, 0 failed, 0 skipped (`Meta` included; the overview is up to date).
- The Core part (`AuthorList`, `SourceAuthors`, `TranslationProject.Authors` / `WithTitle` / `WithAuthors`,
  `ProjectMetadata`, `OutputBuilder.HasOutput`) matches spec §3 signature for signature and is covered by the five
  rules of spec §5.
- The App part (`ProjectService` save methods and output lock, `SourceTab` save on change) matches the spec with two
  small UI deviations and two unasked but sound additions (findings F2, F3).
- One documentation gap: the "next up" items of spec §1 did not reach the backlog (F1).

## 2. Spec Compliance Checklist

| Spec item | Status | Note |
|---|---|---|
| `AuthorList.Parse` / `Format` | ✅ | `Split('&', TrimEntries \| RemoveEmptyEntries)`, null when empty |
| `SourceAuthors.Usable` (Unknown Author, Unknown, Ismeretlen; case, edge whitespace) | ✅ | `Anonymous` kept |
| `TranslationProject.Authors` with normalising `init` | ✅ | Empty list → null, JSON `[]` → null (tested) |
| `WithTitle` trims, blank → null; `WithAuthors` | ✅ | |
| `ProjectMetadata` loads the stored project, changes one field | ✅ | Slug-only API, so a tab snapshot cannot leak in |
| Output refreshed only when an EPUB exists | ✅ | `HasOutput`, extension case ignored |
| `OutputBuilder.Write` uses `project.Authors ?? Usable(source)` | ✅ | |
| `ProjectService.SaveTitleAsync` / `SaveAuthorsAsync`: `EnsureIdle`, per-slug lock, `Task.Run` | ✅ | |
| `RebuildOutputAsync` takes the same lock | ✅ | Also reloads the stored project (F3) |
| `SourceInfo.Authors` = usable source authors | ✅ | Used for the field's placeholder |
| Source tab: `@bind:after` save on change for both fields | ✅ | |
| Title not saved while languages unsaved, hint shown | ✅ | `LanguagesUnsaved` uses the `WithLanguages` comparison |
| Fields disabled during a job **and during a save** | ⚠️ | `disabled` during a job, `readonly` during a save (F2) |
| Notes of the rebuild shown on the tab, typed text kept on error | ✅ | |
| **Save** writes the authors too | ✅ | Waits for a pending metadata save first (F3) |
| `RunFingerprint` unchanged (no title, no authors) | ✅ | |
| Rules overview regenerated | ✅ | ✅ 45 · ◐ 1 |
| Backlog: three items to "Done", new unsaved-changes issue, manual check listed | ✅ | |
| Backlog: out-of-scope "next up" items recorded | ❌ | F1 |
| Manual check (todo task 8) | ⏳ | Open, the user's step |

## 3. Findings

### F1 — Medium — the "next up" items are gone from the backlog — fixed (todo task 9)

Spec §1 parks an editable original title and other metadata (publisher, date, series, language) as "next up". They
lived only in the removed backlog entry "Edited title and author written into the finished output"; the new
`.doc/plans-issues.md` has no trace of them (`grep -i "original title\|publisher\|series"` finds nothing). Fix: add
one backlog idea "More editable metadata: original title, publisher, date, series" pointing to this folder.

### F2 — Low — `readonly` instead of `disabled` while a save runs — fixed (todo task 10)

Spec §3: both fields are `disabled` while a job runs or one of their saves runs. As built, a running job sets
`disabled`, a running save sets `readonly`. The effect for the user is the same (no typing), and `readonly` keeps
the focus and the tab order, which `disabled` would drop in the middle of an Enter or a Tab. The deviation is
reasonable; the spec should say so. Fix: reword spec §3 ("read-only while a save runs") — documentation only.

### F3 — Low (positive) — two additions not in the spec — fixed (todo task 10)

- `RebuildOutputAsync` writes from `store.Load(slug) ?? project` instead of the Output tab's snapshot, so a rebuild
  right after a metadata save uses the saved title and authors.
- `SourceTab.SaveAsync` awaits the pending `_metadataSave` first: clicking **Save** straight out of the title field
  fires `change` before `click`, and the full save must not overtake the field save.

Both close real races. Fix: mention them in spec §3 / §4 so the as-built design and the spec agree.

### F4 — Low — one `Projects.Metadata` example cannot fail

"Saving the title keeps the saved languages" stores the project and then saves the title with the same `From`; it
would pass even if `ProjectMetadata` saved a stale copy. The protection is structural (the API takes only the slug),
so the example documents rather than guards. Fix: accept it, or leave it to the optional Phase 5 test review.

### F5 — Low — no example for the extension case of `HasOutput` — fixed (todo task 15)

Spec §3 says "extension case ignored"; no scenario holds a `.EPUB` file. Fix: one row in `Output.Refresh`
(`"hu - A hobbit (The Hobbit).EPUB"` → refreshed), or accept.

### F6 — Info — notes, no action proposed

- `_outputLocks` keeps one `SemaphoreSlim` per slug for the app's lifetime, deleted projects included. Negligible.
- `WithAuthors` does not trim or drop blank names; only `AuthorList.Parse` does, and every caller goes through it.
- A job's own output write is not under the output lock; accepted in spec §4.
- The Hungarian placeholder `Ismeretlen szerző` is not in the list (only `Ismeretlen`). Add it if it shows up in a
  real source.

## 4. Recommended Follow-ups

1. F1: backlog idea for the remaining metadata (original title, publisher, date, series).
2. F2, F3: spec §3 / §4 wording for `readonly` during a save, the stored project in `RebuildOutputAsync`, and the
   awaited metadata save in **Save**.
3. Optional: F5 row; F4 to Phase 5 if it runs.
4. The user's manual check (todo task 8).

## 5. As-built Diagrams

Metadata save as built (deviations from spec §6 marked):

```plantuml
@startuml
title Title save on change (as built)
actor User
participant "SourceTab" as Tab
participant "ProjectService" as Svc
participant "ProjectMetadata" as Meta
participant "OutputBuilder" as Out

User -> Tab : edit title, leave field
alt tab languages differ from the saved ones
  Tab --> User : hint, Save saves the title
else languages saved
  Tab -> Tab : fields readonly, _metadataSave = task
  note right: F2 - readonly, not disabled
  Tab -> Svc : SaveTitleAsync(slug, title)
  Svc -> Svc : EnsureIdle(slug)
  Svc -> Svc : await the project's output lock
  Svc -> Meta : SaveTitle(slug, title)
  Meta -> Meta : store.Load(slug).WithTitle(title)
  Meta -> Meta : store.Save(saved)
  alt output folder holds an EPUB
    Meta -> Out : Write(book, saved, paths)
    Out --> Meta : OutputFiles (notes)
  else no output yet
    Meta --> Meta : nothing written
  end
  Meta --> Svc : MetadataSaved
  Svc -> Svc : log notes, release the lock
  Svc --> Tab : MetadataSaved
  Tab -> Tab : _loadedTitle from the store
  Tab --> User : notes shown, parent reloads the project
end
@enduml
```

Who writes the output, and under which lock:

```plantuml
@startuml
title Output writers (as built)
[SourceTab] --> [ProjectService] : SaveTitleAsync / SaveAuthorsAsync
[OutputTab] --> [ProjectService] : RebuildOutputAsync
[ProjectService] --> [ProjectMetadata] : under the output lock
[ProjectService] --> [OutputBuilder] : rebuild under the output lock
[ProjectMetadata] --> [OutputBuilder] : only when HasOutput
[JobService] --> [OutputBuilder] : end of a full run, no lock
note right of [ProjectService] : F3 - rebuild reloads\nthe stored project
note bottom of [JobService] : accepted in spec 4:\na job cannot start during a save\n(EnsureIdle), only during a rebuild
@enduml
```

The author choice (`Output.Authors`) and the job's view of the title are as in spec §6, without deviations.
