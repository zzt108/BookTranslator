using System.Globalization;
using System.Text.Json;
using BookTranslator.Core.Downloads;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class CatalogSteps
{
    private string _tree = "[]";
    private IReadOnlyList<ModelFileGroup> _groups = [];

    [Given("the recorded file tree {}")]
    public void GivenTree(TextArg fixture) =>
        _tree = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture.Value!));

    private string? _secondPage;

    [Given("a second page with the file {} of {int} bytes")]
    public void GivenSecondPage(TextArg path, int size) =>
        _secondPage = JsonSerializer.Serialize(new[] { new { type = "file", path = path.Value, size } });

    [Then("the model variants include {}")]
    public void ThenInclude(ListArg names) => _groups.Select(g => g.Name).Should().Equal(names.Items);

    [When("the model files are listed")]
    public async Task WhenListed()
    {
        using var client = new HttpClient(new StubHttp(request =>
        {
            if (request.RequestUri!.Query.Contains("cursor=2")) return StubHttp.Text(_secondPage!);
            var first = StubHttp.Text(_tree);
            if (_secondPage is not null)
                first.Headers.Add("Link", "<https://huggingface.co/api/models/owner/repo/tree/main?cursor=2>; rel=\"next\"");
            return first;
        }));
        _groups = await new HuggingFaceCatalog(client).ListGgufAsync("owner/repo", CancellationToken.None);
    }

    [Then("the model variants are:")]
    public void ThenVariants(DataTable table) =>
        _groups.Select(g => (g.Name, g.Parts.Count, g.TotalSize, g.Parts[0].Sha256)).Should().Equal(table.Rows.Select(r =>
            (Cell(r, "name")!, int.Parse(r["parts"], CultureInfo.InvariantCulture),
                long.Parse(r["bytes"], CultureInfo.InvariantCulture), Cell(r, "sha256"))));

    private static string? Cell(DataTableRow row, string column) => new ArgumentTransformations().ToText(row[column]).Value;
}
