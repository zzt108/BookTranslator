# Spec — Chinese as a source language

Request and measurements: `001 Chinese source language.md`. Direction accepted by the user on 2026-12-11: one Chinese
character is one word, and the new counting applies only when the language of the text is `Chinese`.

## 1. Context & Goal

The user wants to translate Taoist texts from Chinese, mostly Classical Chinese, into Hungarian. The model manages
short passages well enough, but the app cannot size Chinese text: words are counted at white space, which Chinese does
not use, and the token limit of a request is too low for it.

Goal:

- `Chinese` is offered in every language selector.
- A text in Chinese is sized by its characters and cut at Chinese sentence ends.
- A request with Chinese characters gets a token limit that its translation fits.
- Text in every other language is chunked and batched exactly as today, so no started run changes.

Which rules size a text is decided by its **language** (the project's `From`, or the language of a supporting source),
never by looking for Chinese characters: the German Zhuangzi project holds 1,024 of them and has 184 stored chunks,
whose boundaries must not move. Only the token limit looks at the characters; nothing stored depends on it.

Out of scope: paragraph detection in Chinese PDF files; scanned PDF files; Japanese and Korean; tuning Chinese as a
target language; the spurious dialogue dash in Hungarian output (see §4).

## 2. Affected Files

Core:

- `src/BookTranslator.Core/Books/TextRules.cs` — **new**: word count, sentence ends and sentence glue per language;
  ideograph count.
- `src/BookTranslator.Core/Books/Chunker.cs` — **modify**: `Split` takes `TextRules`; `CountWords` moves to `TextRules`.
- `src/BookTranslator.Core/Books/LanguageCodes.cs` — **modify**: `Chinese` = `zh`.
- `src/BookTranslator.Core/Translation/ChunkedBook.cs` — **modify**: `BookSource.Load` chunks and counts with the rules of
  `project.From`.
- `src/BookTranslator.Core/Translation/OutputLimit.cs` — **modify**: an ideograph counts as four characters.
- `src/BookTranslator.Core/StringTables/TokenCheck.cs` — **modify**: `CountWords` takes `TextRules`.
- `src/BookTranslator.Core/StringTables/StringBatcher.cs` — **modify**: `Plan` takes `TextRules`.
- `src/BookTranslator.Core/StringTables/StringTableSource.cs` — **modify**: `Load` passes the rules of `project.From` to the
  batch plan, the word count and the stored check; a request checks its answers with the rules of `job.From`.
- `src/BookTranslator.Core/StringTables/SuspectLines.cs` — **modify**: `Check` takes the rules of the source; `。！？` end a
  sentence and `」』）》` close one.

App:

- `src/BookTranslator.App/Services/ProjectService.cs` — **modify**: the word count of the source analysis uses the rules
  of `project.From`.

Tests:

- `tests/BookTranslator.Specs/Features/Chunking.feature`, `Translation.feature`, `StringTable.feature`,
  `Languages.feature`, `Output.feature` — **modify** (§5).
- `tests/BookTranslator.Specs/Steps/ChunkingSteps.cs`, `StringTableSteps.cs` — **modify**: the changed signatures, and
  steps for paragraphs given as text in a named language.
- `.doc/rules-overview.md` — regenerated.

Docs:

- `README.md` — Chinese in the language list; one sentence: a Chinese character counts as one word.
- `.doc/plans-issues.md` — "Chinese as a language" moves to Done; new entries: Chinese PDF paragraphs, the spurious
  dialogue dash.

## 3. Architecture & Data Flow

### 3.1 `TextRules`

```csharp
public sealed class TextRules
{
    public static TextRules Spaced { get; }              // every language but Chinese: today's behaviour
    public static TextRules Chinese { get; }
    public static TextRules For(string language);         // compared like TranslationProject.SameLanguage

    public int CountWords(string text);
    public IReadOnlyList<string> Sentences(string paragraph);
    public string SentenceGlue { get; }                   // " " spaced, "" Chinese

    public static int CountIdeographs(string text);
}
```

One class owns everything that depends on how a language writes words and sentences. A further language of this kind
(Japanese) then changes one file, and `Chunker`, `StringBatcher` and `SuspectLines` stay unaware of languages.

- **Ideograph:** a code point in U+3400–U+4DBF, U+4E00–U+9FFF, U+F900–U+FAFF, U+20000–U+3FFFF, or `〇` (U+3007).
  Counted by code point (`Rune`), so a surrogate pair is one.
- **Chinese word count:** every ideograph is one word. A run of other characters, ended by white space, an ideograph or
  punctuation in U+3000–U+303F or U+FF00–U+FF65, is one word when it holds a letter or a digit.
- **Chinese sentences:** a sentence ends after `。！？…` with no white space needed, and after `.!?` followed by white
  space. Following end marks and closers (`」』”’）》`) belong to the sentence. A segment keeps its white space, so Latin
  text inside a Chinese paragraph does not lose spaces.
- **Spaced:** `\S+` words and the split after `[.!?…]` plus white space, unchanged.

### 3.2 Callers

- `Chunker.Split(IReadOnlyList<string> paragraphs, int maxWords, TextRules rules)`.
- `StringBatcher.Plan(units, tokenRules, maxWords, TextRules rules)`.
- `TokenCheck.CountWords(tokenRules, text, TextRules rules)`.
- `SuspectLines.Check(tokenRules, sources, translations, TextRules sourceRules)`; the translations of the `repeated`
  check stay `Spaced`.

The parameter is required everywhere, so the compiler finds every caller.

A supporting source in Chinese needs nothing more: step 2 already sends `From` = its language.

### 3.3 Token limit

`OutputLimit.For(text, settings)` = `max(256, (text.Length + 3 × CountIdeographs(text)) × 3 / 2)`, null with thinking on.
An ideograph then allows 6 tokens; measured need: about 2. The signature stays, so every caller (book chunk, string
batch, title, engine test) gets it. A text without ideographs gets exactly today's limit.

## 4. Edge Cases & Risks

- **Started runs:** `From` is part of `RunFingerprint`, so changing it after a run started is already reported as drift.
  No project can have `From` = `Chinese` today, because the selectors do not offer it.
- **Mixed text:** Latin words and digits inside Chinese count as words (3.1). Chinese quotations inside another language
  are sized as today.
- **Unpunctuated Classical editions:** a long paragraph without `。！？…` cannot be split; it stays whole and its chunk is
  marked oversized (today's rule). Very large ones may not fit the context; the job then fails with the cut-off message.
- **Punctuation only** (`——……`): no word.
- **Simplified and traditional characters:** both are in the ranges; one language `Chinese` covers both.
- **Spaces inside Chinese EPUB text:** a line break in the XHTML becomes a space, as for every language. The model gets it
  as it is; no change.
- **Chinese PDF:** paragraph ends are found only at empty lines, so paragraphs can merge into page-sized blocks. They are
  still cut at sentence ends. Out of scope.
- **Token limit in a non-Chinese project** with some Chinese characters: higher than today. It only matters in a
  repetition loop, which still ends.
- **Chinese as target language:** selectable like every language; words of such a translation are counted at white space.
- **Dialogue dash:** two of three probe answers started with `–` although nothing was speech. An added prompt rule did not
  change that (4 passages, one run each), so the prompt stays as it is.
- **Quality of Classical Chinese:** judged only on three short passages. A glossary for Taoist terms will likely matter.
- **Dependency:** builds on `feature/supporting-sources` (PR #21, not merged).

## 5. Verification Strategy — Rules & Examples

| Rule ID | New / Changed | Examples (input → expected) | Open questions | Feature file |
|---|---|---|---|---|
| `Chunking.WordCount` | New | Table "Word count" | — | `Chunking.feature` |
| `Chunking.LongParagraph` | Changed wording | Table "Long paragraph" | — | `Chunking.feature` |
| `StringTable.BatchLimit` | Same wording, new example | Chinese table, chunk size 10, texts `上善若水。`, `水善利万物。`, `道可道。` → batches of 2 and 1 | — | `StringTable.feature` |
| `StringTable.SuspectLines` | Changed wording | Table "Suspect" | — | `StringTable.feature` |
| `Translation.OutputLimit` | Changed wording | Table "Limit" | — | `Translation.feature` |
| `Languages.SelectorOrder` | Same wording, changed rows | `Chinese` stands before `Czech` in the three rows | — | `Languages.feature` |
| `Output.LanguageCode` | Same wording, new row | `Chinese` → `zh` | — | `Output.feature` |

Rule wording (proposed; the user owns it):

- `Chunking.WordCount` — "In Chinese text every Chinese character is one word, a run of other characters with a letter
  or a digit is one word, and punctuation is none. In every other language words are separated by white space."
- `Chunking.LongParagraph` — "A paragraph longer than the limit is split after sentence ends, in Chinese also after
  `。！？…` without a space; a single sentence longer than the limit stays whole and its chunk is marked oversized."
- `StringTable.SuspectLines` — the present text, with "ends like a sentence (`.!?…。！？`)".
- `Translation.OutputLimit` — "A request allows the model at most one and a half times as many tokens as the text to
  translate has characters, a Chinese character counting as four, but at least 256; with thinking on it sends no limit."

**Word count**

| Language | Text | Words |
|---|---|---|
| `Chinese` | `道可道，非常道。` | 6 |
| `German` | `道可道，非常道。` | 1 |
| `" chinese "` | `道可道` | 3 |
| `Chinese` | `他读 Tao Te Ching 三遍。` | 7 |
| `Chinese` | `——……` | 0 |
| `Chinese` | `𠀀𠀁` (supplementary plane) | 2 |
| `German` | `Der Weg.` | 2 |

**Long paragraph** (language `Chinese`)

| Paragraph | Limit | Chunks |
|---|---|---|
| `上善若水。水善利万物。` | 5 | `上善若水。` \| `水善利万物。` |
| `曰：「道可道。」又曰：「名可名。」` | 5 | `曰：「道可道。」` \| `又曰：「名可名。」` |
| `天地玄黄宇宙洪荒` | 5 | the paragraph, oversized |

The existing scenarios of both chunking rules stay unchanged.

**Suspect** (Chinese source, translation equal to the source)

| Text | Suspect |
|---|---|
| `这是一个很长的句子。` | `unchanged` |
| `上善。` (two words) | no |
| `道可道非常道` (no sentence end) | no |

**Limit**

| Text | Limit |
|---|---|
| 42 Chinese characters | 256 |
| 43 Chinese characters | 258 |
| 100 Chinese characters | 600 |
| 100 Latin and 100 Chinese characters | 750 |

The existing rows (6, 171, 175, 2000 characters) stay unchanged.

Manual check (the user): create a project from a Chinese EPUB, look at the word and chunk counts on the Source tab, run a
trial, then a full run; no chunk is cut off.

Open questions:

- **O1 — Source format.** Not answered yet: are the Chinese texts EPUB or PDF? The spec assumes EPUB. If PDF matters,
  paragraph detection becomes part of this feature (recommended only then).
- **O2 — Example Mapping.** Recommended: yes; the tables above are the draft. The rule wording needs the user's approval.

## 6. Diagrams

How a text is sized:

```plantuml
@startuml
start
if (language of the text is Chinese?) then (yes)
  :TextRules.Chinese
  1 ideograph = 1 word
  sentence end also after 。！？…;
else (no)
  :TextRules.Spaced
  as today;
endif
:Chunker (book) or StringBatcher (string table);
:OutputLimit
an ideograph counts as 4 characters;
:Model;
stop
@enduml
```

Who uses the rules:

```plantuml
@startuml
package "Core" {
  [TextRules] as Rules
  [BookSource] as Book
  [Chunker] as Chunker
  [StringTableSource] as Table
  [StringBatcher] as Batcher
  [SuspectLines] as Suspect
  [OutputLimit] as Limit
}
package "App" {
  [ProjectService] as Projects
}
Book --> Rules : For(project.From)
Book --> Chunker : rules
Table --> Rules : For(project.From / job.From)
Table --> Batcher : rules
Table --> Suspect : rules
Projects --> Rules : source analysis
Limit --> Rules : CountIdeographs
@enduml
```
