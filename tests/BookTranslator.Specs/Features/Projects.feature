Feature: Projects

  Rule: Projects.Slug
    A project is named after its file: lower case, accents removed, other characters become hyphens, and a number is added when the name is taken.

    Scenario Outline: A file name becomes a project name
      Given the existing projects <existing>
      When a project name is made for the file <file>
      Then the project name is <name>

      Examples:
        | existing     | file                 | name            |
        | (none)       | "The Hobbit.epub"    | "the-hobbit"    |
        | "the-hobbit" | "The Hobbit.epub"    | "the-hobbit-2"  |
        | (none)       | "Ünnepi könyv!.pdf"  | "unnepi-konyv"  |
        | (none)       | "con.epub"           | "con-book"      |
        | (none)       | "!!!.epub"           | "book"          |
        | (none)       | "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.epub" | "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" |

  Rule: Projects.Duplicate
    A book is identified by its content, not its name: an upload whose content matches the book of one or more projects is reported as already in those projects and creates no project, unless the user asks for another one. Projects made before the content was recorded are recognized too.

    Scenario: A new book becomes a project
      When the book "The Hobbit.epub" with content A is uploaded
      Then the projects are "the-hobbit"

    Scenario: The same content under another name is a duplicate
      Given the book "The Hobbit.epub" with content A was uploaded
      When the book "hobbit copy.epub" with content A is uploaded
      Then the book is already in the projects "the-hobbit"
      And the projects are "the-hobbit"

    Scenario: The same name with other content is another book
      Given the book "The Hobbit.epub" with content A was uploaded
      When the book "The Hobbit.epub" with content B is uploaded
      Then the projects are "the-hobbit", "the-hobbit-2"

    Scenario: A project made before the content was recorded is recognized
      Given the book "The Hobbit.epub" with content A was uploaded
      And the project "the-hobbit" was made before this feature
      When the book "hobbit copy.epub" with content A is uploaded
      Then the book is already in the projects "the-hobbit"
      And the project "the-hobbit" records the content A

    Scenario: Another project can be asked for
      Given the book "The Hobbit.epub" with content A was uploaded
      When the book "The Hobbit.epub" with content A is uploaded
      And another project is asked for
      Then the projects are "the-hobbit", "the-hobbit-2"
      When the book "The Hobbit.epub" with content A is uploaded
      Then the book is already in the projects "the-hobbit", "the-hobbit-2"

  Rule: Projects.Storage
    A project lives in a folder named after its slug and keeps the uploaded book under a safe file name: no folder part, no invalid characters, only `.epub`, `.pdf`, `.docx`, `.md`, `.txt` or an `.xml` string table, which is checked when it is received. An empty file is refused, and so is a book that cannot be read or holds no text. A `.md` or `.txt` file that is not UTF-8 text (or UTF-16 with its byte order mark), or that holds a NUL character, is refused. A project loaded from a folder takes that folder's name. An upload is received into a temporary place first and becomes a project only when it is moved into its folder; an upload that is refused, discarded or left over from an earlier run leaves nothing behind.

    Scenario Outline: The uploaded file name is made safe
      When the file <file> is uploaded
      Then the project <project> keeps the book as <stored>

      Examples:
        | file            | project | stored      |
        | "../x/Book.epub" | "book"  | "Book.epub" |
        | "a:b.pdf"       | "ab"    | "ab.pdf"    |
        | "Notes.docx"    | "notes" | "Notes.docx" |
        | "Notes.md"      | "notes" | "Notes.md"   |
        | "Notes.TXT"     | "notes" | "Notes.txt"  |

    Scenario: A string table becomes a project with small chunks
      When the file "strings.xml" is uploaded with the content "<StringTable><String id='0x1'>Yes</String></StringTable>"
      Then the project "strings" keeps the book as "strings.xml"
      And the project "strings" has chunks of 300 words

    Scenario: An unknown XML is refused
      When the file "bad.xml" is uploaded with the content "<resources/>"
      Then the upload is refused and there is no project
      And the refusal names "unknown string table format (root <resources>)"
      And nothing is left in the temporary place

    Scenario: Another kind of file is refused
      When the file "book.rtf" is uploaded
      Then the upload is refused and there is no project
      And the refusal names "only .epub, .pdf, .docx, .md, .txt and .xml"
      And nothing is left in the temporary place

    Scenario: A copied project folder is a project of its own
      Given the file "The Hobbit.epub" was uploaded
      And the project folder "the-hobbit" is copied to "the-hobbit-2"
      When the project "the-hobbit-2" is loaded
      Then the project name is "the-hobbit-2"

    Scenario: A book left over by an earlier run is cleared
      Given the file "The Hobbit.epub" was uploaded
      And a book was left in the temporary place by an earlier run
      When the leftovers are cleared
      Then nothing is left in the temporary place
      And the projects are "the-hobbit"

    Scenario: A discarded duplicate leaves nothing behind
      Given the book "The Hobbit.epub" with content A was uploaded
      When the book "hobbit copy.epub" with content A is uploaded
      And the upload is discarded
      Then the projects are "the-hobbit"
      And nothing is left in the temporary place

    Scenario: A project asked for after a discard leaves no folder behind
      Given the book "The Hobbit.epub" with content A was uploaded
      When the book "The Hobbit.epub" with content A is uploaded
      And the upload is discarded
      And another project is asked for
      Then the projects are "the-hobbit"
      And there is no folder "the-hobbit-2"

    Scenario Outline: An empty file is refused
      When the file <file> is uploaded with the content ""
      Then the upload is refused and there is no project
      And the refusal names "The file is empty."
      And nothing is left in the temporary place

      Examples:
        | file     |
        | "a.epub" |
        | "a.pdf"  |
        | "a.xml"  |
        | "a.docx" |
        | "a.md"   |
        | "a.txt"  |

    Scenario Outline: A book that cannot be read is refused
      When the file <file> is uploaded with the content "not a book"
      Then the upload is refused and there is no project
      And the refusal names "The book cannot be read"
      And nothing is left in the temporary place

      Examples:
        | file     |
        | "a.epub" |
        | "a.pdf"  |
        | "a.docx" |

    Scenario Outline: A book without text is refused
      When the book <file> without text is uploaded
      Then the upload is refused and there is no project
      And the refusal names "No text found in the book"
      And nothing is left in the temporary place

      Examples:
        | file     |
        | "a.epub" |
        | "a.pdf"  |
        | "a.docx" |
        | "a.md"   |
        | "a.txt"  |

    Scenario Outline: A text file is read as UTF-8, or as UTF-16 by its byte order mark
      When the file "a.txt" is uploaded with the bytes <bytes>
      Then the book of the project "a" reads <text>

      Examples:
        | bytes               | text |
        | "EF BB BF 41"       | "A"  |
        | "C3 A1"             | "á"  |
        | "FF FE 41 00"       | "A"  |
        | "FE FF 00 41"       | "A"  |

    Scenario Outline: A text file in another encoding is refused
      When the file <file> is uploaded with the bytes <bytes>
      Then the upload is refused and there is no project
      And the refusal names "not UTF-8 text"
      And nothing is left in the temporary place

      Examples:
        | file    | bytes                     |
        | "a.txt" | "E1"                      |
        | "a.md"  | "E1"                      |
        | "a.txt" | "FF FE 00 00 41 00 00 00" |
        | "a.txt" | "41 00 42 00"             |

  Rule: Projects.Delete
    Deleting a project moves its whole folder to the Recycle Bin under its own name, and the project is gone from the list; a project with a file in use, one that does not exist, or one whose folder from an earlier failed delete is in the way, is refused and nothing is moved.

    Scenario: A deleted project goes to the Recycle Bin
      Given the file "The Hobbit.epub" was uploaded
      And the file "Dune.epub" was uploaded
      When the project "the-hobbit" is deleted
      Then the folder "the-hobbit" went to the Recycle Bin
      And the projects are "dune"

    Scenario: A project with a file in use is refused
      Given the file "The Hobbit.epub" was uploaded
      And a file of the project "the-hobbit" is open
      When the project "the-hobbit" is deleted
      Then the delete is refused and nothing went to the Recycle Bin
      And the refusal names "in use"
      And the projects are "the-hobbit"
      And the project "the-hobbit" is complete

    Scenario: A folder left over from an earlier delete is refused
      Given the file "The Hobbit.epub" was uploaded
      And a folder "the-hobbit.deleting" is in the way
      When the project "the-hobbit" is deleted
      Then the delete is refused and nothing went to the Recycle Bin
      And the refusal names "the-hobbit.deleting"
      And the projects are "the-hobbit"
      And the project "the-hobbit" is complete

    Scenario Outline: A project that cannot be found is refused
      When the project <project> is deleted
      Then the delete is refused and nothing went to the Recycle Bin
      And the refusal names <reason>

      Examples:
        | project | reason                 |
        | "dune"  | "not found"            |
        | "../x"  | "Invalid project name" |

    Scenario: A deleted book can be uploaded again
      Given the book "The Hobbit.epub" with content A was uploaded
      And the project "the-hobbit" was deleted
      When the book "The Hobbit.epub" with content A is uploaded
      Then the book is already in the projects (none)
      And the projects are "the-hobbit"

  Rule: Projects.AuthorList
    The authors field separates authors with "&", as Calibre does: the parts are trimmed and blank ones dropped; a field with no author left means the authors of the source.

    Scenario Outline: The field text is read as a list of authors
      When the authors field text <text> is read
      Then the field gives the authors <authors>

      Examples:
        | text                            | authors                           |
        | "Terry Pratchett & Neil Gaiman" | "Terry Pratchett", "Neil Gaiman"  |
        | "  Le Guin, Ursula K.  "        | "Le Guin, Ursula K."              |
        | "A && B"                        | "A", "B"                          |
        | ""                              | (null)                            |
        | " & "                           | (null)                            |

    Scenario: Several authors are shown with a separator
      When the authors "A", "B" are shown in the field
      Then the field text is "A & B"

    Scenario: No authors leave the field empty
      When the authors (none) are shown in the field
      Then the field text is ""

  Rule: Projects.Metadata
    Saving the translated title or the authors changes only that field of the saved project; a blank title and an empty author list are stored as none.

    Scenario Outline: A saved title is trimmed and a blank one is none
      When the translated title <title> is saved
      Then the translated title is <stored>

      Examples:
        | title       | stored   |
        | "  A babó " | "A babó" |
        | "   "       | (null)   |

    Scenario: Saving the title keeps the saved languages
      Given the project translates from "German" to "Hungarian"
      When the translated title "Felelet Jóbnak" is saved
      Then the translated title is "Felelet Jóbnak"
      And the project translates from "German" to "Hungarian"

    Scenario: Saving the authors keeps the title
      Given the project has the translated title "A hobbit"
      When the authors "C. G. Jung" are saved
      Then the translated title is "A hobbit"
      And the project authors are "C. G. Jung"

    Scenario: Saving the title keeps the authors
      Given the project has the authors "C. G. Jung"
      When the translated title "A babó" is saved
      Then the project authors are "C. G. Jung"

    Scenario: An empty author list in the project file is none
      Given the project file holds an empty author list
      When the project file is read
      Then the project authors are (null)

  Rule: Projects.CreatedAt
    A new project records when it was created. A project made before this was recorded takes the creation time of its folder; reading it does not change the project file, saving it keeps that time.

    Scenario: A new project records its creation time
      Given the clock shows "2026-12-09 10:00"
      When the file "The Hobbit.epub" is uploaded
      Then the project "the-hobbit" was created at "2026-12-09 10:00"

    Scenario: An older project takes the creation time of its folder
      Given the file "The Hobbit.epub" was uploaded
      And the project "the-hobbit" was made before this feature
      And the folder of the project "the-hobbit" was created at "2026-12-01 08:00"
      When the project "the-hobbit" is loaded
      Then the project "the-hobbit" was created at "2026-12-01 08:00"
      And the project file of "the-hobbit" has no creation time

    Scenario: A recorded creation time wins over the folder
      Given the clock shows "2026-11-01 10:00"
      And the file "The Hobbit.epub" was uploaded
      And the folder of the project "the-hobbit" was created at "2026-12-01 08:00"
      When the project "the-hobbit" is loaded
      Then the project "the-hobbit" was created at "2026-11-01 10:00"

    Scenario: Saving an older project keeps the creation time of its folder
      Given the file "The Hobbit.epub" was uploaded
      And the project "the-hobbit" was made before this feature
      And the folder of the project "the-hobbit" was created at "2026-12-01 08:00"
      When the translated title of the project "the-hobbit" is saved as "A hobbit"
      Then the project file of "the-hobbit" holds the creation time "2026-12-01 08:00"

    Scenario: A copied project folder keeps the creation time of the original
      Given the clock shows "2026-11-01 10:00"
      And the file "The Hobbit.epub" was uploaded
      And the project folder "the-hobbit" is copied to "hobbit-copy"
      When the project "hobbit-copy" is loaded
      Then the project "hobbit-copy" was created at "2026-11-01 10:00"

  Rule: Projects.Sort
    The project list is sorted by name or by creation date, either way round. Names are compared ignoring case; projects with the same name or date are listed by name, then by folder name, always A to Z.

    Scenario Outline: The list is sorted by name or by creation date
      Given the clock shows "2026-12-01 10:00"
      And the file "Alpha.epub" was uploaded
      And the clock shows "2026-12-02 10:00"
      And the file "Gamma.epub" was uploaded
      And the clock shows "2026-12-03 10:00"
      And the file "beta.epub" was uploaded
      When the projects are sorted by <key> <direction>
      Then the list shows <order>

      Examples:
        | key     | direction  | order                    |
        | Name    | ascending  | "alpha", "beta", "gamma" |
        | Name    | descending | "gamma", "beta", "alpha" |
        | Created | ascending  | "alpha", "gamma", "beta" |
        | Created | descending | "beta", "gamma", "alpha" |

    Scenario: Projects created at the same time are listed by name, ascending
      Given the clock shows "2026-12-01 10:00"
      And the file "Beta.epub" was uploaded
      And the file "Alpha.epub" was uploaded
      When the projects are sorted by Created descending
      Then the list shows "alpha", "beta"

    Scenario: Projects with the same name are listed by folder name
      Given the file "The Hobbit.epub" was uploaded
      And the file "The Hobbit.epub" was uploaded
      When the projects are sorted by Name ascending
      Then the list shows "the-hobbit", "the-hobbit-2"

  Rule: Projects.Filter
    The project list can be narrowed to the projects whose name contains the filter text, ignoring case, accents and spaces around the text. An empty filter shows every project.

    Scenario Outline: The list shows the projects whose name contains the filter
      Given the file "The Hobbit.epub" was uploaded
      And the file "Ünnepi könyv.epub" was uploaded
      When the projects are filtered by <filter>
      Then the list shows <shown>

      Examples:
        | filter    | shown                        |
        | "hob"     | "the-hobbit"                 |
        | "HOB"     | "the-hobbit"                 |
        | "  hob  " | "the-hobbit"                 |
        | "unnepi"  | "unnepi-konyv"               |
        | ""        | "the-hobbit", "unnepi-konyv" |
        | (null)    | "the-hobbit", "unnepi-konyv" |
        | "xyz"     | (none)                       |

  Rule: Projects.BusyRefusal
    While a job runs for a project, the project, its settings, glossary, supporting sources, translations, metadata and output cannot be changed; accepting or undoing a suspect line still works, and other projects are not affected.

    Background:
      Given the file "The Hobbit.epub" was uploaded
      And the file "Dune.epub" was uploaded
      And a job runs for the project "the-hobbit"

    Scenario Outline: A change of the project is refused while its job runs
      When <change>
      Then the request is refused with "A job is running for this project."

      Examples:
        | change                                                                |
        | the settings of the project "the-hobbit" are saved                    |
        | the glossary of the project "the-hobbit" is saved                     |
        | the output of the project "the-hobbit" is rebuilt                     |
        | the project "the-hobbit" is deleted from its page                     |
        | a supporting source is added to the project "the-hobbit"              |
        | a supporting source is removed from the project "the-hobbit"          |
        | a supporting source is moved up in the project "the-hobbit"           |
        | a translation of the project "the-hobbit" is saved                    |
        | a line of the project "the-hobbit" is saved                           |
        | the title of the project "the-hobbit" is saved by the project page    |
        | the authors of the project "the-hobbit" are saved by the project page |

    Scenario: The refused deletion keeps the project in the job queue
      When the project "the-hobbit" is deleted from its page
      Then the project "the-hobbit" is not forgotten by the job queue

    Scenario: An idle project is deleted and forgotten
      When the project "dune" is deleted from its page
      Then the project "dune" is forgotten by the job queue

    Scenario: A suspect line can still be accepted
      When the suspect line "Hello" translated as "Szia" of the project "the-hobbit" is accepted
      Then the line "Hello" is accepted as "Szia" in the project "the-hobbit"

    Scenario: A suspect line can still be undone
      When the suspect line "Hello" translated as "Szia" of the project "the-hobbit" is accepted
      And the acceptance of the suspect line "Hello" translated as "Szia" of the project "the-hobbit" is undone
      Then the line "Hello" is not accepted in the project "the-hobbit"

    Scenario: Another project is not affected
      When the settings of the project "dune" are saved
      Then the change is saved

  Rule: Projects.SettingsLimits
    A chunk has at least 50 words and a PDF chapter at least 1 page.

    Background:
      Given the file "The Hobbit.epub" was uploaded

    Scenario Outline: The chunk size has a lower limit
      When the settings of the project "the-hobbit" are saved with <words> words per chunk
      Then <outcome>

      Examples:
        | words | outcome                                                 |
        | 49    | the request is refused with "A chunk needs at least 50 words." |
        | 50    | the change is saved                                     |

    Scenario Outline: A PDF chapter has a lower limit
      When the settings of the project "the-hobbit" are saved with <pages> pages per chapter
      Then <outcome>

      Examples:
        | pages | outcome                                                       |
        | 0     | the request is refused with "A chapter needs at least 1 page." |
        | 1     | the change is saved                                           |

