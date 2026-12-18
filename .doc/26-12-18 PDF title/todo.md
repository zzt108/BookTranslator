# Todo — a metadata title that is not a title

Spec: `spec.md` (rules approved 2026-12-18; Phase 1b skipped by the user). Branch `feature/pdf-title` (from `main`).
Rule: `Reading.SourceTitle` (changed). Feature file: `tests/BookTranslator.Specs/Features/Reading.feature`.
Scenario filter: `dotnet test tests/BookTranslator.Specs --filter "Name~TheTitleOfA"` (the scenario outlines are
"The title of an EPUB / a PDF / a DOCX source"; check that the count is not 0). No new step is needed.

- [x] **T1 (admin).** Commit this folder on the new branch, push it, open the draft PR (`gh pr create --draft`),
  create the empty marker `.version/pr-<N>`; it goes in with the next commit.
  *Verification:* the PR exists and is a draft; `.version/pr-<N>` is in the working tree.
- [x] **T2. Rows first (red).** In the PDF outline of `Reading.SourceTitle` add the spec §5 examples 1–8: the dedication
  sentence → "Dream Yoga"; the 140-character title with a colon and a bracket → kept; the sentence + " -- Author" →
  file name; a 79-character title without a separator → kept and the same title with one more word (80) → file
  name; a long Chinese title with "：" → kept; "Microsoft Word - Joe Hill - A szív alakú doboz" → "A szív alakú
  doboz"; "microsoft word - Memo" → "Memo"; "Microsoft Word is a program" → kept.
  *Verification:* the rows for 1, 3, the 80-character case, 6 and 7 fail; the "kept" rows and all old rows are green.
- [x] **T3. `SourceTitle.Resolve` (rows green).** Constant `MaxPlainTitleLength` = 80 (text elements via `StringInfo`);
  the separators `:`, `：`, a hyphen/en dash/em dash with a space on both sides, `(`, `[`, `（`; a tool title regex
  (`^Microsoft Word - `, case-insensitive, culture-invariant); both fall back to the file name (cut at " -- ")
  the way the placeholder does today; `IsPlaceholder` unchanged.
  *Verification:* all rows of the three outlines green (`Name~TheTitleOfA`); `Translation` scenarios around
  `Translation.feature:353` still green.
- [x] **T4. EPUB row, description, rules overview.** One EPUB row with the long sentence → file name (the rule is shared);
  the `Reading.SourceTitle` description names the two stand-in cases; regenerate `.doc/rules-overview.md` (project
  slot command); the `Meta` scenarios stay green.
  *Verification:* the overview diff only shows the changed description; `Meta` green.
- [x] **T5. Whole suite.** *Verification:* `dotnet build BookTranslator.slnx` and `dotnet test BookTranslator.slnx`
  green; no other test needed a change.
- [x] **T6. Backlog.** Remove "PDF title is taken from the metadata even when it is a sentence" from
  `.doc/plans-issues.md`; add the entry "The source title cannot be edited anywhere" (parked in `facts.md`).
  *Verification:* the old entry is gone, the new one is there.

Manual check: none (spec §5). Offered at the end: import the Dream Yoga PDF and read the title on the project card.

## Follow-up from review.md (Phase 5 skipped by the user)

- [x] **T7. F3: combining-characters row.** PDF row: 14 x "Cafe" + U+0301 joined by spaces (83 chars, 69 text elements,
  no separator) is kept. *Verification:* `Name~TheTitleOfA` green (42); the row would go red if `Resolve` counted `string.Length`.
