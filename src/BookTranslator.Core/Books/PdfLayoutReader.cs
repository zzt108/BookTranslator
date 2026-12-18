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
        var lines = ordered.SelectMany(b => b.TextLines).Select(ToLine).ToList();
        return new PdfPageLayout(page.Number, page.Width, page.Height, lines);
    }

    private static PdfPageLayout ContentOrder(Page page)
    {
        var text = ContentOrderTextExtractor.GetText(page).Replace("\r", "");
        var lines = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Select(PdfLine.Plain).ToList();
        return new PdfPageLayout(page.Number, page.Width, page.Height, lines);
    }

    private static PdfLine ToLine(TextLine line)
    {
        var words = line.Words.Select(ToWord).ToList();
        var letters = words.SelectMany(w => w.Letters).ToList();
        // size-0 letters (invisible text, spacing) must not decide the dominant size
        var sized = letters.Where(l => l.Size > 0).ToList();
        var basis = sized.Count > 0 ? sized : letters;
        double size = basis.Count == 0
            ? 0
            : basis.GroupBy(l => Math.Round(l.Size, 1)).OrderByDescending(g => g.Count()).First().Key;
        string font = basis.Count == 0
            ? ""
            : basis.GroupBy(l => l.Font).OrderByDescending(g => g.Count()).First().Key;
        bool bold = basis.Count > 0 && basis.Count(l => l.Bold) * 2 > basis.Count;
        bool italic = basis.Count > 0 && basis.Count(l => l.Italic) * 2 > basis.Count;
        var box = line.BoundingBox;
        double baseline = letters.Count > 0 ? letters[0].Baseline : box.Bottom;
        return new PdfLine(line.Text.Trim(), words, size, font, bold, italic, box.Left, box.Right, box.Top, box.Bottom,
            baseline);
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
            letter.StartBaseLine.Y);
    }
}
