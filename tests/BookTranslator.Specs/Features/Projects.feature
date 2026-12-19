Feature: Projects

  Rule: Projects.Slug
    A project is named after its file, or after its title when it is cloned: lower case, accents removed, other characters become hyphens, and a number is added when the name is taken.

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

    Scenario Outline: A title becomes a project name, its dots are separators
      Given the existing projects <existing>
      When a project name is made for the title <title>
      Then the project name is <name>

      Examples:
        | existing        | title                | name               |
        | (none)          | "Dune (Qwen3.6 35B)" | "dune-qwen3-6-35b" |
        | "dune-qwen3-6-35b" | "Dune (Qwen3.6 35B)" | "dune-qwen3-6-35b-2" |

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

  Rule: Projects.Tags
    A project has a list of tags. Spaces around a tag are removed and an empty tag is ignored; a tag that differs from one already on the project only in case is not added again, and the first spelling stays. A tag has at most 40 characters. A project's tags are shown in alphabetical order, ignoring case. A project without a `tags.json` file has no tags.

    Background:
      Given the file "The Hobbit.epub" was uploaded

    Scenario Outline: A tag is added
      Given the project "the-hobbit" has the tags <before>
      When a tag <tag> is added to the project "the-hobbit"
      Then the project "the-hobbit" has the tags <after>

      Examples:
        | before  | tag      | after            |
        | (none)  | " Grof " | "Grof"           |
        | "Grof"  | "grof"   | "Grof"           |
        | "Grof"  | ""       | "Grof"           |
        | "Grof"  | "   "    | "Grof"           |
        | "Grof"  | "Lélek"  | "Grof", "Lélek"  |
        | "Lelek" | "Lélek"  | "Lelek", "Lélek" |
        | "b"     | "A"      | "A", "b"         |

    Scenario: A project without a tags file has no tags
      Then the project "the-hobbit" has the tags (none)

    Scenario: A tag of 40 characters is accepted
      When a tag (40 characters) is added to the project "the-hobbit"
      Then the project "the-hobbit" has the tags "xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx"

    Scenario: A tag of 41 characters is refused
      When a tag (41 characters) is added to the project "the-hobbit"
      Then the request is refused with "A tag can have at most 40 characters."
      And the project "the-hobbit" has the tags (none)

    Scenario Outline: A tag is removed ignoring case
      Given the project "the-hobbit" has the tags "Grof"
      When the tag <tag> is removed from the project "the-hobbit"
      Then the project "the-hobbit" has the tags <after>

      Examples:
        | tag    | after  |
        | "GROF" | (none) |
        | "x"    | "Grof" |

    Scenario: Removing the last tag removes the tags file
      Given the project "the-hobbit" has the tags "Grof"
      When the tag "GROF" is removed from the project "the-hobbit"
      Then the project "the-hobbit" has no file or folder "tags.json"

    Scenario Outline: A hand-edited tags file is cleaned when it is read
      Given the tags file of the project "the-hobbit" holds <content>
      Then the project "the-hobbit" has the tags <tags>

      Examples:
        | content                | tags   |
        | "["a","A"," ",null]"   | "a"    |
        | "not json"             | (none) |

    Scenario: A tag added to an unknown project is refused and makes no folder
      When a tag "Grof" is added to the project "dune"
      Then the request is refused with "Project not found."
      And no folder was added to the projects

  Rule: Projects.TagFilter
    The project list can be narrowed to the projects that have every selected tag, ignoring case. "Untagged" shows only the projects without tags and cannot be combined with tags. The tag filter and the name filter apply together.

    Background:
      Given the file "Hobbit.epub" was uploaded
      And the file "Grof-A.epub" was uploaded
      And the file "Grof-B.epub" was uploaded
      And the file "Plain.epub" was uploaded
      And the project "hobbit" has the tags "Tolkien"
      And the project "grof-a" has the tags "Grof", "Lélek"
      And the project "grof-b" has the tags "Grof"

    Scenario Outline: The list shows the projects that have every selected tag
      When the projects are filtered by the tags <tags>
      Then the list shows <shown>

      Examples:
        | tags              | shown                                  |
        | "Grof"            | "grof-a", "grof-b"                     |
        | "grof", "lélek"   | "grof-a"                               |
        | "Grof", "Tolkien" | (none)                                 |
        | "Nobody"          | (none)                                 |
        | (none)            | "grof-a", "grof-b", "hobbit", "plain"  |

    Scenario: Untagged shows only the projects without tags
      When the projects are filtered by untagged
      Then the list shows "plain"

    Scenario: Untagged wins over selected tags
      When the projects are filtered by untagged and the tags "Grof"
      Then the list shows "plain"

    Scenario: The tag filter and the name filter apply together
      When the projects are filtered by the tags "Grof" and the name "-b"
      Then the list shows "grof-b"

    Scenario: Untagged and the name filter apply together
      When the projects are filtered by untagged and the name "hob"
      Then the list shows (none)

  Rule: Projects.TagChips
    The Projects tab shows one chip per tag in use, with the number of projects that have it. Tags that differ only in case are one chip, shown in the spelling most projects use (ties: the ordinally smaller). Chips are in alphabetical order, ignoring case. The "Untagged" chip shows the number of projects without tags; it is not shown when there are none.

    Background:
      Given the file "One.epub" was uploaded
      And the file "Two.epub" was uploaded

    Scenario: Tags that differ only in case are one chip in the spelling most projects use
      Given the file "Three.epub" was uploaded
      And the project "one" has the tags "Grof"
      And the project "two" has the tags "grof"
      And the project "three" has the tags "Grof"
      Then the tag chips are "Grof (3)"

    Scenario: A tie goes to the ordinally smaller spelling
      Given the project "one" has the tags "grof"
      And the project "two" has the tags "Grof"
      Then the tag chips are "Grof (2)"

    Scenario: Chips are in alphabetical order and the untagged projects are counted
      Given the file "Three.epub" was uploaded
      And the project "one" has the tags "b"
      And the project "two" has the tags "A"
      Then the tag chips are "A (1)", "b (1)", "Untagged (1)"

    Scenario: Tags that differ in accents are two chips
      Given the project "one" has the tags "Lelek"
      And the project "two" has the tags "Lélek"
      Then the tag chips are "Lelek (1)", "Lélek (1)"

  Rule: Projects.BusyRefusal
    While a job runs for a project, the project, its settings, glossary, supporting sources, translations, metadata and output cannot be changed; accepting or undoing a suspect line and changing the tags still works, and other projects are not affected.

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

    Scenario: A tag can still be added
      When a tag "Grof" is added to the project "the-hobbit"
      Then the project "the-hobbit" has the tags "Grof"

    Scenario: Saving the project settings keeps the tags
      Given the project "dune" has the tags "Grof"
      When the settings of the project "dune" are saved
      Then the change is saved
      And the project "dune" has the tags "Grof"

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


  Rule: Projects.Clone
    A project can be cloned with another profile: the clone has the source, the supporting sources, the glossary, the languages, the chunk settings, the translated title and the authors of the original, but its own name, profile, title and creation time. A blank title becomes "<title> (<profile name>)", with a number added while a project already has that title; a title the user types is kept as typed. The name is made from the title, with a number added when it is taken. The original is not changed.

    Background:
      Given the file "The Hobbit.epub" was uploaded
      And the profile "p1" named "P1 name"
      And the profile "p2" named "P2 name"

    Scenario: A clone has the content and the settings of the original with its own profile and title
      Given the project "the-hobbit" translates from "English" to "Hungarian"
      And the project "the-hobbit" has 500 words per chunk and 20 pages per chapter
      And the project "the-hobbit" has the translated title "A hobbit" and the authors "Tolkien"
      And the project "the-hobbit" has the glossary "Bilbo = Bilbó"
      And the project "the-hobbit" has the supporting source "Notes.xml" in "en"
      And the project "the-hobbit" was created on "2020-01-01"
      When the project "the-hobbit" is cloned with the profile "p2" and the title "The Hobbit (P2)"
      Then the clone is the project "the-hobbit-p2"
      And the project "the-hobbit-p2" has the profile "p2" and the title "The Hobbit (P2)"
      And the project "the-hobbit-p2" has the settings of the project "the-hobbit"
      And the project "the-hobbit-p2" holds the same files under "source" as the project "the-hobbit"
      And the glossary of the project "the-hobbit-p2" reads "Bilbo = Bilbó"
      And the project "the-hobbit-p2" was created after "2020-01-01"
      And the project "the-hobbit" has the translated title "A hobbit" and the authors "Tolkien"
      And the project "the-hobbit" has the profile "qwen36-35b-a3b-q6k" and the title "The Hobbit"
      And the project "the-hobbit" was created at "2020-01-01 00:00"
      And the projects are "the-hobbit", "the-hobbit-p2"

    Scenario Outline: A blank title becomes the title with the profile name, any other title is trimmed
      When the project "the-hobbit" is cloned with the profile "p2" and the title <title>
      Then the project <slug> has the profile "p2" and the title <result>

      Examples:
        | title             | slug              | result            |
        | ""                | "the-hobbit-p2-name" | "The Hobbit (P2 name)" |
        | "   "            | "the-hobbit-p2-name" | "The Hobbit (P2 name)" |
        | (null)            | "the-hobbit-p2-name" | "The Hobbit (P2 name)" |
        | "  Hobbit Qwen  " | "hobbit-qwen"        | "Hobbit Qwen"          |

    Scenario: A default title that another project already has gets a number
      Given the project "the-hobbit" was cloned with the profile "p2" and the title ""
      When the project "the-hobbit" is cloned with the profile "p2" and the title ""
      Then the clone is the project "the-hobbit-p2-name-2"
      And the project "the-hobbit-p2-name-2" has the profile "p2" and the title "The Hobbit (P2 name) 2"
      And the project "the-hobbit" offers the clone title "The Hobbit (P2 name) 3" for the profile "p2"

    Scenario: A title the user types is kept even when another project has it
      Given the project "the-hobbit" was cloned with the profile "p2" and the title "Twin"
      When the project "the-hobbit" is cloned with the profile "p2" and the title "Twin"
      Then the clone is the project "twin-2"
      And the project "twin-2" has the profile "p2" and the title "Twin"

    Scenario Outline: Whether a title is already taken
      Given the project "the-hobbit" was cloned with the profile "p2" and the title "Twin"
      Then the title <title> is taken

      Examples:
        | title      |
        | "Twin"     |
        | "  twin  " |
        | "The Hobbit" |

    Scenario: A new title is not taken
      Then the title "Something else" is not taken

    Scenario: A taken name gets a number
      Given the project "the-hobbit" was cloned with the profile "p2" and the title "The Hobbit (P2)"
      When the project "the-hobbit" is cloned with the profile "p2" and the title "The Hobbit (P2)"
      Then the clone is the project "the-hobbit-p2-2"

    Scenario: The dots of a title are separators, not an extension
      When the project "the-hobbit" is cloned with the profile "p2" and the title "Dune (Qwen3.6 35B)"
      Then the clone is the project "dune-qwen3-6-35b"

    Scenario: A project without supporting sources, glossary and authors is cloned without them
      When the project "the-hobbit" is cloned with the profile "p2" and the title "Plain"
      Then the clone is the project "plain"
      And the project "plain" has no supporting sources
      And the project "plain" has no glossary
      And the project "plain" has the translated title (null) and the authors (none)

  Rule: Projects.CloneContents
    A clone has the source, the glossary, the trials and the tags of the original, byte for byte, and nothing else: the run, its accepted lines, the output and the archive stay with the original, so the clone starts with a fresh run.

    Background:
      Given the file "The Hobbit.epub" was uploaded
      And the profile "p2" named "P2 name"

    Scenario: The run of the original is not copied
      Given the project "the-hobbit" has a run
      When the project "the-hobbit" is cloned with the profile "p2" and the title "Clone"
      Then the project "clone" has no file or folder "chunks"
      And the project "clone" has no file or folder "run.json"
      And the project "clone" has no file or folder "accepted.json"
      And the project "clone" has no file or folder "output"
      And the project "clone" has no file or folder "archive"

    Scenario: The trials of the original are copied byte for byte
      Given the project "the-hobbit" has a trial of the profile "p1" with the chunks "1", "2"
      When the project "the-hobbit" is cloned with the profile "p2" and the title "Clone"
      Then the project "clone" has the trial chunks "1", "2" of the profile "p1"
      And the project "clone" holds the same files under "trials" as the project "the-hobbit"
      And the project "the-hobbit" has the trial chunks "1", "2" of the profile "p1"

    Scenario: An original without trials gives a clone without trials
      When the project "the-hobbit" is cloned with the profile "p2" and the title "Clone"
      Then the project "clone" has no trials

    Scenario: The tags of the original are copied
      Given the project "the-hobbit" has the tags "Grof"
      When the project "the-hobbit" is cloned with the profile "p2" and the title "Clone"
      Then the project "clone" has the tags "Grof"

    Scenario: An original without tags gives a clone without tags.json
      When the project "the-hobbit" is cloned with the profile "p2" and the title "Clone"
      Then the project "clone" has no file or folder "tags.json"

  Rule: Projects.CloneRefused
    A clone is refused, with nothing made, while a job runs for the original, for a profile that does not exist and for a project that does not exist; a copy that fails half-way leaves no new project behind and the original unchanged.

    Background:
      Given the file "The Hobbit.epub" was uploaded
      And the profile "p2" named "P2 name"

    Scenario: A job runs for the original
      Given a job runs for the project "the-hobbit"
      When the project "the-hobbit" is cloned with the profile "p2" and the title "Clone"
      Then the request is refused with "A job is running for this project."
      And there is no clone
      And no folder was added to the projects

    Scenario Outline: An unknown profile
      When the project "the-hobbit" is cloned with the profile <profile> and the title "Clone"
      Then there is no clone
      And no folder was added to the projects

      Examples:
        | profile |
        | "nope"  |
        | ""      |
        | "   "   |
        | (null)  |

    Scenario: The refusal names the unknown profile
      When the project "the-hobbit" is cloned with the profile "nope" and the title "Clone"
      Then the request is refused with "There is no profile nope."

    Scenario: An unknown project
      When the project "dune" is cloned with the profile "p2" and the title "Clone"
      Then the request is refused with "Project not found: dune"
      And there is no clone

    Scenario: A trial file in use makes the copy fail and leaves nothing behind
      Given the project "the-hobbit" has a trial of the profile "p1" with the chunks "1"
      And a trial file of the project "the-hobbit" is locked
      When the project "the-hobbit" is cloned with the profile "p2" and the title "Clone"
      Then there is no clone
      And no folder was added to the projects
      And the project "the-hobbit" has the trial chunks "1" of the profile "p1"
