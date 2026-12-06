using Reqnroll;

namespace SpecCatalog
{
    [Binding]
    public sealed class MetaSteps(MetaScenarioState state)
    {
        [Given("a feature file {} containing:")]
        public void GivenFeatureFile(TextArg path, string text)
        {
            state.Sources.Add(new FeatureSource(path.Value ?? "", text));
        }

        [Given("rules.md contains the rule {}")]
        public void GivenRulesMdContains(TextArg id)
        {
            state.LegacyRuleIds.Add(id.Value ?? "");
        }

        [Given("the repository feature files and rules.md")]
        public void GivenRepositoryFiles()
        {
            state.Sources.AddRange(RepoFiles.LoadFeatures());
            state.LegacyRuleIds.AddRange(RepoFiles.ReadLegacyRuleIds());
        }

        [When("the feature catalog is checked")]
        public void WhenCatalogIsChecked()
        {
            state.Catalog = FeatureRuleCatalog.Parse(state.Sources);
            state.Problems = CatalogChecks.All(state.Catalog, state.LegacyRuleIds);
        }

        [Then("rule {} has status {}")]
        public void ThenRuleHasStatus(TextArg id, string expected)
        {
            state.Catalog.Should().NotBeNull();
            var rule = state.Catalog.Rules.Should().ContainSingle(r => r.Id == id.Value).Which;
            var actual = rule.Coverage.ToString().ToLowerInvariant() + (rule.HasDefect ? "+defect" : "");
            actual.Should().Be(expected);
        }

        [When("the overview is rendered")]
        public void WhenOverviewIsRendered()
        {
            state.Overview = RulesOverviewRenderer.Render(FeatureRuleCatalog.Parse(state.Sources));
        }

        // A doc string cannot express the final newline, so the step adds exactly one to the expected text.
        [Then("the overview is:")]
        public void ThenOverviewIs(string docString)
        {
            state.Overview.Should().NotBeNull();
            var expected = docString.Replace("\r\n", "\n") + "\n";
            state.Overview.Should().Be(expected);
        }

        [Then("the committed overview is current")]
        public void ThenCommittedOverviewIsCurrent()
        {
            state.Overview.Should().NotBeNull();
            var rendered = state.Overview.Replace("\r\n", "\n");

            if (Environment.GetEnvironmentVariable(RulesOverviewRenderer.UpdateEnvironmentVariable) == "1")
            {
                File.WriteAllText(RepoFiles.OverviewPath, rendered, new System.Text.UTF8Encoding(false));
                return;
            }

            var committed = File.Exists(RepoFiles.OverviewPath)
                ? File.ReadAllText(RepoFiles.OverviewPath).Replace("\r\n", "\n")
                : null;

            // Passed as a format argument ("{0}"): the message contains braces, which would break format parsing.
            var because = $"{RepoFiles.OverviewPath} is " + (committed is null ? "missing" : "out of date") +
                $". Regenerate it with: $env:{RulesOverviewRenderer.UpdateEnvironmentVariable}=1; " +
                $"try {{ dotnet test {RepoFiles.SpecsProject} }} finally {{ Remove-Item Env:{RulesOverviewRenderer.UpdateEnvironmentVariable} }}";
            committed.Should().Be(rendered, "{0}", because);
        }

        [Then("there are no problems")]
        public void ThenNoProblems()
        {
            // Asserted on the joined string, not the collection: a collection message may shorten long items,
            // and the problems must be readable in full.
            string.Join(Environment.NewLine, state.Problems).Should().BeEmpty("there should be no problems");
        }

        [Then("the problems are:")]
        public void ThenProblemsAre(DataTable table)
        {
            var expected = table.Rows.Select(r => r["problem"]).OrderBy(p => p, StringComparer.Ordinal).ToList();
            var actual = state.Problems.OrderBy(p => p, StringComparer.Ordinal).ToList();
            actual.Should().Equal(expected);
        }
    }
}
