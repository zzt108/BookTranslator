namespace BookTranslator.Core.Projects;

/// <summary>A further source of a string table project, stored under <c>source/supporting</c>.</summary>
/// <param name="Sha256">Of the content, lower-case hex; identifies the entry.</param>
public sealed record SupportingSource(string File, string Language, string Sha256);
