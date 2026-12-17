namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class PropertyCommandTests(WpfHost host)
{
    [Fact]
    public async Task GetProperties_ShowsSetValuesWithTheirSourceAndBinding()
    {
        var properties = await host.TextAsync("get_properties", ("element", "#NameBox"));

        Assert.Matches(@"^e\d+ TextBox #NameBox @NameInput  \d+ of \d+ set properties", properties);
        Assert.Matches(@"Text = ""[^""]*""  Local \+Expression \+Binding\(CustomerName Active\)", properties);
        Assert.Contains("AutomationProperties.AutomationId = \"NameInput\"  Local", properties, StringComparison.Ordinal);
        Assert.DoesNotContain("IsTabStop = ", properties, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetProperties_AllWithFilter_ListsDefaultsByName()
    {
        var properties = await host.TextAsync("get_properties", ("element", "#NameBox"), ("all", "true"), ("filter", "tabstop"));

        Assert.Contains("IsTabStop = True  ", properties, StringComparison.Ordinal);
        Assert.DoesNotContain("Text = ", properties, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetProperty_OfABoundProperty_DescribesTheBindingAndItsResolvedSource()
    {
        var detail = await host.TextAsync("get_property", ("element", "#NameBox"), ("name", "Text"));

        Assert.Contains(".Text : String", detail, StringComparison.Ordinal);
        Assert.Contains("binding: Path=CustomerName", detail, StringComparison.Ordinal);
        Assert.Contains("UpdateSourceTrigger=PropertyChanged", detail, StringComparison.Ordinal);
        Assert.Contains("source: DataContext -> SampleModel.CustomerName", detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetProperty_DelvesIntoTheViewModelAndIndexesCollections()
    {
        var model = await host.TextAsync("get_property", ("element", "#HostWindow"), ("name", "DataContext"));
        var item = await host.TextAsync("get_property", ("element", "#ItemsList"), ("name", "ItemsSource[1]"));

        Assert.Contains("members:", model, StringComparison.Ordinal);
        Assert.Contains("Items = ObservableCollection<String> (Count=3)", model, StringComparison.Ordinal);
        Assert.Contains("value: \"Beta\"", item, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetProperty_AttachedPropertyByOwnerName()
    {
        var detail = await host.TextAsync("get_property", ("element", "#NameBox"), ("name", "AutomationProperties.AutomationId"));

        Assert.Contains("value: \"NameInput\"", detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetProperty_UnknownName_IsRefusedWithARemedy()
    {
        var reply = await host.SendAsync("get_property", ("element", "#NameBox"), ("name", "NoSuchProperty"));

        Assert.False(reply.Succeeded);
        Assert.StartsWith("ERROR PropertyNotFound", reply.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SetProperty_ConvertsLikeXamlAndClearRestoresTheStyleValue()
    {
        var set = await host.TextAsync("set_property", ("element", "#SaveButton"), ("name", "Background"), ("value", "Red"));
        var cleared = await host.TextAsync("set_property", ("element", "#SaveButton"), ("name", "Background"), ("clear", "true"));

        Assert.Contains("Background = #FFFF0000  Local", set, StringComparison.Ordinal);
        Assert.Contains("Background = #FF0078D4  Style", cleared, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SetProperty_BindingMarkup_BindsTheProperty()
    {
        var bound = await host.TextAsync("set_property", ("element", "#DetailsExpander"), ("name", "Tag"), ("value", "{Binding Status}"));

        Assert.Contains("+Binding(Status Active)", bound, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SetProperty_ReadOnlyProperty_IsRefused()
    {
        var reply = await host.SendAsync("set_property", ("element", "#NameBox"), ("name", "IsMouseOver"), ("value", "True"));

        Assert.False(reply.Succeeded);
        Assert.Contains("read-only", reply.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BindingErrors_NameTheBrokenBindingAndItsPath()
    {
        var errors = await host.TextAsync("binding_errors");

        Assert.Matches(@"^\d+ broken bindings in the live tree", errors);
        Assert.Contains("TextBlock #BrokenBinding .Text  +Binding(DoesNotExist PathError)", errors, StringComparison.Ordinal);
    }
}
