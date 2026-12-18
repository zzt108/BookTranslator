using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace BookTranslator.Core.Books;

/// <summary>
/// A <c>.docx</c> source: a zip with <c>word/document.xml</c>. Every body paragraph with text is a paragraph, also
/// in tables and text boxes; Word's own table of contents and deleted tracked changes are left out.
/// </summary>
internal static partial class DocxReader
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace Mc = "http://schemas.openxmlformats.org/markup-compatibility/2006";

    private sealed record Style(int HeadingLevel, bool IsTocEntry);

    public static Book Read(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var document = Load(zip, "word/document.xml")
                       ?? throw new InvalidDataException("Invalid DOCX, missing: word/document.xml");

        var notes = new Dictionary<string, string>(StringComparer.Ordinal);
        AddNotes(Load(zip, "word/footnotes.xml"), "footnote", notes);
        AddNotes(Load(zip, "word/endnotes.xml"), "endnote", notes);

        var blocks = new List<SourceBlock>();
        var styles = Styles(Load(zip, "word/styles.xml"));
        if (document.Root?.Element(W + "body") is { } body) Walk(body, styles, blocks);

        var core = Load(zip, "docProps/core.xml");
        string? title = core?.Descendants().FirstOrDefault(e => e.Name.LocalName == "title")?.Value;
        var authors = (core?.Descendants().Where(e => e.Name.LocalName == "creator") ?? [])
            .Select(e => e.Value.Trim())
            .Where(a => a.Length > 0)
            .ToList();

        var (chapters, toc, _) = HeadingChapters.Build(blocks, notes);
        return new Book(SourceTitle.Resolve(title, path), chapters, authors, toc);
    }

    private static XDocument? Load(ZipArchive zip, string name)
    {
        var entry = zip.GetEntry(name);
        if (entry is null) return null;
        using var stream = entry.Open();
        return XDocument.Load(stream);
    }

    /// <summary>The note bodies by key; the separator "notes" Word keeps among them are no notes.</summary>
    private static void AddNotes(XDocument? part, string kind, Dictionary<string, string> notes)
    {
        foreach (var note in part?.Root?.Elements(W + kind) ?? [])
        {
            if ((string?)note.Attribute(W + "type") is "separator" or "continuationSeparator" or "continuationNotice")
                continue;
            if ((string?)note.Attribute(W + "id") is not { } id) continue;
            var paragraphs = note.Descendants(W + "p").Select(p =>
            {
                var text = new StringBuilder();
                Collect(p, text, [], null);
                return Whitespace().Replace(text.ToString(), " ").Trim();
            });
            notes[kind + id] = string.Join(' ', paragraphs.Where(p => p.Length > 0));
        }
    }

    /// <summary>
    /// By built-in name or outline level, own or inherited through <c>w:basedOn</c>: the style ID is localized
    /// (<c>Cmsor1</c>), and a style based on a heading carries no outline level of its own.
    /// </summary>
    private static Dictionary<string, Style> Styles(XDocument? styles)
    {
        var raw = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (var style in styles?.Root?.Elements(W + "style") ?? [])
            if ((string?)style.Attribute(W + "styleId") is { } id) raw[id] = style;

        var result = new Dictionary<string, Style>(StringComparer.Ordinal);
        foreach (var (id, style) in raw)
        {
            var name = StyleName(style);
            result[id] = new Style(HeadingLevel(style, raw, []), TocName().IsMatch(name));
        }
        return result;
    }

    private static string StyleName(XElement style) =>
        ((string?)style.Element(W + "name")?.Attribute(W + "val") ?? "").ToLowerInvariant();

    /// <summary>The style's heading level (0 = none); <paramref name="seen"/> stops a <c>basedOn</c> cycle.</summary>
    private static int HeadingLevel(XElement style, Dictionary<string, XElement> raw, HashSet<XElement> seen)
    {
        var name = StyleName(style);
        if (HeadingName().Match(name) is { Success: true } heading)
            return int.Parse(heading.Groups[1].ValueSpan, System.Globalization.CultureInfo.InvariantCulture);
        if (TocName().IsMatch(name) || name == "title") return 0;
        if (OutlineLevel(style.Element(W + "pPr")) is { } outline) return outline;
        if (!seen.Add(style)) return 0;
        return (string?)style.Element(W + "basedOn")?.Attribute(W + "val") is { } parent && raw.TryGetValue(parent, out var based)
            ? HeadingLevel(based, raw, seen)
            : 0;
    }

    /// <summary>A heading level from a <c>w:outlineLvl</c> (0 is level 1; 9 is body text), or null without one.</summary>
    private static int? OutlineLevel(XElement? properties) =>
        (int?)properties?.Element(W + "outlineLvl")?.Attribute(W + "val") is { } level ? (level is >= 0 and < 9 ? level + 1 : 0) : null;

    private static void Walk(XElement parent, Dictionary<string, Style> styles, List<SourceBlock> blocks)
    {
        foreach (var element in parent.Elements())
        {
            if (element.Name == W + "p") Paragraph(element, styles, blocks);
            else if (!IsLeftOut(element)) Walk(element, styles, blocks);
        }
    }

    private static bool IsLeftOut(XElement element) =>
        element.Name == Mc + "Fallback" || element.Name == W + "del" || element.Name == W + "moveFrom"
        || (element.Name == W + "sdt" && element.Element(W + "sdtPr")?.Descendants(W + "docPartGallery")
                .Any(g => (string?)g.Attribute(W + "val") == "Table of Contents") == true);

    private static void Paragraph(XElement paragraph, Dictionary<string, Style> styles, List<SourceBlock> blocks)
    {
        var id = (string?)paragraph.Element(W + "pPr")?.Element(W + "pStyle")?.Attribute(W + "val");
        var style = id is not null && styles.TryGetValue(id, out var found) ? found : null;
        if (style is { IsTocEntry: true }) return;

        var text = new StringBuilder();
        var textBoxes = new List<XElement>();
        var references = new List<string>();
        Collect(paragraph, text, textBoxes, references);
        var block = new SourceBlock(Whitespace().Replace(text.ToString(), " ").Trim(),
            OutlineLevel(paragraph.Element(W + "pPr")) ?? style?.HeadingLevel ?? 0);
        block.References.AddRange(references);
        blocks.Add(block);
        foreach (var box in textBoxes) Walk(box, styles, blocks);
    }

    /// <summary>The text of a paragraph's own runs; its text boxes are set aside as blocks of their own.</summary>
    private static void Collect(XElement parent, StringBuilder text, List<XElement> textBoxes, List<string>? references)
    {
        foreach (var element in parent.Elements())
        {
            if (element.Name == W + "t") text.Append(element.Value);
            else if (element.Name == W + "tab" || element.Name == W + "br" || element.Name == W + "cr") text.Append(' ');
            else if (element.Name == W + "noBreakHyphen") text.Append('-');
            else if (element.Name == W + "txbxContent") textBoxes.Add(element);
            else if (element.Name == W + "footnoteReference" || element.Name == W + "endnoteReference")
            {
                if (references is null || (string?)element.Attribute(W + "id") is not { } id) continue;
                var kind = element.Name == W + "footnoteReference" ? "footnote" : "endnote";
                references.Add(kind + id);
                text.Append(SourceBlock.ReferenceSlot);
            }
            // Properties hold no text (and their tab stops are not tabs); field codes are not the field's result.
            else if (element.Name != W + "pPr" && element.Name != W + "rPr" && element.Name != W + "instrText"
                     && !IsLeftOut(element))
                Collect(element, text, textBoxes, references);
        }
    }

    [GeneratedRegex(@"^heading ([1-9])\z", RegexOptions.CultureInvariant)]
    private static partial Regex HeadingName();

    [GeneratedRegex(@"^toc [1-9]\z", RegexOptions.CultureInvariant)]
    private static partial Regex TocName();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
