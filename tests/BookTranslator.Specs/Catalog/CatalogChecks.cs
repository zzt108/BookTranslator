using System.Text.RegularExpressions;

namespace SpecCatalog
{
    /// <summary>Pure consistency checks over a parsed catalog. Each message names file:line and the ID where there is one.</summary>
    public static class CatalogChecks
    {
        public static IReadOnlyList<string> All(FeatureCatalog catalog, IReadOnlyCollection<string> legacyRuleIds)
        {
            var problems = new List<string>();
            problems.AddRange(Structure(catalog));
            problems.AddRange(RuleIds(catalog));
            problems.AddRange(RuleStatus(catalog));
            problems.AddRange(SingleCatalog(catalog, legacyRuleIds));
            return problems;
        }

        /// <summary>Every feature file parses, and every scenario is inside a Rule (found while parsing).</summary>
        public static IReadOnlyList<string> Structure(FeatureCatalog catalog) => catalog.Problems;

        /// <summary>No rule ID is both in the legacy rules.md and in a feature file.</summary>
        public static IReadOnlyList<string> SingleCatalog(FeatureCatalog catalog, IReadOnlyCollection<string> legacyRuleIds)
        {
            return catalog.Rules
                .Where(r => legacyRuleIds.Contains(r.Id))
                .Select(r => $"{r.File}:{r.Line}: rule \"{r.Id}\" is also listed in .doc/rules.md.")
                .ToList();
        }

        /// <summary>@partial needs a scenario and a "Gaps:" line; @deprecated allows no scenarios.</summary>
        public static IReadOnlyList<string> RuleStatus(FeatureCatalog catalog)
        {
            var problems = new List<string>();

            foreach (var rule in catalog.Rules)
            {
                var where = $"{rule.File}:{rule.Line}: rule \"{rule.Id}\"";

                if (rule.Tags.Contains(FeatureRule.PartialTag))
                {
                    if (rule.ScenarioCount == 0)
                    {
                        problems.Add($"{where} is {FeatureRule.PartialTag} but has no scenario.");
                    }

                    if (rule.Gaps is null)
                    {
                        problems.Add($"{where} is {FeatureRule.PartialTag} but has no \"Gaps:\" line.");
                    }
                }

                if (rule.Tags.Contains(FeatureRule.DeprecatedTag) && rule.ScenarioCount > 0)
                {
                    problems.Add($"{where} is {FeatureRule.DeprecatedTag} but has scenarios.");
                }
            }

            return problems;
        }

        private static readonly Regex ValidRuleId = new(@"^[A-Z][A-Za-z0-9]*\.[A-Z][A-Za-z0-9]*$", RegexOptions.Compiled);

        /// <summary>Every rule is titled <c>&lt;Area&gt;.&lt;RuleName&gt;</c>, and the ID is unique across all files.</summary>
        public static IReadOnlyList<string> RuleIds(FeatureCatalog catalog)
        {
            var problems = new List<string>();

            foreach (var rule in catalog.Rules.Where(r => !ValidRuleId.IsMatch(r.Id)))
            {
                problems.Add($"{rule.File}:{rule.Line}: invalid rule ID \"{rule.Id}\" (expected <Area>.<RuleName>).");
            }

            var duplicates = catalog.Rules
                .Where(r => ValidRuleId.IsMatch(r.Id))
                .GroupBy(r => r.Id)
                .Where(g => g.Count() > 1);

            foreach (var group in duplicates)
            {
                var locations = string.Join(" and ", group.Select(r => $"{r.File}:{r.Line}"));
                problems.Add($"duplicate rule ID \"{group.Key}\": {locations}.");
            }

            return problems;
        }
    }
}
