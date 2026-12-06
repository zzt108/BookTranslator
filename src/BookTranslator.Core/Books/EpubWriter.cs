using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace BookTranslator.Core.Books;

/// <summary>Writes a minimal, valid EPUB 3 (readable by Calibre, Kobo, Apple Books, Send-to-Kindle...).</summary>
public static class EpubWriter
{
    static readonly UTF8Encoding Utf8NoBom = new(false);

    public static void Write(string path, string title, string langCode, IReadOnlyList<string> authors,
                             IReadOnlyList<Chapter> chapters)
    {
        if (File.Exists(path)) File.Delete(path);
        using var fs = File.Create(path);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create);

        // mimetype MUST be the first entry and uncompressed
        Add(zip, "mimetype", "application/epub+zip", CompressionLevel.NoCompression);
        Add(zip, "META-INF/container.xml", """
            <?xml version="1.0" encoding="UTF-8"?>
            <container version="1.0" xmlns="urn:oasis:names:tc:opendocument:xmlns:container">
              <rootfiles><rootfile full-path="OEBPS/content.opf" media-type="application/oebps-package+xml"/></rootfiles>
            </container>
            """);

        string t = X(title);
        string creators = string.Concat(authors.Select(a => $"    <dc:creator>{X(a)}</dc:creator>\n"));
        var manifest = new StringBuilder();
        var spine = new StringBuilder();
        var nav = new StringBuilder();

        for (int i = 0; i < chapters.Count; i++)
        {
            string id = $"ch{i + 1:D3}";
            string first = chapters[i].Paragraphs.FirstOrDefault() ?? $"{i + 1}.";
            string navTitle = first.Length > 60 ? first[..60] + "…" : first;

            var body = new StringBuilder();
            foreach (var p in chapters[i].Paragraphs) body.Append("<p>").Append(X(p)).Append("</p>\n");

            Add(zip, $"OEBPS/{id}.xhtml", $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <!DOCTYPE html>
                <html xmlns="http://www.w3.org/1999/xhtml" xml:lang="{langCode}" lang="{langCode}">
                <head><title>{X(navTitle)}</title><link rel="stylesheet" type="text/css" href="style.css"/></head>
                <body>
                {body}</body>
                </html>
                """);
            manifest.Append($"""<item id="{id}" href="{id}.xhtml" media-type="application/xhtml+xml"/>""").Append('\n');
            spine.Append($"""<itemref idref="{id}"/>""").Append('\n');
            nav.Append($"""<li><a href="{id}.xhtml">{X(navTitle)}</a></li>""").Append('\n');
        }

        Add(zip, "OEBPS/style.css", "body{font-family:serif;line-height:1.4} p{text-indent:1.2em;margin:0 0 .3em 0}");
        Add(zip, "OEBPS/nav.xhtml", $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE html>
            <html xmlns="http://www.w3.org/1999/xhtml" xmlns:epub="http://www.idpf.org/2007/ops" xml:lang="{langCode}">
            <head><title>{t}</title></head>
            <body><nav epub:type="toc" id="toc"><h1>{t}</h1><ol>
            {nav}</ol></nav></body>
            </html>
            """);
        Add(zip, "OEBPS/content.opf", $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <package xmlns="http://www.idpf.org/2007/opf" version="3.0" unique-identifier="bookid">
              <metadata xmlns:dc="http://purl.org/dc/elements/1.1/">
                <dc:identifier id="bookid">urn:uuid:{Guid.NewGuid()}</dc:identifier>
                <dc:title>{t}</dc:title>
            {creators}    <dc:language>{langCode}</dc:language>
                <meta property="dcterms:modified">{DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)}</meta>
              </metadata>
              <manifest>
                <item id="nav" href="nav.xhtml" media-type="application/xhtml+xml" properties="nav"/>
                <item id="css" href="style.css" media-type="text/css"/>
            {manifest}  </manifest>
              <spine>
            {spine}  </spine>
            </package>
            """);
    }

    static string X(string s) => SecurityElement.Escape(s) ?? "";

    static void Add(ZipArchive zip, string name, string content, CompressionLevel level = CompressionLevel.Optimal)
    {
        var entry = zip.CreateEntry(name, level);
        using var w = new StreamWriter(entry.Open(), Utf8NoBom);
        w.Write(content);
    }
}
