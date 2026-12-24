using System.Globalization;
using System.Text.RegularExpressions;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed partial class ArgumentNoteTests(WpfHost host)
{
    [Fact]
    public async Task FindElements_MaxAboveItsLimit_EndsWithTheCapItUsed()
    {
        var capped = await host.TextAsync("find_elements", ("name", "SaveButton"), ("max", "9999"));
        var within = await host.TextAsync("find_elements", ("name", "SaveButton"), ("max", "2000"));

        Assert.Equal(within + "\nmax=9999 capped at 2000", capped);
    }

    [Fact]
    public async Task WaitFor_ATimeoutOutsideItsRange_IsNotedOnSuccessAndOnError()
    {
        var satisfied = await host.TextAsync("wait_for", ("element", "#SaveButton"), ("timeoutMs", "400000"));
        var allowed = await host.TextAsync("wait_for", ("element", "#SaveButton"), ("timeoutMs", "300000"));
        var failed = await host.SendAsync("wait_for", ("element", "#NoSuchThing"), ("timeoutMs", "-5"));

        Assert.EndsWith("\ntimeoutMs=400000 capped at 300000", satisfied, StringComparison.Ordinal);
        Assert.DoesNotContain("capped at", allowed, StringComparison.Ordinal);
        Assert.False(failed.Succeeded);
        Assert.Contains("raise timeoutMs= (max 300000)", failed.Text, StringComparison.Ordinal);
        Assert.EndsWith("\ntimeoutMs=-5 raised to 0", failed.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetProperties_ACommaListInFilter_ListsThePropertiesOfEveryEntry()
    {
        var width = await host.TextAsync("get_properties", ("element", "#SaveButton"), ("all", "true"), ("filter", "ActualWidth"));
        var enabled = await host.TextAsync("get_properties", ("element", "#SaveButton"), ("all", "true"), ("filter", "IsEnabled"));
        var both = await host.TextAsync("get_properties", ("element", "#SaveButton"), ("all", "true"), ("filter", "actualwidth, IsEnabled"));

        Assert.InRange(Shown(width), 1, 10);
        Assert.InRange(Shown(enabled), 1, 10);
        Assert.Equal(Shown(width) + Shown(enabled), Shown(both));
        Assert.Contains("ActualWidth", both, StringComparison.Ordinal);
        Assert.Contains("IsEnabled", both, StringComparison.Ordinal);
    }

    private static int Shown(string answer) => int.Parse(Count.Match(answer).Groups[1].Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"  (\d+) of \d+ ")]
    private static partial Regex Count { get; }
}
