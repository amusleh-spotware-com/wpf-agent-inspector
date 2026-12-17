namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class StyleCommandTests(WpfHost host)
{
    [Fact]
    public async Task GetStyles_ShowsTheKeySettersAndTriggerState()
    {
        var styles = await host.TextAsync("get_styles", ("element", "#SaveButton"));

        Assert.Contains("style: key=PrimaryButton TargetType=Button source=Local", styles, StringComparison.Ordinal);
        Assert.Contains("setter Background = #FF0078D4", styles, StringComparison.Ordinal);
        Assert.Contains("trigger IsMouseOver=True  inactive -> Foreground=#FFFFFF00", styles, StringComparison.Ordinal);
        Assert.Contains("template: ControlTemplate", styles, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetStyles_OfAnUnstyledControl_SaysItUsesTheThemeStyle()
    {
        var styles = await host.TextAsync("get_styles", ("element", "#AgreeBox"));

        Assert.Contains("style: none", styles, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetResources_ListsTheChainWithValuesAndTypes()
    {
        var resources = await host.TextAsync("get_resources", ("element", "#SaveButton"));

        Assert.Contains("Window #HostWindow", resources, StringComparison.Ordinal);
        Assert.Contains("AccentBrush = #FF0078D4  (SolidColorBrush)", resources, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetResources_Key_ResolvesItAndNamesItsOwner()
    {
        var resource = await host.TextAsync("get_resources", ("element", "#SaveButton"), ("key", "AccentBrush"));
        var missing = await host.TextAsync("get_resources", ("element", "#SaveButton"), ("key", "NoSuchKey"));

        Assert.Contains("key AccentBrush = #FF0078D4", resource, StringComparison.Ordinal);
        Assert.Contains("defined in: e", resource, StringComparison.Ordinal);
        Assert.Contains("#HostWindow", resource, StringComparison.Ordinal);
        Assert.StartsWith("0 resources match key NoSuchKey", missing, StringComparison.Ordinal);
    }
}
