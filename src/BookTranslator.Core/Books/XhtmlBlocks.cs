using System.Net;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace BookTranslator.Core.Books;

/// <summary>
/// One XHTML page as blocks: the paragraphs <see cref="BookReader.HtmlToParagraphs"/> gives, together with the ids
/// each one holds and the note references in it.
/// </summary>
public static partial class XhtmlBlocks
{
    private static readonly XNamespace Ops = "http://www.idpf.org/2007/ops";

    /// <summary>A link that may be a note reference; <paramref name="Text"/> is what stays when it is none.</summary>
    internal sealed record Link(string Text, string Href);

    internal sealed class Page
    {
        public List<SourceBlock> Blocks { get; } = [];
        public Dictionary<string, SourceBlock> Ids { get; } = new(StringComparer.Ordinal);

        /// <summary>The candidate links of a block, one per reference slot in its text.</summary>
        public Dictionary<SourceBlock, List<Link>> Links { get; } = [];

        /// <summary>The number or symbol link a block begins with: a note body's way back.</summary>
        public Dictionary<SourceBlock, string> BackLinks { get; } = [];

        /// <summary>False for a page that is not XML: it has neither ids nor notes.</summary>
        public bool IsXml { get; init; } = true;
    }

    /// <summary>The paragraphs of a page; null when it is not well-formed XML.</summary>
    public static List<string>? Paragraphs(string xhtml)
    {
        var page = Parse(xhtml);
        if (!page.IsXml) return null;
        return page.Blocks.Select(b => Restore(b, page.Links.GetValueOrDefault(b))).ToList();
    }

    internal static Page Parse(string xhtml)
    {
        if (Load(xhtml)?.Root is not { } root)
        {
            var fallback = new Page { IsXml = false };
            fallback.Blocks.AddRange(BookReader.HtmlToParagraphs(xhtml).Select(p => new SourceBlock(p)));
            return fallback;
        }
        var walker = new Walker();
        walker.Element(root);
        walker.End();
        return walker.Page;
    }

    /// <summary>Null when the page is not well-formed XML, even with its named HTML entities replaced.</summary>
    internal static XDocument? Load(string xhtml)
    {
        xhtml = NamedEntity().Replace(xhtml, match =>
            match.Groups[1].Value is "amp" or "lt" or "gt" or "quot" or "apos"
                ? match.Value
                : WebUtility.HtmlDecode(match.Value) is var decoded && decoded != match.Value
                    ? SecurityElement.Escape(decoded)!
                    : match.Value);
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        try
        {
            using var reader = XmlReader.Create(new StringReader(xhtml.TrimStart()), settings);
            return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException) { return null; }
    }

    /// <summary>True when <c>epub:type</c> or <c>role</c> holds one of the values.</summary>
    internal static bool Is(XElement element, string[] types, string[] roles) =>
        Tokens(element.Attribute(Ops + "type")).Any(types.Contains) || Tokens(element.Attribute("role")).Any(roles.Contains);

    private static string[] Tokens(XAttribute? attribute) =>
        attribute?.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? [];

    /// <summary>The block's text with every candidate link that is no reference put back.</summary>
    internal static string Restore(SourceBlock block, List<Link>? links, Func<int, bool>? isReference = null)
    {
        if (links is null) return block.Text;
        var text = new StringBuilder();
        int slot = 0;
        foreach (var c in block.Text)
        {
            if (c != SourceBlock.ReferenceSlot) text.Append(c);
            else
            {
                if (isReference?.Invoke(slot) == true) text.Append(c);
                else if (slot < links.Count) text.Append(links[slot].Text);
                slot++;
            }
        }
        return Collapse(text.ToString());
    }

    private static string Collapse(string text) => Whitespace().Replace(text, " ").Trim();

    private sealed class Walker
    {
        private static readonly HashSet<string> BlockNames = new(StringComparer.Ordinal)
        {
            "p", "div", "h1", "h2", "h3", "h4", "h5", "h6", "li", "blockquote", "tr", "section", "header", "footer",
            "figcaption", "dd", "dt"
        };

