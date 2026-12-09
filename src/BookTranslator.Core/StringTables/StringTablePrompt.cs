using System.Text;
using BookTranslator.Core.Translation;

namespace BookTranslator.Core.StringTables;

/// <summary>The messages of one batch: the generic rules, the format's notes and the glossary, then the lines.</summary>
public static class StringTablePrompt
{
    public static IReadOnlyList<ChatMessage> Build(string from, string to, string formatNotes, string? glossary,
                                                   string numberedLines) =>
    [
        new ChatMessage("system", System(from, to, formatNotes, glossary)),
        new ChatMessage("user", $"{ChatTranslatorPrompt.TextHeader}\n{numberedLines}"),
    ];

    private static string System(string from, string to, string formatNotes, string? glossary)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"You translate the string table of a game or an application from {from} into {to}.");
        sb.AppendLine("Rules:");
        sb.AppendLine("- Answer with exactly one line for each input line, starting with its [n] prefix, and nothing else.");
        sb.AppendLine("- Copy control codes and placeholders unchanged and keep them in their place in the sentence.");
        sb.AppendLine("- A string may be a fragment of a sentence: follow the source's first-letter case and its leading or trailing \"...\".");
        sb.AppendLine("- Never add a suffix to a placeholder; rephrase instead.");
        sb.AppendLine("- Keep user interface text short and consistent.");
        sb.AppendLine("- Leave names that are not in the glossary as they are.");
        sb.AppendLine("- Do not reformat quotation marks or dashes.");
        sb.AppendLine(formatNotes.Trim());
        if (!string.IsNullOrWhiteSpace(glossary))
        {
            sb.AppendLine("Always use this glossary for names and recurring terms (source = translation):");
            sb.AppendLine(glossary.Trim());
        }
        return sb.ToString();
    }
}
