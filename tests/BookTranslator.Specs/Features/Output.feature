Feature: Output

  Rule: Output.Epub
    The result is a valid EPUB 3: mimetype first and uncompressed, text escaped, one spine item and one table of contents entry per chapter.

    Scenario: The mimetype entry comes first and is stored
      Given a chapter with the paragraph "a"
      When the EPUB is written
      Then the first zip entry is "mimetype" stored uncompressed

    Scenario: Paragraph text is escaped
      Given a chapter with the paragraph "A < B & C"
      When the EPUB is written
      Then chapter 1 contains "<p>A &lt; B &amp; C</p>"

    Scenario: Every chapter is in the spine and the table of contents
      Given a chapter with the paragraph "a"
      And a chapter with the paragraph "b"
      And a chapter with the paragraph "c"
      When the EPUB is written
      Then the spine has 3 items and the table of contents has 3 entries

  Rule: Output.LanguageCode
    The EPUB carries the ISO 639-1 code of the target language, or "und" for a language the app does not know.

    Scenario Outline: A language name maps to a code
      When the language code of <language> is looked up
      Then the language code is <code>

      Examples:
        | language    | code  |
        | "Hungarian" | "hu"  |
        | "German"    | "de"  |
        | "Klingon"   | "und" |

    Scenario: Every offered language has a code
      Then every offered language has a language code
