using System.Diagnostics;
using System.Text.RegularExpressions;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class HealthCommandTests(WpfHost host)
{
    [Fact]
    public async Task UiHealth_AnswersLatencyFramesElementsAndProcessFacts()
    {
        var health = await host.TextAsync("ui_health", ("seconds", "1"));

        Assert.StartsWith("sampled 1 s\nUI thread ", health, StringComparison.Ordinal);
        Assert.True(Number(health, @"\((\d+) samples\)") >= 2, health);
        Assert.True(Number(health, @"(\d+) visual elements") >= 20, health);
        Assert.True(Number(health, @"working set (\d+) MB") >= 10, health);
        Assert.True(Number(health, @"USER (\d+),") >= 1, health);
        Assert.Matches(@"\nverdict: .+$", health);
    }

    [Fact]
    public async Task UiHealth_ReportsHowLongTheUiThreadWasBlocked()
    {
        var sampling = host.TextAsync("ui_health", ("seconds", "2"));

        await host.RunAsync(static () => Busy(TimeSpan.FromMilliseconds(800)));

        var health = await sampling;

        Assert.InRange(Number(health, @"max (\d+) ms \("), 500, 5000);
        Assert.InRange(Number(health, @"longest frame gap (\d+) ms"), 500, 5000);
        Assert.InRange(Number(health, @"verdict: UI thread \d+ blocked (\d+) ms \(limit 100\)"), 500, 5000);
    }

    [Fact]
    public async Task UiHealth_AnswersWhileTheUiThreadIsStillBlocked()
    {
        var sampling = host.TextAsync("ui_health", ("seconds", "1"));
        var blocking = host.RunAsync(static () => Busy(TimeSpan.FromMilliseconds(2500)));
        var health = await sampling;
        var answeredFirst = !blocking.IsCompleted;

        await blocking;

        Assert.True(answeredFirst, health);
        Assert.Contains("elements not counted", health, StringComparison.Ordinal);
        Assert.InRange(Number(health, @"verdict: UI thread \d+ still blocked after (\d+) ms"), 700, 2500);
    }

    private static bool Busy(TimeSpan duration)
    {
        var clock = Stopwatch.StartNew();

        while (clock.Elapsed < duration)
            Thread.SpinWait(1000);

        return true;
    }

    private static int Number(string text, string pattern)
    {
        var match = Regex.Match(text, pattern);

        Assert.True(match.Success, pattern + " not in: " + text);

        return int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
    }
}
