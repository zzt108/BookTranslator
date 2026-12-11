namespace BookTranslator.Core.Books;

/// <summary>
/// One paragraph of a source before it is placed in a chapter. A class, not a record: a table of contents entry
/// follows the block itself to its final position.
/// </summary>
internal sealed class SourceBlock(string text, int headingLevel = 0)
{
    /// <summary>Stands in <see cref="Text"/> where the n-th reference of <see cref="References"/> belongs.</summary>
    public const char ReferenceSlot = (char)0xE000;

    public string Text { get; set; } = text;

    /// <summary>1 for the top heading; 0 for a plain paragraph.</summary>
    public int HeadingLevel { get; } = headingLevel;

    /// <summary>The keys of the notes the block refers to, in reading order.</summary>
    public List<string> References { get; } = [];

    /// <summary>Set when the block is part of a note body that stands in the text (EPUB).</summary>
    public string? NoteKey { get; set; }
}
