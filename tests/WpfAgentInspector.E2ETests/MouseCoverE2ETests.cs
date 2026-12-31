namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class MouseCoverE2ETests(AppsFixture apps)
{
    private const string Mark = @"\ncovered by e\d+ ListBoxItem at its centre - a user's click there does not reach the target\n";
    private const string Finding = @"\n  e\d+ Button #SaveButton is covered by e\d+ ListBoxItem";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AButtonUnderTheList_IsClickedAndMarkedUntilTheListMovesBack(bool isFramework)
    {
        var app = (isFramework ? apps.Net48 : apps.Net11).ToString(CultureInfo.InvariantCulture);

        try
        {
            await apps.CallAsync("set_property", Args.Of(("app", app), ("element", "#ItemsList"), ("name", "RenderTransform"), ("value", "1,0,0,1,0,-60")));

            Assert.Matches(@"^invoke e\d+ Button #SaveButton" + Mark + "now: ", await apps.CallAsync("interact", Args.Of(("app", app), ("element", "#SaveButton"))));
            Assert.Matches(@" \(wpf\)" + Mark + "focus: ", await apps.CallAsync("send_input", Args.Of(("app", app), ("element", "#SaveButton"), ("click", "left"))));
            Assert.Matches(Finding, await apps.CallAsync("audit_ui", Args.Of(("app", app), ("element", "#Root"))));
        }
        finally
        {
            await apps.CallAsync("set_property", Args.Of(("app", app), ("element", "#ItemsList"), ("name", "RenderTransform"), ("revert", true)));
        }

        Assert.Contains(", 0 covered controls, ", await apps.CallAsync("audit_ui", Args.Of(("app", app), ("element", "#Root"))), StringComparison.Ordinal);
    }
}
