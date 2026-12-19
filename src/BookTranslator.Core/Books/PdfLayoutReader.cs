using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis;
using UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter;
using UglyToad.PdfPig.DocumentLayoutAnalysis.ReadingOrderDetector;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.DocumentLayoutAnalysis.WordExtractor;

namespace BookTranslator.Core.Books;

/// <summary>Reads a PDF into the line model: words, blocks and reading order from the PdfPig layout analysis.</summary>
public static class PdfLayoutReader
{
    /// <summary>
    /// Words of one analysed line whose baselines lie more than this share of the line's size apart belong to two
    /// lines that the layout analysis merged (tight OCR lines, interleaved word by word); the line is split.
    /// </summary>
    public const double LineSplitRatio = 0.5;

    public static PdfBookLayout Read(PdfDocument doc, ILogger? logger = null)
    {
        logger ??= NullLogger.Instance;
        var pages = doc.GetPages()
            .Select(page => ReadPage(page.Number, () => Analyse(page), () => ContentOrder(page), logger))
            .ToList();
        return new PdfBookLayout(pages);
    }

    /// <summary>
    /// Runs the analysis of one page. When it throws or finds no line, the page is read with <paramref name="fallback"/>
    /// (content-order text, no geometry) and a log line names the page: a book that imports today still reads.
    /// A page that is really empty stays an empty page.
    /// </summary>
    public static PdfPageLayout ReadPage(int number, Func<PdfPageLayout> analyse, Func<PdfPageLayout> fallback,
                                         ILogger logger)
    {
        string reason;
        try
        {
            var layout = analyse();
            if (layout.Lines.Count > 0) return layout;
            reason = "the analysis found no line";
        }
        catch (Exception ex)
        {
            reason = ex.GetType().Name + ": " + ex.Message;
        }
        var plain = fallback();
        if (plain.Lines.Count > 0)
            logger.LogWarning("PDF page {Page}: layout analysis failed ({Reason}); read as plain text", number, reason);
        return plain;
    }

    private static PdfPageLayout Analyse(Page page)
    {
        var words = NearestNeighbourWordExtractor.Instance.GetWords(page.Letters).ToList();
        var blocks = DocstrumBoundingBoxes.Instance.GetBlocks(words);
        var ordered = UnsupervisedReadingOrderDetector.Instance.Get(blocks);
        var lines = ordered.SelectMany(b => b.TextLines).SelectMany(ToLines).ToList();
        return new PdfPageLayout(page.Number, page.Width, page.Height, lines);
    }

    private static PdfPageLayout ContentOrder(Page page)
    {
        var text = ContentOrderTextExtractor.GetText(page).Replace("\r", "");
        var lines = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Select(PdfLine.Plain).ToList();
        return new PdfPageLayout(page.Number, page.Width, page.Height, lines);
    }

    /// <summary>
    /// The analysed line as one <see cref="PdfLine"/>, or as several when its words stand on clearly different
    /// baselines (<see cref="LineSplitRatio"/>), top line first. A small word (a raised mark) never starts a line of its
    /// own: it joins the line with the nearest baseline.
    /// </summary>
    private static IEnumerable<PdfLine> ToLines(TextLine line)
    {
        var words = line.Words.Select(w => (Source: w, Word: ToWord(w))).ToList();
        var rows = SplitRows(words.Select(w => w.Word).ToList());
        if (rows.Count <= 1)
        {
            var box = line.BoundingBox;
            return [ToLine(words.Select(w => w.Word).ToList(), line.Text.Trim(), box.Left, box.Right, box.Top, box.Bottom)];
        }

        return rows.Select(row =>
        {
            var ordered = row.Select(i => words[i]).ToList();
            return ToLine(ordered.Select(w => w.Word).ToList(), string.Join(' ', ordered.Select(w => w.Word.Text)).Trim(),
                ordered.Min(w => w.Source.BoundingBox.Left), ordered.Max(w => w.Source.BoundingBox.Right),
                ordered.Max(w => w.Source.BoundingBox.Top), ordered.Min(w => w.Source.BoundingBox.Bottom));
        }).ToList();
    }

