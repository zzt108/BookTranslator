using System.Text;

namespace BookTranslator;

public static class Prompts
{
    public static string System(string from, string to, string? glossary)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"You are an experienced literary translator. Translate the user's text from {from} into {to}.");
        sb.AppendLine("Rules:");
        sb.AppendLine("- Output ONLY the translation. No comments, no notes, no explanations, no preface.");
        sb.AppendLine("- Keep the paragraph structure: one blank line between paragraphs, same number of paragraphs as the source.");
        sb.AppendLine($"- Write natural, fluent, idiomatic {to}. Do not translate word by word; translate idioms by meaning.");
        sb.AppendLine("- Keep the narrator's voice, tense and register consistent. Dialogue must sound like real spoken language.");
        if (to.Equals("Hungarian", StringComparison.OrdinalIgnoreCase))
        {
            sb.AppendLine("- Format dialogue the Hungarian way: each spoken line starts with an en dash (–), not quotation marks.");
            sb.AppendLine("- Choose tegezés/magázás according to the relationship of the characters and keep it consistent.");
        }
        if (!string.IsNullOrWhiteSpace(glossary))
        {
            sb.AppendLine("- Always use this glossary for names and recurring terms (source = translation):");
            sb.AppendLine(glossary.Trim());
        }
        return sb.ToString();
    }

    public static string User(string textToTranslate, string? previousTranslated)
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(previousTranslated))
        {
            sb.AppendLine("PREVIOUS PASSAGE (already translated, for context only - do NOT repeat or translate it):");
            sb.AppendLine(previousTranslated.Trim());
            sb.AppendLine();
        }
        sb.AppendLine("TEXT TO TRANSLATE:");
        sb.AppendLine(textToTranslate.Trim());
        return sb.ToString();
    }
}
