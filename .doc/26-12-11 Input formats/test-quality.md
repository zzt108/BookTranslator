# Test quality — Input formats, footnotes and table of contents

Phase 5, 2026-12-11. Branch `feature/input-formats`, after commit `defa8e3`. Scope: every scenario and step definition in the
diff against `main` (77 new scenarios / outlines in 7 feature files, 9 new or changed step files). Checklist:
`process.md` §5 of the `test-review` skill; only failing items are recorded.

## 1. Summary & verdict

**Verdict: the tests are sound; no `[BUG]` or `[HIGH]` finding.** Rules and scenarios are traceable, the new step
phrases are justified in the done notes of `todo.md`, and the suite is green (867 / 867, `-c Release`).

The main finding is **Q1 (Medium)**: four `Rule:` descriptions no longer say everything the scenarios now check,
because tasks 16–20 changed or added behaviour. Rule wording is yours, so the proposals are only `diff` fences below.
The rest are Low and need no action before merge.

## 2. Can the follow-up tests fail? (checklist 1)

The scenarios added by tasks 16–20 were checked by hand-mutating the production code, running the whole suite and
reverting (`git status` clean afterwards). Each mutation was shown by a non-empty `git diff` before the run.

| Mutation | Result |
|---|---|
| `OutputToc`: a label always takes the translated paragraph (R1 fix removed) | red: `ACountMismatchGivesTheSourceLabelWhenTheTargetIsLaterInTheChunk` |
| `FrontMatter`: every `---` block counts as YAML (R3 fix removed) | red: the new `Reading.MarkdownParagraphs` row |
| `StrictText`: no NUL check (R6 fix removed) | red: the `41 00 42 00` row |
| `DocxReader`: `basedOn` not followed (R2 fix removed) | red: both `…BasedOnAHeadingStyle…` scenarios |

The cycle guard itself (a `basedOn` loop) is covered only by "does not hang": without the guard the scenario would
overflow the stack, so it fails, but the first attempt at this mutation did not compile, so it was not run. The other
new scenarios of tasks 1–14 were read, not mutated.

## 3. Findings

### Q1 — Medium: rule descriptions and scenarios disagree (checklist 12)

Proposals only; the wording is yours.

**`Output.Toc`**: R1 added an exception the description does not state.

```diff
-A label equal to its target paragraph's source text (whitespace ignored) is that paragraph's translation;
+A label equal to its target paragraph's source text (whitespace ignored) is that paragraph's translation (when the
+chunk's translation has another paragraph count, only if the target opens the chunk, otherwise the source label);
```

**`Reading.HeadingChapters`**: inherited styles and a paragraph's own outline level are not mentioned.

```diff
-A DOCX heading is known by its style's built-in name or outline level, not by its style ID.
+A DOCX heading is known by its style's built-in name or outline level (own, or inherited from the style it is based
+on) or by an outline level on the paragraph itself, not by its style ID.
```

**`Reading.MarkdownParagraphs`**: "the front matter are left out" does not say what front matter is (R3).

```diff
-HTML tags and the front matter are left out;
+HTML tags and the front matter (a leading `---` block of YAML-like lines) are left out;
```

**`Projects.Storage`**: the NUL refusal (R6).

```diff
-A `.md` or `.txt` file that is not UTF-8 text (or UTF-16 with its byte order mark) is refused.
+A `.md` or `.txt` file that is not UTF-8 text (or UTF-16 with its byte order mark), or that holds a NUL character, is refused.
```

### Q2 — Low: small gaps in the examples (checklist 11)

- `Translation.FootnoteMarks`: the `[^n] 3 times` wording (a mark found three times or more, added in task 10) has no
  row, and neither has a chunk with a missing and an extra mark at once (the `"; "`-joined order is untested). Add two
  rows if you want them pinned.
- `Reading.PlainTextParagraphs`: the one CRLF row writes `\r` and `\\n` in the same cell; a lone `\r` (old Mac line
  ending) has no row although `StrictText` converts it.

### Q3 — Low: `Output.Footnotes` pins the HTML shape (checklist 7)

The `chapter {int} contains` steps compare literal markup (`<a epub:type="noteref" href="#fn1" id="ref1">`), so a
harmless change of attribute order or quoting turns them red. The XML parse step (`chapter {int} is XML with unique
ids`) and the nav step already check structure; the literal checks could parse the chapter and look at the elements
instead. Not worth a task on its own; fix it when the writer changes next.

### Q4 — Low: near-duplicates (checklist 8)

- `Output.Toc`: "A label equal to its paragraph takes its translation" and "Extra white space in a label does not count"
  differ only in the nav label's spacing; they could be one outline.
- `Reading.HeadingChapters` (DOCX): six scenarios share the same four-paragraph body and differ in the style
  definitions given. They are Givens, not cell values, so an outline would be heavier than the six scenarios. Accepted.

### Q5 — Low: hidden conventions in `ProjectSteps` (checklist 10)

`Docx(text)` puts the text into the XML unescaped (a `<` or `&` in an example would fail with an XML error instead of
passing silently, so it fails loudly: acceptable), and an empty text is replaced by a stand-in (`![cover](cover.png)`,
`"   "`) so that the file is not empty. Both are commented in the code; the second could also be a named step.

## 4. Vocabulary, silent-green risks, declarative steps

- **Vocabulary (10):** every new phrase has its reason in a done note of tasks 1–14 and 17. Tasks 16, 18, 19 and 20 added
  rows or scenarios with existing phrases only. Steps are thin adapters (write a fixture, call production, assert); the
  assertions in `ThenEpubToc` and `ThenTableOfContentsIs` build their expected strings from the table, not from
  production code (independent oracle, 2).
- **Silent-green cells (11):** text cells are quoted, `(null)` is used for null (`(null)` author), whitespace has its
  own scenarios (`Chapter  1`). Numbers go through `CultureInfo.InvariantCulture`; no step reads the machine culture,
  the clock or the real temp folder (each scenario has its own project folder from `RunContext`). `reqnroll.json` has
  `missingOrPendingStepsOutcome` = `Error`, so a step typo fails the run.
- **Declarative steps (12):** the scenarios read as behaviour. The DOCX and EPUB fixtures state raw WordprocessingML and
  XHTML in a cell; that is the only way to state runs, tracked changes and ids exactly (task 4 done note), and the
  `Then` side stays in reader terms (chapters, paragraphs, table of contents).
- **Overview:** `.doc/rules-overview.md` is generated, matches the feature files (the `Meta` scenarios are green in the
  867) and was regenerated in tasks 16–20. Every rule ID named in `spec.md` §5 has a `Rule:` block.

## 5. Recommended follow-ups

| # | Finding | Effort | Recommendation |
|---|---|---|---|
| 1 | Q1 rule wording (four descriptions) | small, yours | apply the diffs, or tell me which |
| 2 | Q2 two `FootnoteMarks` rows, one lone-`\r` row | tiny | do, or park |
| 3 | Q3 literal markup in `Output.Footnotes` | small | park in `plans-issues.md` |
| 4 | Q4, Q5 | none | accept as they are |

Accepted follow-ups go back to Phase 2 as new tasks in `todo.md`.
