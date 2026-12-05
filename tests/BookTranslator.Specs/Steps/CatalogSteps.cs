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

    [When("the model files are listed")]
    public async Task WhenListed()
    {
        using var client = new HttpClient(new StubHttp(_ => StubHttp.Text(_tree)));
        _groups = await new HuggingFaceCatalog(client).ListGgufAsync("owner/repo", CancellationToken.None);
    }

    [Then("the model variants are:")]
    public void ThenVariants(DataTable table) =>
        _groups.Select(g => (g.Name, g.Parts.Count, g.TotalSize)).Should().Equal(table.Rows.Select(r =>
            (r["name"].Trim('"'), int.Parse(r["parts"]), long.Parse(r["bytes"]))));
}
