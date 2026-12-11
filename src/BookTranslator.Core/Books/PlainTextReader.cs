namespace BookTranslator.Core.Books;

/// <summary>A <c>.txt</c> source: one chapter; paragraphs at blank lines, or one per line when there is none.</summary>
internal static class PlainTextReader
{
    public static Book Read(string path)
    {
        var paragraphs = Paragraphs(StrictText.Read(path));
        List<Chapter> chapters = paragraphs.Count > 0 ? [new Chapter(paragraphs)] : [];
        return new Book(SourceTitle.Resolve(null, path), chapters, []);
    }

    private static List<string> Paragraphs(string text)
    {
        // Blank lines at the edges separate nothing, so they must not switch off the one-per-line reading.
        var lines = text.Trim().Split('\n').Select(line => line.Trim()).ToList();
        if (!lines.Contains("")) return lines.Where(line => line.Length > 0).ToList();

        var paragraphs = new List<string>();
        var current = new List<string>();
        foreach (var line in lines.Append(""))
        {
            if (line.Length > 0) current.Add(line);
            else if (current.Count > 0)
            {
                paragraphs.Add(string.Join(' ', current));
                current.Clear();
            }
        }
        return paragraphs;
    }
}
