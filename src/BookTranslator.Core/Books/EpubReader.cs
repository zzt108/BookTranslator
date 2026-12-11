using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace BookTranslator.Core.Books;

/// <summary>
/// An EPUB is a zip: META-INF/container.xml -> .opf file -> spine (reading order) -> XHTML files. Footnotes are
/// moved to the end of the referring chapter; the table of contents comes from <c>nav</c>, else from the NCX.
/// </summary>
internal static partial class EpubReader
{
    private sealed record Manifest(string Href, string[] Properties);

    /// <summary>An entry of the source's table of contents, before its target has a position.</summary>
    private sealed record Entry(string Label, string? Href, string Folder, List<Entry> Children);

    public static Book Read(string path)
    {
        using var zip = ZipFile.OpenRead(path);

        var container = LoadXml(zip, "META-INF/container.xml");
        string opfPath = container.Descendants().First(e => e.Name.LocalName == "rootfile")
                                  .Attribute("full-path")!.Value;
        var opf = LoadXml(zip, opfPath);
        string baseDir = FolderOf(opfPath);

        string? declared = opf.Descendants().FirstOrDefault(e => e.Name.LocalName == "title")?.Value;
        string title = SourceTitle.Resolve(declared, path);

        var authors = opf.Descendants()
            .Where(e => e.Name.LocalName == "creator")
            .Select(e => e.Value.Trim())
            .Where(a => a.Length > 0)
            .ToList();

        var manifest = opf.Descendants()
            .Where(e => e.Name.LocalName == "item" && e.Attribute("id") != null && e.Attribute("href") != null)
            .GroupBy(e => e.Attribute("id")!.Value)
            .ToDictionary(g => g.Key, g => new Manifest(g.First().Attribute("href")!.Value,
                ((string?)g.First().Attribute("properties") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)));

        var pages = new List<(string Path, XhtmlBlocks.Page Page)>();
        foreach (var itemref in opf.Descendants().Where(e => e.Name.LocalName == "itemref"))
        {
            string? idref = itemref.Attribute("idref")?.Value;
            if (idref == null || !manifest.TryGetValue(idref, out var item)) continue;

            string entryPath = Resolve(baseDir, item.Href.Split('#')[0]);
            if (ReadText(zip, entryPath) is { } xhtml) pages.Add((entryPath, XhtmlBlocks.Parse(xhtml)));
        }

        var byPath = new Dictionary<string, XhtmlBlocks.Page>(StringComparer.OrdinalIgnoreCase);
        foreach (var (pagePath, page) in pages) byPath.TryAdd(pagePath, page);

        var notes = Notes(pages, byPath);
        var (chapters, positions) = NoteCollector.Collect(pages.Select(p => (IReadOnlyList<SourceBlock>)p.Page.Blocks), notes);

        var spine = opf.Descendants().FirstOrDefault(e => e.Name.LocalName == "spine");
        var entries = NavEntries(zip, baseDir, manifest.Values) ?? NcxEntries(zip, baseDir, spine, manifest) ?? [];
        var toc = new List<TocEntry>();
        AddEntries(entries, level: 1, byPath, positions, toc);
        return new Book(title, chapters, authors, toc);
    }

    // ---------------------------------------------------------------- notes

    /// <summary>Decides which links are note references, marks their targets as note bodies and gives their texts.</summary>
    private static Dictionary<string, string> Notes(
        List<(string Path, XhtmlBlocks.Page Page)> pages, Dictionary<string, XhtmlBlocks.Page> byPath)
    {
        int targets = 0;
        // Block keys of elements marked as notes are unique per page only: make them unique in the book.
        for (int i = 0; i < pages.Count; i++)
            foreach (var block in pages[i].Page.Blocks.Where(b => b.NoteKey is not null))
                block.NoteKey = $"{i}:{block.NoteKey}";

        var references = new Dictionary<SourceBlock, HashSet<int>>();
        foreach (var (pagePath, page) in pages)
        foreach (var block in page.Blocks)
        {
            if (block.NoteKey is not null || !page.Links.TryGetValue(block, out var links)) continue;
            for (int slot = 0; slot < links.Count; slot++)
            {
                var target = Target(links[slot].Href, pagePath, byPath);
                // A block that refers itself is a referrer, not a note: the link that points to it is a way back.
                if (target is null || target == block || target.References.Count > 0) continue;
                target.NoteKey ??= "target" + ++targets;
                block.References.Add(target.NoteKey);
                if (!references.TryGetValue(block, out var slots)) references[block] = slots = [];
                slots.Add(slot);
            }
        }

        var notes = new Dictionary<string, string>(StringComparer.Ordinal);
        var referenced = pages.SelectMany(p => p.Page.Blocks).SelectMany(b => b.References).ToHashSet(StringComparer.Ordinal);
        foreach (var (_, page) in pages)
        foreach (var block in page.Blocks)
        {
            var slots = references.GetValueOrDefault(block);
            block.Text = XhtmlBlocks.Restore(block, page.Links.GetValueOrDefault(block), slot => slots?.Contains(slot) == true);
            if (block.NoteKey is not { } key || !referenced.Contains(key)) continue;

            var text = block.Text;
            if (!notes.ContainsKey(key) && page.BackLinks.TryGetValue(block, out var back)
                && text.StartsWith(back, StringComparison.Ordinal))
                text = text[back.Length..].TrimStart('.', ')', ']', ' ');
            notes[key] = notes.TryGetValue(key, out var earlier) ? $"{earlier} {text}" : text;
        }
        return notes;
    }

