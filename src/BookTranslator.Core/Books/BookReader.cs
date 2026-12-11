using System.Net;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Outline;

namespace BookTranslator.Core.Books;

public static class BookReader
{
    public static Book Read(string path, int pdfPagesPerChapter) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".epub" => EpubReader.Read(path),
            ".pdf" => ReadPdf(path, pdfPagesPerChapter),
            ".txt" => PlainTextReader.Read(path),
            ".md" => MarkdownReader.Read(path),
            ".docx" => DocxReader.Read(path),
            var ext => throw new NotSupportedException(
                $"Unsupported format: {ext} (only .epub, .pdf, .docx, .md and .txt)")
        };

    // ---------------------------------------------------------------- XHTML

    /// <summary>
    /// Crude but robust: block-level closing tags become paragraph breaks, everything else is stripped. An EPUB page
    /// is read by <see cref="XhtmlBlocks"/>; this is its fallback for a page that is not XML.
    /// </summary>
    public static List<string> HtmlToParagraphs(string html)
    {
        const RegexOptions o = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant;
        html = Regex.Replace(html, @"<(head|script|style)\b.*?</\1\s*>", "", o);
        html = Regex.Replace(html, @"<br\s*/?>", " ", o);
        html = Regex.Replace(html, @"</(p|div|h[1-6]|li|blockquote|tr|section|header|footer|figcaption|dd|dt)\s*>", "\n\n", o);
        html = Regex.Replace(html, @"<[^>]+>", "", o);
        html = WebUtility.HtmlDecode(html);

        return Regex.Split(html, @"\n\s*\n")
            .Select(p => Regex.Replace(p, @"\s+", " ").Trim())
            .Where(p => p.Length > 0)
            .ToList();
    }

    // ---------------------------------------------------------------- PDF
    // PDFs have no real paragraphs or chapters, only positioned text. We guess.

    static Book ReadPdf(string path, int pagesPerChapter)
    {
        using var doc = PdfDocument.Open(path);
        string title = SourceTitle.Resolve(doc.Information.Title, path);

        var chapters = new List<Chapter>();
        var current = new List<string>();
        var pageStarts = new List<int>();   // per page: the index of its first paragraph in the whole book
        int read = 0;
        int pageNo = 0;
        foreach (var page in doc.GetPages())
        {
            pageNo++;
            pageStarts.Add(read + current.Count);
            current.AddRange(PdfTextToParagraphs(ContentOrderTextExtractor.GetText(page)));
            if (pageNo % pagesPerChapter == 0 && current.Count > 0)
            {
                chapters.Add(new Chapter(current));
                read += current.Count;
                current = new List<string>();
            }
        }
        if (current.Count > 0) chapters.Add(new Chapter(current));
        string[] authors = string.IsNullOrWhiteSpace(doc.Information.Author) ? [] : [doc.Information.Author.Trim()];
        var toc = new List<TocEntry>();
        if (doc.TryGetBookmarks(out var bookmarks)) AddBookmarks(bookmarks.Roots, level: 1, pageStarts, chapters, toc);
        return new Book(title, chapters, authors, toc);
    }

    /// <summary>
    /// A bookmark targets the first paragraph of its page, or the next one there is. A bookmark without such a
    /// target is dropped; its children move up one level.
    /// </summary>
    static void AddBookmarks(IReadOnlyList<BookmarkNode> nodes, int level, List<int> pageStarts, List<Chapter> chapters,
                             List<TocEntry> toc)
    {
        foreach (var node in nodes)
        {
            var label = Regex.Replace(node.Title ?? "", @"\s+", " ").Trim();
            var target = node is DocumentBookmarkNode { PageNumber: var number } && number >= 1 && number <= pageStarts.Count
                ? PositionOf(pageStarts[number - 1], chapters)
                : null;
            bool kept = target is not null && label.Length > 0;
            if (kept) toc.Add(new TocEntry(label, level, target!.Value.Chapter, target.Value.Paragraph));
            AddBookmarks(node.Children, kept ? level + 1 : level, pageStarts, chapters, toc);
        }
    }

    static (int Chapter, int Paragraph)? PositionOf(int paragraph, List<Chapter> chapters)
    {
        for (int c = 0; c < chapters.Count; paragraph -= chapters[c++].Paragraphs.Count)
            if (paragraph < chapters[c].Paragraphs.Count) return (c, paragraph);
        return null;
    }

    public static List<string> PdfTextToParagraphs(string pageText)
    {
        var lines = pageText.Replace("\r", "").Split('\n')
            .Select(l => l.Trim())
            .Where(l => !Regex.IsMatch(l, @"^\d{1,4}$")) // bare page numbers
            .ToList();

        var nonEmpty = lines.Where(l => l.Length > 0).ToList();
        // "full line" width = 80th percentile of line lengths; a clearly shorter line usually ends a paragraph
        var sorted = nonEmpty.Select(l => l.Length).OrderBy(x => x).ToList();
        double fullLen = sorted.Count > 0 ? sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * 0.8))] : 0;

        var paragraphs = new List<string>();
        var sb = new System.Text.StringBuilder();
        string prev = "";

        void Flush()
        {
            var t = Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
            if (t.Length > 0) paragraphs.Add(t);
            sb.Clear();
        }

        foreach (var line in lines)
        {
            if (line.Length == 0) { Flush(); prev = ""; continue; }

            bool prevEndsSentence = Regex.IsMatch(prev, @"[.!?…:”""’]$");
            bool prevIsShort = prev.Length > 0 && prev.Length < fullLen * 0.75;
            bool startsNew = Regex.IsMatch(line, @"^[\p{Lu}""“‘'\-–—]");
            if (sb.Length > 0 && prevEndsSentence && prevIsShort && startsNew) Flush();

            if (sb.Length > 0 && sb[^1] == '-' && line.Length > 0 && char.IsLower(line[0]))
                sb.Length--;                       // de-hyphenate: "trans-" + "lation"
            else if (sb.Length > 0)
                sb.Append(' ');
            sb.Append(line);
            prev = line;
        }
        Flush();
        return paragraphs;
    }
}
