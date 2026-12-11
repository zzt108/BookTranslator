# 001 — User languages and supporting sources

Request (user, 2026-12-11):

> new idea:
>
> * the user has native language and other languages with proficiency. these are their most frequently used languages.
> * a project can have a primary source and many supporting source. like primary is DE but it has EN source too
> * if something cannot be translated from the primary source then it is replaced from the secondary source if the
>   user is proficient enough in that language.
> * do phase 1

## Facts found in Phase 1 (2026-12-11)

- `TranslationProject` (`project.json`) holds exactly one `SourceFile` and one `From` / `To` pair. The app settings
  (`AppSettings`, `settings.json`) hold nothing about the user's languages.
- The language selectors offer the 13 names of `LanguageCodes` (English names, ISO 639-1 codes).
- String tables: every text has an id (`StringUnit.Id`). The RDR2 German and English files have the same id set
  (1 id differs on each side), in a different order (`.doc/26-12-09 XML translation/001 XML string table.md`).
- String tables: a string that fails every attempt keeps its **primary source text** in the output, with the chunk
  warning `line n: source text kept (<reason>)` (`LineWarnings.SourceKept`, rule `StringTable.Fallback`).
- The XML translation feature parked exactly this idea: D4 "One source file, the user picks English or German per
  project; a reference language is a backlog idea."
