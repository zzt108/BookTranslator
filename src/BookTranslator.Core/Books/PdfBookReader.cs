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

    /// <summary>
    /// Reads a PDF: the line model, then paragraphs with their footnotes. Chapters: when some paragraph is a heading
    /// with a level, the top level used starts a chapter (<see cref="HeadingChapters"/>); else every
    /// <paramref name="pagesPerChapter"/> pages are one chapter. Either way the notes go to the end of their chapter
    /// and the marks become <c>[^n]</c>. Table of contents: the PDF bookmarks when there are any (a bookmark targets the
    /// first paragraph on its page or later, at its final position); else the headings.
    /// </summary>
    public static Book Read(string path, int pagesPerChapter, TextRules rules)
    {
        using var doc = PdfDocument.Open(path);
        string title = SourceTitle.Resolve(doc.Information.Title, path);

        // every page of the document, empty pages included: the paragraphs carry their page numbers
        var layout = PdfLayoutReader.Read(doc);
        var text = Paragraphs(layout, rules);
        var notes = text.Notes.ToDictionary(n => n.Key, n => n.Text, StringComparer.Ordinal);
        List<Chapter> chapters;
        List<TocEntry> headingToc = [];
        Dictionary<SourceBlock, (int Chapter, int Paragraph)> positions;
        if (text.Blocks.Any(b => b.HeadingLevel > 0))
            (chapters, headingToc, positions) = HeadingChapters.Build(text.Blocks, notes);
        else
            (chapters, positions) = NoteCollector.Collect(
                text.Blocks.GroupBy(b => (b.Page - 1) / pagesPerChapter).Select(g => (IReadOnlyList<SourceBlock>)g.ToList()),
                notes);
        // the blocks that stayed in the text, in reading order, with their final positions
        var placed = text.Blocks.Where(positions.ContainsKey).Select(b => (b.Page, Position: positions[b])).ToList();
        string[] authors = string.IsNullOrWhiteSpace(doc.Information.Author) ? [] : [doc.Information.Author.Trim()];
        var toc = new List<TocEntry>();
        if (doc.TryGetBookmarks(out var bookmarks))
            AddBookmarks(bookmarks.Roots, level: 1, layout.Pages.Count, placed, toc);
        // bookmarks win; when none of them leads anywhere, the headings are the table of contents
        return new Book(title, chapters, authors, toc.Count > 0 ? toc : headingToc,
            $"PDF footnotes: {text.Notes.Count} notes, {text.Linked} linked");
    }

    /// <summary>
    /// A bookmark targets the first block that starts on its page, or the next one there is, at the position the
    /// notes left it. A bookmark without such a target is dropped; its children move up one level.
    /// </summary>
    static void AddBookmarks(IReadOnlyList<BookmarkNode> nodes, int level, int pageCount,
                             List<(int Page, (int Chapter, int Paragraph) Position)> placed, List<TocEntry> toc)
    {
        foreach (var node in nodes)
        {
            var label = Regex.Replace(node.Title ?? "", @"\s+", " ").Trim();
            int start = node is DocumentBookmarkNode { PageNumber: var number } && number >= 1 && number <= pageCount
                ? placed.FindIndex(b => b.Page >= number)
                : -1;
            bool kept = start >= 0 && label.Length > 0;
            if (kept)
            {
                var (chapter, paragraph) = placed[start].Position;
                toc.Add(new TocEntry(label, level, chapter, paragraph));
            }
            AddBookmarks(node.Children, kept ? level + 1 : level, pageCount, placed, toc);
        }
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
        return Paragraphs(layout, rules).Blocks.Select(b => new PdfParagraph(b.Text, b.Page)).ToList();
    }

    /// <summary>
    /// The body paragraphs of a book and the notes taken off its pages; <see cref="Linked"/> counts the notes a mark
    /// in the text refers to.
    /// </summary>
    internal sealed record PdfText(List<SourceBlock> Blocks, IReadOnlyList<PdfNote> Notes, int Linked);

    /// <summary>
    /// The paragraphs of a book, each with the page where it starts; a sentence over a page end is joined. The
    /// footnotes leave the body: the join steps over them. A note without a mark is a loose note of the last body
    /// block of its page, or of the first body block after it when its page has none.
    /// </summary>
    internal static PdfText Paragraphs(PdfBookLayout layout, TextRules rules)
    {
        var paragraphs = new List<SourceBlock>();
        bool lastIsHeading = false;
        bool lastIsSizeHeading = false;
        var metrics = new PdfBookMetrics(layout);
        var pages = layout.Pages.Select(page => PdfFootnotes.DetachMarks(CleanPage(page), metrics)).ToList();
        PdfPageZones.Clean(pages, metrics);
        var numbers = layout.Pages.Select(p => p.Number).ToList();
        var notes = PdfFootnotes.SplitNotes(pages, numbers, metrics, rules);
        var linked = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < pages.Count; i++)
            PdfFootnoteMarks.Link(pages[i], notes.Where(n => n.Page == numbers[i]).ToList(), metrics, linked);

        for (int i = 0; i < pages.Count; i++) pages[i] = PdfHeadings.JoinDropCaps(pages[i], metrics.BodySize);
        var headings = PdfHeadings.Find(pages, metrics.BodySize, metrics.SizeJitter);
        var widths = FullWidths(pages);
        var pending = new List<string>();   // loose notes of pages without body text
        for (int i = 0; i < pages.Count; i++)
        {
            var loose = notes.Where(n => n.Page == numbers[i] && !linked.Contains(n.Key)).Select(n => n.Key).ToList();
            var page = SplitPage(pages[i], widths[i], rules, numbers[i], headings, metrics);
            if (page.Count == 0)
            {
                pending.AddRange(loose);
                continue;
            }

            // the page end only ends a paragraph when a sentence or a heading ends there
            bool joins = paragraphs.Count > 0 && !lastIsSizeHeading
                         && !(lastIsHeading && !ContinuesIn(Visible(page[0].Block.Text)))
                         && !page[0].IsHeading && !rules.EndsSentence(Visible(paragraphs[^1].Text));
            var first = joins ? paragraphs[^1] : page[0].Block;   // holds the first body text of the page
            if (joins)
            {
                Append(paragraphs[^1], page[0].Block, rules);
                lastIsHeading = false;
                lastIsSizeHeading = false;
                page.RemoveAt(0);
            }
            paragraphs.AddRange(page.Select(p => p.Block));
            if (page.Count > 0)
            {
                lastIsHeading = page[^1].IsHeading;
                lastIsSizeHeading = page[^1].BySize;
            }

            first.LooseNotes.AddRange(pending);
            pending.Clear();
            paragraphs[^1].LooseNotes.AddRange(loose);
        }
        if (paragraphs.Count > 0) paragraphs[^1].LooseNotes.AddRange(pending);
        return new PdfText(paragraphs, notes, linked.Count);
    }

    /// <summary>Joins <paramref name="next"/> onto <paramref name="block"/>: text and references.</summary>
    private static void Append(SourceBlock block, SourceBlock next, TextRules rules)
    {
        block.Text = Join(block.Text, next.Text, rules);
        block.References.AddRange(next.References);
        block.LooseNotes.AddRange(next.LooseNotes);
    }

    /// <summary>The text without reference slots: what the reader of the page sees.</summary>
    internal static string Visible(string text) => text.Replace(SourceBlock.ReferenceSlot.ToString(), "");

    /// <summary>A line that starts in lower case goes on with the sentence of the line before it.</summary>
    private static bool ContinuesIn(string line) => line.Length > 0 && char.IsLower(line[0]);

    /// <summary>
    /// Glues two pieces of text. A hyphen at the end goes when the next piece goes on in lower case, also when
    /// reference slots follow the hyphen: the slots stay where they are.
    /// </summary>
    internal static string Join(string text, string next, TextRules rules)
    {
        int end = text.Length;
        while (end > 0 && text[end - 1] == SourceBlock.ReferenceSlot) end--;
        return EndsHyphenated(text[..end]) && ContinuesIn(Visible(next))
            ? text[..(end - 1)] + text[end..] + next     // de-hyphenate: "trans-" + "lation"
            : text + rules.SentenceGlue + next;
    }

    /// <summary>
    /// The lines of a page without the watermark of a download site. A line that held only the watermark goes
    /// entirely, so it leaves no paragraph break.
    /// </summary>
    private static List<PdfLine> CleanPage(PdfPageLayout page) =>
        page.Lines
            .Select(l => (Line: l, Text: l.Text.Replace("\r", "").Trim()))
            .Select(l => (l.Line, Clean: Watermark.Replace(l.Text, "").Trim(), WasEmpty: l.Text.Length == 0))
            .Where(l => l.WasEmpty || l.Clean.Length > 0)
            .Select(l => l.Line with { Text = l.Clean })
            .ToList();

    /// <summary>The text without the watermark of a download site.</summary>
    internal static string WithoutWatermark(string text) => Watermark.Replace(text, "").Trim();

    private static readonly Regex Watermark = new(@"OceanofPDF\.com", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private const char SoftHyphen = '\u00AD';

    internal static bool EndsHyphenated(string text) => text.Length > 0 && text[^1] is '-' or SoftHyphen;

    /// <summary>Runs of white space become one space.</summary>
    internal static string Collapsed(string text) => Regex.Replace(text, @"\s+", " ").Trim();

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
    /// A paragraph of one page; a heading is never joined with other text. <see cref="IsHeading"/> is true for a size
    /// heading and for the text-level guess (a short line); only a size heading is <see cref="BySize"/>, and it is
    /// never joined, whatever follows it.
    /// </summary>
    private readonly record struct PageParagraph(SourceBlock Block, bool IsHeading, bool BySize);

    /// <summary>
    /// A clearly shorter line that ends a sentence usually ends a paragraph; an empty line always does. A short line
    /// without a sentence end that starts a paragraph is a heading, a paragraph of its own, unless the line itself or
    /// the next line starts in lower case: then the sentence goes on. The length and sentence tests see the visible
    /// text, without reference slots. A line larger than the body text (<paramref name="headings"/>) is a heading
    /// with a level of its own; consecutive heading lines of one level are one heading, its rows read top-down. The
    /// short-line guess gets the body heading level when it stands like a heading (<see cref="PdfBodyHeadings"/>),
    /// else level 0. On a page with a steady left edge, an indented line starts a paragraph when the line before
    /// it ends a sentence and the line after it is back at the edge (<see cref="PdfIndents"/>).
    /// </summary>
    private static List<PageParagraph> SplitPage(List<PdfLine> lines, int fullWidth, TextRules rules, int page,
                                                 PdfHeadings headings, PdfBookMetrics metrics)
    {
        var paragraphs = new List<PageParagraph>();
        var sb = new System.Text.StringBuilder();
        var references = new List<string>();   // the note keys of the slots in sb, in order
        string prev = "";
        var steadyLeft = metrics.SteadyLeft(page);

        // a clearly shorter line without a sentence end, a hyphen or a lower-case start: the short-line guess
        bool IsShortLine(PdfLine l)
        {
            var v = Visible(l.Text);
            return v.Length < fullWidth * 0.5 && !rules.EndsSentence(v) && !EndsHyphenated(v)
                   && !ContinuesIn(v);
        }

        void Add(string text, bool isHeading, IEnumerable<string> keys, int level = 0, bool bySize = false)
        {
            var block = new SourceBlock(text, level) { Page = page };
            block.References.AddRange(keys);
            paragraphs.Add(new PageParagraph(block, isHeading, bySize));
        }

        void Flush()
        {
            var t = Collapsed(sb.ToString());
            if (t.Length > 0) Add(t, isHeading: false, references);
            sb.Clear();
            references.Clear();
        }

        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i].Text;
            var visible = Visible(line);
            if (line.Length == 0) { Flush(); prev = ""; continue; }

            int level = headings.LevelOf(lines[i]);
            if (level > 0)
            {
                Flush();
                var run = new List<PdfLine> { lines[i] };
                while (i + 1 < lines.Count && lines[i + 1].Text.Length > 0 && headings.LevelOf(lines[i + 1]) == level)
                    run.Add(lines[++i]);
                // a title over several rows can come out of the layout analysis misordered: rows top-down again
                run = PdfLineRows.InReadingOrder(run, l => l, metrics.LinePitch);
                var heading = run[0].Text;
                for (int k = 1; k < run.Count; k++) heading = Join(heading, run[k].Text, rules);
                Add(Collapsed(heading), isHeading: true, run.SelectMany(l => l.References), level, bySize: true);
                prev = "";
                continue;
            }

            var next = i + 1 < lines.Count ? lines[i + 1] : null;
            if (sb.Length > 0 && rules.EndsSentence(prev)
                && PdfIndents.StartsParagraph(lines[i], next, steadyLeft, metrics.BodySize)) Flush();

            bool prevIsShort = prev.Length > 0 && prev.Length < fullWidth * 0.75;
            if (sb.Length > 0 && rules.EndsSentence(prev) && prevIsShort && rules.StartsParagraph(visible)) Flush();

            if (sb.Length == 0 && IsShortLine(lines[i])
                && !(i + 1 < lines.Count && ContinuesIn(Visible(lines[i + 1].Text))))
            {
                int bodyLevel = headings.BodyHeadingLevel > 0
                                && PdfBodyHeadings.HasLevel(lines, i, IsShortLine, metrics)
                    ? headings.BodyHeadingLevel
                    : 0;
                Add(Collapsed(line), isHeading: true, lines[i].References, bodyLevel);
                prev = "";
                continue;
            }

            var joined = sb.Length == 0 ? line : Join(sb.ToString(), line, rules);
            sb.Clear().Append(joined);
            references.AddRange(lines[i].References);
            prev = visible;
        }
        Flush();
        return paragraphs;
    }
}

/// <summary>A paragraph of a PDF and the page (1-based) of its first line.</summary>
public sealed record PdfParagraph(string Text, int Page);
