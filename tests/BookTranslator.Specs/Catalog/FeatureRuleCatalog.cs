using Gherkin;
using Gherkin.Ast;

namespace SpecCatalog
{
    /// <summary>A feature file as text, identified by its path relative to the Features folder.</summary>
    public sealed record FeatureSource(string RelativePath, string Text);

    /// <summary>One <c>Rule:</c> block: its ID (the title), description, tags and scenario counts.</summary>
    public sealed record FeatureRule(
        string Id,
        string File,
        int Line,
        IReadOnlyList<string> Tags,
        IReadOnlyList<string> DescriptionLines,
        int ScenarioCount,
        int CaseCount)
    {
        public const string PartialTag = "@partial";
        public const string DefectTag = "@defect";
        public const string DeprecatedTag = "@deprecated";
        private const string GapsPrefix = "Gaps:";

        /// <summary>Derived: scenarios give Tested, none give Untested; @partial and @deprecated override.</summary>
        public RuleCoverage Coverage =>
            Tags.Contains(DeprecatedTag) ? RuleCoverage.Deprecated
            : Tags.Contains(PartialTag) ? RuleCoverage.Partial
            : ScenarioCount > 0 ? RuleCoverage.Tested
            : RuleCoverage.Untested;

        public bool HasDefect => Tags.Contains(DefectTag);

        /// <summary>Text after "Gaps:" in the description, or null when there is none.</summary>
        public string? Gaps
        {
            get
            {
                var line = DescriptionLines.FirstOrDefault(l => l.StartsWith(GapsPrefix, StringComparison.Ordinal));
                var text = line?[GapsPrefix.Length..].Trim();
                return string.IsNullOrEmpty(text) ? null : text;
            }
        }

        /// <summary>The description without the Gaps line, joined with spaces.</summary>
        public string Wording => string.Join(" ",
            DescriptionLines.Where(l => !l.StartsWith(GapsPrefix, StringComparison.Ordinal)));
    }

    public enum RuleCoverage { Tested, Partial, Untested, Deprecated }

    public sealed record FeatureCatalog(IReadOnlyList<FeatureRule> Rules, IReadOnlyList<string> Problems);

    /// <summary>Reads the rule catalog out of feature files with the same Gherkin parser Reqnroll uses.</summary>
    public static class FeatureRuleCatalog
    {
        public static FeatureCatalog Parse(IEnumerable<FeatureSource> sources)
        {
            var rules = new List<FeatureRule>();
            var problems = new List<string>();

            foreach (var source in sources)
            {
                GherkinDocument document;
                try
                {
                    document = new Parser().Parse(new StringReader(source.Text));
                }
                catch (ParserException ex)
                {
                    var line = (ex as CompositeParserException)?.Errors.FirstOrDefault()?.Location?.Line
                               ?? ex.Location?.Line ?? 0;
                    problems.Add($"{source.RelativePath}:{line}: not valid Gherkin.");
                    continue;
                }

                if (document.Feature is null)
                {
                    continue;
                }

                foreach (var child in document.Feature.Children)
                {
                    switch (child)
                    {
                        case Scenario scenario:
                            problems.Add($"{source.RelativePath}:{scenario.Location.Line}: scenario \"{scenario.Name}\" is not inside a Rule.");
                            break;
                        case Rule rule:
                            rules.Add(ToFeatureRule(source.RelativePath, rule));
                            break;
                    }
                }
            }

            return new FeatureCatalog(rules, problems);
        }

        private static FeatureRule ToFeatureRule(string file, Rule rule)
        {
            var scenarios = rule.Children.OfType<Scenario>().ToList();
            var cases = scenarios.Sum(s => s.Examples.Any()
                ? s.Examples.Sum(e => e.TableBody.Count())
                : 1);

            var description = (rule.Description ?? "")
                .Split('\n')
                .Select(l => l.Trim())
                .Where(l => l.Length > 0)
                .ToList();

            return new FeatureRule(
                rule.Name,
                file,
                rule.Location.Line,
                rule.Tags.Select(t => t.Name).ToList(),
                description,
                scenarios.Count,
                cases);
        }
    }
}