- In the RDR2 trial the German source gave a much better Hungarian text than the English one (backlog, "Waiting for a
  manual check", XML translation).
- Books: chunks are cut by word count and have no stable id per paragraph; a German and an English edition of the
  same book do not line up paragraph by paragraph. There is no per-line "source text kept" fallback for a book.
- Measured on the full RDR2 files (German primary, English supporting), 2026-12-11:
  - 187,133 distinct German texts; 22,780 of them are used by more than one id.
  - **8,588 distinct German texts (45,720 strings) have more than one distinct English text** across their ids, for
    example `~z~Guten Morgen.` → `~z~Good morning.`, `~z~Good morning there.`, `~z~Good morning to you.`. A batch holds
    each distinct German text once, so "the English text of this line" is not always one text.
  - 216 of 256,889 common ids differ in their structural tokens between German and English, 190 of them in the
    subtitle timing `~sl:…~` (for example `~sl:0.0:1.7~` vs `~sl:0.0:1.4~`).
  - 1 id is only in the German file, 1 only in the English file.
- The German RDR2 run (`german-translation`, 1,725 of 5,589 batches done) has 42 `source text kept` lines: 28
  `structural tokens differ`, 14 `unchanged`. Extrapolated, roughly 100–150 lines for the whole table: the fallback is
  a last resort for a small number of strings.
- A failed line is decided in `StringTableSource.BatchTranslator` (`AskAloneAsync`, during the run and during
  `RepairAsync`): the chunk stores the trimmed primary text and the warning. The output (`WriteOutput`) maps each
  unit's primary text to its stored line; it does not know ids per line.
- Related backlog idea: "Favorite languages" (2026-12-09): favorites at the top of every language selector.

## Decisions (Phase 1)

- **D1** Scope: string tables only. Their ids find the same text in the supporting file for free; books have no id
  per paragraph and no per-line "source text kept" today. Supporting sources for books are a backlog idea.
- **D2** The fallback chain for one string, in this order: (1) translate from the primary source (today);
  (2) if that fails, translate the supporting source's text of the same id into the target language; (3) if that
  fails too and the user reads the supporting language well enough, keep the supporting text untranslated; (4) else
  keep the primary text (today's behaviour). Trigger: only a line that would get `source text kept` today; suspect
  lines (for example `unchanged`) do not trigger it.
- **D3** The user's languages are app-level (`settings.json`), not per project: a native language and other languages
  with a CEFR level (A1–C2). "Proficient enough" = B2 or higher, a fixed threshold for now. The level selector shows
  a short description of every level (user, 2026-12-11), as in the Phase 1 explanation; in English only (Q4).
- **D4** One primary text, several supporting texts (its ids differ in the supporting file): the supporting text of
  the **first id** of that primary text, in the primary file's order, is used for all its ids. One request, one stored
  line, the chunk format, the Review tab and line editing stay as they are. Rejected: a fallback per id (a new
  id-keyed store next to the chunks) and "only when all supporting texts agree".
- **D5** Steps 2–4 are decided **during the run** (and during Repair), and the chunk stores the result: the
  translation via the supporting language, the supporting text, or the primary text, each with its warning. The
  Review tab shows exactly what goes into the output. A later change of the user's levels does not touch finished
  chunks (Repair or Translate again does). Rejected: choosing between supporting and primary text when the output is
  written.
- **D6** Several supporting sources: step 2 tries them in the order the project lists them (the user orders them by
  quality); step 3 takes the supporting language the user reads best (B2 or higher), on equal levels the project
  order decides.
- **D7** Data model and upload: `project.json` gets an ordered `SupportingSources` list (file and language); the
  order is the D6 order. The files live under the project's `source/` folder. The Source tab gets an "Add supporting
  source" part (file and language), and a list with up / down and remove. On upload:
  - the format must be the primary's (`StringTableFormats.Detect`), else the file is refused;
  - **several sources may share a language**, the primary's language included (user, 2026-12-11: "mostly for books");
  - **a file whose content is the same as the primary's or another supporting source's (SHA-256) is refused**; the
    file name does not count (user, 2026-12-11). Two files with the same name but other content are both kept, so the
    stored name must be unique (detail in the spec);
  - ids only in the supporting file are ignored; ids only in the primary file have no fallback (step 4).
  A supporting source in the target language ("take over an existing translation") is out of scope: a backlog idea.
- **D8** Supporting sources are **not** part of `RunFingerprint`: they change only lines that were given up on, never a
  good translation, so adding, removing or reordering one does not stop a run. The user's languages are app-level and
  not in it either. **Repair** (Review tab) also runs steps 2–4 on the `source text kept` lines of finished chunks when
  the project has a supporting source (42 such lines in the German RDR2 run today).
- **D9** Line warnings, in the format of today: `translated via <source> (<why the primary failed>)`,
  `<language> text kept (<why>)`, and `source text kept (<why>)` as today. All three are warnings, so the line is
  listed on the Review tab. Since several sources may share a language (D7), `<source>` must name the source, not
  only its language (wording in the spec).
- **D10** The profile is edited on the Setup page, in a new "Your languages" part before "App": a native language
  selector; a list of other languages, each with a language selector, a level selector (every level with its short
  description, D3) and remove; an "Add language" button.
- **D11** The backlog idea "Favorite languages" is merged in: the profile's languages (native first, then the others
  by level) head every language selector, the rest follow alphabetically. Selectors: Source tab From and To, the
  Setup test language, the supporting source language, the profile's own language selectors.
- **D12** Example Mapping: yes. Areas `Languages.*` (profile, threshold, selector order) and
  `StringTable.Supporting*` (fallback chain, upload, id pairing, token edge case, Repair).
- **Spec questions** (2026-12-11, `spec.md` §5): **Q1** the primary language does not compete in step 3: a
  readable supporting text is kept even when the user reads the primary language better (user: "if I add another
  source, I am not satisfied with the primary, otherwise why would I translate it again?"; the proposal to skip step
  3 was rejected). **Q2** the glossary is sent unchanged in step 2. **Q3** warning wording as proposed. **Q4** level
  descriptions in English only, no Hungarian exam names. Rule wording approved as proposed.
- Edge case agreed with D4: a fallback text must keep the **primary** text's structural tokens (today's check). A
  supporting text whose structural tokens differ from the primary's is skipped for that string (at most 216 ids in
  RDR2).

## Decisions (Phase 1b, spec review, 2026-12-11)

`spec-review.md` findings F1–F12 accepted. Choices made by the user:

- **F3 → A**: with a supporting source, a `given up` line is open until it is accepted; every Repair asks it again,
  also when nothing changed since. No per-line state of "what was tried".
- **F5 → (b)**: an unreadable or invalid `languages` entry in `settings.json` reads as an empty profile; the other
  settings are kept (no whole-file reset).
