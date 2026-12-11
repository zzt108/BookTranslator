namespace BookTranslator.Core.Books;

/// <summary>
/// The leading <c>---</c> block of a Markdown file, read line by line: <c>title:</c> and <c>author:</c> (one name or
/// a <c>- name</c> list). Everything else in the block is ignored.
/// </summary>
internal sealed record FrontMatter(string Body, string? Title, IReadOnlyList<string> Authors)
{
    private const string Fence = "---";

    public static FrontMatter Parse(string text)
    {
        var lines = text.Split('\n');
        int end = lines[0].TrimEnd() == Fence ? Array.FindIndex(lines, 1, line => line.TrimEnd() == Fence) : -1;
        if (end < 0) return new FrontMatter(text, null, []);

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

    private static string Unquote(string value)
    {
        value = value.Trim();
        return value.Length >= 2 && value[0] == value[^1] && value[0] is '"' or '\'' ? value[1..^1].Trim() : value;
    }
}
