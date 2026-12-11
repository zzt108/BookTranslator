using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace BookTranslator.Core.StringTables.Rdr2;

/// <summary>The official language file of RDR2, as Universal RDR2 String Translator loads it.</summary>
public sealed partial class Rdr2StringTableFormat : IStringTableFormat
{
    private const string RootName = "StringTable";
    private const string EntryName = "String";
    private const string IdName = "id";

    // Written by hand: the game files use apostrophes, which XmlWriter does not.
    private const string Declaration = "<?xml version='1.0' encoding='utf-8'?>";

    public string Name => "RDR2 string table";

    public bool Recognizes(XName root) => root == RootName;

    public TokenRules Tokens { get; } = new(AnyToken(), token => StructuralToken().IsMatch(token));

    public string PromptNotes => """
        This is the language file of the game Red Dead Redemption 2.
        - Control codes look like ~...~.
        - A ~sl:...~ code is subtitle timing: keep it between the same sentences.
        - ~1~, ~2~ and the like are placeholders the game fills in.
        - A line starting with ~z~ is spoken dialogue: natural spoken language, with the form of address (formal or informal) the source shows.
        - Other lines are user interface text, in the informal imperative.
        """;

    // No space inside, so "a ~ b" holds no token.
    [GeneratedRegex("~[A-Za-z0-9_:.]*~")]
    private static partial Regex AnyToken();

    /// <summary>The dialogue mark, the subtitle timings and the numbered placeholders.</summary>
    [GeneratedRegex(@"^~(z|sl:[0-9:.]*|[0-9]+[A-Za-z]*)~$")]
    private static partial Regex StructuralToken();

    /// <summary>
    /// Restores a lost colon before the closing tilde: <c>~sl:1.0~</c> for <c>~sl:1.0:~</c>. Only when the source proves
    /// the code (it has more of the colon form than the translation and none of the colonless form), as many as are
    /// missing, left to right.
    /// </summary>
    public (string Text, int Repaired) RepairTokens(string source, string translation)
    {
        var inSource = Count(source);
        var inTranslation = Count(translation);
        var toRestore = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (token, wanted) in inSource)
        {
            if (!token.EndsWith(":~", StringComparison.Ordinal) || !StructuralToken().IsMatch(token)) continue;
            var colonless = token[..^2] + "~";
            inTranslation.TryGetValue(token, out var have);
            inTranslation.TryGetValue(colonless, out var surplus);
            if (wanted <= have || surplus == 0 || inSource.ContainsKey(colonless)) continue;
            toRestore[colonless] = Math.Min(wanted - have, surplus);
        }
        if (toRestore.Count == 0) return (translation, 0);

        var repaired = 0;
        var text = AnyToken().Replace(translation, match =>
        {
            if (!toRestore.TryGetValue(match.Value, out var left) || left == 0) return match.Value;
            toRestore[match.Value] = left - 1;
            repaired++;
            return match.Value[..^1] + ":~";
        });
        return (text, repaired);
    }

    private static Dictionary<string, int> Count(string text)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (Match match in AnyToken().Matches(text))
            counts[match.Value] = counts.GetValueOrDefault(match.Value) + 1;
        return counts;
    }

    public StringTableDocument Read(string path)
    {
        var units = new List<StringUnit>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            using var stream = File.OpenRead(path);
            using var reader = XmlReader.Create(stream); // default settings: no DTD, no entity expansion
            reader.MoveToContent();
            if (!reader.IsEmptyElement)
            {
                reader.Read();
                while (reader.NodeType != XmlNodeType.EndElement)
                {
                    if (reader.NodeType == XmlNodeType.Element)
                    {
                        var unit = ReadEntry(reader);
                        if (!ids.Add(unit.Id)) throw new InvalidStringTableException($"duplicate id {unit.Id}");
                        units.Add(unit);
                    }
                    else if (reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA)
                        throw new InvalidStringTableException($"unexpected text in <{RootName}>");
                    reader.Read();
                }
            }
            while (reader.Read()) { } // anything after the root must be well-formed too
        }
        catch (XmlException ex)
        {
            throw new InvalidStringTableException(ex.Message);
        }
        return new StringTableDocument(units, new Layout(EndsWithNewline(path)));
    }

    public void Write(string path, StringTableDocument source, Func<StringUnit, string> textFor)
    {
        var xml = new StringBuilder(Declaration).Append('\n');
        var settings = new XmlWriterSettings
        {
            OmitXmlDeclaration = true, Indent = true, IndentChars = "  ", NewLineChars = "\n",
        };
        using (var writer = XmlWriter.Create(xml, settings))
        {
            writer.WriteStartElement(RootName);
            foreach (var unit in source.Units)
            {
                writer.WriteStartElement(EntryName);
                writer.WriteAttributeString(IdName, unit.Id);
                writer.WriteString(textFor(unit));
                writer.WriteFullEndElement(); // an empty text is not self-closing
            }
            writer.WriteFullEndElement();
        }
        if (source.Layout is Layout { FinalNewline: true }) xml.Append('\n');
        AtomicFile.WriteAllText(path, xml.ToString());
    }

    /// <summary>Leaves the reader on the entry's end.</summary>
    private static StringUnit ReadEntry(XmlReader reader)
    {
        if (reader.Name != EntryName)
            throw new InvalidStringTableException($"unexpected element <{reader.Name}> in <{RootName}>");
        var id = reader.GetAttribute(IdName)
                 ?? throw new InvalidStringTableException($"a <{EntryName}> without an id");
        if (reader.AttributeCount != 1)
            throw new InvalidStringTableException($"another attribute than id in {id}");

        var text = new StringBuilder();
        if (!reader.IsEmptyElement)
        {
            while (reader.Read() && reader.NodeType != XmlNodeType.EndElement)
            {
                if (reader.NodeType == XmlNodeType.Element)
                    throw new InvalidStringTableException($"a child element in {id}");
                if (reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA
                    or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace)
                    text.Append(reader.Value);
            }
        }
        var value = text.ToString();
        if (value.AsSpan().IndexOfAny('\r', '\n') >= 0)
            throw new InvalidStringTableException($"line break in {id}");
        return new StringUnit(id, value);
    }

    private static bool EndsWithNewline(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length == 0) return false;
        stream.Seek(-1, SeekOrigin.End);
        return stream.ReadByte() == '\n';
    }

    private sealed record Layout(bool FinalNewline);
}
