namespace BookTranslator.Core.Books;

/// <summary>
/// The leading <c>---</c> block of a Markdown file, read line by line: <c>title:</c> and <c>author:</c> (one name or
/// a <c>- name</c> list). Everything else in the block is ignored. A block holding any line that does not look like
/// YAML is no front matter (a thematic break, or the underline of a heading).
/// </summary>
internal sealed record FrontMatter(string Body, string? Title, IReadOnlyList<string> Authors)
{
    private const string Fence = "---";

    public static FrontMatter Parse(string text)
    {
        var lines = text.Split('\n');
        int end = lines[0].TrimEnd() == Fence ? Array.FindIndex(lines, 1, line => line.TrimEnd() == Fence) : -1;
        if (end < 0 || !lines[1..end].All(LooksLikeYaml)) return new FrontMatter(text, null, []);

        string? title = null;
        var authors = new List<string>();
        bool inAuthorList = false;
        foreach (var line in lines[1..end])
        {
            var item = line.Trim();
            if (inAuthorList && item.StartsWith("- ", StringComparison.Ordinal))
            {
                authors.Add(Unquote(item[2..]));
                continue;
            }
            inAuthorList = false;
            if (line.StartsWith("title:", StringComparison.Ordinal)) title = Unquote(line["title:".Length..]);
            else if (line.StartsWith("author:", StringComparison.Ordinal))
            {
                var name = Unquote(line["author:".Length..]);
                if (name.Length > 0) authors.Add(name);
                else inAuthorList = true;
            }
        }
        return new FrontMatter(string.Join('\n', lines[(end + 1)..]), title,
            authors.Where(a => a.Length > 0).ToList());
    }

    /// <summary>A blank line, a comment, a list item, an indented line or a <c>key:</c> line; prose is none of these.</summary>
    private static bool LooksLikeYaml(string line)
    {
        if (string.IsNullOrWhiteSpace(line) || char.IsWhiteSpace(line[0])) return true;
        if (line[0] == '#' || line.StartsWith("- ", StringComparison.Ordinal)) return true;
        int colon = line.IndexOf(':');
        return colon > 0 && line[..colon].All(c => char.IsLetterOrDigit(c) || c is '_' or '-' or '.' or ' ');
    }

    private static string Unquote(string value)
    {
        value = value.Trim();
        return value.Length >= 2 && value[0] == value[^1] && value[0] is '"' or '\'' ? value[1..^1].Trim() : value;
    }
}
