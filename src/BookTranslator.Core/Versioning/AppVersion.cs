using System.Globalization;
using System.Reflection;

namespace BookTranslator.Core.Versioning;

/// <summary>The version of the app as it is shown.</summary>
public sealed record AppVersion(int Major, int Feature, DateTime UtcDate, string? Sha)
{
    public string Text => string.Create(CultureInfo.InvariantCulture, $"{ShortText} · {UtcDate:yyyy-MM-dd HH:mm} UTC");

    public string ShortText => string.Create(CultureInfo.InvariantCulture, $"v{Major}.{Feature}");

    public string FileVersion => VersionRules.FileVersion(Major, Feature, UtcDate);

    public static AppVersion From(int major, IEnumerable<string> markerFileNames, string? commitDateIso,
                                  DateTime buildUtc, string? sha) =>
        new(major, VersionRules.FeatureNumber(markerFileNames), VersionRules.UtcDate(commitDateIso, buildUtc),
            string.IsNullOrWhiteSpace(sha) ? null : sha);

    /// <summary>
    /// Reads what the build wrote into the assembly; null when it wrote nothing usable.
    /// Never throws on bad metadata: showing a version must not stop the start-up.
    /// </summary>
    public static AppVersion? FromAssembly(Assembly assembly)
    {
        var metadata = new Dictionary<string, string?>();
        foreach (var attribute in assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            metadata[attribute.Key] = attribute.Value;

        if (metadata.GetValueOrDefault("VersionMarkers") is not { } markers) return null;
        if (!int.TryParse(metadata.GetValueOrDefault("MajorVersion"), NumberStyles.None,
                          CultureInfo.InvariantCulture, out var major)) return null;

        VersionRules.TryParseDate(metadata.GetValueOrDefault("BuildDate"), out var built);
        return From(
            major,
            markers.Split(';', StringSplitOptions.RemoveEmptyEntries),
            metadata.GetValueOrDefault("CommitDate"),
            built.UtcDateTime,
            metadata.GetValueOrDefault("CommitSha"));
    }
}
