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

  Rule: Projects.Storage
    A project lives in a folder named after its slug and keeps the uploaded book under a safe file name: no folder part, no invalid characters, only `.epub` or `.pdf`. A project loaded from a folder takes that folder's name.

    Scenario Outline: The uploaded file name is made safe
      When the file <file> is uploaded
      Then the project <project> keeps the book as <stored>

      Examples:
        | file            | project | stored      |
        | "../x/Book.epub" | "book"  | "Book.epub" |
        | "a:b.pdf"       | "ab"    | "ab.pdf"    |

    Scenario: Another kind of file is refused
      When the file "book.txt" is uploaded
      Then the upload is refused and there is no project

    Scenario: A copied project folder is a project of its own
      Given the file "The Hobbit.epub" was uploaded
      And the project folder "the-hobbit" is copied to "the-hobbit-2"
      When the project "the-hobbit-2" is loaded
      Then the project name is "the-hobbit-2"
