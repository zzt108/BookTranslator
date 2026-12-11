namespace BookTranslator.Core.StringTables;

/// <summary>
/// For every distinct primary text, the text each supporting source has for it: that of the first id with this primary
/// text, in the primary file's order. Null when the source lacks the id, its text has no letter, or its structural
/// tokens differ from the primary text's.
/// </summary>
public sealed class SupportingTexts
{
    private readonly Dictionary<string, string?[]> _texts;

    private SupportingTexts(Dictionary<string, string?[]> texts) => _texts = texts;

    /// <param name="supporting">In the order of the project's list.</param>
    public static SupportingTexts Build(
        StringTableDocument primary, IReadOnlyList<StringTableDocument> supporting, TokenRules rules)
    {
        var byId = supporting
            .Select(d => d.Units.ToDictionary(u => u.Id, u => u.Text, StringComparer.Ordinal))
            .ToList();
        var texts = new Dictionary<string, string?[]>(StringComparer.Ordinal);
        foreach (var unit in primary.Units)
        {
            if (texts.ContainsKey(unit.Text)) continue;
            texts.Add(unit.Text, byId.Select(source => Usable(unit, source, rules)).ToArray());
        }
        return new SupportingTexts(texts);
    }

    /// <summary>One entry per supporting source, in their order.</summary>
    public IReadOnlyList<string?> For(string primaryText) => _texts[primaryText];

    private static string? Usable(StringUnit primary, Dictionary<string, string> source, TokenRules rules) =>
        source.TryGetValue(primary.Id, out var text)
        && TokenCheck.HasLetter(rules, text)
        && TokenCheck.Check(rules, primary.Text, text).Failure is null
            ? text
            : null;
}
