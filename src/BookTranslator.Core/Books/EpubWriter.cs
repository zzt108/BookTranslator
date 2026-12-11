using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace BookTranslator.Core.Books;

/// <summary>Writes a minimal, valid EPUB 3 (readable by Calibre, Kobo, Apple Books, Send-to-Kindle...).</summary>
public static class EpubWriter
{
    static readonly UTF8Encoding Utf8NoBom = new(false);

    /// <param name="toc">Targets are positions in <paramref name="chapters"/>; without one every chapter gets an entry.</param>
    public static void Write(string path, string title, string langCode, IReadOnlyList<string> authors,
                             IReadOnlyList<Chapter> chapters, IReadOnlyList<TocEntry>? toc = null)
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
        var targets = (toc ?? []).Select(e => (e.Chapter, e.Paragraph)).ToHashSet();

        for (int i = 0; i < chapters.Count; i++)
        {
            string id = $"ch{i + 1:D3}";
            string first = FootnoteMarks.Remove(chapters[i].Paragraphs.FirstOrDefault() ?? $"{i + 1}.");
            string navTitle = first.Length > 60 ? first[..60] + "…" : first;

            var body = Body(chapters[i].Paragraphs, paragraph =>
                targets.Contains((i, paragraph)) ? $" id=\"{TargetId(i, paragraph)}\"" : "");

            Add(zip, $"OEBPS/{id}.xhtml", $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <!DOCTYPE html>
                <html xmlns="http://www.w3.org/1999/xhtml" xmlns:epub="http://www.idpf.org/2007/ops" xml:lang="{langCode}" lang="{langCode}">
                <head><title>{X(navTitle)}</title><link rel="stylesheet" type="text/css" href="style.css"/></head>
                <body>
                {body}</body>
                </html>
                """);
            manifest.Append($"""<item id="{id}" href="{id}.xhtml" media-type="application/xhtml+xml"/>""").Append('\n');
            spine.Append($"""<itemref idref="{id}"/>""").Append('\n');
            nav.Append($"""<li><a href="{id}.xhtml">{X(navTitle)}</a></li>""").Append('\n');
        }

        if (toc is { Count: > 0 }) nav = Nested(toc);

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

    /// <summary>
    /// The paragraphs of a chapter. A mark whose note is in the same chapter links to it and the note links back;
    /// a mark without a note, or a note without a mark, stays plain text.
    /// </summary>
    static StringBuilder Body(IReadOnlyList<string> paragraphs, Func<int, string> idOf)
    {
        var referred = paragraphs.Where(p => FootnoteMarks.NoteNumber(p) is null)
            .SelectMany(FootnoteMarks.Find).ToHashSet();
        var notes = new Dictionary<int, int>();    // number -> paragraph
        for (int i = 0; i < paragraphs.Count; i++)
            if (FootnoteMarks.NoteNumber(paragraphs[i]) is { } n && referred.Contains(n))
                notes.TryAdd(n, i);

        var body = new StringBuilder();
        var linked = new HashSet<int>();
        for (int i = 0; i < paragraphs.Count; i++)
        {
            var number = FootnoteMarks.NoteNumber(paragraphs[i]);
            if (number is { } n && notes.GetValueOrDefault(n, -1) == i)
            {
                var text = paragraphs[i][(FootnoteMarks.Mark(n).Length + 1)..];
                body.Append($"<aside epub:type=\"footnote\" id=\"fn{n}\"><p{idOf(i)}><a href=\"#ref{n}\">{n}</a> ")
                    .Append(X(text)).Append("</p></aside>\n");
                continue;
            }
            var escaped = X(paragraphs[i]);
            if (number is null)
                foreach (var mark in notes.Keys)
                    escaped = Link(escaped, mark, linked);
            body.Append($"<p{idOf(i)}>").Append(escaped).Append("</p>\n");
        }
        return body;
    }

    /// <summary>Only the first link of a number gets the id: a repeated mark must not repeat it.</summary>
    static string Link(string text, int number, HashSet<int> linked)
    {
        var mark = FootnoteMarks.Mark(number);
        int at;
        int from = 0;
        while ((at = text.IndexOf(mark, from, StringComparison.Ordinal)) >= 0)
        {
            var id = linked.Add(number) ? $" id=\"ref{number}\"" : "";
            var link = $"<a epub:type=\"noteref\" href=\"#fn{number}\"{id}>{number}</a>";
            text = text[..at] + link + text[(at + mark.Length)..];
            from = at + link.Length;
        }
        return text;
    }

    static string TargetId(int chapter, int paragraph) => $"p{chapter + 1}-{paragraph + 1}";

    private sealed record Node(TocEntry Entry, List<Node> Children);

    /// <summary>The entries as nested list items; a level jump of more than one nests once.</summary>
    static StringBuilder Nested(IReadOnlyList<TocEntry> toc)
    {
        var roots = new List<Node>();
        var open = new Stack<Node>();
        foreach (var entry in toc)
        {
            while (open.Count > 0 && open.Peek().Entry.Level >= entry.Level) open.Pop();
            var node = new Node(entry, []);
            (open.Count > 0 ? open.Peek().Children : roots).Add(node);
            open.Push(node);
        }
        var nav = new StringBuilder();
        Render(roots, nav);
        return nav;
    }

    static void Render(List<Node> nodes, StringBuilder nav)
    {
        foreach (var (entry, children) in nodes)
        {
            nav.Append($"<li><a href=\"ch{entry.Chapter + 1:D3}.xhtml#{TargetId(entry.Chapter, entry.Paragraph)}\">")
               .Append(X(entry.Label)).Append("</a>");
            if (children.Count > 0)
            {
                nav.Append("<ol>\n");
                Render(children, nav);
                nav.Append("</ol>");
            }
            nav.Append("</li>\n");
        }
    }

    static string X(string s) => SecurityElement.Escape(s) ?? "";

    static void Add(ZipArchive zip, string name, string content, CompressionLevel level = CompressionLevel.Optimal)
    {
        var entry = zip.CreateEntry(name, level);
        using var w = new StreamWriter(entry.Open(), Utf8NoBom);
        w.Write(content);
    }
}