    /// <summary><paramref name="from"/> is the page the href is written on, or the folder of its file.</summary>
    private static SourceBlock? Target(string href, string from, Dictionary<string, XhtmlBlocks.Page> pages)
    {
        var (path, fragment) = Split(href, FolderOf(from), from);
        if (!pages.TryGetValue(path, out var page)) return null;
        if (fragment is null || !page.IsXml) return page.Blocks.FirstOrDefault();
        return page.Ids.GetValueOrDefault(fragment);
    }

    // ---------------------------------------------------------------- table of contents

    private static List<Entry>? NavEntries(ZipArchive zip, string baseDir, IEnumerable<Manifest> manifest)
    {
        var item = manifest.FirstOrDefault(m => m.Properties.Contains("nav"));
        if (item is null) return null;
        string path = Resolve(baseDir, item.Href);
        if (ReadText(zip, path) is not { } xhtml || XhtmlBlocks.Load(xhtml) is not { } document) return null;

        var nav = document.Descendants().FirstOrDefault(e => e.Name.LocalName == "nav" && XhtmlBlocks.Is(e, ["toc"], ["doc-toc"]));
        var list = nav?.Descendants().FirstOrDefault(e => e.Name.LocalName == "ol");
        return list is null ? null : ListEntries(list, FolderOf(path), path);
    }

    private static List<Entry> ListEntries(XElement list, string folder, string path) =>
        list.Elements().Where(e => e.Name.LocalName == "li").Select(li =>
        {
            var link = li.Elements().FirstOrDefault(e => e.Name.LocalName is "a" or "span");
            var href = (string?)link?.Attribute("href");
            var inner = li.Elements().FirstOrDefault(e => e.Name.LocalName == "ol");
            return new Entry(Label(link?.Value), href is null ? null : Qualify(href, path), folder,
                inner is null ? [] : ListEntries(inner, folder, path));
        }).ToList();

    private static List<Entry>? NcxEntries(ZipArchive zip, string baseDir, XElement? spine,
                                           Dictionary<string, Manifest> manifest)
    {
        if ((string?)spine?.Attribute("toc") is not { } id || !manifest.TryGetValue(id, out var item)) return null;
        string path = Resolve(baseDir, item.Href);
        if (ReadText(zip, path) is not { } xml || XhtmlBlocks.Load(xml) is not { } document) return null;

        var map = document.Descendants().FirstOrDefault(e => e.Name.LocalName == "navMap");
        return map is null ? null : PointEntries(map, FolderOf(path), path);
    }

    private static List<Entry> PointEntries(XElement parent, string folder, string path) =>
        parent.Elements().Where(e => e.Name.LocalName == "navPoint").Select(point =>
        {
            var label = point.Elements().FirstOrDefault(e => e.Name.LocalName == "navLabel")?.Value;
            var src = (string?)point.Elements().FirstOrDefault(e => e.Name.LocalName == "content")?.Attribute("src");
            return new Entry(Label(label), src is null ? null : Qualify(src, path), folder,
                PointEntries(point, folder, path));
        }).ToList();

    private static string Label(string? text) => Whitespace().Replace(text ?? "", " ").Trim();

    /// <summary>A link to a place in the table of contents file itself gets that file's name.</summary>
    private static string Qualify(string href, string path) =>
        href.StartsWith('#') ? path[FolderOf(path).Length..] + href : href;

    /// <summary>An entry without a target in the book is dropped; its children move up one level.</summary>
    private static void AddEntries(List<Entry> entries, int level, Dictionary<string, XhtmlBlocks.Page> pages,
        Dictionary<SourceBlock, (int Chapter, int Paragraph)> positions, List<TocEntry> toc)
    {
        foreach (var entry in entries)
        {
            var target = entry.Href is null ? null : Target(entry.Href, entry.Folder, pages);
            bool kept = target is not null && entry.Label.Length > 0 && positions.ContainsKey(target);
            if (kept)
            {
                var (chapter, paragraph) = positions[target!];
                toc.Add(new TocEntry(entry.Label, level, chapter, paragraph));
            }
            AddEntries(entry.Children, kept ? level + 1 : level, pages, positions, toc);
        }
    }

    // ---------------------------------------------------------------- zip

    /// <summary>The page and the fragment a href means; a bare fragment stays on the page it is in.</summary>
    private static (string Path, string? Fragment) Split(string href, string folder, string from)
    {
        int hash = href.IndexOf('#');
        var file = hash < 0 ? href : href[..hash];
        var fragment = hash < 0 ? null : Uri.UnescapeDataString(href[(hash + 1)..]);
        return (file.Length == 0 ? from : Resolve(folder, file), fragment is "" ? null : fragment);
    }

    private static string FolderOf(string path) => path.Contains('/') ? path[..(path.LastIndexOf('/') + 1)] : "";

    private static string Resolve(string folder, string href) =>
        NormalizeZipPath(folder + Uri.UnescapeDataString(href.Split('#')[0]));

    private static string? ReadText(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path)
                    ?? zip.Entries.FirstOrDefault(e => e.FullName.Equals(path, StringComparison.OrdinalIgnoreCase));
        if (entry == null) return null;
        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }

    private static XDocument LoadXml(ZipArchive zip, string entryPath)
    {
        var entry = zip.GetEntry(entryPath) ?? throw new InvalidDataException($"Invalid EPUB, missing: {entryPath}");
        using var s = entry.Open();
        return XDocument.Load(s);
    }

    private static string NormalizeZipPath(string p)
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

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
