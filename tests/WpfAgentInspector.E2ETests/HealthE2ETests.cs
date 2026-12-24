using System.Text.RegularExpressions;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed partial class HealthE2ETests(AppsFixture apps)
{
    [Fact]
    public Task UiHealth_MeasuresTheRunningApp_OnNet11() => MeasuresAsync(apps.Net11);

    [Fact]
    public Task UiHealth_MeasuresTheRunningApp_OnNet48() => MeasuresAsync(apps.Net48);

    private async Task MeasuresAsync(int processId)
    {
        var health = await apps.CallAsync("ui_health", Args.Of(("app", processId.ToString(CultureInfo.InvariantCulture)), ("seconds", 1)));
        var elements = ThreadLine.Match(health);

        Assert.StartsWith("sampled 1 s\n", health, StringComparison.Ordinal);
        Assert.True(elements.Success, health);
        Assert.True(int.Parse(elements.Groups[1].Value, CultureInfo.InvariantCulture) >= 50, health);
        Assert.Matches(@"\nprocess: working set \d+ MB, managed heap \d+ MB, collections gen0 \+\d+ gen1 \+\d+ gen2 \+\d+, handles \d+, GDI \d+, USER \d+, threads \d+\nverdict: ", health);
    }

    [GeneratedRegex(@"UI thread \d+: latency p50 \d+\.\d ms, max \d+ ms \(\d+ samples\); \d+ fps, longest frame gap \d+ ms; (\d+) visual elements")]
    private static partial Regex ThreadLine { get; }
}
