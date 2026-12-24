namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class ContrastE2ETests(AppsFixture apps)
{
    [Fact]
    public async Task AuditUi_AForegroundMadeTooFaint_IsReportedWithItsRatioUntilItIsReverted()
    {
        const string Finding = @"\n  e\d+ TextBlock #Greeting ""[^""]+"" 2\.6:1 needs 4\.5:1 \(#FF999999 on #FFF7F7F7\)";

        try
        {
            await apps.Net11Async("set_property", Args.Of(("element", "#Greeting"), ("name", "Foreground"), ("value", "#FF999999")));

            Assert.Matches(Finding, await apps.Net11Async("audit_ui", Args.Of(("element", "#Root"))));
        }
        finally
        {
            await apps.Net11Async("set_property", Args.Of(("element", "#Greeting"), ("name", "Foreground"), ("revert", true)));
        }

        Assert.DoesNotMatch(Finding, await apps.Net11Async("audit_ui", Args.Of(("element", "#Root"))));
    }

    [Fact]
    public async Task AuditUi_OnTheFrameworkSample_FindsTheAccentTextBelowTheThreshold()
    {
        var report = await apps.CallAsync("audit_ui", Args.Of(("app", apps.Net48.ToString(CultureInfo.InvariantCulture)), ("element", "#Root")));

        Assert.Matches(@"\n  e\d+ TextBlock #AccentText ""Accent"" 4\.2:1 needs 4\.5:1 \(#FF0078D4 on #FFF7F7F7\)", report);
    }
}
