using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Extensions.Footnotes;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace BookTranslator.Core.Books;

/// <summary>
/// A <c>.md</c> source as plain paragraphs: inline marks, list and quote markers are dropped and their text kept;
/// images, code blocks, thematic breaks and HTML are left out.
/// </summary>
internal static class MarkdownReader
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseFootnotes().Build();

    public static Book Read(string path)
    {
        var front = FrontMatter.Parse(StrictText.Read(path));
        var document = Markdown.Parse(front.Body, Pipeline);

        var blocks = new List<SourceBlock>();
        foreach (var block in document) Add(block, blocks, topLevel: true);

        var notes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var note in document.Descendants<Footnote>())
        {
            var body = new List<SourceBlock>();
            foreach (var block in note) Add(block, body, topLevel: false);
            notes[KeyOf(note)] = string.Join(' ', body.Select(b => NoteCollector.Clean(b.Text)).Where(t => t.Length > 0));
        }

        var (chapters, toc, _) = HeadingChapters.Build(blocks, notes);
        return new Book(SourceTitle.Resolve(front.Title, path), chapters, front.Authors, toc);
    }

    private static void Add(Block block, List<SourceBlock> blocks, bool topLevel)
    {
        switch (block)
        {
            // The note bodies are read apart: they go where they are referred to.
            case LinkReferenceDefinitionGroup:
            case FootnoteGroup:
                break;
            case ContainerBlock container:
                foreach (var child in container) Add(child, blocks, topLevel: false);
                break;
            case HeadingBlock heading:
                blocks.Add(BlockOf(heading.Inline, topLevel ? heading.Level : 0));
                break;
            case ParagraphBlock paragraph:
                blocks.Add(BlockOf(paragraph.Inline));
                break;
        }
    }

    private static string KeyOf(Footnote note) => note.Label ?? "";

    private static SourceBlock BlockOf(ContainerInline? inline, int headingLevel = 0)
    {
        var text = new StringBuilder();
        var references = new List<string>();
        if (inline is not null) Append(inline, text, references);
        var block = new SourceBlock(Regex.Replace(text.ToString(), @"\s+", " ").Trim(), headingLevel);
        block.References.AddRange(references);
        return block;
    }

    private static void Append(Inline inline, StringBuilder text, List<string> references)
    {
        switch (inline)
        {
            case LinkInline { IsImage: true }:
                break;
            case FootnoteLink { IsBackLink: false } reference:
                references.Add(KeyOf(reference.Footnote));
                text.Append(SourceBlock.ReferenceSlot);
                break;
            case LiteralInline literal:
                text.Append(literal.Content.AsSpan());
                break;
            case CodeInline code:
                text.Append(code.Content);
                break;
            case AutolinkInline link:
                text.Append(link.Url);
                break;
            case HtmlEntityInline entity:
                text.Append(entity.Transcoded.AsSpan());
                break;
            case LineBreakInline:
                text.Append(' ');
                break;
            case ContainerInline container:
                foreach (var child in container) Append(child, text, references);
                break;
        }
    }
}
