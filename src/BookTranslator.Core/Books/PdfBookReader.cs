using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Outline;

namespace BookTranslator.Core.Books;

public static class PdfBookReader
{
    /// <summary>
    /// Goes up when the PDF reader cuts paragraphs differently; a run records it. Version 1 is the reader that split
    /// every page on its own; version 2 joined sentences over page ends; version 3 reads the line model.
    /// </summary>
    public const int PdfReaderVersion = 3;

    /// <summary>The reader version of a PDF source; null for every other kind of source.</summary>
    public static int? PdfReaderVersionFor(string sourceFile) =>
        Path.GetExtension(sourceFile).Equals(".pdf", StringComparison.OrdinalIgnoreCase) ? PdfReaderVersion : null;

    // PDFs have no real paragraphs or chapters, only positioned text. We guess.

    public static Book Read(string path, int pagesPerChapter, TextRules rules)
    {
        using var doc = PdfDocument.Open(path);
        string title = SourceTitle.Resolve(doc.Information.Title, path);

        // every page of the document, empty pages included: the paragraphs carry their page numbers
        var layout = PdfLayoutReader.Read(doc);
        var paragraphs = Paragraphs(layout, rules);
        var chapters = paragraphs
            .GroupBy(p => (p.Page - 1) / pagesPerChapter)
            .Select(g => new Chapter(g.Select(p => p.Text).ToList()))
            .ToList();
        var pageStarts = new List<int>();   // per page: the index of its first paragraph in the whole book
        for (int page = 1, next = 0; page <= layout.Pages.Count; page++)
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

    /// <summary>
    /// The string-level adapter: each page text becomes geometry-less lines (one per text line, empty lines kept as
    /// paragraph breaks), so only the rules that need no geometry apply.
    /// </summary>
    public static List<PdfParagraph> PdfPagesToParagraphs(IReadOnlyList<string> pageTexts, TextRules rules)
    {
        var layout = new PdfBookLayout(pageTexts
            .Select((text, i) => new PdfPageLayout(i + 1, 0, 0,
                text.Replace("\r", "").Split('\n').Select(PdfLine.Plain).ToList()))
            .ToList());
        return Paragraphs(layout, rules).Select(b => new PdfParagraph(b.Text, b.Page)).ToList();
    }

    /// <summary>The paragraphs of a book, each with the page where it starts; a sentence over a page end is joined.</summary>
    internal static List<SourceBlock> Paragraphs(PdfBookLayout layout, TextRules rules)
    {
        var paragraphs = new List<SourceBlock>();
        bool lastIsHeading = false;
        var pages = layout.Pages.Select(CleanPage).ToList();
        DropRunningHeaders(pages);
        var widths = FullWidths(pages);
        for (int i = 0; i < pages.Count; i++)
        {
            var page = SplitPage(pages[i], widths[i], rules, layout.Pages[i].Number);
            if (page.Count == 0) continue;

            // the page end only ends a paragraph when a sentence or a heading ends there
            if (paragraphs.Count > 0 && !(lastIsHeading && !ContinuesIn(Visible(page[0].Block.Text)))
                && !page[0].IsHeading && !rules.EndsSentence(Visible(paragraphs[^1].Text)))
            {
                Append(paragraphs[^1], page[0].Block, rules);
                lastIsHeading = false;
                page.RemoveAt(0);
            }
            paragraphs.AddRange(page.Select(p => p.Block));
            if (page.Count > 0) lastIsHeading = page[^1].IsHeading;
        }
        return paragraphs;
    }

    /// <summary>Joins <paramref name="next"/> onto <paramref name="block"/>: text and references.</summary>
    private static void Append(SourceBlock block, SourceBlock next, TextRules rules)
    {
        block.Text = Join(block.Text, next.Text, rules);
        block.References.AddRange(next.References);
    }

    /// <summary>The text without reference slots: what the reader of the page sees.</summary>
    internal static string Visible(string text) => text.Replace(SourceBlock.ReferenceSlot.ToString(), "");

    /// <summary>A line that starts in lower case goes on with the sentence of the line before it.</summary>
    private static bool ContinuesIn(string line) => line.Length > 0 && char.IsLower(line[0]);

    /// <summary>
    /// Glues two pieces of text. A hyphen at the end goes when the next piece goes on in lower case, also when
    /// reference slots follow the hyphen: the slots stay where they are.
    /// </summary>
    private static string Join(string text, string next, TextRules rules)
    {
        int end = text.Length;
        while (end > 0 && text[end - 1] == SourceBlock.ReferenceSlot) end--;
        return EndsHyphenated(text[..end]) && ContinuesIn(Visible(next))
            ? text[..(end - 1)] + text[end..] + next     // de-hyphenate: "trans-" + "lation"
            : text + rules.SentenceGlue + next;
    }

    /// <summary>
    /// The lines of a page without bare page numbers and the watermark of a download site. A line that held only the
    /// watermark goes entirely, so it leaves no paragraph break.
    /// </summary>
    private static List<PdfLine> CleanPage(PdfPageLayout page) =>
        page.Lines
            .Select(l => (Line: l, Text: l.Text.Replace("\r", "").Trim()))
            .Select(l => (l.Line, Clean: Watermark.Replace(l.Text, "").Trim(), WasEmpty: l.Text.Length == 0))
            .Where(l => l.WasEmpty || l.Clean.Length > 0)
            .Select(l => l.Line with { Text = l.Clean })
            .Where(l => !Regex.IsMatch(Visible(l.Text), @"^\d{1,4}$"))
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
    private static void DropRunningHeaders(List<List<PdfLine>> pages)
    {
        var first = pages.Select(lines => lines.FindIndex(l => l.Text.Length > 0)).ToList();
        var last = pages.Select(lines => lines.FindLastIndex(l => l.Text.Length > 0)).ToList();
        // the keys are taken before any line goes
        var headers = pages.Select((lines, i) => first[i] < 0 ? null : HeaderKey(lines[first[i]].Text)).ToList();
        var footers = pages.Select((lines, i) => last[i] < 0 ? null : HeaderKey(lines[last[i]].Text)).ToList();

        for (int i = 0; i < pages.Count; i++)
        {
            bool header = IsRepeated(headers, i), footer = IsRepeated(footers, i);
            if (footer) pages[i].RemoveAt(last[i]);
            if (header && !(footer && first[i] == last[i])) pages[i].RemoveAt(first[i]);
        }
    }

    private static string HeaderKey(string line) =>
        Regex.Replace(Regex.Replace(Visible(line), @"\d+", "#"), @"\s+", " ");

    private static bool IsRepeated(List<string?> keys, int page) =>
        keys[page] is { } key
        && Enumerable.Range(page - HeaderReach, 2 * HeaderReach + 1)
            .Any(other => other != page && other >= 0 && other < keys.Count && keys[other] == key);

    private const int LinesOfAFullPage = 5;

    /// <summary>
    /// The full line width of each page. A page with too few lines to tell takes the median of the other pages; when
    /// there is no page with enough lines, its own.
    /// </summary>
    private static List<int> FullWidths(List<List<PdfLine>> pages)
    {
        var own = pages.Select(FullWidth).ToList();
        var sparse = pages.Select(p => p.Count(l => l.Text.Length > 0) < LinesOfAFullPage).ToList();
        var measured = own.Where((_, i) => !sparse[i]).Order().ToList();
        return measured.Count == 0
            ? own
            : own.Select((width, i) => sparse[i] ? measured[measured.Count / 2] : width).ToList();
    }

    /// <summary>"Full line" width: the 80th percentile of the line lengths.</summary>
    private static int FullWidth(List<PdfLine> lines)
    {
        var sorted = lines.Select(l => Visible(l.Text).Length).Where(n => n > 0).Order().ToList();
        return sorted.Count > 0 ? sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * 0.8))] : 0;
    }

    /// <summary>
    /// A paragraph of one page; a heading is never joined with other text. <see cref="IsHeading"/> is the text-level
    /// guess (a short line), not a <see cref="SourceBlock.HeadingLevel"/>.
    /// </summary>
    private readonly record struct PageParagraph(SourceBlock Block, bool IsHeading);

    /// <summary>
    /// A clearly shorter line that ends a sentence usually ends a paragraph; an empty line always does. A short line
    /// without a sentence end that starts a paragraph is a heading, a paragraph of its own, unless the line itself or
    /// the next line starts in lower case: then the sentence goes on. The length and sentence tests see the visible
    /// text, without reference slots.
    /// </summary>
    private static List<PageParagraph> SplitPage(List<PdfLine> lines, int fullWidth, TextRules rules, int page)
    {
        var paragraphs = new List<PageParagraph>();
        var sb = new System.Text.StringBuilder();
        string prev = "";

        static string Collapsed(string text) => Regex.Replace(text, @"\s+", " ").Trim();

        void Add(string text, bool isHeading) =>
            paragraphs.Add(new PageParagraph(new SourceBlock(text) { Page = page }, isHeading));

        void Flush()
        {
            var t = Collapsed(sb.ToString());
            if (t.Length > 0) Add(t, isHeading: false);
            sb.Clear();
        }

        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i].Text;
            var visible = Visible(line);
            if (line.Length == 0) { Flush(); prev = ""; continue; }

            bool prevIsShort = prev.Length > 0 && prev.Length < fullWidth * 0.75;
            if (sb.Length > 0 && rules.EndsSentence(prev) && prevIsShort && rules.StartsParagraph(visible)) Flush();

            if (sb.Length == 0 && visible.Length < fullWidth * 0.5 && !rules.EndsSentence(visible)
                && !EndsHyphenated(visible) && !ContinuesIn(visible)
                && !(i + 1 < lines.Count && ContinuesIn(Visible(lines[i + 1].Text))))
            {
                Add(Collapsed(line), isHeading: true);
                prev = "";
                continue;
            }

            var joined = sb.Length == 0 ? line : Join(sb.ToString(), line, rules);
            sb.Clear().Append(joined);
            prev = visible;
        }
        Flush();
        return paragraphs;
    }
}

/// <summary>A paragraph of a PDF and the page (1-based) of its first line.</summary>
public sealed record PdfParagraph(string Text, int Page);
