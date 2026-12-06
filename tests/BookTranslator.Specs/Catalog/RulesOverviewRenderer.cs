using System.Text;

namespace SpecCatalog
{
    /// <summary>Renders the rules overview Markdown from a catalog: "\n" line endings, deterministic order.</summary>
    public static class RulesOverviewRenderer
    {
        public const string UpdateEnvironmentVariable = "UPDATE_RULES_OVERVIEW";

        public static string Render(FeatureCatalog catalog)
        {
            var sb = new StringBuilder();
            sb.Append("# Rules overview\n\n");
            sb.Append($"Generated from the feature files. Do not edit by hand: run the tests with {UpdateEnvironmentVariable}=1 to regenerate.\n\n");
            sb.Append(Totals(catalog.Rules));

            var areas = catalog.Rules
                .GroupBy(r => Area(r.Id))
                .ToList();                       // GroupBy keeps first-occurrence order

            foreach (var area in areas)
            {
                sb.Append($"\n## {Escape(area.Key)}\n\n");
                sb.Append("| ID | Rule | Status | Scenarios | Cases | Gaps | Feature |\n");
                sb.Append("|---|---|---|---|---|---|---|\n");

                foreach (var rule in area)
                {
                    var cells = new[]
                    {
                        Escape(rule.Id),
                        Escape(rule.Wording),
                        StatusCell(rule),
                        rule.ScenarioCount.ToString(),
                        rule.CaseCount.ToString(),
                        Escape(rule.Gaps ?? ""),
                        Escape(rule.File)
                    };
                    sb.Append("| ").Append(string.Join(" | ", cells)).Append(" |\n");
                }
            }

            return sb.ToString();
        }

        private static string Totals(IReadOnlyList<FeatureRule> rules)
        {
            int Count(RuleCoverage c) => rules.Count(r => r.Coverage == c);
            return $"✅ {Count(RuleCoverage.Tested)} · ◐ {Count(RuleCoverage.Partial)} · ❌ {Count(RuleCoverage.Untested)} · ⛔ {Count(RuleCoverage.Deprecated)} · 🐞 {rules.Count(r => r.HasDefect)}\n";
        }

        private static string StatusCell(FeatureRule rule)
        {
            var symbol = rule.Coverage switch
            {
                RuleCoverage.Tested => "✅",
                RuleCoverage.Partial => "◐",
                RuleCoverage.Deprecated => "⛔",
                _ => "❌"
            };
            return rule.HasDefect ? $"{symbol} 🐞" : symbol;
        }

        private static string Area(string id)
        {
            var dot = id.IndexOf('.');
            return dot > 0 ? id[..dot] : id;
        }

        private static string Escape(string text) => text.Replace("|", "\\|");
    }
}
