using System.Globalization;
using BookTranslator.Core.Monitoring;
using Reqnroll;
using SpecCatalog;

namespace BookTranslator.Specs.Steps;

[Binding]
public sealed class MonitoringSteps
{
    private GpuSnapshot? _gpu;

    [When("the nvidia-smi output {} is parsed")]
    public void WhenParsed(TextArg output) => _gpu = NvidiaSmiParser.Parse(output.Value!);

    [Then("the GPU has used {word}, total {word} and utilization {word}")]
    public void ThenGpu(string used, string total, string utilization) =>
        _gpu.Should().Be(new GpuSnapshot(Value(used), Value(total), Value(utilization)));

    [Then("there is no GPU")]
    public void ThenNoGpu() => _gpu.Should().BeNull();

    private static int? Value(string text) => text == "unknown" ? null : int.Parse(text, CultureInfo.InvariantCulture);
}
