using System.Text.RegularExpressions;

namespace SpecCatalog
{
    /// <summary>
    /// The only place that touches the repository's file system: finds the repo root, loads the
    /// feature files and reads the rule IDs of the legacy <c>.doc/rules.md</c>.
    /// Project-owned: copied once, then edited (the four constants below).
    /// </summary>
    public static class RepoFiles
    {
        /// <summary>A file that exists only in the repository root (solution file, .git folder marker file, ...).</summary>
        private const string RootMarker = "BookTranslator.slnx";

        /// <summary>Name of the specs project (folder and project name); used in the regenerate hint.</summary>
        public const string SpecsProject = "tests/BookTranslator.Specs";

        private static readonly string[] FeaturesPath = [SpecsProject, "Features"];
        private static readonly string[] OverviewPathParts = [".doc", "rules-overview.md"];
        private static readonly string[] LegacyRulesPathParts = [".doc", "rules.md"];

        private static readonly Regex LegacyRuleRow =
            new(@"^\|\s*([A-Z][A-Za-z0-9]*\.[A-Z][A-Za-z0-9]*)\s*\|", RegexOptions.Compiled);

        private static readonly Lazy<string> root = new(FindRoot);

        /// <summary>The folder holding <see cref="RootMarker"/>, found by walking up from the test output folder.</summary>
        public static string Root => root.Value;

        public static string FeaturesFolder => Path.Combine([Root, .. FeaturesPath]);

        public static string RulesMdPath => Path.Combine([Root, .. LegacyRulesPathParts]);

        public static string OverviewPath => Path.Combine([Root, .. OverviewPathParts]);

        /// <summary>All feature files, ordered by path, identified relative to the Features folder (forward slashes).</summary>
        public static IReadOnlyList<FeatureSource> LoadFeatures()
        {
            return Directory.EnumerateFiles(FeaturesFolder, "*.feature", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(FeaturesFolder, path).Replace('\\', '/'))
                .OrderBy(relative => relative, StringComparer.Ordinal)
                .Select(relative => new FeatureSource(
                    relative,
                    File.ReadAllText(Path.Combine(FeaturesFolder, relative))))
                .ToList();
        }

        /// <summary>IDs in the first cell of the tables in the legacy <c>.doc/rules.md</c>; empty when the project has none.</summary>
        public static IReadOnlyCollection<string> ReadLegacyRuleIds()
        {
            if (!File.Exists(RulesMdPath))
            {
                return [];
            }

            return File.ReadLines(RulesMdPath)
                .Select(line => LegacyRuleRow.Match(line))
                .Where(m => m.Success)
                .Select(m => m.Groups[1].Value)
                .ToList();
        }

        private static string FindRoot()
        {
            var start = AppContext.BaseDirectory;
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, RootMarker)))
                {
                    return dir.FullName;
                }
            }

            throw new InvalidOperationException(
                $"Repository root not found: no folder above <{start}> contains {RootMarker}.");
        }
    }
}
