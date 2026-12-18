namespace BookTranslator.Core.Books;

/// <summary>
/// Blocks with heading levels become chapters and a table of contents (DOCX, Markdown, PDF). <c>Positions</c> says
/// where each block that stayed in place ended up (see <see cref="NoteCollector.Collect"/>).
/// </summary>
internal static class HeadingChapters
{
    public static (List<Chapter> Chapters, List<TocEntry> Toc, Dictionary<SourceBlock, (int Chapter, int Paragraph)> Positions)
        Build(
        IReadOnlyList<SourceBlock> blocks, IReadOnlyDictionary<string, string> notes)
    {
        var used = blocks.Where(b => b.Text.Length > 0).ToList();
        int top = used.Where(b => b.HeadingLevel > 0).Select(b => b.HeadingLevel).DefaultIfEmpty(0).Min();

        var split = new List<List<SourceBlock>>();
        foreach (var block in used)
        {
            if (split.Count == 0 || (top > 0 && block.HeadingLevel == top)) split.Add([]);
            split[^1].Add(block);
        }

        var (chapters, positions) = NoteCollector.Collect(split, notes);
        var toc = new List<TocEntry>();
        foreach (var block in used.Where(b => b.HeadingLevel > 0))
        {
            var label = NoteCollector.Clean(block.Text);
            if (label.Length > 0 && positions.TryGetValue(block, out var at))
                toc.Add(new TocEntry(label, block.HeadingLevel, at.Chapter, at.Paragraph));
        }
        return (chapters, toc, positions);
    }
}
