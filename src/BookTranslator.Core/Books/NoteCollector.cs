using System.Text;

namespace BookTranslator.Core.Books;

/// <summary>
/// Numbers the note references through the book, moves each note to the end of the referring chapter and drops the
/// chapters left without paragraphs. A block's loose notes (no mark in the text) follow its own notes, numbered on.
/// </summary>
internal static class NoteCollector
{
    /// <summary><c>Positions</c> says where each block that stayed in place ended up: 0-based chapter and paragraph.</summary>
    public static (List<Chapter> Chapters, Dictionary<SourceBlock, (int Chapter, int Paragraph)> Positions) Collect(
        IEnumerable<IReadOnlyList<SourceBlock>> chapters, IReadOnlyDictionary<string, string> notes)
    {
        var source = chapters.ToList();
        var referenced = source.SelectMany(c => c).Where(b => b.NoteKey is null)
            .SelectMany(b => b.References)
            .ToHashSet(StringComparer.Ordinal);

        var result = new List<Chapter>();
        var positions = new Dictionary<SourceBlock, (int, int)>();
        int number = 0;
        foreach (var chapter in source)
        {
            var paragraphs = new List<string>();
            var collected = new List<string>();
            foreach (var block in chapter)
            {
                // A referenced note body is written where it is referred to, not here.
                if (block.NoteKey is { } own && referenced.Contains(own)) continue;
                string? Number(string key)
                {
                    var note = Clean(notes.GetValueOrDefault(key) ?? "");
                    if (note.Length == 0) return null;
                    var mark = FootnoteMarks.Mark(++number);
                    collected.Add($"{mark} {note}");
                    return mark;
                }
                var text = Resolve(block, Number);
                // A loose note has no mark in the text: only its body is written, after the block's own notes.
                foreach (var loose in block.LooseNotes) Number(loose);
                if (text.Length == 0) continue;
                positions[block] = (result.Count, paragraphs.Count);
                paragraphs.Add(text);
            }
            paragraphs.AddRange(collected);
            if (paragraphs.Count > 0) result.Add(new Chapter(paragraphs));
        }
        return (result, positions);
    }

    /// <summary>The text without its reference slots, for a label or a note.</summary>
    public static string Clean(string text) => text.Replace(SourceBlock.ReferenceSlot.ToString(), "").Trim();

    /// <summary>Replaces each reference slot by its mark, with no space before it.</summary>
    private static string Resolve(SourceBlock block, Func<string, string?> markOf)
    {
        var text = new StringBuilder();
        int reference = 0;
        foreach (var c in block.Text)
        {
            if (c != SourceBlock.ReferenceSlot)
            {
                text.Append(c);
                continue;
            }
            // A note body's own references (its back link) and a reference to a missing note leave nothing.
            var mark = block.NoteKey is null && reference < block.References.Count
                ? markOf(block.References[reference++])
                : null;
            if (mark is null) continue;
            while (text.Length > 0 && text[^1] == ' ') text.Length--;
            text.Append(mark);
        }
        return text.ToString().Trim();
    }
}
