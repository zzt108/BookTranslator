Feature: Meta

  Rule: Meta.FeatureStructure
    Every feature file parses, and every scenario is inside a `Rule:`.

    Scenario: A scenario outside a Rule is reported with file and line
      Given a feature file "A.feature" containing:
        """
        Feature: X
          Scenario: S
            Given a step
        """
      When the feature catalog is checked
      Then the problems are:
        | problem                                          |
        | A.feature:2: scenario "S" is not inside a Rule.  |

    Scenario: A file that is not valid Gherkin is reported with file and line
      Given a feature file "A.feature" containing:
        """
        Bogus
        """
      When the feature catalog is checked
      Then the problems are:
        | problem                          |
        | A.feature:1: not valid Gherkin. |

    Scenario: A well-formed file has no problem
      Given a feature file "A.feature" containing:
        """
        Feature: X
          Rule: Area.Name
            A rule.

            Scenario: S
              Given a step
        """
      When the feature catalog is checked
      Then there are no problems

  Rule: Meta.FeatureRuleIds
    Every `Rule:` in the feature files is titled with an ID `<Area>.<RuleName>`, unique across all feature files.

    Scenario: The same ID in two files is one problem naming both places
      Given a feature file "A.feature" containing:
        """
        Feature: X
          Rule: Status.X
            A rule.
        """
      And a feature file "B.feature" containing:
        """
        Feature: Y
          Rule: Status.X
            Another rule.
        """
      When the feature catalog is checked
      Then the problems are:
        | problem                                                   |
        | duplicate rule ID "Status.X": A.feature:2 and B.feature:2. |

    Scenario: A title that is not an ID is reported
      Given a feature file "A.feature" containing:
        """
        Feature: X
          Rule: rejecting stamps
            A rule.
        """
      When the feature catalog is checked
      Then the problems are:
        | problem                                                                          |
        | A.feature:2: invalid rule ID "rejecting stamps" (expected <Area>.<RuleName>). |

    Scenario: A valid, unique ID has no problem
      Given a feature file "A.feature" containing:
        """
        Feature: X
          Rule: Status.X
            A rule.
        """
      When the feature catalog is checked
      Then there are no problems

  Rule: Meta.RuleStatusDerived
    A rule with scenarios is ✅, one without is ❌; `@partial` makes it ◐ and requires at least one scenario and a `Gaps:` line; `@deprecated` makes it ⛔ and allows no scenarios; `@defect` adds 🐞.

    Scenario: A rule with a scenario is tested
      Given a feature file "A.feature" containing:
        """
        Feature: X
          Rule: Area.Name
            A rule.

            Scenario: S
              Given a step
        """
      When the feature catalog is checked
      Then rule "Area.Name" has status tested
      And there are no problems

    Scenario: A rule with only a description is untested
      Given a feature file "A.feature" containing:
        """
        Feature: X
          Rule: Area.Name
            A rule.
        """
      When the feature catalog is checked
      Then rule "Area.Name" has status untested
      And there are no problems

    Scenario: A partial rule with a scenario and a Gaps line is partial
      Given a feature file "A.feature" containing:
        """
        Feature: X
          @partial
          Rule: Area.Name
            A rule.
            Gaps: the empty case

            Scenario: S
              Given a step
        """
      When the feature catalog is checked
      Then rule "Area.Name" has status partial
      And there are no problems

    Scenario: A partial rule without a Gaps line is a problem
      Given a feature file "A.feature" containing:
        """
        Feature: X
          @partial
          Rule: Area.Name
            A rule.

            Scenario: S
              Given a step
        """
      When the feature catalog is checked
      Then the problems are:
        | problem |
        | A.feature:3: rule "Area.Name" is @partial but has no "Gaps:" line. |

    Scenario: A partial rule without a scenario is a problem
      Given a feature file "A.feature" containing:
        """
        Feature: X
          @partial
          Rule: Area.Name
            A rule.
            Gaps: everything
        """
      When the feature catalog is checked
      Then the problems are:
        | problem |
        | A.feature:3: rule "Area.Name" is @partial but has no scenario. |

    Scenario: A deprecated rule with a scenario is a problem
      Given a feature file "A.feature" containing:
        """
        Feature: X
          @deprecated
          Rule: Area.Name
            A rule.

            Scenario: S
              Given a step
        """
      When the feature catalog is checked
      Then the problems are:
        | problem |
        | A.feature:3: rule "Area.Name" is @deprecated but has scenarios. |

    Scenario: A deprecated rule without scenarios is deprecated
      Given a feature file "A.feature" containing:
        """
        Feature: X
          @deprecated
          Rule: Area.Name
            A rule.
        """
      When the feature catalog is checked
      Then rule "Area.Name" has status deprecated
      And there are no problems

    Scenario: A defect tag adds to the status
      Given a feature file "A.feature" containing:
        """
        Feature: X
          @defect
          Rule: Area.Name
            A rule.

            Scenario: S
              Given a step
        """
      When the feature catalog is checked
      Then rule "Area.Name" has status tested+defect
      And there are no problems

    Scenario: An unknown tag is ignored
      Given a feature file "A.feature" containing:
        """
        Feature: X
          @wip
          Rule: Area.Name
            A rule.

            Scenario: S
              Given a step
        """
      When the feature catalog is checked
      Then rule "Area.Name" has status tested
      And there are no problems

  Rule: Meta.SingleCatalog
    No rule ID is both in `.doc/rules.md` and in a feature file.

    Scenario: An ID in both places is reported
      Given rules.md contains the rule "Status.RowColor"
      And a feature file "A.feature" containing:
        """
        Feature: X
          Rule: Status.RowColor
            A rule.
        """
      When the feature catalog is checked
      Then the problems are:
        | problem                                                        |
        | A.feature:2: rule "Status.RowColor" is also listed in .doc/rules.md. |

    Scenario: Disjoint IDs have no problem
      Given rules.md contains the rule "Import.NewJobDefaults"
      And a feature file "A.feature" containing:
        """
        Feature: X
          Rule: Status.RowColor
            A rule.
        """
      When the feature catalog is checked
      Then there are no problems

    Scenario: The repository has no problems
      Given the repository feature files and rules.md
      When the feature catalog is checked
      Then there are no problems

  @partial
  Rule: Meta.OverviewCurrent
    `.doc/rules-overview.md` equals the overview rendered from the feature files (line endings ignored); `UPDATE_RULES_OVERVIEW=1` rewrites it.
    Gaps: the UPDATE_RULES_OVERVIEW rewrite, the stale or missing file message and the line-ending normalisation are checked by hand only.

    Scenario: The overview lists tested and untested rules with counts and escapes the pipe
      Given a feature file "A.feature" containing:
        """
        Feature: X
          Rule: A.Tested
            Covers a | b.

            Scenario Outline: S
              Given a step <n>

              Examples:
                | n |
                | 1 |
                | 2 |
                | 3 |

          Rule: A.Missing
            Nothing yet.
        """
      When the overview is rendered
      Then the overview is:
        """
        # Rules overview

        Generated from the feature files. Do not edit by hand: run the tests with UPDATE_RULES_OVERVIEW=1 to regenerate.

        ✅ 1 · ◐ 0 · ❌ 1 · ⛔ 0 · 🐞 0

        ## A

        | ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
        |---|---|---|---|---|---|---|
        | A.Tested | Covers a \| b. | ✅ | 1 | 3 |  | A.feature |
        | A.Missing | Nothing yet. | ❌ | 0 | 0 |  | A.feature |
        """

    Scenario: The overview shows partial, deprecated and defect rules per area
      Given a feature file "B.feature" containing:
        """
        Feature: Y
          @partial
          Rule: B.Part
            Partly covered.
            Gaps: the empty case

            Scenario: S
              Given a step

          @deprecated
          Rule: B.Old
            Retired.

          @defect
          Rule: B.Bug
            Known to be wrong.

            Scenario: T
              Given a step
        """
      When the overview is rendered
      Then the overview is:
        """
        # Rules overview

        Generated from the feature files. Do not edit by hand: run the tests with UPDATE_RULES_OVERVIEW=1 to regenerate.

        ✅ 1 · ◐ 1 · ❌ 0 · ⛔ 1 · 🐞 1

        ## B

        | ID | Rule | Status | Scenarios | Cases | Gaps | Feature |
        |---|---|---|---|---|---|---|
        | B.Part | Partly covered. | ◐ | 1 | 1 | the empty case | B.feature |
        | B.Old | Retired. | ⛔ | 0 | 0 |  | B.feature |
        | B.Bug | Known to be wrong. | ✅ 🐞 | 1 | 1 |  | B.feature |
        """

    Scenario: The committed overview is current
      Given the repository feature files and rules.md
      When the overview is rendered
      Then the committed overview is current
