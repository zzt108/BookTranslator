using System.Net;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Outline;

namespace BookTranslator.Core.Books;

public static class BookReader
{
    /// <summary>
    /// Goes up when the PDF reader cuts paragraphs differently; a run records it. Version 1 is the reader that split
    /// every page on its own.
    /// </summary>
    public const int PdfReaderVersion = 2;

    /// <summary>The reader version of a PDF source; null for every other kind of source.</summary>
    public static int? PdfReaderVersionFor(string sourceFile) =>
        Path.GetExtension(sourceFile).Equals(".pdf", StringComparison.OrdinalIgnoreCase) ? PdfReaderVersion : null;

    public static Book Read(string path, int pdfPagesPerChapter, TextRules rules) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".epub" => EpubReader.Read(path),
            ".pdf" => ReadPdf(path, pdfPagesPerChapter, rules),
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

    static Book ReadPdf(string path, int pagesPerChapter, TextRules rules)
    {
        using var doc = PdfDocument.Open(path);
        string title = SourceTitle.Resolve(doc.Information.Title, path);

        // one text per page of the document, empty pages included: the paragraphs carry their page numbers
        var pageTexts = doc.GetPages().Select(p => ContentOrderTextExtractor.GetText(p)).ToList();
        var paragraphs = PdfPagesToParagraphs(pageTexts, rules);
        var chapters = paragraphs
            .GroupBy(p => (p.Page - 1) / pagesPerChapter)
            .Select(g => new Chapter(g.Select(p => p.Text).ToList()))
            .ToList();
        var pageStarts = new List<int>();   // per page: the index of its first paragraph in the whole book
        for (int page = 1, next = 0; page <= pageTexts.Count; page++)
        {
            while (next < paragraphs.Count && paragraphs[next].Page < page) next++;
            pageStarts.Add(next);
        }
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

    public static List<PdfParagraph> PdfPagesToParagraphs(IReadOnlyList<string> pageTexts, TextRules rules)
    {
        var paragraphs = new List<PdfParagraph>();
        bool lastIsHeading = false;
        var pages = pageTexts.Select(CleanPage).ToList();
        DropRunningHeaders(pages);
        var widths = FullWidths(pages);
        for (int i = 0; i < pages.Count; i++)
        {
            var page = SplitPage(pages[i], widths[i], rules);
            if (page.Count == 0) continue;

            // the page end only ends a paragraph when a sentence or a heading ends there
            if (paragraphs.Count > 0 && !(lastIsHeading && !ContinuesIn(page[0].Text)) && !page[0].IsHeading
                && !rules.EndsSentence(paragraphs[^1].Text))
            {
                paragraphs[^1] = paragraphs[^1] with { Text = Join(paragraphs[^1].Text, page[0].Text, rules) };
                lastIsHeading = false;
                page.RemoveAt(0);
            }
            paragraphs.AddRange(page.Select(p => new PdfParagraph(p.Text, i + 1)));
            if (page.Count > 0) lastIsHeading = page[^1].IsHeading;
        }
        return paragraphs;
    }

    /// <summary>A line that starts in lower case goes on with the sentence of the line before it.</summary>
    private static bool ContinuesIn(string line) => line.Length > 0 && char.IsLower(line[0]);

    private static string Join(string text, string next, TextRules rules) =>
        EndsHyphenated(text) && char.IsLower(next[0])
            ? text[..^1] + next                 // de-hyphenate: "trans-" + "lation"
            : text + rules.SentenceGlue + next;

    /// <summary>
    /// The lines of a page without bare page numbers and the watermark of a download site. A line that held only the
    /// watermark goes entirely, so it leaves no paragraph break.
    /// </summary>
    private static List<string> CleanPage(string pageText) =>
        pageText.Replace("\r", "").Split('\n')
            .Select(l => l.Trim())
            .Select(l => (Line: Watermark.Replace(l, "").Trim(), WasEmpty: l.Length == 0))
            .Where(l => l.WasEmpty || l.Line.Length > 0)
            .Select(l => l.Line)
            .Where(l => !Regex.IsMatch(l, @"^\d{1,4}$"))
            .ToList();

    private static readonly Regex Watermark = new(@"OceanofPDF\.com", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private const char SoftHyphen = '\u00AD';

    private static bool EndsHyphenated(string text) => text.Length > 0 && text[^1] is '-' or SoftHyphen;

    /// <summary>Two pages away covers headers that alternate between odd and even pages.</summary>
    private const int HeaderReach = 2;

    /// <summary>
    /// Drops the first or last line of a page when a page nearby has the same first or last line, page numbers in it
    /// aside: a running header or footer.
    /// </summary>
    private static void DropRunningHeaders(List<List<string>> pages)
    {
        var first = pages.Select(lines => lines.FindIndex(l => l.Length > 0)).ToList();
        var last = pages.Select(lines => lines.FindLastIndex(l => l.Length > 0)).ToList();
        // the keys are taken before any line goes
        var headers = pages.Select((lines, i) => first[i] < 0 ? null : HeaderKey(lines[first[i]])).ToList();
        var footers = pages.Select((lines, i) => last[i] < 0 ? null : HeaderKey(lines[last[i]])).ToList();

        for (int i = 0; i < pages.Count; i++)
        {
            bool header = IsRepeated(headers, i), footer = IsRepeated(footers, i);
            if (footer) pages[i].RemoveAt(last[i]);
            if (header && !(footer && first[i] == last[i])) pages[i].RemoveAt(first[i]);
        }
    }

    private static string HeaderKey(string line) => Regex.Replace(Regex.Replace(line, @"\d+", "#"), @"\s+", " ");

    private static bool IsRepeated(List<string?> keys, int page) =>
        keys[page] is { } key
        && Enumerable.Range(page - HeaderReach, 2 * HeaderReach + 1)
            .Any(other => other != page && other >= 0 && other < keys.Count && keys[other] == key);

    private const int LinesOfAFullPage = 5;

    /// <summary>
    /// The full line width of each page. A page with too few lines to tell takes the median of the other pages; when
    /// there is no page with enough lines, its own.
    /// </summary>
    private static List<int> FullWidths(List<List<string>> pages)
    {
        var own = pages.Select(FullWidth).ToList();
        var sparse = pages.Select(p => p.Count(l => l.Length > 0) < LinesOfAFullPage).ToList();
        var measured = own.Where((_, i) => !sparse[i]).Order().ToList();
        return measured.Count == 0
            ? own
            : own.Select((width, i) => sparse[i] ? measured[measured.Count / 2] : width).ToList();
    }

    /// <summary>"Full line" width: the 80th percentile of the line lengths.</summary>
    private static int FullWidth(List<string> lines)
    {
        var sorted = lines.Where(l => l.Length > 0).Select(l => l.Length).Order().ToList();
        return sorted.Count > 0 ? sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * 0.8))] : 0;
    }

    /// <summary>A paragraph of one page; a heading is never joined with other text.</summary>
    private readonly record struct PageParagraph(string Text, bool IsHeading);

    /// <summary>
    /// A clearly shorter line that ends a sentence usually ends a paragraph; an empty line always does. A short line
    /// without a sentence end that starts a paragraph is a heading, a paragraph of its own, unless the line itself or
    /// the next line starts in lower case: then the sentence goes on.
    /// </summary>
    private static List<PageParagraph> SplitPage(List<string> lines, int fullWidth, TextRules rules)
    {
        var paragraphs = new List<PageParagraph>();
        var sb = new System.Text.StringBuilder();
        string prev = "";

        static string Collapsed(string text) => Regex.Replace(text, @"\s+", " ").Trim();

        void Flush()
        {
            var t = Collapsed(sb.ToString());
            if (t.Length > 0) paragraphs.Add(new PageParagraph(t, IsHeading: false));
            sb.Clear();
        }

        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Length == 0) { Flush(); prev = ""; continue; }

            bool prevIsShort = prev.Length > 0 && prev.Length < fullWidth * 0.75;
            if (sb.Length > 0 && rules.EndsSentence(prev) && prevIsShort && rules.StartsParagraph(line)) Flush();

            if (sb.Length == 0 && line.Length < fullWidth * 0.5 && !rules.EndsSentence(line) && !EndsHyphenated(line)
                && !ContinuesIn(line)
                && !(i + 1 < lines.Count && ContinuesIn(lines[i + 1])))
            {
                paragraphs.Add(new PageParagraph(Collapsed(line), IsHeading: true));
                prev = "";
                continue;
            }

            var joined = sb.Length == 0 ? line : Join(sb.ToString(), line, rules);
            sb.Clear().Append(joined);
            prev = line;
        }
        Flush();
        return paragraphs;
    }
}

/// <summary>A paragraph of a PDF and the page (1-based) of its first line.</summary>
public sealed record PdfParagraph(string Text, int Page);