        private readonly StringBuilder _text = new();
        private readonly List<string> _ids = [];
        private readonly List<Link> _links = [];
        private string? _note;
        private string? _backLink;
        private int _notes;

        public Page Page { get; } = new();

        public void Element(XElement element)
        {
            var name = element.Name.LocalName.ToLowerInvariant();
            if (name is "head" or "script" or "style") return;
            if (name == "br")
            {
                _text.Append(' ');
                return;
            }

            // A note body is cut off from its surroundings, whatever element holds it.
            bool isNote = _note is null && Is(element, ["footnote", "endnote", "rearnote"], ["doc-footnote", "doc-endnote"]);
            if (isNote)
            {
                Flush();
                _note = "note" + (++_notes).ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            if ((string?)element.Attribute("id") is { } id) _ids.Add(id);

            if (name == "a" && (string?)element.Attribute("href") is { } href && IsInternal(href))
                Anchor(element, href);
            else
                Children(element);

            if (BlockNames.Contains(name) && !element.IsEmpty) Flush();
            if (isNote)
            {
                Flush();
                _note = null;
            }
        }

        private void Children(XElement element)
        {
            foreach (var node in element.Nodes())
            {
                if (node is XText text) _text.Append(text.Value);
                else if (node is XElement child) Element(child);
            }
        }

        private void Anchor(XElement element, string href)
        {
            var label = element.Value.Trim();
            if (_backLink is null && _text.ToString().AsSpan().Trim().IsEmpty && BackLinkLabel().IsMatch(label))
                _backLink = label;

            bool noteRef = Is(element, ["noteref"], ["doc-noteref"])
                           || (NoteLabel().IsMatch(label)
                               && (element.Ancestors().Any(IsSup) || element.Descendants().Any(IsSup)));
            if (!noteRef)
            {
                Children(element);
                return;
            }
            foreach (var inner in element.Descendants().Attributes("id")) _ids.Add(inner.Value);
            _links.Add(new Link(element.Value, href));
            _text.Append(SourceBlock.ReferenceSlot);
        }

        private static bool IsSup(XElement element) => element.Name.LocalName == "sup";

        private static bool IsInternal(string href) => !href.Contains(':');

        /// <summary>Ends the block. Ids with no text yet wait for the next block.</summary>
        private void Flush()
        {
            int link = 0;
            foreach (var piece in BlankLine().Split(_text.ToString()))
            {
                var text = Collapse(piece);
                if (text.Length == 0) continue;
                var block = new SourceBlock(text) { NoteKey = _note };
                Page.Blocks.Add(block);
                int slots = text.Count(c => c == SourceBlock.ReferenceSlot);
                if (slots > 0) Page.Links[block] = _links.GetRange(link, Math.Min(slots, _links.Count - link));
                link += slots;
                foreach (var id in _ids) Page.Ids.TryAdd(id, block);
                _ids.Clear();
                if (_backLink is not null) Page.BackLinks[block] = _backLink;
                _backLink = null;
            }
            _text.Clear();
            _links.Clear();
        }

        /// <summary>Ids after the last text belong to the last block.</summary>
        public void End()
        {
            Flush();
            if (Page.Blocks.Count > 0)
                foreach (var id in _ids)
                    Page.Ids.TryAdd(id, Page.Blocks[^1]);
        }
    }

    [GeneratedRegex(@"&([A-Za-z][A-Za-z0-9]*);")]
    private static partial Regex NamedEntity();

    [GeneratedRegex(@"\n\s*\n")]
    private static partial Regex BlankLine();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"^([0-9]{1,4}|[*†‡])\z")]
    private static partial Regex NoteLabel();

    [GeneratedRegex(@"^(\[?[0-9]{1,4}[\]).]?|[*†‡↩↑^]︎?)\z")]
    private static partial Regex BackLinkLabel();
}
