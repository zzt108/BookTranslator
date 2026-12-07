Feature: Reading

  Rule: Reading.EpubParagraphs
    Block elements of an EPUB page become paragraphs; head, style and script are dropped, line breaks become spaces and entities are decoded.

    Scenario Outline: XHTML is split into paragraphs
      When the XHTML <html> is split into paragraphs
      Then the paragraphs are <paragraphs>

      Examples:
        | html                         | paragraphs    |
        | "<p>a</p><p>b</p>"           | "a", "b"      |
        | "<p>x<br/>y</p>"             | "x y"         |
        | "<p>Tom &amp; Jerry</p>"     | "Tom & Jerry" |
        | "<style>p{}</style><p>a</p>" | "a"           |
        | "<p> </p>"                   | (none)        |

  Rule: Reading.SpineOrder
    Chapters follow the reading order of the EPUB spine; a spine entry without a manifest item is skipped; a href may be URL-encoded and carry a fragment.

    Scenario: Chapters follow the spine, not the manifest
      Given an EPUB with the manifest items:
        | id   | href       | file       | text  |
        | "c1" | "c1.xhtml" | "c1.xhtml" | "one" |
        | "c2" | "c2.xhtml" | "c2.xhtml" | "two" |
      And the EPUB spine is "c2", "c1"
      When the EPUB is read
      Then the chapters are "two", "one"

    Scenario: A spine entry without a manifest item is skipped
      Given an EPUB with the manifest items:
        | id   | href       | file       | text  |
        | "c1" | "c1.xhtml" | "c1.xhtml" | "one" |
      And the EPUB spine is "missing", "c1"
      When the EPUB is read
      Then the chapters are "one"

    Scenario: An encoded href with a fragment finds its file
      Given an EPUB with the manifest items:
        | id   | href                   | file              | text  |
        | "c1" | "text/ch%201.xhtml#p3" | "text/ch 1.xhtml" | "one" |
      And the EPUB spine is "c1"
      When the EPUB is read
      Then the chapters are "one"

  Rule: Reading.PdfParagraphs
    PDF text is rebuilt into paragraphs: bare page numbers are dropped, hyphenated words are joined, and a clearly short line that ends a sentence ends the paragraph.

    Scenario: A bare page number is dropped
      Given a PDF page with the lines:
        | line         |
        | "42"         |
        | "Some text." |
      When the page is split into paragraphs
      Then the paragraphs are "Some text."

    Scenario: A hyphenated word is joined
      Given a PDF page with the lines:
        | line     |
        | "trans-" |
        | "lation" |
      When the page is split into paragraphs
      Then the paragraphs are "translation"

    Scenario: A short line that ends a sentence ends the paragraph
      Given a PDF page with the lines:
        | line                                                |
        | "This line is long and fills the whole page width"  |
        | "Short end."                                        |
        | "The next paragraph fills the page width once more" |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width Short end.", "The next paragraph fills the page width once more"

    Scenario: A full-width line that ends a sentence continues the paragraph
      Given a PDF page with the lines:
        | line                                                |
        | "This line is long and fills the whole page width." |
        | "The next sentence also fills the page width fully" |
      When the page is split into paragraphs
      Then the paragraphs are "This line is long and fills the whole page width. The next sentence also fills the page width fully"

  Rule: Reading.SourceTitle
    The book's title is the title in the source metadata (EPUB `dc:title`, PDF document title). An empty or placeholder title (Untitled with or without a number, Unknown, No title, Title, Document) gives the source file name instead, and a catalogue string joined by ` -- ` keeps only its first part; a placeholder left after the cut also gives the file name.

    Scenario Outline: The title of an EPUB source
      Given the source file is named <file>
      And a source EPUB titled <metadata> by the authors (none)
      When the source book is read
      Then the book title is <title>

      Examples:
        | metadata                                       | file        | title                 |
        | "The Hobbit"                                   | "book.epub" | "The Hobbit"          |
        | "Unknown"                                      | "book.epub" | "book"                |
        | ""                                             | "book.epub" | "book"                |
        | "Untitled Love Story"                          | "book.epub" | "Untitled Love Story" |
        | "Antwort auf Hiob -- Carl Gustav Jung -- 1967" | "book.epub" | "Antwort auf Hiob"    |
        | "Dune--Messiah"                                | "book.epub" | "Dune--Messiah"       |
        | "Untitled Document"                            | "book.epub" | "book"                |
        | "No title"                                     | "book.epub" | "book"                |
        | "Title"                                        | "book.epub" | "book"                |
        | "Document"                                     | "book.epub" | "book"                |
        | "The   Hobbit"                                 | "book.epub" | "The Hobbit"          |
        | "Unknown"                                      | "Hiob.epub" | "Hiob"                |

    Scenario Outline: The title of a PDF source
      Given the source file is named <file>
      And a source PDF titled <metadata> by the author (null)
      When the source book is read
      Then the book title is <title>

      Examples:
        | metadata                     | file                                                | title                 |
        | "Untitled"                   | "Grof.pdf"                                          | "Grof"                |
        | " untitled "                 | "Grof.pdf"                                          | "Grof"                |
        | "Untitled-1"                 | "Grof.pdf"                                          | "Grof"                |
        | "Untitled 23"                | "Grof.pdf"                                          | "Grof"                |
        | (null)                       | "Grof.pdf"                                          | "Grof"                |
        | "Untitled"                   | "Untitled.pdf"                                      | "Untitled"            |
        | "Untitled"                   | "The Holotropic Mind -- Stanislaw Grof -- 2011.pdf" | "The Holotropic Mind" |
        | "Untitled -- Stanislaw Grof" | "Grof.pdf"                                          | "Grof"                |
        | "Untitled -- Stanislaw Grof" | "The Holotropic Mind -- Stanislaw Grof.pdf"         | "The Holotropic Mind" |
        | (null)                       | " -- .pdf"                                          | " -- "                |
