namespace BookTranslator.Core.Languages;

public static class CefrLevels
{
    /// <summary>The short description the level selector shows.</summary>
    public static string Describe(CefrLevel level) => level switch
    {
        CefrLevel.A1 => "A1 – beginner: single words and set phrases",
        CefrLevel.A2 => "A2 – elementary: simple everyday sentences",
        CefrLevel.B1 => "B1 – intermediate: the main points of clear text",
        CefrLevel.B2 => "B2 – upper intermediate: everyday text without effort",
        CefrLevel.C1 => "C1 – advanced: demanding text, nuances too",
        CefrLevel.C2 => "C2 – near-native: everything, effortlessly",
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, null),
    };
}
