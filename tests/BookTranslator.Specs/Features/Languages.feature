Feature: Languages

  Rule: Languages.Reads
    The user reads a language when it is their native language or one of their other languages at level B2 or higher.

    Scenario Outline: Native, or B2 and higher
      Given the user's native language is "Hungarian"
      And the user's other languages are "English C1", "German B2", "French B1"
      Then reading <language> is <answer>

      Examples:
        | language    | answer |
        | "Hungarian" | yes    |
        | "English"   | yes    |
        | "German"    | yes    |
        | "French"    | no     |
        | "Spanish"   | no     |
        | " english " | yes    |

    Scenario Outline: An empty profile reads nothing
      Then reading <language> is no

      Examples:
        | language    |
        | "Hungarian" |
        | "English"   |

  Rule: Languages.Profile
    A profile names every language at most once, the native one included, and only languages the app offers; any other profile is refused. Settings without a readable profile have an empty one; the other settings stay.

    Scenario Outline: A profile that is accepted
      When the profile with the native language <native> and the other languages <others> is saved
      Then the saved native language is <saved native>
      And the saved other languages are <saved others>

      Examples:
        | native      | others                    | saved native | saved others              |
        | "Hungarian" | "English C1", "German B2" | "Hungarian"  | "English C1", "German B2" |
        | (null)      | "English C1"              | (null)       | "English C1"              |
        | "  "        | "English C1"              | (null)       | "English C1"              |
        | "hungarian" | "english C1"              | "Hungarian"  | "English C1"              |

    Scenario Outline: A profile that is refused
      When the profile with the native language <native> and the other languages <others> is saved
      Then the profile is refused with <reason>

      Examples:
        | native      | others                     | reason                                     |
        | "Hungarian" | "Hungarian C2"             | "Hungarian is already the native language." |
        | "Hungarian" | "English C1", "english B1" | "English is listed twice."                 |
        | "Hungarian" | "Klingon C1"               | "Klingon is not a language the app offers." |

    Scenario Outline: Settings without a readable profile
      Given the settings file <file>
      Then the settings have an empty profile
      And the settings have the projects root "D:/Books"

      Examples:
        | file                                                                                                                                       |
        | "{ 'projectsRoot': 'D:/Books' }"                                                                                                           |
        | "{ 'projectsRoot': 'D:/Books', 'languages': null }"                                                                                        |
        | "{ 'projectsRoot': 'D:/Books', 'languages': { 'native': 'Hungarian', 'others': [ { 'language': 'English', 'level': 'B3' } ] } }"           |
        | "{ 'languages': { 'native': null, 'others': [ { 'language': 'English', 'level': 'C1' }, { 'language': 'English', 'level': 'B1' } ] }, 'projectsRoot': 'D:/Books' }" |
        | "{ 'projectsRoot': 'D:/Books', 'languages': 'English' }"                                                                                   |

    Scenario: A stored profile is read back
      Given the settings file "{ 'projectsRoot': 'D:/Books' }"
      When the profile with the native language "Hungarian" and the other languages "English C1" is saved
      And the settings are written and read again
      Then the settings have the native language "Hungarian" and the other languages "English C1"
      And the settings have the projects root "D:/Books"

  Rule: Languages.SelectorOrder
    Every language selector lists the native language first, then the user's other languages from the highest level down, equal levels alphabetically, then all other languages alphabetically.

    Scenario: Native first, then by level
      Given the user's native language is "Hungarian"
      And the user's other languages are "English C1", "German B2", "French B1"
      Then the language selector lists "Hungarian", "English", "German", "French", "Chinese", "Czech", "Danish", "Dutch", "Italian", "Polish", "Portuguese", "Romanian", "Russian", "Slovak", "Spanish"

    Scenario: Equal levels are alphabetical
      Given the user's native language is "Hungarian"
      And the user's other languages are "German B2", "English B2"
      Then the language selector lists "Hungarian", "English", "German", "Chinese", "Czech", "Danish", "Dutch", "French", "Italian", "Polish", "Portuguese", "Romanian", "Russian", "Slovak", "Spanish"

    Scenario: An empty profile keeps the alphabetical order
      Then the language selector lists "Chinese", "Czech", "Danish", "Dutch", "English", "French", "German", "Hungarian", "Italian", "Polish", "Portuguese", "Romanian", "Russian", "Slovak", "Spanish"

  Rule: Languages.LevelText
    Every level is offered with its short description.

    Scenario Outline: The description of a level
      Then level <level> is described as <text>

      Examples:
        | level | text                                                    |
        | "A1"  | "A1 – beginner: single words and set phrases"           |
        | "A2"  | "A2 – elementary: simple everyday sentences"            |
        | "B1"  | "B1 – intermediate: the main points of clear text"      |
        | "B2"  | "B2 – upper intermediate: everyday text without effort" |
        | "C1"  | "C1 – advanced: demanding text, nuances too"            |
        | "C2"  | "C2 – near-native: everything, effortlessly"            |
