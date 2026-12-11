using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace BookTranslator.Core.StringTables;

/// <summary>Everything one string table format knows. A new format is one more implementation.</summary>
public interface IStringTableFormat
{
    /// <summary>Shown on the Source tab.</summary>
    string Name { get; }

    /// <summary>The root element decides.</summary>
    bool Recognizes(XName root);

    /// <summary>Reads and validates the file; throws <see cref="InvalidStringTableException"/>.</summary>
    StringTableDocument Read(string path);

    /// <summary>Writes the table with the structure of <paramref name="source"/> and the texts of <paramref name="textFor"/>.</summary>
    void Write(string path, StringTableDocument source, Func<StringUnit, string> textFor);

    TokenRules Tokens { get; }

    /// <summary>Appended to the generic system message.</summary>
    string PromptNotes { get; }

    /// <summary>The translation with the tokens the model provably bent put right, and how many.</summary>
    (string Text, int Repaired) RepairTokens(string source, string translation) => (translation, 0);
}

/// <summary>
/// Every match of <paramref name="Token"/> is a control code, not text. A structural one must be kept by a
/// translation; a difference in the others is only worth a warning. A format without tokens passes a pattern that
/// never matches.
/// </summary>
public sealed record TokenRules(Regex Token, Func<string, bool> IsStructural);
