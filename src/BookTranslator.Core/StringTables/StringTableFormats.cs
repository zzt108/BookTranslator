using System.Xml;
using System.Xml.Linq;
using BookTranslator.Core.StringTables.Rdr2;

namespace BookTranslator.Core.StringTables;

public static class StringTableFormats
{
    /// <summary>Asked in this order; the first that recognizes the root wins.</summary>
    public static IReadOnlyList<IStringTableFormat> All { get; } = [new Rdr2StringTableFormat()];

    /// <summary>Reads only up to the root element. The default reader settings keep DTDs prohibited.</summary>
    public static IStringTableFormat Detect(string path)
    {
        XName root;
        try
        {
            using var stream = File.OpenRead(path);
            using var reader = XmlReader.Create(stream);
            reader.MoveToContent();
            root = XName.Get(reader.LocalName, reader.NamespaceURI);
        }
        catch (XmlException ex)
        {
            throw new InvalidStringTableException(ex.Message);
        }
        return All.FirstOrDefault(f => f.Recognizes(root))
               ?? throw new InvalidStringTableException($"unknown string table format (root <{root.LocalName}>)");
    }
}