    /// <summary>
    /// Groups the words of one analysed line into rows by baseline (<see cref="LineSplitRatio"/>), top row first, as
    /// indexes into <paramref name="words"/>; the indexes of a row run left to right. A small word (a raised mark)
    /// never starts a row: it joins the row with the nearest baseline. One group (all indexes, in the given order)
    /// when the words stand on a single baseline.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<int>> SplitRows(IReadOnlyList<PdfWord> words)
    {
        double size = DominantSize(words.SelectMany(w => w.Letters).ToList());
        var rows = new List<List<int>>();
        if (size > 0)
            foreach (int i in Enumerable.Range(0, words.Count).Where(i => !IsSmall(words[i], size))
                         .OrderByDescending(i => words[i].Baseline))
            {
                if (rows.Count == 0 || words[rows[^1][^1]].Baseline - words[i].Baseline > LineSplitRatio * size)
                    rows.Add([]);
                rows[^1].Add(i);
            }
        if (rows.Count <= 1) return [Enumerable.Range(0, words.Count).ToList()];

        foreach (int i in Enumerable.Range(0, words.Count).Where(i => IsSmall(words[i], size)))
            rows.MinBy(r => Math.Abs(words[r[0]].Baseline - words[i].Baseline))!.Add(i);
        return rows.Select(r => (IReadOnlyList<int>)r.OrderBy(i => words[i].Left).ToList()).ToList();
    }

    private static bool IsSmall(PdfWord word, double lineSize)
    {
        var letters = word.Letters.Where(l => !char.IsWhiteSpace(l.Value)).ToList();
        return letters.Count > 0 && letters.All(l => l.IsSmall(lineSize));
    }

    /// <summary>The most common letter size; size-0 letters (invisible text, spacing) do not decide it.</summary>
    private static double DominantSize(IReadOnlyList<PdfLetterInfo> letters)
    {
        var sized = letters.Where(l => l.Size > 0).ToList();
        var basis = sized.Count > 0 ? sized : letters;
        return basis.Count == 0 ? 0 : basis.GroupBy(l => Math.Round(l.Size, 1)).OrderByDescending(g => g.Count()).First().Key;
    }

    private static PdfLine ToLine(List<PdfWord> words, string text, double left, double right, double top, double bottom)
    {
        var letters = words.SelectMany(w => w.Letters).ToList();
        var sized = letters.Where(l => l.Size > 0).ToList();
        var basis = sized.Count > 0 ? sized : letters;
        double size = DominantSize(letters);
        string font = basis.Count == 0
            ? ""
            : basis.GroupBy(l => l.Font).OrderByDescending(g => g.Count()).First().Key;
        bool bold = basis.Count > 0 && basis.Count(l => l.Bold) * 2 > basis.Count;
        bool italic = basis.Count > 0 && basis.Count(l => l.Italic) * 2 > basis.Count;
        double baseline = letters.Count > 0 ? letters[0].Baseline : bottom;
        return new PdfLine(text, words, size, font, bold, italic, left, right, top, bottom, baseline);
    }

    private static PdfWord ToWord(Word word)
    {
        var letters = word.Letters.Select(ToLetter).ToList();
        double baseline = letters.Count > 0 ? letters[0].Baseline : word.BoundingBox.Bottom;
        return new PdfWord(word.Text, letters, word.BoundingBox.Left, word.BoundingBox.Right, baseline);
    }

    private static PdfLetterInfo ToLetter(Letter letter)
    {
        string font = letter.FontName ?? "";
        bool bold = letter.FontDetails.IsBold || font.Contains("Bold", StringComparison.OrdinalIgnoreCase);
        bool italic = letter.FontDetails.IsItalic
            || font.Contains("Italic", StringComparison.OrdinalIgnoreCase)
            || font.Contains("Oblique", StringComparison.OrdinalIgnoreCase);
        char value = letter.Value.Length > 0 ? letter.Value[0] : ' ';
        return new PdfLetterInfo(value, letter.PointSize, font, bold, italic, letter.BoundingBox.Left,
            letter.StartBaseLine.Y, letter.Value.Length > 1 ? letter.Value : null,
            letter.BoundingBox.Bottom - letter.StartBaseLine.Y, letter.BoundingBox.Height);
    }
}
