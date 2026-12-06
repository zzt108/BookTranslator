using System.Globalization;
using BookTranslator.Core.Monitoring;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class MonitoringSteps : IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private GpuSnapshot? _gpu;

    [Given("the system culture is {}")]
    public void GivenCulture(TextArg name) => CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name.Value!);

    [When("the nvidia-smi output {} is parsed")]
    public void WhenParsed(TextArg output) => _gpu = NvidiaSmiParser.Parse(output.Value!);

    /// <summary><c>(null)</c> means no GPU.</summary>
    [Then("the GPU reading is {}")]
    public void ThenReading(TextArg reading) =>
        (_gpu is null
                ? null
                : $"used {Text(_gpu.UsedMb)}, total {Text(_gpu.TotalMb)}, utilization {Text(_gpu.UtilizationPercent)}")
            .Should().Be(reading.Value);

    public void Dispose() => CultureInfo.CurrentCulture = _culture;

    private static string Text(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "unknown";
}
