# 001 — Translate an XML string table

Request (user, 2026-12-09, in Hungarian; translated):

> I want to translate an XML file. It's a sample of the freely available official language file. The translation
> must have the same structure and only literals should be translated.

Then: "Let's start Phase 1 for the XML translation feature."

## The sample

RDR2 official language files (community-distributed, `C:\=Download\Compressed\RDR2 Official Language - …`):

```xml
<?xml version='1.0' encoding='utf-8'?>
<StringTable>
  <String id="0x0001B945">~z~~sl:0.0:3.5~Denn Männer sind Mistkerle voller Vorurteile ...~sl:0.2~Sie brauchen uns Frauen, …</String>
  <String id="0x00056E38">~1~ verstauen</String>
  …
</StringTable>
```

A 26-string sample (`GermanMini Translation.xml`) was translated by hand in chat into Hungarian
(`HungarianMini Translation.xml`); ids and `~…~` tokens were checked to match.

## Measured on the full files (2026-12-09)

| | German | English |
|---|---|---|
| Size | 21.8 MB | 19.9 MB |
| `<String>` elements | 256,890 | 256,890 |
| Words | 1,841,136 | 1,802,172 |
| Longest string | 275 words | 244 words |

- Same id set in both (1 id differs on each side), in a different order.
- No child elements inside `<String>`, no attribute other than `id`, no empty string, no line break in a string.
- English: 191,781 distinct texts of 256,890; 3,817 strings hold no letter (tokens, numbers, punctuation only).
- 181,567 strings start with `~z~` (subtitles / dialogue); 75,323 do not (UI, help, items, names).
- Tokens `~…~`: `~z~`, `~sl:a:b~` / `~sl:a~` / `~sl:~` (subtitle timing), `~1~`, `~2~` … (placeholders),
  `~s~ ~o~ ~t~ ~m~ ~e~ ~a~ …` (colour / format), `~COLOR_…~`, `~HC_~`, `~lr:n~`, `~1p~`, `~1b~`, `~~`.
  Their counts differ a little between German and English (for example `~s~` 6,816 vs 6,326): a translation may
  legitimately add or drop a format token.
- Literal `<br>` (escaped in the file) occurs 20 times.

## Facts found in Phase 1 (2026-12-09)

- Byte layout of the English file: declaration `<?xml version='1.0' encoding='utf-8'?>` (apostrophes), no BOM, LF
  line ends, two-space indent, `id` in double quotes, a final newline; entities in text: 803 `&amp;`, 28 `&lt;`,
  28 `&gt;`; no raw `>` in text.
- `README.txt` next to it: the file goes next to `RDR2.exe`, named `* Translation.xml`, one at a time; ids missing
  from the file fall back to the game's own text.
- The hand-made Hungarian sample uses the formal address (*„Hagyjon békén!”*) where German has `Sie`; English has no
  such cue. It also shows sentence fragments (`~z~és hazudna.`) and a placeholder that cannot take a suffix
  (`~1~ elrakása`).

## Decisions (Phase 1, 2026-12-09)

- **D1** A new source kind behind `ITranslationSource` in the existing project and run (not a separate run, not a CLI).
- **D2** Numbered lines `[n] text` both ways; strict check (numbers, structural tokens); fallback string by string;
  a string that keeps failing keeps its source text with a warning; transport errors fail the run as today.
- **D3** Each distinct text once; no-letter texts copied; no previous-passage context.
- **D4** One source file, the user picks English or German per project; a reference language is a backlog idea.
- **D5** Own prompt for string tables; the game setting goes into the glossary.
- **D6** Batch ≤ `ChunkWords` words (default 300 for `.xml`) and ≤ 40 strings.
- **D7** Byte-faithful round trip; invalid structure refused at upload; output name = source name with the From
  language replaced by the To language.
- **D8** UI: `.xml` upload, Source tab without title / authors / PDF fields, Review with numbered lines checked on
  Save, Output tab lists `.xml`, untranslated strings keep the source text.
- **D9** Example Mapping: yes, area `StringTable`.
- **D10** (asked by the user: "other XMLs may look completely different later") A generic string pipeline plus a thin
  format adapter `IStringTableFormat` (root-element detection, read, write, token rules, prompt notes). One adapter
  now, `Rdr2StringTableFormat`; an unknown `.xml` is refused. A configurable XPath / regex mapping was rejected as
  premature. Rule naming: generic `StringTable.<Name>`, adapter `StringTable.<Format><Name>`.
- **Phase 1b** (2026-12-09) Spec review: 1 High, 6 Medium, 5 Low, 4 Nit; all accepted and applied (see
  `spec-review.md`, *Resolution*). The main addition: the batch plan's hash (`RunFingerprint.SourceLayout`) guards
  stored batches against a changed batching between app versions.
