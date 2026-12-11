using System.Globalization;
using BookTranslator.Core.Books;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class ChunkingSteps
{
    private readonly List<string> _paragraphs = [];
    private List<Chunk> _chunks = [];
    private TextRules _rules = TextRules.Spaced;

    [Given("paragraphs of {} words")]
    public void GivenParagraphs(ListArg wordCounts) =>
        _paragraphs.AddRange(wordCounts.Items.Select(n => Words(int.Parse(n, CultureInfo.InvariantCulture))));

    [Given("one paragraph of {int} sentences of {int} words")]
    public void GivenSentences(int sentences, int words) =>
        _paragraphs.Add(string.Join(' ', Enumerable.Range(0, sentences).Select(_ => Words(words) + ".")));

    [Given("the {} paragraph {}")]
    public void GivenTextParagraph(TextArg language, TextArg paragraph)
    {
        _rules = TextRules.For(language.Value!);
        _paragraphs.Add(paragraph.Value!);
    }

    [When("the chapter is chunked with at most {int} words")]
    public void WhenChunked(int maxWords) => _chunks = Chunker.Split(_paragraphs, maxWords, _rules);

    [Then("the chunks are {}")]
    public void ThenChunksAre(ChunksArg expected) =>
        _chunks.Select(c => string.Join(",", c.Paragraphs.Select(_rules.CountWords)))
            .Should().Equal(expected.Chunks.Select(c => string.Join(",", c)));

    [Then("the {} text {} has {int} words")]
    public void ThenTextHasWords(TextArg language, TextArg text, int words) =>
        TextRules.For(language.Value!).CountWords(text.Value!).Should().Be(words);

    [Then("the chunk texts are {}")]
    public void ThenChunkTextsAre(ListArg expected) =>
        _chunks.Select(c => string.Join("\n\n", c.Paragraphs)).Should().Equal(expected.Items);

    [Then("every chunk ends with a sentence end")]
    public void ThenEveryChunkEndsWithSentenceEnd() =>
        _chunks.Should().OnlyContain(c => c.Paragraphs[c.Paragraphs.Count - 1].EndsWith('.'));

    [Then("the oversized chunks are {}")]
    public void ThenOversizedAre(ListArg numbers) =>
        _chunks.Select((c, i) => (c, i)).Where(x => x.c.IsOversized)
            .Select(x => (x.i + 1).ToString(CultureInfo.InvariantCulture))
            .Should().Equal(numbers.Items);

    private static string Words(int count) => string.Join(' ', Enumerable.Repeat("word", count));
}
