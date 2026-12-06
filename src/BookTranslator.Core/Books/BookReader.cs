using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace BookTranslator.Core.Books;

public static class BookReader
{
    public static Book Read(string path, int pdfPagesPerChapter) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".epub" => ReadEpub(path),
            ".pdf" => ReadPdf(path, pdfPagesPerChapter),
            var ext => throw new NotSupportedException($"Unsupported format: {ext} (only .epub and .pdf)")
        };

    // ---------------------------------------------------------------- EPUB
    // An EPUB is a zip: META-INF/container.xml -> .opf file -> spine (reading order) -> XHTML files.

    static Book ReadEpub(string path)
    {
        using var zip = ZipFile.OpenRead(path);

        var container = LoadXml(zip, "META-INF/container.xml");
        string opfPath = container.Descendants().First(e => e.Name.LocalName == "rootfile")
                                  .Attribute("full-path")!.Value;
        var opf = LoadXml(zip, opfPath);
        string baseDir = opfPath.Contains('/') ? opfPath[..(opfPath.LastIndexOf('/') + 1)] : "";

        string? declared = opf.Descendants().FirstOrDefault(e => e.Name.LocalName == "title")?.Value.Trim();
        string title = string.IsNullOrEmpty(declared) ? Path.GetFileNameWithoutExtension(path) : declared;

        var authors = opf.Descendants()
            .Where(e => e.Name.LocalName == "creator")
            .Select(e => e.Value.Trim())
            .Where(a => a.Length > 0)
            .ToList();

        var manifest = opf.Descendants()
            .Where(e => e.Name.LocalName == "item" && e.Attribute("id") != null && e.Attribute("href") != null)
            .GroupBy(e => e.Attribute("id")!.Value)
            .ToDictionary(g => g.Key, g => g.First().Attribute("href")!.Value);

        var chapters = new List<Chapter>();
        foreach (var itemref in opf.Descendants().Where(e => e.Name.LocalName == "itemref"))
        {
            string? idref = itemref.Attribute("idref")?.Value;
            if (idref == null || !manifest.TryGetValue(idref, out var href)) continue;

            string entryPath = NormalizeZipPath(baseDir + Uri.UnescapeDataString(href.Split('#')[0]));
            var entry = zip.GetEntry(entryPath)
                        ?? zip.Entries.FirstOrDefault(e => e.FullName.Equals(entryPath, StringComparison.OrdinalIgnoreCase));
            if (entry == null) continue;

            using var reader = new StreamReader(entry.Open());
            var paragraphs = HtmlToParagraphs(reader.ReadToEnd());
            if (paragraphs.Count > 0) chapters.Add(new Chapter(paragraphs));
        }
        return new Book(title, chapters, authors);
    }

    static XDocument LoadXml(ZipArchive zip, string entryPath)
    {
        var entry = zip.GetEntry(entryPath) ?? throw new InvalidDataException($"Invalid EPUB, missing: {entryPath}");
        using var s = entry.Open();
        return XDocument.Load(s);
    }

    static string NormalizeZipPath(string p)
    {
        var stack = new List<string>();
        foreach (var part in p.Replace('\\', '/').Split('/'))
        {
            if (part is "" or ".") continue;
            if (part == "..") { if (stack.Count > 0) stack.RemoveAt(stack.Count - 1); }
            else stack.Add(part);
        }
        return string.Join('/', stack);
    }

    /// <summary>Crude but robust: block-level closing tags become paragraph breaks, everything else is stripped.</summary>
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
        string title = string.IsNullOrWhiteSpace(doc.Information.Title)
            ? Path.GetFileNameWithoutExtension(path)
            : doc.Information.Title!;

        var chapters = new List<Chapter>();
        var current = new List<string>();
        int pageNo = 0;
        foreach (var page in doc.GetPages())
        {
            pageNo++;
            current.AddRange(PdfTextToParagraphs(ContentOrderTextExtractor.GetText(page)));
            if (pageNo % pagesPerChapter == 0 && current.Count > 0)
            {
                chapters.Add(new Chapter(current));
                current = new List<string>();
            }
        }
        if (current.Count > 0) chapters.Add(new Chapter(current));
        string[] authors = string.IsNullOrWhiteSpace(doc.Information.Author) ? [] : [doc.Information.Author.Trim()];
        return new Book(title, chapters, authors);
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
