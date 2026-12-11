namespace BookTranslator.Core.Books;

/// <summary>The languages the UI offers, by their English name, with their ISO 639-1 code.</summary>
public static class LanguageCodes
{
    public const string Undetermined = "und";

    private static readonly Dictionary<string, string> Codes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Chinese"] = "zh",
        ["Czech"] = "cs",
        ["Danish"] = "da",
        ["Dutch"] = "nl",
        ["English"] = "en",
        ["French"] = "fr",
        ["German"] = "de",
        ["Hungarian"] = "hu",
        ["Italian"] = "it",
        ["Polish"] = "pl",
        ["Portuguese"] = "pt",
        ["Romanian"] = "ro",
        ["Russian"] = "ru",
        ["Slovak"] = "sk",
        ["Spanish"] = "es",
    };

    public static IReadOnlyList<string> Names { get; } = Codes.Keys.Order(StringComparer.Ordinal).ToList();

    public static string For(string language) => Codes.GetValueOrDefault(language.Trim(), Undetermined);
}
