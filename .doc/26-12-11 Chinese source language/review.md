# Review — Chinese as a source language

Phase 4, 2026-12-11. Reviewed: `git diff d44f538..HEAD` (the three commits of this feature on
`feature/chinese-source-language`; the branch is stacked on `feature/supporting-sources`, PR #21, whose commits are not
part of this review). Compared with `spec.md` and `todo.md`.

## 1. Summary & verdict

The implementation follows the spec closely. `TextRules` owns word counting, sentence splitting and the glue; every
caller takes it as a required parameter; the rules are chosen by the language of the text, never by its characters, so
`Spaced` reproduces the old behaviour exactly (same regexes, same glue). The token limit counts an ideograph as four
characters. `Chinese` is offered and mapped to `zh`.

- Build: green, 0 warnings.
- Tests: 717 passed, 0 failed (baseline 698; +19 = the new examples of §5).
- `.doc/rules-overview.md` regenerated, `Meta` scenarios green.

**Verdict: ready for the manual check (task 8).** No blocking finding. One medium finding (F1): the wiring that picks
the rules from `project.From` / `job.From` is not covered by any scenario, so task 8 is its only check today.

## 2. Spec compliance checklist

| Spec item | Status | Note |
|---|---|---|
| §3.1 `TextRules` (`Spaced`, `Chinese`, `For`, `CountWords`, `Sentences`, `SentenceGlue`, `CountIdeographs`) | ✅ | Ideograph ranges and `〇` as specified; counted by `Rune` |
| §3.1 Chinese word count (ideograph = word, run with letter/digit = word, punctuation none) | ✅ | |
| §3.1 Chinese sentences (`。！？…` without space, `.!?` with space, closers kept) | ✅ | White space kept in the segment, glue `""` |
| §3.1 `Spaced` unchanged | ✅ | Same `\S+` and `(?<=[.!?…])\s+` as before |
| §3.2 `Chunker.Split` takes `TextRules`; `Chunker.CountWords` removed | ✅ | |
| §3.2 `StringBatcher.Plan`, `TokenCheck.CountWords` take `TextRules` | ✅ | |
| §3.2 `SuspectLines.Check` takes source rules; `repeated` stays `Spaced` | ✅ | |
| §3.2 `BookSource.Load`, `StringTableSource.Load`, `ProjectService` use `project.From` | ✅ | Not covered by a scenario (F1) |
| §3.2 Request checks use `job.From` (supporting source in its own language) | ✅ | `AskBatchAsync`, `AskAloneAsync`; step 2 sets `From = source.Language` |
| §3.3 `OutputLimit` = `max(256, (len + 3 × ideographs) × 3 / 2)` | ✅ | Signature unchanged |
| `LanguageCodes`: `Chinese` = `zh` | ✅ | |
| §5 all rule examples | ✅ | 7 + 3 + 1 + 3 + 4 rows, plus selector order and code |
| §2 README, `plans-issues.md` | ✅ | |
| §2 Affected files complete | ⚠️ | `docs/user-guide.md` changed but not listed (F6) |
| Task 8 manual check | ⏳ | Open |

## 3. Findings

### F1 — Medium — The choice of rules by language is not tested end to end

`TextRules.For(project.From)` in `BookSource.Load`, `StringTableSource.Load` and `ProjectService.AnalyzeAsync`, and
`TextRules.For(job.From)` in `AskBatchAsync` / `AskAloneAsync`, are each one line that no scenario reaches with a
Chinese project. If any of them passed `TextRules.Spaced` (or `project.From` where `job.From` is meant), all 717 tests
would stay green and a Chinese source would again be one "word" per paragraph. The spec and `todo.md` accept this and
leave it to the manual check (task 8), which covers the book path but not the string-table path or a Chinese supporting
source.

Recommendation: one scenario in `StringTable.feature` that loads a string-table project with `From` = `"Chinese"` and
checks its batch sizes (rule `StringTable.BatchLimit`), and one in `Chunking.feature` or `Translation.feature` that
loads a book project with Chinese paragraphs and checks its chunk word counts. Both can use the existing project steps.

### F2 — Low — Manual check still open

