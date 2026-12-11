using System.Text;

namespace BookTranslator.Core.Books;

/// <summary>Renders a book as plain Markdown: the extracted source text and the translated result.</summary>
public static class MarkdownWriter
{
    public static string ToMarkdown(string title, IEnumerable<Chapter> chapters)
    {
        var sb = new StringBuilder($"# {title}\n\n");
        int i = 0;
        foreach (var chapter in chapters)
        {
            sb.Append($"\n---\n\n<!-- part {++i} -->\n\n");
            foreach (var paragraph in chapter.Paragraphs) sb.Append(Rendered(paragraph)).Append("\n\n");
        }
        return sb.ToString();
    }

    /// <summary>A note paragraph in the Markdown footnote syntax: <c>[^n]: text</c>.</summary>
    private static string Rendered(string paragraph) =>
        FootnoteMarks.NoteNumber(paragraph) is { } number
            ? $"{FootnoteMarks.Mark(number)}:{paragraph[FootnoteMarks.Mark(number).Length..]}"
            : paragraph;
}
