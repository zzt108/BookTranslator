using BookTranslator.Core.Books;
using BookTranslator.Core.Projects;

namespace BookTranslator.Core.Translation;

/// <summary>
/// The source's table of contents over the translation: translated labels, and targets as positions in the written
/// book (the chapter among the written ones, the paragraph in the written chapter).
/// </summary>
public static class OutputToc
{
    private sealed record Place(int Chapter, int Paragraph, string Text, bool IsTranslation);

    /// <summary>An entry whose chunk is not translated yet is left out.</summary>
    public static IReadOnlyList<TocEntry> Resolve(BookSource source, ChunkStore store)
    {
        if (source.Book.Toc is not { Count: > 0 } toc) return [];
        var (places, labels) = Read(source, store);

        var result = new List<TocEntry>();
        int own = 0;    // entries so far that are translated in the label chapter, in its order
        foreach (var entry in toc)
        {
            var original = source.Book.Chapters[entry.Chapter].Paragraphs[entry.Paragraph];
            bool ofTarget = BookSource.IsTargetText(entry.Label, original);
            int label = ofTarget ? -1 : own++;
            if (!places.TryGetValue((entry.Chapter, entry.Paragraph), out var place)) continue;
            result.Add(new TocEntry(
                ofTarget ? (place.IsTranslation ? FromParagraph(entry.Label, original, place.Text) : entry.Label)
                         : labels.GetValueOrDefault(label, entry.Label),
                entry.Level, place.Chapter, place.Paragraph));
        }
        return result;
    }

    /// <summary>Where each source paragraph went, and the translated labels by their index in the label chapter.</summary>
    private static (Dictionary<(int, int), Place> Places, Dictionary<int, string> Labels) Read(
        BookSource source, ChunkStore store)
    {
        var places = new Dictionary<(int, int), Place>();
        var labels = new Dictionary<int, string>();
        int written = 0;    // chapters written so far
        foreach (var chapter in source.Chunks.Where(c => store.Exists(c.Id)).GroupBy(c => c.Id.Chapter))
        {
            int offset = 0;
            foreach (var chunk in chapter)
            {
                var translated = ResponseCleaner.SplitParagraphs(store.Read(chunk.Id));
                var sources = source.ParagraphSources[chunk.Id];
                bool sameCount = translated.Count == sources.Count;
                for (int i = 0; i < sources.Count && translated.Count > 0; i++)
                {
                    if (sources[i] is not { } paragraph) continue;
                    if (chapter.Key == source.LabelChapter)
                    {
                        if (sameCount) labels[paragraph] = translated[i];
                        continue;
                    }
                    // With another paragraph count the target is the chunk's first paragraph, and its text is
                    // the translation of the target only when the target is that paragraph.
                    int at = sameCount ? i : 0;
                    places[(chapter.Key - 1, paragraph)] =
                        new Place(written, offset + at, translated[at], sameCount || i == 0);
                }
                offset += translated.Count;
            }
            if (chapter.Key < source.LabelChapter) written++;
        }
        return (places, labels);
    }

    /// <summary>The translated paragraph as a label, cut like the source label when that was cut.</summary>
    private static string FromParagraph(string label, string original, string translated)
    {
        var text = FootnoteMarks.Remove(translated).Trim();
        var wanted = FootnoteMarks.Remove(label).Trim();
        var ellipsis = wanted.EndsWith('…') ? "…" : wanted.EndsWith("...", StringComparison.Ordinal) ? "..." : null;
        // A paragraph that itself ends in an ellipsis was not cut.
        if (ellipsis is null || FootnoteMarks.Remove(original).Trim().Length <= wanted.Length) return text;

        int length = wanted.Length - ellipsis.Length;
        if (text.Length <= length) return text;
        if (char.IsHighSurrogate(text[length - 1])) length--;
        return text[..length].TrimEnd() + ellipsis;
    }
}
