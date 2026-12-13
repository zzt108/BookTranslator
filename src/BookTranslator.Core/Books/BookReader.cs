using System.Net;
using System.Text.RegularExpressions;

namespace BookTranslator.Core.Books;

public static class BookReader
{
    public static Book Read(string path, int pdfPagesPerChapter, TextRules rules) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".epub" => EpubReader.Read(path),
            ".pdf" => PdfBookReader.Read(path, pdfPagesPerChapter, rules),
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
}
