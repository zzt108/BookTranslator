namespace BookTranslator.Core.StringTables;

/// <summary>One translatable text of a string table, under its id.</summary>
public sealed record StringUnit(string Id, string Text);

/// <summary>
/// A string table as its format read it. <paramref name="Layout"/> is the adapter's own: what it needs to write the
/// file as it was.
/// </summary>
public sealed record StringTableDocument(IReadOnlyList<StringUnit> Units, object? Layout);

/// <summary>The file is not a string table this app can translate; the message says why.</summary>
public sealed class InvalidStringTableException(string message) : Exception(message);
