using BookTranslator.Core.Books;

namespace BookTranslator.Core.Languages;

public enum CefrLevel { A1, A2, B1, B2, C1, C2 }

public sealed record KnownLanguage(string Language, CefrLevel Level);

/// <summary>
/// The languages of the user: the native one and the others with their level. App-level, stored in
/// <c>settings.json</c>.
/// </summary>
public sealed record UserLanguages(string? Native, IReadOnlyList<KnownLanguage> Others)
{
    public static UserLanguages Empty { get; } = new(null, []);

    /// <summary>The native language, or one of the others at B2 or higher.</summary>
    public bool Reads(string language) => Rank(language) is not null;

    /// <summary>Lower is read better, the native language is 0; null for a language the user does not read.</summary>
    public int? Rank(string language)
    {
        if (Native is not null && Same(Native, language)) return 0;
        var known = Others.FirstOrDefault(o => Same(o.Language, language));
        return known is { Level: >= CefrLevel.B2 } ? CefrLevel.C2 - known.Level + 1 : null;
    }

    /// <summary>
    /// The profile with the names as the app writes them. Throws <see cref="InvalidOperationException"/> for a language
    /// the app does not offer or one named twice.
    /// </summary>
    public static UserLanguages Validate(string? native, IReadOnlyList<KnownLanguage> others)
    {
        var canonicalNative = string.IsNullOrWhiteSpace(native) ? null : Canonical(native);
        var result = new List<KnownLanguage>();
        foreach (var other in others)
        {
            var name = Canonical(other?.Language ?? "");
            if (!Enum.IsDefined(other!.Level)) throw new InvalidOperationException($"{name} has no known level.");
            if (name == canonicalNative)
                throw new InvalidOperationException($"{name} is already the native language.");
            if (result.Any(o => o.Language == name)) throw new InvalidOperationException($"{name} is listed twice.");
            result.Add(other with { Language = name });
        }
        return new UserLanguages(canonicalNative, result);
    }

    /// <summary>The name as the app writes it; throws for a language the app does not offer.</summary>
    internal static string Canonical(string language) =>
        LanguageCodes.Names.FirstOrDefault(name => Same(name, language))
        ?? throw new InvalidOperationException($"{language.Trim()} is not a language the app offers.");

    private static bool Same(string a, string b) =>
        string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}
