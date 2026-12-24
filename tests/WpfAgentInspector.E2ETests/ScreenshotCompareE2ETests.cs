using ModelContextProtocol.Protocol;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class ScreenshotCompareE2ETests(AppsFixture apps)
{
    private const string Row = "#AuditRow";

    [Theory]
    [InlineData("Net11")]
    [InlineData("Net48")]
    public async Task Compare_AfterAPropertyChange_NamesTheElement_AndSaysSameOnceReverted(string runtime)
    {
        var app = (runtime is "Net48" ? apps.Net48 : apps.Net11).ToString(CultureInfo.InvariantCulture);
        var before = Path.Combine(Repository.IsolatedDirectory("compare"), "before.png");

        await apps.CallAsync("screenshot", Args.Of(("app", app), ("element", Row), ("path", before)));
        await apps.CallAsync("set_property", Args.Of(("app", app), ("element", "#OffThemeBadge"), ("name", "Background"), ("value", "#FF0000FF")));

        var changed = await apps.Server.CallRawAsync("screenshot", Args.Of(("app", app), ("element", Row), ("compare", before)), TestContext.Current.CancellationToken);

        await apps.CallAsync("set_property", Args.Of(("app", app), ("element", "#OffThemeBadge"), ("name", "Background"), ("revert", true)));

        var reverted = await apps.CallAsync("screenshot", Args.Of(("app", app), ("element", Row), ("compare", before)));

        Assert.Matches(@"^changed: \d+\.\d\d% \(\d+ of \d+ pixels\) in 1 area\n\d+,\d+ \d+x\d+  e\d+ Border #OffThemeBadge 16x16$", Assert.Single(changed.Content.OfType<TextContentBlock>()).Text);
        Assert.Equal("image/png", Assert.Single(changed.Content.OfType<ImageContentBlock>()).MimeType);
        Assert.Matches(@"^same: 0 of [1-9]\d* pixels differ$", reverted);
    }

    [Fact]
    public async Task Compare_SavingOverItsOwnBaseline_IsRefusedAndKeepsTheFile()
    {
        var before = Path.Combine(Repository.IsolatedDirectory("compare"), "before.png");

        await apps.Net11Async("screenshot", Args.Of(("element", Row), ("path", before)));

        var saved = await File.ReadAllBytesAsync(before, TestContext.Current.CancellationToken);
        var refused = await apps.Net11Async("screenshot", Args.Of(("element", "#SaveButton"), ("compare", before), ("path", before.ToUpperInvariant())));

        Assert.StartsWith("ERROR InvalidArgument: path= and compare= are the same file", refused, StringComparison.Ordinal);
        Assert.Equal(saved, await File.ReadAllBytesAsync(before, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Compare_WithPath_SavesTheOutlinedPictureInsteadOfReturningIt()
    {
        var folder = Repository.IsolatedDirectory("compare");
        var before = Path.Combine(folder, "before.png");
        var outlined = Path.Combine(folder, "outlined.png");

        await apps.Net11Async("screenshot", Args.Of(("element", "#SaveButton"), ("path", before)));

        var answer = await apps.Net11Async("screenshot", Args.Of(("element", Row), ("compare", before), ("path", outlined)));

        Assert.StartsWith("size changed: ", answer, StringComparison.Ordinal);
        Assert.EndsWith("saved " + outlined, answer, StringComparison.Ordinal);
        Assert.True(File.Exists(outlined));
    }
}
