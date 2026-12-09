// Compiled twice: into BookTranslator.Core, and as the source of the build task in Directory.Build.props
// (RoslynCodeTaskFactory). The latter gets no ImplicitUsings and no Nullable from the props, and may run on
// .NET Framework MSBuild: keep the explicit header and use only APIs that exist there.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
#if !BOOKTRANSLATOR_CORE
using Microsoft.Build.Framework;
#endif

namespace BookTranslator.Core.Versioning
{
    public static class VersionRules
    {
        private const string MarkerPrefix = "pr-";

        /// <summary>The highest N among the names "pr-&lt;N&gt;", 0 when there is none.</summary>
        public static int FeatureNumber(IEnumerable<string> fileNames)
        {
            var highest = 0;
            foreach (var name in fileNames)
            {
                if (name.StartsWith(MarkerPrefix, StringComparison.Ordinal)
                    && int.TryParse(name.Substring(MarkerPrefix.Length), NumberStyles.None,
                        CultureInfo.InvariantCulture, out var number))
                {
                    highest = Math.Max(highest, number);
                }
            }
            return highest;
        }

        /// <summary>Parses git's strict ISO date.</summary>
        public static bool TryParseDate(string? iso, out DateTimeOffset date) =>
            DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out date);

        /// <summary>The commit date in UTC, or <paramref name="buildUtc"/> without a usable one; seconds cut.</summary>
        public static DateTime UtcDate(string? commitDateIso, DateTime buildUtc)
        {
            var date = TryParseDate(commitDateIso, out var commit) ? commit.UtcDateTime : buildUtc;
            return new DateTime(date.Year, date.Month, date.Day, date.Hour, date.Minute, 0, DateTimeKind.Utc);
        }

        public static string FileVersion(int major, int feature, DateTime utc) =>
            string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}.{3}",
                major, feature, utc.Year % 100 * 1000 + utc.DayOfYear, utc.Hour * 100 + utc.Minute);
    }

#if !BOOKTRANSLATOR_CORE
    /// <summary>Turns the markers and the commit date into the version properties of the build.</summary>
    public sealed class BookTranslatorVersionTask : Microsoft.Build.Utilities.Task
    {
        [Required]
        public int MajorVersion { get; set; }

        public string[] Markers { get; set; } = new string[0];

        public string CommitDate { get; set; } = "";

        [Output]
        public string Version { get; private set; } = "";

        [Output]
        public string FileVersion { get; private set; } = "";

        [Output]
        public string InformationalVersion { get; private set; } = "";

        /// <summary>Set only when the commit date is not usable.</summary>
        [Output]
        public string BuildDate { get; private set; } = "";

        public override bool Execute()
        {
            var now = DateTime.UtcNow;
            var feature = VersionRules.FeatureNumber(Markers);
            InformationalVersion = string.Format(CultureInfo.InvariantCulture, "{0}.{1}", MajorVersion, feature);
            Version = InformationalVersion + ".0";
            FileVersion = VersionRules.FileVersion(MajorVersion, feature, VersionRules.UtcDate(CommitDate, now));
            if (!VersionRules.TryParseDate(CommitDate, out _))
            {
                BuildDate = now.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            }
            return true;
        }
    }
#endif
}
