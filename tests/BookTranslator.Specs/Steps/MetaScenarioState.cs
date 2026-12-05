
namespace SpecCatalog
{
    /// <summary>Per-scenario state of the catalog (Meta) steps.</summary>
    public sealed class MetaScenarioState
    {
        public List<FeatureSource> Sources { get; } = [];
        public List<string> LegacyRuleIds { get; } = [];
        public FeatureCatalog? Catalog { get; set; }
        public string? Overview { get; set; }
        public IReadOnlyList<string> Problems { get; set; } = [];
    }
}
