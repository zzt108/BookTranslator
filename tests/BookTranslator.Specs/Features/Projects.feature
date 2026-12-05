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