Task 8 is unchecked. Until it runs, nothing confirms on a real Chinese EPUB that the Source tab counts and the chunk
sizes are sensible, or that no answer is cut off at the new limit. Keep PR #22 as a draft until then.

### F3 — Nit — Two rare Chinese full stops are not sentence ends

The half-width `｡` (U+FF61) and the full-width `．` (U+FF0E) end sentences in some editions but are not in
`ChineseSentenceEnd` or `SuspectLines.SentenceEnds`. A paragraph that uses them stays whole and its chunk is marked
oversized. Add them only if a real source shows them.

### F4 — Nit — `TextRules.For(job.From)` is computed inside the retry lambda

`StringTableSource.AskAloneAsync` (line 442) looks up the rules on every attempt; `AskBatchAsync` (line 415) looks
them up once per answer. Harmless (a string compare), but the two places read differently. Could be hoisted above
`Retry.ExecuteAsync`.

### F5 — Nit — User's guide says "in characters" without the exceptions

`docs/user-guide.md`: "the chunk size and the word count are in characters". A Latin word or a number counts as one
word and punctuation counts as none, so "roughly in characters" or "each Chinese character is one word" (as in the
README) is more exact.

### F6 — Info — Scope: the user's guide

Commit `f5bdcec` adds the languages, the Chinese specifics and the supporting sources to `docs/user-guide.md` and drops
the README limitation about authors that cannot be edited. Neither is in spec §2; the commit message states both
intentionally. Accepted as documentation, no action.

### F7 — Info — Stacked PR

The branch builds on `feature/supporting-sources` (PR #21, not merged). PR #22 should target that branch or be
retargeted to `main` after #21 merges, otherwise its diff shows both features.

## 4. Edge cases checked

| Case | Result |
|---|---|
| Non-Chinese project with Chinese characters (German Zhuangzi) | Chunks unchanged: rules by language; only the token limit rises |
| `" chinese "` as language | Trimmed, case-insensitive (example in `Chunking.WordCount`) |
| Supplementary-plane ideographs (`𠀀𠀁`) | Counted per `Rune`: 2 |
| Punctuation only (`——……`) | 0 words |
| Unpunctuated paragraph | Stays whole, oversized |
| Closing quotes after `。` (`「道可道。」`) | Stay with their sentence |
| `repeated` check with a Chinese target | Counts with `Spaced` (documented in spec §4) |
| Thinking on | No limit, unchanged |
| Null `From` | `TranslationProject.From` is non-nullable; `For` would throw like `SameLanguage` does — same contract |

## 5. Recommended follow-ups

1. F1: two wiring scenarios (string-table project and book project with `From` = `Chinese`). → Phase 2 tasks.
2. F2: run task 8 (the user).
3. F4, F5: small tidy-ups, can ride along with F1.
4. F3: only on evidence.

## 6. Diagrams (as built)

No deviation from the spec diagrams. The rules are chosen in four places, all by language:

```plantuml
@startuml
start
:language of the text
(project.From, or job.From for a supporting source);
if (TextRules.For(language)) then (Chinese)
  :TextRules.Chinese
  1 ideograph = 1 word
  sentence end also after 。！？…
  glue "";
else (other)
  :TextRules.Spaced
  as before;
endif
:Chunker.Split (book)
StringBatcher.Plan (string table)
SuspectLines.Check (answers);
:OutputLimit.For
len + 3 x ideographs, x 1.5, min 256;
:Model;
stop
@enduml
```

```plantuml
@startuml
package "Core" {
  [TextRules] as Rules
  [BookSource] as Book
  [Chunker] as Chunker
  [StringTableSource] as Table
  [StringBatcher] as Batcher
  [TokenCheck] as Tokens
  [SuspectLines] as Suspect
  [OutputLimit] as Limit
}
package "App" {
  [ProjectService] as Projects
}
Book --> Rules : For(project.From)
Book --> Chunker : rules
Table --> Rules : For(project.From) / For(job.From)
Table --> Batcher : rules
Batcher --> Tokens : rules
Table --> Suspect : rules of the source
Suspect --> Tokens : source rules; Spaced for repeated
Projects --> Rules : For(project.From)
Limit --> Rules : CountIdeographs
@enduml
```

Untested lines (F1) are the `For(...)` arrows from `BookSource`, `StringTableSource` and `ProjectService`.
