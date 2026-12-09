Feature: Version

  Rule: Version.Number
    The version reads "v<major>.<feature> · <date> UTC" in every culture, the short version "v<major>.<feature>". The feature number is the highest N among the .version/pr-<N> files (0 when there is none; other names are ignored); the date is the last commit's in UTC as yyyy-MM-dd HH:mm, seconds cut (the build time when git gives no usable commit date). A blank commit sha counts as none. The file version is <major>.<feature>.<yy*1000+day of year>.<HH*100+mm>.

    Scenario Outline: The version is made of the markers and the commit date
      Given the version markers <markers>
      And the last commit date <date>
      When the version is computed
      Then the version text is <text>
      And the short version is <short>

      Examples:
        | markers         | date                        | text                            | short   |
        | "pr-9", "pr-10" | "2026-12-09T14:32:05+01:00" | "v1.10 · 2026-12-09 13:32 UTC"  | "v1.10" |
        | (none)          | "2026-12-09T13:32:00Z"      | "v1.0 · 2026-12-09 13:32 UTC"   | "v1.0"  |

    Scenario Outline: Only marker names count for the feature number
      Given the version markers <markers>
      When the version is computed
      Then the feature number is <feature>

      Examples:
        | markers                                                                           | feature |
        | "pr-10", "readme.txt", "PR-30", "pr-x", "pr-", "pr-10.txt", "pr-99999999999"      | 10      |
        | "pr-007"                                                                          | 7       |
        | "pr-10.txt"                                                                       | 0       |
        | "PR-30"                                                                           | 0       |
        | "pr-"                                                                             | 0       |
        | "pr-x"                                                                            | 0       |
        | "readme.txt"                                                                      | 0       |
        | "pr-99999999999"                                                                  | 0       |
        | "pr-+11"                                                                          | 0       |
        | "pr- 11"                                                                          | 0       |

    Scenario Outline: Without a usable commit date the build time is shown
      Given the version markers "pr-10"
      And the last commit date <date>
      And the build time "2026-12-09 13:32"
      When the version is computed
      Then the version text is "v1.10 · 2026-12-09 13:32 UTC"

      Examples:
        | date                          |
        | (null)                        |
        | "fatal: not a git repository" |
        | ""                            |

    Scenario: The seconds of the build time are cut too
      Given the version markers "pr-10"
      And the last commit date (null)
      And the build time "2026-12-09 13:32:59"
      When the version is computed
      Then the version text is "v1.10 · 2026-12-09 13:32 UTC"
      And the file version is "1.10.26343.1332"

    Scenario Outline: The date is in UTC with the seconds cut, and gives the file version
      Given the version markers "pr-10"
      And the last commit date <date>
      When the version is computed
      Then the version text is <text>
      And the file version is <file>

      Examples:
        | date                        | text                           | file               |
        | "2026-12-09T13:32:59Z"      | "v1.10 · 2026-12-09 13:32 UTC" | "1.10.26343.1332"  |
        | "2026-12-09T09:05:00Z"      | "v1.10 · 2026-12-09 09:05 UTC" | "1.10.26343.905"   |
        | "2026-01-05T10:00:00Z"      | "v1.10 · 2026-01-05 10:00 UTC" | "1.10.26005.1000"  |
        | "2027-01-01T00:30:00+01:00" | "v1.10 · 2026-12-31 23:30 UTC" | "1.10.26365.2330"  |

    Scenario: The version is written the same in every culture
      Given the system culture is "fi-FI"
      And the version markers "pr-9", "pr-10"
      And the last commit date "2026-12-09T14:32:05+01:00"
      When the version is computed
      Then the version text is "v1.10 · 2026-12-09 13:32 UTC"

    Scenario Outline: A blank commit sha counts as none
      Given the commit sha <sha>
      When the version is computed
      Then the commit sha is <shown>

      Examples:
        | sha       | shown     |
        | "   "     | (null)    |
        | "abc1234" | "abc1234" |
