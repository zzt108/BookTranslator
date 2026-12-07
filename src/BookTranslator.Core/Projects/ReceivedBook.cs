namespace BookTranslator.Core.Projects;

/// <summary>A book copied into <c>&lt;projects root&gt;\.incoming\&lt;Id&gt;\&lt;FileName&gt;</c>, not yet a project.</summary>
public sealed record ReceivedBook(string Id, string FileName, string Sha256);
