Feature: Tray

  Rule: Tray.StatusTooltip
    The tray tooltip names the app, with its short version when there is one, then the running job's state; without a job, the engine's state, the queue's state and the last job's outcome.

    Scenario Outline: A job without progress shows its phase
      Given a job for <title> in phase <phase>
      When the tooltip is composed
      Then the tooltip lines are <text>

      Examples:
        | title  | phase          | text                                          |
        | "Hiob" | StartingEngine | "BookTranslator / Hiob: starting the engine"  |
        | "Hiob" | Translating    | "BookTranslator / Hiob: translating"          |
        | "Hiob" | Stopping       | "BookTranslator / Hiob: stopping"             |
        | "   "  | Stopping       | "BookTranslator / Untitled: stopping"         |

    Scenario Outline: A translating job shows its progress
      Given a job for "Hiob" in phase Translating
      And it has translated <completed> of <total> chunks with <remaining> left
      When the tooltip is composed
      Then the tooltip lines are <text>

      Examples:
        | completed | total | remaining  | text                                                                       |
        | 42        | 180   | "01:20:00" | "BookTranslator / Hiob: 42/180 chunks (23%), ~1 h 20 min left"             |
        | 42        | 180   | "00:00:30" | "BookTranslator / Hiob: 42/180 chunks (23%), ~less than 1 min left"        |
        | 42        | 180   | "00:20:00" | "BookTranslator / Hiob: 42/180 chunks (23%), ~20 min left"                 |
        | 42        | 180   | "26:05:00" | "BookTranslator / Hiob: 42/180 chunks (23%), ~26 h 5 min left"             |
        | 42        | 180   | "00:01:00" | "BookTranslator / Hiob: 42/180 chunks (23%), ~1 min left"                  |
        | 42        | 180   | "01:00:00" | "BookTranslator / Hiob: 42/180 chunks (23%), ~1 h 0 min left"              |
        | 42        | 180   | (null)     | "BookTranslator / Hiob: 42/180 chunks (23%)"                               |
        | 0         | 0     | (null)     | "BookTranslator / Hiob: 0/0 chunks"                                        |
        | 2         | 3     | (null)     | "BookTranslator / Hiob: 2/3 chunks (66%)"                                  |

    Scenario Outline: A job with a finish time shows it instead of the time left
      Given a job for "Hiob" in phase Translating
      And it has translated 42 of 180 chunks with "01:20:00" left
      And it will be done at <finish>
      When the tooltip is composed
      Then the tooltip lines are <text>

      Examples:
        | finish             | text                                                         |
        | "2026-12-07 14:35" | "BookTranslator / Hiob: 42/180 chunks (23%), done ~14:35"            |
        | "2026-12-08 02:10" | "BookTranslator / Hiob: 42/180 chunks (23%), done ~2026-12-08 02:10" |

    Scenario Outline: Without a job the engine state is shown
      Given the engine state is <engine>
      When the tooltip is composed
      Then the tooltip lines are <text>

      Examples:
        | engine  | text                              |
        | Off     | "BookTranslator"                  |
        | Running | "BookTranslator / Engine running" |
        | Failed  | "BookTranslator / Engine failed"  |

    Scenario Outline: Without a job the last outcome is shown
      Given the last job for "Hiob" <outcome> at <finished>
      When the tooltip is composed
      Then the tooltip lines are <text>

      Examples:
        | outcome   | finished           | text                                                 |
        | succeeded | "2026-12-07 06:12" | "BookTranslator / Finished Hiob at 06:12"            |
        | cancelled | "2026-12-07 06:12" | "BookTranslator / Stopped Hiob at 06:12"             |
        | failed    | "2026-12-07 06:12" | "BookTranslator / Hiob failed at 06:12"              |
        | succeeded | "2026-12-06 06:12" | "BookTranslator / Finished Hiob at 2026-12-06 06:12" |

    Scenario: The engine and the last outcome are shown together
      Given the engine state is Running
      And the last job for "Hiob" succeeded at "2026-12-07 06:12"
      When the tooltip is composed
      Then the tooltip lines are "BookTranslator / Engine running / Finished Hiob at 06:12"

    Scenario: A running job hides the engine, the queue and the last outcome
      Given a job for "Hiob" in phase StartingEngine
      And the engine state is Failed
      And the last job for "Hiob" failed at "2026-12-07 06:12"
      And the queue has 2 waiting books and is paused
      When the tooltip is composed
      Then the tooltip lines are "BookTranslator / Hiob: starting the engine"

    Scenario Outline: Without a job a scheduled queue shows its start time
      Given the queue has <waiting> waiting books and starts at <start>
      When the tooltip is composed
      Then the tooltip lines are <text>

      Examples:
        | waiting | start              | text                                                            |
        | 3       | "2026-12-07 23:00" | "BookTranslator / Queue starts at 23:00 · 3 waiting"            |
        | 1       | "2026-12-08 23:00" | "BookTranslator / Queue starts at 2026-12-08 23:00 · 1 waiting" |
        | 0       | "2026-12-07 23:00" | "BookTranslator"                                                |

    Scenario: Without a job a paused queue is shown
      Given the queue has 3 waiting books and is paused
      When the tooltip is composed
      Then the tooltip lines are "BookTranslator / Queue paused · 3 waiting"

    Scenario: A queue that nothing holds is not shown
      Given the queue has 3 waiting books and is not held
      When the tooltip is composed
      Then the tooltip lines are "BookTranslator"

    Scenario: The start time is written the same in every culture
      Given the system culture is "fi-FI"
      And the queue has 2 waiting books and starts at "2026-12-07 23:00"
      When the tooltip is composed
      Then the tooltip lines are "BookTranslator / Queue starts at 23:00 · 2 waiting"

    Scenario: The engine, the queue and the last outcome are shown in this order
      Given the engine state is Running
      And the queue has 2 waiting books and is paused
      And the last job for "Hiob" succeeded at "2026-12-07 06:12"
      When the tooltip is composed
      Then the tooltip lines are "BookTranslator / Engine running / Queue paused · 2 waiting / Finished Hiob at 06:12"

    Scenario Outline: The first line carries the short version when there is one
      Given the app version is <version>
      And the engine state is Running
      When the tooltip is composed
      Then the tooltip lines are <text>

      Examples:
        | version | text                                    |
        | "v1.10" | "BookTranslator v1.10 / Engine running" |
        | (null)  | "BookTranslator / Engine running"       |
        | "   "   | "BookTranslator / Engine running"       |

    Scenario: The version is named while a job runs
      Given the app version is "v1.10"
      And a job for "Hiob" in phase Stopping
      When the tooltip is composed
      Then the tooltip lines are "BookTranslator v1.10 / Hiob: stopping"

  Rule: Tray.TooltipLength
    The tray tooltip never exceeds 127 characters; only the book title is shortened.

    Scenario Outline: The title of a running job is shortened only as far as needed
      Given a job for <title> in phase Translating
      And it has translated 42 of 180 chunks with (null) left
      When the tooltip is composed
      Then the tooltip has 127 characters
      And the tooltip starts with "BookTranslator / x"
      And the tooltip ends with <end>

      Examples:
        | title            | end                       |
        | (200 characters) | "…: 42/180 chunks (23%)"  |
        | (91 characters)  | "x: 42/180 chunks (23%)"  |
        | (92 characters)  | "x…: 42/180 chunks (23%)" |

    Scenario Outline: The version counts toward the length, only the title is shortened
      Given the app version is "v1.10"
      And a job for <title> in phase Translating
      And it has translated 42 of 180 chunks with (null) left
      When the tooltip is composed
      Then the tooltip has 127 characters
      And the tooltip starts with "BookTranslator v1.10 / x"
      And the tooltip ends with <end>

      Examples:
        | title            | end                       |
        | (200 characters) | "…: 42/180 chunks (23%)"  |
        | (85 characters)  | "x: 42/180 chunks (23%)"  |
        | (86 characters)  | "x…: 42/180 chunks (23%)" |

    Scenario: A finish time on another day still fits, the title gives way
      Given a job for (200 characters) in phase Translating
      And it has translated 42 of 180 chunks with "26:05:00" left
      And it will be done at "2026-12-08 02:10"
      When the tooltip is composed
      Then the tooltip has 127 characters
      And the tooltip ends with "…: 42/180 chunks (23%), done ~2026-12-08 02:10"

    Scenario: A character of two units is never cut in half
      Given a job for (200 characters, emoji at 89) in phase Translating
      And it has translated 42 of 180 chunks with (null) left
      When the tooltip is composed
      Then the tooltip has 126 characters
      And the tooltip ends with "x…: 42/180 chunks (23%)"

    Scenario: A long title in the outcome line is shortened
      Given the engine state is Running
      And the last job for (200 characters) succeeded at "2026-12-07 06:12"
      When the tooltip is composed
      Then the tooltip has 127 characters
      And the tooltip starts with "BookTranslator / Engine running / Finished x"
      And the tooltip ends with "… at 06:12"
