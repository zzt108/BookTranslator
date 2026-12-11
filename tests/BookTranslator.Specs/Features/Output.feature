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
        | "Chinese"   | "zh"  |
        | "Klingon"   | "und" |

    Scenario: Every offered language has a code
      Then every offered language has a language code

  Rule: Output.FileName
    The output files are named <language code> - <translated title> (<original title>); the part in brackets is left out when there is no translated title or it equals the original, characters a file name cannot hold are removed, and a name longer than 150 characters loses the bracketed part first.

    Scenario Outline: The output name is built from the language and the titles
      When the output name is built for the language <code> with the translated title <translated> and the original title <original>
      Then the output name is <name>

      Examples:
        | code  | translated                | original      | name                              |
        | "hu"  | "A hobbit"                | "The Hobbit"  | "hu - A hobbit (The Hobbit)"      |
        | "hu"  | (null)                    | "The Hobbit"  | "hu - The Hobbit"                 |
        | "hu"  | "  dune "                 | "Dune"        | "hu - dune"                       |
        | "und" | "A hobbit"                | "The Hobbit"  | "und - A hobbit (The Hobbit)"     |
        | "hu"  | "Miért? A kérdés: igen."  | "Why"         | "hu - Miért A kérdés igen (Why)"  |
        | "hu"  | "   "                     | "The Hobbit"  | "hu - The Hobbit"                 |
        | "hu"  | "A   hobbit"              | "The Hobbit"  | "hu - A hobbit (The Hobbit)"      |

    Scenario: A long title loses the original in brackets first
      Given a translated title of 140 characters in one word
      When the output name is built for the language "hu" with that translated title and the original title "The Hobbit"
      Then the output name consists of "hu - " and the translated title

    Scenario: A title that is still too long is cut at a whole word
      Given a translated title of 40 words
      When the output name is built for the language "hu" with that translated title and the original title "The Hobbit"
      Then the output name is "hu - alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha"

    Scenario: An original title that is empty after cleaning gives the source file name
      Given a source EPUB titled "???" by the authors (none)
      And the project has the translated title "A hobbit"
      And chunk 1 was translated as "Egy hobbit."
      When the output is rebuilt
      Then the output EPUB is named "hu - A hobbit (book)"

  Rule: Output.PathLength
    The full path of every file the output is written to, its temporary file included, stays within 240 characters: in a long output folder the name is shortened the same way as a name over 150 characters, but not below 30 characters; when even that does not fit, the files are still written and a warning says the folder is too long.

    Scenario Outline: The name limit follows the length of the output folder
      When the name limit for an output folder of <folder> characters is looked up
      Then the name limit is <limit>

      Examples:
        | folder | limit |
        | 50     | 150   |
        | 114    | 118   |
        | 210    | 30    |

    Scenario: A long title is cut to the room the folder leaves
      Given an output folder of 114 characters
      And a translated title of 40 words
      When the output name is built in that folder for the language "hu" with that translated title and the original title "The Hobbit"
      Then the output name is "hu - alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha"

    Scenario: A short title is not cut in a long folder
      Given an output folder of 114 characters
      When the output name is built in that folder for the language "hu" with the translated title "A hobbit" and the original title "The Hobbit"
      Then the output name is "hu - A hobbit (The Hobbit)"

    Scenario: A rebuild in a long output folder stays within the path limit
      Given the project's output folder is 114 characters long
      And a source EPUB titled "The Hobbit" by the authors (none)
      And a translated title of 40 words
      And the project has that translated title
      And chunk 1 was translated as "Egy hobbit."
      When the output is rebuilt
      Then the full path of the temporary Markdown file is 240 characters
      And no path warning is reported

    Scenario: A rebuild with the shorter name removes the old long files
      Given the project's output folder is 114 characters long
      And a source EPUB titled "The Hobbit" by the authors (none)
      And a translated title of 40 words
      And the project has that translated title
      And chunk 1 was translated as "Egy hobbit."
      And the output folder holds an old EPUB and Markdown whose names have 150 characters
      When the output is rebuilt
      Then the output EPUB is named "hu - alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha alpha"
      And the output folder holds only the EPUB and Markdown just written
      And no old file is reported as not deleted

    Scenario: A folder too long for any name still gets the files and a warning
      Given the project's output folder is 210 characters long
      And a source EPUB titled "The Hobbit" by the authors (none)
      And a translated title of 40 words
      And the project has that translated title
      And chunk 1 was translated as "Egy hobbit."
      When the output is rebuilt
      Then the output EPUB and Markdown exist
      And the output EPUB is named "hu - alpha alpha alpha alpha"
      And a path warning of 246 characters is reported

  Rule: Output.Metadata
    The EPUB's title, and the Markdown heading, is the translated title, or the original title when there is none.

    Scenario: The translated title is in the output
      Given a source EPUB titled "The Hobbit" by the authors "J. R. R. Tolkien"
      And the project has the translated title "A hobbit"
      And chunk 1 was translated as "Egy hobbit."
      When the output is rebuilt
      Then the EPUB title is "A hobbit"
      And the EPUB navigation title is "A hobbit"
      And the Markdown heading is "A hobbit"

    Scenario: Without a translated title the original title is used
      Given a source EPUB titled "The Hobbit" by the authors "J. R. R. Tolkien"
      And the project has no translated title
      And chunk 1 was translated as "Egy hobbit."
      When the output is rebuilt
      Then the EPUB title is "The Hobbit"
      And the Markdown heading is "The Hobbit"

    Scenario Outline: A source EPUB with a blank title falls back to the file name
      Given a source EPUB titled <title> by the authors (none)
      And the project has no translated title
      And chunk 1 was translated as "Egy könyv."
      When the output is rebuilt
      Then the EPUB title is "book"
      And the Markdown heading is "book"
      And the output EPUB is named "hu - book"

      Examples:
        | title |
        | ""    |
        | "   " |

    Scenario: Characters that XML and file names treat specially are kept in the metadata
      Given a source EPUB titled "The Hobbit" by the authors "Smith & Jones"
      And the project has the translated title "Kard & toll: miért?"
      And chunk 1 was translated as "Egy hobbit."
      When the output is rebuilt
      Then the EPUB title is "Kard & toll: miért?"
      And the EPUB authors are "Smith & Jones"
      And the output EPUB is named "hu - Kard & toll miért (The Hobbit)"

  Rule: Output.Authors
    The EPUB lists the project's authors when it has any; otherwise the source book's authors, without placeholders such as "Unknown Author" or "Unknown".

    Scenario: Every author of an EPUB source is listed, in order
      Given a source EPUB titled "Good Omens" by the authors "Terry Pratchett", "Neil Gaiman"
      And chunk 1 was translated as "Jó omenek."
      When the output is rebuilt
      Then the EPUB authors are "Terry Pratchett", "Neil Gaiman"

    Scenario: An EPUB source without an author gives an EPUB without one
      Given a source EPUB titled "Anonymous" by the authors (none)
      And chunk 1 was translated as "Névtelen."
      When the output is rebuilt
      Then the EPUB authors are (none)

    Scenario: The author of a PDF source is listed as one author
      Given a source PDF titled "A Wizard of Earthsea" by the author "Le Guin, Ursula K."
      And chunk 1 was translated as "Egy földtengeri varázsló."
      When the output is rebuilt
      Then the EPUB authors are "Le Guin, Ursula K."

    Scenario: Authors are trimmed and blank ones are skipped
      Given a source EPUB titled "Good Omens" by the authors "  Neil Gaiman  ", ""
      And chunk 1 was translated as "Jó omenek."
      When the output is rebuilt
      Then the EPUB authors are "Neil Gaiman"

    Scenario Outline: The project's authors replace the source's
      Given a source EPUB titled "Answer to Job" by the authors <source>
      And the project has the authors <project>
      And chunk 1 was translated as "Válasz Jóbnak."
      When the output is rebuilt
      Then the EPUB authors are <listed>

      Examples:
        | source           | project            | listed             |
        | "C. G. Jung"     | "Carl Gustav Jung" | "Carl Gustav Jung" |
        | "Unknown Author" | "Carl Gustav Jung" | "Carl Gustav Jung" |

    Scenario Outline: Placeholder authors of the source are left out
      Given a source EPUB titled "Answer to Job" by the authors <source>
      And chunk 1 was translated as "Válasz Jóbnak."
      When the output is rebuilt
      Then the EPUB authors are <listed>

      Examples:
        | source                         | listed       |
        | "Unknown Author"               | (none)       |
        | "unknown"                      | (none)       |
        | "Ismeretlen"                   | (none)       |
        | "Unknown Author", "C. G. Jung" | "C. G. Jung" |
        | "Anonymous"                    | "Anonymous"  |
        | "Unknown Writers Guild"        | "Unknown Writers Guild" |

  Rule: Output.Cleanup
    After the output is written, only the EPUB and Markdown just written remain in the output folder; a file that cannot be deleted is left for the next rebuild, and other kinds of files are not touched.

    Scenario: The files of the old names are removed
      Given a source EPUB titled "The Hobbit" by the authors (none)
      And the project has the translated title "A hobbit"
      And chunk 1 was translated as "Egy hobbit."
      And the output folder holds the files "The Hobbit.hu.epub", "The Hobbit.hu.md"
      When the output is rebuilt
      Then the output folder holds exactly the files "hu - A hobbit (The Hobbit).epub", "hu - A hobbit (The Hobbit).md"
      And no old file is reported as not deleted

    Scenario: A title that only changes case does not delete the files just written
      Given a source EPUB titled "The Hobbit" by the authors (none)
      And the project has the translated title "A Hobbit"
      And chunk 1 was translated as "Egy hobbit."
      And the output folder holds the files "hu - A hobbit (The Hobbit).epub", "hu - A hobbit (The Hobbit).md"
      When the output is rebuilt
      Then the output folder holds exactly the files "hu - A Hobbit (The Hobbit).epub", "hu - A Hobbit (The Hobbit).md"
      And no old file is reported as not deleted

    Scenario: An old file with an upper-case extension is removed too
      Given a source EPUB titled "The Hobbit" by the authors (none)
      And the project has the translated title "A hobbit"
      And chunk 1 was translated as "Egy hobbit."
      And the output folder holds the files "old.EPUB"
      When the output is rebuilt
      Then the output folder holds exactly the files "hu - A hobbit (The Hobbit).epub", "hu - A hobbit (The Hobbit).md"

    Scenario: A file open in another program stays and is not an error
      Given a source EPUB titled "The Hobbit" by the authors (none)
      And the project has the translated title "A hobbit"
      And chunk 1 was translated as "Egy hobbit."
      And the output folder holds the files "The Hobbit.hu.epub", "The Hobbit.hu.md"
      And the file "The Hobbit.hu.epub" in the output folder is open in another program
      When the output is rebuilt
      Then the output folder holds exactly the files "The Hobbit.hu.epub", "hu - A hobbit (The Hobbit).epub", "hu - A hobbit (The Hobbit).md"
      And the old file "The Hobbit.hu.epub" is reported as not deleted

    Scenario: Other kinds of files are not touched
      Given a source EPUB titled "The Hobbit" by the authors (none)
      And the project has the translated title "A hobbit"
      And chunk 1 was translated as "Egy hobbit."
      And the output folder holds the files "notes.txt"
      When the output is rebuilt
      Then the output folder holds exactly the files "notes.txt", "hu - A hobbit (The Hobbit).epub", "hu - A hobbit (The Hobbit).md"

  Rule: Output.Refresh
    After the title or the authors are saved, the output is written again when the output folder already holds an EPUB; without one, nothing is written.

    Scenario: An EPUB with an upper-case extension is refreshed too
      Given a source EPUB titled "The Hobbit" by the authors (none)
      And chunk 1 was translated as "Egy hobbit."
      And the output folder holds the files "hu - A hobbit (The Hobbit).EPUB"
      When the translated title "A babó" is saved
      Then the output folder holds exactly the files "hu - A babó (The Hobbit).epub", "hu - A babó (The Hobbit).md"

    Scenario: A saved title renames the existing output
      Given a source EPUB titled "The Hobbit" by the authors (none)
      And chunk 1 was translated as "Egy hobbit."
      And the output folder holds the files "hu - A hobbit (The Hobbit).epub"
      When the translated title "A babó" is saved
      Then the output folder holds exactly the files "hu - A babó (The Hobbit).epub", "hu - A babó (The Hobbit).md"
      And the EPUB title is "A babó"
      And the Markdown heading is "A babó"

    Scenario: Saved authors reach the existing EPUB
      Given a source EPUB titled "The Hobbit" by the authors "J. R. R. Tolkien"
      And chunk 1 was translated as "Egy hobbit."
      And the output is rebuilt
      When the authors "C. G. Jung" are saved
      Then the EPUB authors are "C. G. Jung"

    Scenario: Without an output folder nothing is written
      Given a source EPUB titled "The Hobbit" by the authors (none)
      And chunk 1 was translated as "Egy hobbit."
      When the translated title "A babó" is saved
      Then there is no output folder

    Scenario: An output folder without an EPUB is left alone
      Given a source EPUB titled "The Hobbit" by the authors (none)
      And chunk 1 was translated as "Egy hobbit."
      And the output folder holds the files "notes.txt"
      When the translated title "A babó" is saved
      Then the output folder holds exactly the files "notes.txt"
