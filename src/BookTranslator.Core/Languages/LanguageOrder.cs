namespace BookTranslator.Core.Languages;

/// <summary>
/// The order of every language selector: the native language, the user's other languages from the highest level down,
/// then the rest. Equal levels and the rest are alphabetical.
/// </summary>
public static class LanguageOrder
{
    public static IReadOnlyList<string> For(UserLanguages languages, IReadOnlyList<string> names) => names
        .OrderBy(name => Group(languages, name))
        .ThenBy(name => name, StringComparer.Ordinal)
        .ToList();

    // 0: native; 1..6: C2 down to A1; 7: not one of the user's languages
    private static int Group(UserLanguages languages, string name)
    {
        if (Same(languages.Native, name)) return 0;
        var known = languages.Others.FirstOrDefault(o => Same(o.Language, name));
        return known is null ? 7 : CefrLevel.C2 - known.Level + 1;
    }

    private static bool Same(string? a, string b) =>
        string.Equals(a?.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}
